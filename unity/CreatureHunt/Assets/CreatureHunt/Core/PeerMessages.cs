using System.IO;
using System.Text;

namespace CreatureHunt.Core
{
    public enum MessageKind : byte
    {
        Hello = 1,
        MapChunk = 2,
        GuestStatus = 3,
        Creature = 4,
        Offset = 5,
    }

    /// <summary>How far the guest is with the host's room map.</summary>
    public enum GuestPhase : byte { Receiving = 1, Refused = 2, LiningUp = 3, Recognized = 4 }

    internal sealed class HelloMessage
    {
        public bool IsHost;
        public string OsVersion;
        public bool IsReply;
        public byte[] AppliedMapHash;
    }

    /// <summary>
    /// What the two iPads say to each other. Every message starts with two marker bytes and a kind. Decoding never
    /// throws: anything that is too short, too long, out of range or not finite is simply not a message.
    /// </summary>
    public static class PeerMessages
    {
        public const int ProtocolNumber = 1;
        public const int MaxOsVersionBytes = 256;
        const byte MarkerOne = (byte)'C';
        const byte MarkerTwo = (byte)'H';

        public static bool TryGetKind(byte[] data, out MessageKind kind)
        {
            kind = 0;
            if (data == null || data.Length < 3 || data[0] != MarkerOne || data[1] != MarkerTwo)
                return false;
            if (data[2] < (byte)MessageKind.Hello || data[2] > (byte)MessageKind.Offset)
                return false;
            kind = (MessageKind)data[2];
            return true;
        }

        public static byte[] EncodeHello(int protocol, bool isHost, string osVersion, bool isReply, byte[] appliedMapHash)
        {
            return Encode(MessageKind.Hello, writer =>
            {
                writer.Write(protocol);
                writer.Write(isHost);
                Bytes.WriteString(writer, osVersion ?? string.Empty);
                writer.Write(isReply);
                byte[] hash = appliedMapHash ?? new byte[0];
                writer.Write(hash.Length);
                writer.Write(hash);
            });
        }

        public static byte[] EncodeChunk(MapChunk chunk)
        {
            return Encode(MessageKind.MapChunk, writer =>
            {
                byte[] checksum = chunk.Checksum ?? new byte[0];
                byte[] data = chunk.Data ?? new byte[0];
                writer.Write(checksum.Length);
                writer.Write(checksum);
                writer.Write(chunk.TotalLength);
                writer.Write(chunk.ChunkSize);
                writer.Write(chunk.ChunkCount);
                writer.Write(chunk.Index);
                writer.Write(data.Length);
                writer.Write(data);
            });
        }

        public static byte[] EncodeGuestStatus(GuestPhase phase, int chunksReceived)
        {
            return Encode(MessageKind.GuestStatus, writer =>
            {
                writer.Write((byte)phase);
                writer.Write(chunksReceived);
            });
        }

        public static byte[] EncodeCreature(PoseData pose)
        {
            return Encode(MessageKind.Creature, writer =>
            {
                writer.Write(pose.Position.X);
                writer.Write(pose.Position.Y);
                writer.Write(pose.Position.Z);
                writer.Write(pose.Qx);
                writer.Write(pose.Qy);
                writer.Write(pose.Qz);
                writer.Write(pose.Qw);
            });
        }

        public static byte[] EncodeOffset(double seconds, float meters)
        {
            return Encode(MessageKind.Offset, writer =>
            {
                writer.Write(seconds);
                writer.Write(meters);
            });
        }

        internal static bool TryDecodeHello(byte[] data, out HelloMessage hello)
        {
            hello = null;
            if (!TryStart(data, MessageKind.Hello, out ByteReader reader))
                return false;
            int protocol = reader.ReadInt();
            bool isHost = reader.ReadBool();
            int osLength = reader.ReadInt();
            if (!reader.Ok || protocol != ProtocolNumber || osLength < 0 || osLength > MaxOsVersionBytes)
                return false;
            string os = ReadStringOfLength(reader, osLength);
            bool isReply = reader.ReadBool();
            int hashLength = reader.ReadInt();
            if (!reader.Ok || (hashLength != 0 && hashLength != Bytes.HashSize))
                return false;
            byte[] hash = reader.ReadBytes(hashLength);
            if (!reader.Ok || reader.Remaining != 0)
                return false;
            hello = new HelloMessage { IsHost = isHost, OsVersion = os, IsReply = isReply, AppliedMapHash = hash };
            return true;
        }

