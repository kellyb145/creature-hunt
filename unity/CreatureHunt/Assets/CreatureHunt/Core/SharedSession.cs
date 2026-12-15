using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CreatureHunt.Core
{
    public enum SharedState
    {
        Idle, Connecting, SameRole, VersionMismatch, SendingMap, WaitingForMap, MapRefused, LiningUp, Together, PeerLost
    }

    /// <summary>
    /// One iPad's side of the conversation with the other. The host owns the room map and the creature; the guest
    /// receives the map, lines up with it and then follows the creature. Time comes only from Tick, and nothing here
    /// uses threads or clocks, so each iPad can be ticked in any order and at any rate.
    ///
    /// Any message can go missing without either iPad noticing, so nothing counts on one message arriving. Whoever waits
    /// for an answer asks again, and everything small (the guest's status, the creature, the offsets) is said again every
    /// couple of seconds. Hearing something twice changes nothing.
    /// </summary>
    public sealed class SharedSession
    {
        const int MaxChunksPerTick = 4;
        const int MaxUnreadChunks = 32;
        const double RepeatSeconds = 2.0;
        const double ChunkSilenceSeconds = 5.0;
        const double RetryAfterFailureSeconds = 1.0;

        readonly IPeerLink link;
        readonly IRoomTracker tracker;
        readonly TestLog log;
        readonly MapAssembler assembler = new MapAssembler();
        readonly List<KeyValuePair<double, float>> myOffsets = new();

        enum Role { None, Host, Guest }

        Role role = Role.None;
        double now;
        int lastPeerCount;
        bool everHeardPeer;

        // True once the two iPads have said Hello and can work together, until either of them starts again.
        bool started;

        // The host's map, and how far the guest is with it.
        IReadOnlyList<MapChunk> chunks;
        byte[] mapHash;
        int nextChunk;
        int chunksGuestHas;

        // The guest's side: the map it has applied, and the room the tracker held right after that.
        byte[] appliedHash;
        int appliedRoom;
        double lastChunkAt;
        GuestPhase? sentPhase;
        int sentReceived;
        double nextStatusAt;

        // Messages waiting to go out.
        bool helloDue;
        bool replyDue;
        double nextHelloAt;
        bool creatureDue;
        int offsetsSent;
        double repeatAt;

        // After a failed Send we wait, then try a fresh Hello to start the conversation again.
        bool broken;
        double retryAt;

        double? togetherSince;

        public SharedSession(IPeerLink link, IRoomTracker tracker, TestLog log)
        {
            this.link = link ?? throw new ArgumentNullException(nameof(link));
            this.tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
            this.log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public SharedState State { get; private set; } = SharedState.Idle;
        public PoseData? Creature { get; private set; }
        public string PeerOsVersion { get; private set; }

        /// <summary>How much of the map the guest has, 0 to 1, the same on both iPads.</summary>
        public float Progress
        {
            get
            {
                switch (State)
                {
                    case SharedState.SendingMap:
                        return (float)chunksGuestHas / chunks.Count;
                    case SharedState.WaitingForMap:
                        return assembler.ChunkCount == 0 ? 0f : (float)assembler.Received / assembler.ChunkCount;
                    case SharedState.LiningUp:
                    case SharedState.Together:
                        return 1f;
                    default:
                        return 0f;
                }
            }
        }

        string MyDevice => role == Role.Guest ? "second" : "first";
        string PeerDevice => role == Role.Guest ? "first" : "second";

        /// <summary>Shares this map. Only right while this iPad's own tracker holds exactly this map and recognizes it.</summary>
        public void Host(byte[] map)
        {
            if (map == null || map.Length == 0 || map.Length > MapTransfer.MaxMapBytes)
                throw new ArgumentException("A room map must be between 1 byte and 64 MiB.", nameof(map));
            RequireNoRole();
            role = Role.Host;
            chunks = MapTransfer.Split(map);
            mapHash = MapTransfer.Checksum(map);
            Begin();
        }

        public void Join()
        {
            RequireNoRole();
            role = Role.Guest;
            Begin();
        }

        void RequireNoRole()
        {
            if (role != Role.None)
                throw new InvalidOperationException("This session has already hosted or joined.");
        }

        void Begin()
        {
            State = SharedState.Connecting;
            link.Start();
        }

        public void PlaceCreature(PoseData pose)
        {
            if (role != Role.Host)
                throw new InvalidOperationException("Only the host places the creature.");
            if (!PeerMessages.IsFinite(pose))
                throw new ArgumentException("The creature's pose must be made of finite numbers.", nameof(pose));
            Creature = pose;
            creatureDue = true;
        }

        /// <summary>Logs the reading here at once and sends it to the other iPad, now or at the next Together.</summary>
        public void ReportOffset(float meters)
        {
            if (!PeerMessages.IsValidMeters(meters))
                throw new ArgumentOutOfRangeException(nameof(meters), "An offset must be a finite number of zero or more.");
            if (!togetherSince.HasValue)
                throw new InvalidOperationException("There is nothing to count from before the iPads are first Together.");

            double seconds = Math.Max(0, now - togetherSince.Value);
            log.AddOffset(MyDevice, seconds, meters);
            myOffsets.Add(new KeyValuePair<double, float>(seconds, meters));
        }

        public void Tick(double nowSeconds)
        {
            if (role == Role.None)
                return;
            now = nowSeconds;

            int peerCount = link.PeerCount;
            bool connected = peerCount > 0;
            if (!connected && lastPeerCount > 0)
                OnConnectionLost();
            else if (connected && lastPeerCount == 0)
                OnConnected();
            lastPeerCount = peerCount;

            // Whatever is still queued from before a drop is stale unless it is an offset, which is true whenever it arrives.
            while (link.TryReceive(out byte[] data))
                Handle(data, connected);

            if (role == Role.Guest)
                FollowTracker();

            if (connected)
            {
                AskAgainIfUnanswered();
                SendWhatIsDue();
            }
        }

        void OnConnected()
        {
            helloDue = true;
            retryAt = now;
        }

        void OnConnectionLost()
        {
            helloDue = false;
            replyDue = false;
            broken = false;
            LosePeer();
        }

        /// <summary>The other iPad is gone for now: drop whatever was half done, but keep the room, the creature and the clock.</summary>
        void LosePeer()
        {
            started = false;
            assembler.Reset();
            State = everHeardPeer ? SharedState.PeerLost : SharedState.Connecting;
        }

        void Handle(byte[] data, bool connected)
        {
            if (!PeerMessages.TryGetKind(data, out MessageKind kind))
                return;

            if (kind == MessageKind.Offset)
            {
                if (PeerMessages.TryDecodeOffset(data, out double seconds, out float meters)
                    && !log.HasOffset(PeerDevice, seconds, meters))
                    log.AddOffset(PeerDevice, seconds, meters);
                return;
            }
            if (!connected)
                return;

            switch (kind)
            {
                case MessageKind.Hello:
                    if (PeerMessages.TryDecodeHello(data, out HelloMessage hello))
                        HandleHello(hello);
                    break;
                case MessageKind.MapChunk:
                    if (PeerMessages.TryDecodeChunk(data, out MapChunk chunk))
                        HandleChunk(chunk);
                    break;
                case MessageKind.GuestStatus:
                    if (PeerMessages.TryDecodeGuestStatus(data, out GuestPhase phase, out int received))
                        HandleGuestStatus(phase, received);
                    break;
                case MessageKind.Creature:
                    if (PeerMessages.TryDecodeCreature(data, out PoseData pose))
                        HandleCreature(pose);
                    break;
            }
        }

        void HandleHello(HelloMessage hello)
        {
            if (!hello.IsReply)
            {
                // Whatever the two iPads were in the middle of, the other one has started again.
                started = false;
                assembler.Reset();
                replyDue = true;
            }
            if (broken)
                retryAt = now;

            PeerOsVersion = hello.OsVersion;
            if (hello.IsHost == (role == Role.Host))
            {
                started = false;
                State = SharedState.SameRole;
                return;
            }

            everHeardPeer = true;
            if (!string.Equals(hello.OsVersion, tracker.OsVersion ?? string.Empty, StringComparison.Ordinal))
            {
                started = false;
                State = SharedState.VersionMismatch;
                return;
            }
            if (!started)
                StartConversation(hello);
        }

        void StartConversation(HelloMessage hello)
        {
            started = true;
            if (role == Role.Host)
            {
                nextChunk = 0;
                chunksGuestHas = 0;
                State = Same(hello.AppliedMapHash, mapHash) ? SharedState.LiningUp : SharedState.SendingMap;
            }
            else
            {
                lastChunkAt = now;
                sentPhase = null;
                State = Same(hello.AppliedMapHash, appliedHash) ? SharedState.LiningUp : SharedState.WaitingForMap;
            }
        }

        void HandleChunk(MapChunk chunk)
        {
            if (role != Role.Guest || !started || State != SharedState.WaitingForMap)
                return;

            lastChunkAt = now;
            assembler.Add(chunk);
            if (assembler.Failed)
            {
                // Everything arrived but it does not add up.
                AskForMap();
                return;
            }
            if (!assembler.Complete)
                return;

            byte[] map = assembler.Build();
            byte[] hash = assembler.Checksum;
            assembler.Reset();
            if (!tracker.TryApplyMap(map))
            {
                State = SharedState.MapRefused;
                return;
            }
            if (!Same(hash, appliedHash))
                togetherSince = null;
            appliedHash = hash;
            appliedRoom = tracker.RoomNumber;
            State = SharedState.LiningUp;
        }

        void HandleGuestStatus(GuestPhase phase, int received)
        {
            if (role != Role.Host || !started)
                return;

            switch (phase)
            {
                case GuestPhase.Receiving:
                    if (State == SharedState.SendingMap)
                        chunksGuestHas = Math.Min(received, chunks.Count);
                    break;
                case GuestPhase.Refused:
                    State = SharedState.MapRefused;
                    break;
                case GuestPhase.LiningUp:
                    State = SharedState.LiningUp;
                    break;
                case GuestPhase.Recognized:
                    EnterTogether();
                    break;
            }
        }

        void HandleCreature(PoseData pose)
        {
            if (role != Role.Guest || !started || (State != SharedState.LiningUp && State != SharedState.Together))
                return;
            Creature = pose;
        }

        /// <summary>The guest is Together exactly while its tracker recognizes the host's room.</summary>
        void FollowTracker()
        {
            if (appliedHash != null && tracker.RoomNumber != appliedRoom)
            {
                // This iPad holds another room now, so shared positions mean nothing here until it has the map again.
                appliedHash = null;
                togetherSince = null;
                if (started)
                    AskForMap();
            }
            if (!started || (State != SharedState.LiningUp && State != SharedState.Together))
                return;
            if (tracker.IsRecognized)
                EnterTogether();
            else
                State = SharedState.LiningUp;
        }

        void AskForMap()
        {
            assembler.Reset();
            lastChunkAt = now;
            helloDue = true;
            State = SharedState.WaitingForMap;
        }

        void EnterTogether()
        {
            if (State == SharedState.Together)
                return;
            State = SharedState.Together;
            togetherSince ??= now;
            repeatAt = now;
        }

        void AskAgainIfUnanswered()
        {
            if ((State == SharedState.Connecting || State == SharedState.PeerLost) && now >= nextHelloAt)
                helloDue = true;

            // Only the guest can tell a stuck transfer from a slow one, so only the guest asks for the map again.
            if (State == SharedState.WaitingForMap && now - lastChunkAt > ChunkSilenceSeconds)
                AskForMap();
        }

        void SendWhatIsDue()
        {
            if (broken && now < retryAt)
                return;

            if (helloDue)
            {
                if (!TrySend(MyHello(false)))
                    return;
                helloDue = false;
                nextHelloAt = now + RepeatSeconds;
            }
            if (replyDue)
            {
                if (!TrySend(MyHello(true)))
                    return;
                replyDue = false;
            }
            if (!started)
                return;

            if (role == Role.Guest && !SendStatus())
                return;
            if (State == SharedState.SendingMap && !SendChunks())
                return;
            if (State == SharedState.Together)
                SendSharedThings();
        }

        byte[] MyHello(bool isReply)
        {
            return PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, role == Role.Host, tracker.OsVersion, isReply,
                role == Role.Host ? mapHash : appliedHash);
        }

        bool SendStatus()
        {
            GuestPhase phase = State switch
            {
                SharedState.Together => GuestPhase.Recognized,
                SharedState.LiningUp => GuestPhase.LiningUp,
                SharedState.MapRefused => GuestPhase.Refused,
                _ => GuestPhase.Receiving,
            };
            int received = assembler.Received;
            if (phase == sentPhase && received == sentReceived && now < nextStatusAt)
                return true;
            if (!TrySend(PeerMessages.EncodeGuestStatus(phase, received)))
                return false;
            sentPhase = phase;
            sentReceived = received;
            nextStatusAt = now + RepeatSeconds;
            return true;
        }

        /// <summary>Sends a few chunks, and never more than the guest can catch up on, so a big map does not pile up in the link.</summary>
        bool SendChunks()
        {
            int limit = Math.Min(chunks.Count, chunksGuestHas + MaxUnreadChunks);
            for (int sent = 0; sent < MaxChunksPerTick && nextChunk < limit; sent++)
            {
                if (!TrySend(PeerMessages.EncodeChunk(chunks[nextChunk])))
                    return false;
                nextChunk++;
            }
            return true;
        }

        void SendSharedThings()
        {
            if (now >= repeatAt)
            {
                repeatAt = now + RepeatSeconds;
                creatureDue = true;
                offsetsSent = 0;
            }
            if (role == Role.Host && creatureDue && Creature.HasValue)
            {
                if (!TrySend(PeerMessages.EncodeCreature(Creature.Value)))
                    return;
                creatureDue = false;
            }
            while (offsetsSent < myOffsets.Count)
            {
                KeyValuePair<double, float> offset = myOffsets[offsetsSent];
                if (!TrySend(PeerMessages.EncodeOffset(offset.Key, offset.Value)))
                    return;
                offsetsSent++;
            }
        }

        /// <summary>A failed send is not an error for the caller: the other iPad counts as lost until a fresh Hello gets through.</summary>
        bool TrySend(byte[] message)
        {
            try
            {
                link.Send(message);
                broken = false;
                return true;
            }
            catch (InvalidOperationException)
            {
            }
            catch (IOException)
            {
            }
            LosePeer();
            broken = true;
            retryAt = now + RetryAfterFailureSeconds;
            helloDue = true;
            replyDue = false;
            return false;
        }

        static bool Same(byte[] a, byte[] b)
        {
            return a != null && b != null && a.Length > 0 && a.SequenceEqual(b);
        }
    }
}
