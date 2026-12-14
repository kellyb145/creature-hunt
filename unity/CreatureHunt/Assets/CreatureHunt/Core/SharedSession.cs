using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CreatureHunt.Core
{
    public enum SharedState { Idle, Connecting, VersionMismatch, SendingMap, WaitingForMap, LiningUp, Together, PeerLost }

    /// <summary>
    /// One iPad's side of the conversation with the other. The host owns the room map and the creature; the guest
    /// receives the map, lines up with it and then follows the creature. Time comes only from Tick, and nothing here
    /// uses threads or clocks, so each iPad can be ticked in any order and at any rate.
    /// </summary>
    public sealed class SharedSession
    {
        const int MaxChunksPerTick = 4;
        const double RetryAfterFailureSeconds = 1.0;

        readonly IPeerLink link;
        readonly IRoomTracker tracker;
        readonly TestLog log;
        readonly MapAssembler assembler = new MapAssembler();
        readonly List<KeyValuePair<double, float>> pendingOffsets = new();

        enum Role { None, Host, Guest }

        Role role = Role.None;
        double now;
        int lastPeerCount;

        // The room map: the host's own, or the one the guest has applied.
        byte[] hostMap;
        IReadOnlyList<MapChunk> chunks;
        byte[] mapHash;
        byte[] appliedHash;

        // What is known about the other iPad in the current conversation.
        bool everHeardPeer;
        bool peerKnown;
        bool started;
        bool peerRecognized;
        int nextChunk;
        bool recognizedSent;

        // Messages waiting to go out.
        bool helloDue;
        bool replyDue;
        bool creatureDirty;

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

        public float Progress
        {
            get
            {
                switch (State)
                {
                    case SharedState.SendingMap:
                        return chunks == null ? 0f : (float)nextChunk / chunks.Count;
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

        public void Host(byte[] map)
        {
            if (map == null || map.Length == 0 || map.Length > MapTransfer.MaxMapBytes)
                throw new ArgumentException("A room map must be between 1 byte and 64 MiB.", nameof(map));
            RequireNoRole();
            role = Role.Host;
            hostMap = map;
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
            creatureDirty = true;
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
            pendingOffsets.Add(new KeyValuePair<double, float>(seconds, meters));
        }

        public void Tick(double nowSeconds)
        {
            if (role == Role.None)
                return;
            now = nowSeconds;

            int peerCount = link.PeerCount;
            if (peerCount == 0 && lastPeerCount > 0)
                OnConnectionLost();
            else if (peerCount > 0 && lastPeerCount == 0)
                OnConnected();
            lastPeerCount = peerCount;

            // Whatever is still queued from before a drop is stale unless it is an offset, which is true whenever it arrives.
            while (link.TryReceive(out byte[] data))
                Handle(data, peerCount > 0);

            if (peerCount > 0)
                SendWhatIsDue();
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
            peerKnown = false;
            peerRecognized = false;
            recognizedSent = false;
            nextChunk = 0;
            assembler.Reset();
            State = everHeardPeer ? SharedState.PeerLost : SharedState.Connecting;
        }

        void Handle(byte[] data, bool connected)
        {
            if (!PeerMessages.TryGetKind(data, out MessageKind kind))
                return;

            if (kind == MessageKind.Offset)
            {
                if (PeerMessages.TryDecodeOffset(data, out double seconds, out float meters))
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
                case MessageKind.Recognized:
                    if (PeerMessages.IsRecognized(data))
                        HandleRecognized();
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
                peerRecognized = false;
                recognizedSent = false;
                nextChunk = 0;
                assembler.Reset();
                replyDue = true;
            }
            if (broken)
                retryAt = now;

            PeerOsVersion = hello.OsVersion;
            if (hello.IsHost == (role == Role.Host))
            {
                peerKnown = false;
                State = SharedState.Connecting;
                return;
            }

            everHeardPeer = true;
            peerKnown = true;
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
            bool peerHasMyMap = role == Role.Host
                ? Same(hello.AppliedMapHash, mapHash)
                : Same(hello.AppliedMapHash, appliedHash);

            if (role == Role.Host)
            {
                nextChunk = 0;
                State = peerHasMyMap ? SharedState.LiningUp : SharedState.SendingMap;
            }
            else
            {
                State = peerHasMyMap ? SharedState.LiningUp : SharedState.WaitingForMap;
            }
        }

        void HandleChunk(MapChunk chunk)
        {
            if (role != Role.Guest || !peerKnown || !started || State != SharedState.WaitingForMap)
                return;

            assembler.Add(chunk);
            if (assembler.Failed)
            {
                // Everything arrived but it does not add up: ask the host to start over.
                assembler.Reset();
                started = false;
                State = SharedState.Connecting;
                helloDue = true;
                return;
            }
            if (!assembler.Complete)
                return;

            byte[] map = assembler.Build();
            byte[] hash = assembler.Checksum;
            assembler.Reset();
            tracker.ApplyMap(map);
            if (!Same(hash, appliedHash))
                togetherSince = null;
            appliedHash = hash;
            State = SharedState.LiningUp;
        }

        void HandleRecognized()
        {
            if (role != Role.Host || !started || (State != SharedState.LiningUp && State != SharedState.Together))
                return;
            peerRecognized = true;
            EnterTogether();
        }

        void HandleCreature(PoseData pose)
        {
            if (role != Role.Guest || !peerKnown || !started || (State != SharedState.LiningUp && State != SharedState.Together))
                return;
            Creature = pose;
        }

        void EnterTogether()
        {
            if (State == SharedState.Together)
                return;
            State = SharedState.Together;
            if (!togetherSince.HasValue)
                togetherSince = now;
            creatureDirty = Creature.HasValue && role == Role.Host;
        }

        void SendWhatIsDue()
        {
            if (broken && now < retryAt)
                return;

            if (helloDue)
            {
                if (!TrySend(PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, role == Role.Host, tracker.OsVersion,
                        false, role == Role.Host ? mapHash : appliedHash)))
                    return;
                helloDue = false;
            }
            if (replyDue)
            {
                if (!TrySend(PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, role == Role.Host, tracker.OsVersion,
                        true, role == Role.Host ? mapHash : appliedHash)))
                    return;
                replyDue = false;
            }

            if (role == Role.Host)
            {
                if (started && State == SharedState.SendingMap && !SendChunks())
                    return;
            }
            else if (started && State == SharedState.LiningUp && !recognizedSent && tracker.IsRecognized)
            {
                if (!TrySend(PeerMessages.EncodeRecognized()))
                    return;
                recognizedSent = true;
                EnterTogether();
            }

            if (State != SharedState.Together)
                return;
            if (role == Role.Host && creatureDirty && Creature.HasValue)
            {
                if (!TrySend(PeerMessages.EncodeCreature(Creature.Value)))
                    return;
                creatureDirty = false;
            }
            while (pendingOffsets.Count > 0)
            {
                KeyValuePair<double, float> offset = pendingOffsets[0];
                if (!TrySend(PeerMessages.EncodeOffset(offset.Key, offset.Value)))
                    return;
                pendingOffsets.RemoveAt(0);
            }
        }

        bool SendChunks()
        {
            for (int sent = 0; sent < MaxChunksPerTick && nextChunk < chunks.Count; sent++)
            {
                if (!TrySend(PeerMessages.EncodeChunk(chunks[nextChunk])))
                    return false;
                nextChunk++;
            }
            if (nextChunk == chunks.Count)
                State = SharedState.LiningUp;
            return true;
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