        internal static bool TryDecodeChunk(byte[] data, out MapChunk chunk)
        {
            chunk = null;
            if (!TryStart(data, MessageKind.MapChunk, out ByteReader reader))
                return false;
            int checksumLength = reader.ReadInt();
            if (!reader.Ok || checksumLength != Bytes.HashSize)
                return false;
            byte[] checksum = reader.ReadBytes(checksumLength);
            int total = reader.ReadInt();
            int size = reader.ReadInt();
            int count = reader.ReadInt();
            int index = reader.ReadInt();
            int length = reader.ReadInt();
            if (!reader.Ok || length < 0 || length > reader.Remaining)
                return false;
            byte[] bytes = reader.ReadBytes(length);
            if (!reader.Ok || reader.Remaining != 0)
                return false;
            chunk = new MapChunk(checksum, total, size, count, index, bytes);
            return true;
        }

        internal static bool TryDecodeGuestStatus(byte[] data, out GuestPhase phase, out int chunksReceived)
        {
            phase = 0;
            chunksReceived = 0;
            if (!TryStart(data, MessageKind.GuestStatus, out ByteReader reader))
                return false;
            byte[] phaseByte = reader.ReadBytes(1);
            int received = reader.ReadInt();
            if (!reader.Ok || reader.Remaining != 0 || received < 0 || received > MapTransfer.MaxChunkCount)
                return false;
            if (phaseByte[0] < (byte)GuestPhase.Receiving || phaseByte[0] > (byte)GuestPhase.Recognized)
                return false;
            phase = (GuestPhase)phaseByte[0];
            chunksReceived = received;
            return true;
        }

        internal static bool TryDecodeCreature(byte[] data, out PoseData pose)
        {
            pose = default;
            if (!TryStart(data, MessageKind.Creature, out ByteReader reader))
                return false;
            var position = new Vec3(reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
            var candidate = new PoseData(position, reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
            if (!reader.Ok || reader.Remaining != 0 || !IsFinite(candidate))
                return false;
            pose = candidate;
            return true;
        }

        internal static bool TryDecodeOffset(byte[] data, out double seconds, out float meters)
        {
            seconds = 0;
            meters = 0;
            if (!TryStart(data, MessageKind.Offset, out ByteReader reader))
                return false;
            double s = reader.ReadDouble();
            float m = reader.ReadFloat();
            if (!reader.Ok || reader.Remaining != 0 || !IsValidSeconds(s) || !IsValidMeters(m))
                return false;
            seconds = s;
            meters = m;
            return true;
        }

        public static bool IsValidMeters(float meters) => meters >= 0f && !float.IsInfinity(meters);

        public static bool IsValidSeconds(double seconds) => seconds >= 0 && !double.IsInfinity(seconds);

        public static bool IsFinite(PoseData pose)
        {
            return IsFinite(pose.Position.X) && IsFinite(pose.Position.Y) && IsFinite(pose.Position.Z)
                && IsFinite(pose.Qx) && IsFinite(pose.Qy) && IsFinite(pose.Qz) && IsFinite(pose.Qw);
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static bool TryStart(byte[] data, MessageKind expected, out ByteReader reader)
        {
            reader = null;
            if (!TryGetKind(data, out MessageKind kind) || kind != expected)
                return false;
            reader = new ByteReader(data, data.Length);
            reader.ReadBytes(3);
            return reader.Ok;
        }

        static string ReadStringOfLength(ByteReader reader, int length)
        {
            byte[] utf8 = reader.ReadBytes(length);
            return reader.Ok ? Encoding.UTF8.GetString(utf8) : string.Empty;
        }

        static byte[] Encode(MessageKind kind, System.Action<BinaryWriter> body)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(MarkerOne);
                writer.Write(MarkerTwo);
                writer.Write((byte)kind);
                body(writer);
            }
            return stream.ToArray();
        }
    }
}
