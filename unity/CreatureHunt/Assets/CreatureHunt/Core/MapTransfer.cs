using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace CreatureHunt.Core
{
    /// <summary>One piece of a room map, with enough to tell which transfer it belongs to and to check it against the others.</summary>
    public sealed class MapChunk
    {
        public byte[] Checksum { get; }
        public int TotalLength { get; }
        public int ChunkSize { get; }
        public int ChunkCount { get; }
        public int Index { get; }
        public byte[] Data { get; }

        public MapChunk(byte[] checksum, int totalLength, int chunkSize, int chunkCount, int index, byte[] data)
        {
            Checksum = checksum;
            TotalLength = totalLength;
            ChunkSize = chunkSize;
            ChunkCount = chunkCount;
            Index = index;
            Data = data;
        }
    }

    public static class MapTransfer
    {
        public const int MaxMapBytes = 64 * 1024 * 1024;
        public const int MaxChunkBytes = 1024 * 1024;
        public const int MaxChunkCount = 1 << 16;
        public const int DefaultChunkSize = 65536;

        public static byte[] Checksum(byte[] data)
        {
            using SHA256 sha = SHA256.Create();
            return sha.ComputeHash(data);
        }

        public static IReadOnlyList<MapChunk> Split(byte[] map, int chunkSize = DefaultChunkSize)
        {
            if (map == null || map.Length == 0 || map.Length > MaxMapBytes)
                throw new ArgumentException("A map must be between 1 byte and 64 MiB.", nameof(map));
            if (chunkSize < 1 || chunkSize > MaxChunkBytes)
                throw new ArgumentException("A chunk must be between 1 byte and 1 MiB.", nameof(chunkSize));
            long count = ((long)map.Length + chunkSize - 1) / chunkSize;
            if (count > MaxChunkCount)
                throw new ArgumentException("The chunks are too small for this map.", nameof(chunkSize));

            byte[] checksum = Checksum(map);
            var chunks = new List<MapChunk>((int)count);
            for (int index = 0; index < count; index++)
            {
                int start = index * chunkSize;
                var data = new byte[Math.Min(chunkSize, map.Length - start)];
                Buffer.BlockCopy(map, start, data, 0, data.Length);
                chunks.Add(new MapChunk(checksum, map.Length, chunkSize, (int)count, index, data));
            }
            return chunks;
        }
    }

    /// <summary>
    /// Puts the chunks of one map back together. Everything a chunk claims is checked against the limits and against
    /// the other claims before any memory is set aside, and nothing here throws on a bad chunk.
    /// </summary>
    public sealed class MapAssembler
    {
        byte[] checksum;
        int chunkSize;
        int chunkCount;
        byte[] buffer;
        bool[] have;
        int received;

        public bool Complete { get; private set; }

        /// <summary>True when every chunk arrived but the whole did not match its checksum. The pieces are thrown away.</summary>
        public bool Failed { get; private set; }

        public int Received => received;
        public int ChunkCount => chunkCount;
        public byte[] Checksum => checksum;

        /// <summary>
        /// True when the chunk was valid and new. A chunk of a different transfer starts over. A repeated chunk,
        /// or a chunk that breaks the limits or contradicts itself, changes nothing and gives false.
        /// </summary>
        public bool Add(MapChunk chunk)
        {
            if (!IsValid(chunk))
                return false;

            if (!IsSameTransfer(chunk))
                Start(chunk);
            else if (Complete || have[chunk.Index])
                return false;

            Failed = false;
            Buffer.BlockCopy(chunk.Data, 0, buffer, chunk.Index * chunkSize, chunk.Data.Length);
            have[chunk.Index] = true;
            received++;
            if (received == chunkCount)
                Finish();
            return true;
        }

        /// <summary>The whole map. Only once Complete; the array is not copied.</summary>
        public byte[] Build()
        {
            if (!Complete)
                throw new InvalidOperationException("The map is not complete.");
            return buffer;
        }

        public void Reset()
        {
            Clear();
            Failed = false;
        }

        void Clear()
        {
            checksum = null;
            buffer = null;
            have = null;
            chunkSize = 0;
            chunkCount = 0;
            received = 0;
            Complete = false;
        }

        static bool IsValid(MapChunk chunk)
        {
            if (chunk == null || chunk.Checksum == null || chunk.Checksum.Length != Bytes.HashSize || chunk.Data == null)
                return false;
            if (chunk.TotalLength < 1 || chunk.TotalLength > MapTransfer.MaxMapBytes)
                return false;
            if (chunk.ChunkSize < 1 || chunk.ChunkSize > MapTransfer.MaxChunkBytes)
                return false;
            long expectedCount = ((long)chunk.TotalLength + chunk.ChunkSize - 1) / chunk.ChunkSize;
            if (expectedCount > MapTransfer.MaxChunkCount || chunk.ChunkCount != expectedCount)
                return false;
            if (chunk.Index < 0 || chunk.Index >= chunk.ChunkCount)
                return false;
            long expectedLength = chunk.Index < chunk.ChunkCount - 1
                ? chunk.ChunkSize
                : chunk.TotalLength - (long)(chunk.ChunkCount - 1) * chunk.ChunkSize;
            return chunk.Data.Length == expectedLength;
        }

        bool IsSameTransfer(MapChunk chunk)
        {
            if (checksum == null || buffer == null || chunk.TotalLength != buffer.Length
                || chunk.ChunkSize != chunkSize || chunk.ChunkCount != chunkCount)
                return false;
            for (int i = 0; i < Bytes.HashSize; i++)
            {
                if (checksum[i] != chunk.Checksum[i])
                    return false;
            }
            return true;
        }

        void Start(MapChunk chunk)
        {
            checksum = (byte[])chunk.Checksum.Clone();
            chunkSize = chunk.ChunkSize;
            chunkCount = chunk.ChunkCount;
            buffer = new byte[chunk.TotalLength];
            have = new bool[chunkCount];
            received = 0;
            Complete = false;
        }

        void Finish()
        {
            byte[] actual = MapTransfer.Checksum(buffer);
            for (int i = 0; i < Bytes.HashSize; i++)
            {
                if (actual[i] != checksum[i])
                {
                    Clear();
                    Failed = true;
                    return;
                }
            }
            Complete = true;
        }
    }
}
