using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Shared helpers for the saved files. Every file ends with a SHA-256 of everything before it, and every
    /// length read from a file is checked against the bytes actually present.
    /// </summary>
    internal static class Bytes
    {
        public const int HashSize = 32;

        public static void WriteString(BinaryWriter writer, string value)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(value);
            writer.Write(utf8.Length);
            writer.Write(utf8);
        }

        /// <summary>Everything written so far, followed by its SHA-256.</summary>
        public static byte[] Seal(MemoryStream body)
        {
            byte[] bytes = body.ToArray();
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(bytes);
            var sealedBytes = new byte[bytes.Length + HashSize];
            Buffer.BlockCopy(bytes, 0, sealedBytes, 0, bytes.Length);
            Buffer.BlockCopy(hash, 0, sealedBytes, bytes.Length, HashSize);
            return sealedBytes;
        }

        /// <summary>True when the data is long enough and its trailing SHA-256 matches. The body is data minus the hash.</summary>
        public static bool IsIntact(byte[] data)
        {
            if (data == null || data.Length < HashSize)
                return false;
            int bodyLength = data.Length - HashSize;
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(data, 0, bodyLength);
            for (int i = 0; i < HashSize; i++)
            {
                if (hash[i] != data[bodyLength + i])
                    return false;
            }
            return true;
        }
    }

    /// <summary>Reads the body of a sealed file. Reading past the end clears Ok and returns zero values; it never throws.</summary>
    internal sealed class ByteReader
    {
        readonly byte[] data;
        readonly int end;
        int position;

        public bool Ok { get; private set; } = true;
        public int Remaining => end - position;

        public ByteReader(byte[] data, int length)
        {
            this.data = data;
            end = length;
        }

        bool Take(int count, out int at)
        {
            at = position;
            if (!Ok || count < 0 || count > Remaining)
            {
                Ok = false;
                return false;
            }
            position += count;
            return true;
        }

        public int ReadInt() => Take(4, out int at) ? BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at, 4)) : 0;

        public long ReadLong() => Take(8, out int at) ? BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(at, 8)) : 0;

        public float ReadFloat() => BitConverter.Int32BitsToSingle(ReadInt());

        public double ReadDouble() => BitConverter.Int64BitsToDouble(ReadLong());

        public bool ReadBool() => Take(1, out int at) && data[at] != 0;

        public byte[] ReadBytes(int length)
        {
            if (!Take(length, out int at))
                return new byte[0];
            var result = new byte[length];
            Buffer.BlockCopy(data, at, result, 0, length);
            return result;
        }

        public string ReadString()
        {
            int length = ReadInt();
            return Take(length, out int at) ? Encoding.UTF8.GetString(data, at, length) : string.Empty;
        }

        /// <summary>Reads an entry count and rejects one that could not fit in the bytes left, given the smallest an entry can be.</summary>
        public int ReadCount(int minEntryBytes)
        {
            int count = ReadInt();
            if (count < 0 || (long)count * minEntryBytes > Remaining)
            {
                Ok = false;
                return 0;
            }
            return count;
        }
    }
}
