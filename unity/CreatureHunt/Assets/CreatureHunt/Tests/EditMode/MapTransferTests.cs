using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class MapTransferTests
    {
        public static byte[] NewMap(int length, int seed)
        {
            var map = new byte[length];
            var random = new Random(seed);
            random.NextBytes(map);
            return map;
        }

        static void Shuffle<T>(IList<T> items, int seed)
        {
            var random = new Random(seed);
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        [TestCase(1)]
        [TestCase(65536)]
        [TestCase(65537)]
        [TestCase(5000000)]
        public void Split_map_is_rebuilt_exactly(int length)
        {
            byte[] map = NewMap(length, length);
            var chunks = new List<MapChunk>(MapTransfer.Split(map));
            Shuffle(chunks, 7);
            var assembler = new MapAssembler();

            for (int i = 0; i < chunks.Count; i++)
            {
                Assert.IsFalse(assembler.Complete);
                Assert.IsTrue(assembler.Add(chunks[i]));
            }

            Assert.IsTrue(assembler.Complete);
            Assert.IsFalse(assembler.Failed);
            CollectionAssert.AreEqual(map, assembler.Build());
        }

        [Test]
        public void Split_uses_chunks_of_the_asked_size_with_a_shorter_last_one()
        {
            IReadOnlyList<MapChunk> chunks = MapTransfer.Split(NewMap(10, 1), 4);

            Assert.AreEqual(3, chunks.Count);
            Assert.AreEqual(4, chunks[0].Data.Length);
            Assert.AreEqual(2, chunks[2].Data.Length);
        }

        [Test]
        public void Split_refuses_an_empty_map_and_unusable_chunk_sizes()
        {
            Assert.Throws<ArgumentException>(() => MapTransfer.Split(new byte[0]));
            Assert.Throws<ArgumentException>(() => MapTransfer.Split(null));
            Assert.Throws<ArgumentException>(() => MapTransfer.Split(new byte[5], 0));
            Assert.Throws<ArgumentException>(() => MapTransfer.Split(new byte[5], MapTransfer.MaxChunkBytes + 1));
        }

        [Test]
        public void Repeated_chunk_changes_nothing()
        {
            byte[] map = NewMap(300, 2);
            IReadOnlyList<MapChunk> chunks = MapTransfer.Split(map, 100);
            var assembler = new MapAssembler();

            Assert.IsTrue(assembler.Add(chunks[0]));
            Assert.IsFalse(assembler.Add(chunks[0]));
            Assert.AreEqual(1, assembler.Received);
            Assert.IsTrue(assembler.Add(chunks[1]));
            Assert.IsFalse(assembler.Complete);
            Assert.IsTrue(assembler.Add(chunks[2]));
            Assert.IsFalse(assembler.Add(chunks[2]));
            Assert.IsTrue(assembler.Complete);
            CollectionAssert.AreEqual(map, assembler.Build());
        }

        [Test]
        public void Chunk_from_another_transfer_starts_over()
        {
            byte[] mapA = NewMap(1000, 3);
            byte[] mapB = NewMap(1000, 4);
            IReadOnlyList<MapChunk> a = MapTransfer.Split(mapA, 100);
            IReadOnlyList<MapChunk> b = MapTransfer.Split(mapB, 100);
            var assembler = new MapAssembler();
            for (int i = 0; i < 5; i++) assembler.Add(a[i]);

            foreach (MapChunk chunk in b) assembler.Add(chunk);

            Assert.IsTrue(assembler.Complete);
            CollectionAssert.AreEqual(mapB, assembler.Build());
        }

        [Test]
        public void Same_map_cut_into_different_sizes_does_not_mix()
        {
            byte[] map = NewMap(1000, 5);
            var assembler = new MapAssembler();
            IReadOnlyList<MapChunk> big = MapTransfer.Split(map, 500);
            IReadOnlyList<MapChunk> small = MapTransfer.Split(map, 100);
            assembler.Add(big[0]);

            foreach (MapChunk chunk in small) assembler.Add(chunk);

            Assert.IsTrue(assembler.Complete);
            CollectionAssert.AreEqual(map, assembler.Build());
        }

        [Test]
        public void Wrong_checksum_never_completes()
        {
            byte[] map = NewMap(300, 6);
            IReadOnlyList<MapChunk> chunks = MapTransfer.Split(map, 100);
            byte[] damaged = (byte[])chunks[1].Data.Clone();
            damaged[5] ^= 0xFF;
            var assembler = new MapAssembler();

            assembler.Add(chunks[0]);
            assembler.Add(new MapChunk(chunks[1].Checksum, 300, 100, 3, 1, damaged));
            assembler.Add(chunks[2]);

            Assert.IsFalse(assembler.Complete);
            Assert.IsTrue(assembler.Failed);
            Assert.Throws<InvalidOperationException>(() => assembler.Build());
        }

        [Test]
        public void After_a_failed_transfer_the_same_chunks_can_be_sent_again()
        {
            byte[] map = NewMap(300, 7);
            IReadOnlyList<MapChunk> chunks = MapTransfer.Split(map, 100);
            byte[] damaged = (byte[])chunks[1].Data.Clone();
            damaged[0] ^= 0xFF;
            var assembler = new MapAssembler();
            assembler.Add(chunks[0]);
            assembler.Add(new MapChunk(chunks[1].Checksum, 300, 100, 3, 1, damaged));
            assembler.Add(chunks[2]);

            foreach (MapChunk chunk in chunks) assembler.Add(chunk);

            Assert.IsTrue(assembler.Complete);
            Assert.IsFalse(assembler.Failed);
            CollectionAssert.AreEqual(map, assembler.Build());
        }

        static MapChunk Chunk(byte[] checksum, int total, int size, int count, int index, int dataLength)
        {
            return new MapChunk(checksum, total, size, count, index, new byte[dataLength]);
        }

        [Test]
        public void Chunks_that_break_the_limits_or_disagree_are_ignored()
        {
            byte[] checksum = MapTransfer.Checksum(new byte[] { 1 });
            var assembler = new MapAssembler();
            var bad = new[]
            {
                Chunk(checksum, int.MaxValue, 65536, 32768, 0, 65536),         // 2 GB claimed
                Chunk(checksum, 64 * 1024 * 1024 + 1, 1048576, 65, 0, 1048576), // just over the map limit
                Chunk(checksum, 300, 100, 3, -1, 100),                          // negative index
                Chunk(checksum, 300, 100, 3, 3, 100),                           // index past the count
                Chunk(checksum, 300, 100, 4, 0, 100),                           // count disagrees with total and size
                Chunk(checksum, 300, 100, 3, 0, 99),                            // data shorter than claimed
                Chunk(checksum, 300, 100, 3, 2, 101),                           // last chunk too long
                Chunk(checksum, 300, 0, 3, 0, 100),                             // chunk size zero
                Chunk(checksum, 0, 100, 0, 0, 0),                               // empty map
                Chunk(checksum, 3000000, 2000000, 2, 0, 2000000),               // chunk over 1 MiB
                Chunk(new byte[5], 300, 100, 3, 0, 100),                        // checksum of the wrong size
                Chunk(null, 300, 100, 3, 0, 100),
                new MapChunk(checksum, 300, 100, 3, 0, null),
                null,
            };

            foreach (MapChunk chunk in bad)
            {
                Assert.IsFalse(assembler.Add(chunk));
                Assert.AreEqual(0, assembler.Received);
                Assert.AreEqual(0, assembler.ChunkCount);
            }
        }

        [Test]
        public void A_bad_chunk_does_not_disturb_a_transfer_in_progress()
        {
            byte[] map = NewMap(300, 8);
            IReadOnlyList<MapChunk> chunks = MapTransfer.Split(map, 100);
            var assembler = new MapAssembler();
            assembler.Add(chunks[0]);

            Assert.IsFalse(assembler.Add(Chunk(chunks[0].Checksum, int.MaxValue, 100, 3, 1, 100)));
            assembler.Add(chunks[1]);
            assembler.Add(chunks[2]);

            Assert.IsTrue(assembler.Complete);
            CollectionAssert.AreEqual(map, assembler.Build());
        }
    }
}
