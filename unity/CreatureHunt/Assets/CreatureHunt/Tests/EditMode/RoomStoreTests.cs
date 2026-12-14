using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class RoomStoreTests
    {
        string folder;
        RoomStore store;

        [SetUp]
        public void CreateFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "creature-hunt-tests-" + Guid.NewGuid().ToString("N"));
            store = new RoomStore(folder);
        }

        [TearDown]
        public void DeleteFolder()
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }

        static RoomInfo NewRoom(string id, int saveCount, bool withCreature = true)
        {
            return new RoomInfo
            {
                Id = id,
                OsVersion = "26.1",
                SavedUtc = new DateTimeOffset(new DateTime(2026, 12, 12, 8, 30, 15, DateTimeKind.Utc).AddTicks(1234567)),
                SaveCount = saveCount,
                PlaneCount = 6,
                Creature = withCreature ? new PoseData(new Vec3(1.5f, -2.25f, 0.125f), 0.1f, 0.2f, 0.3f, 0.9f) : (PoseData?)null,
            };
        }

        static byte[] NewMap(int length, byte seed)
        {
            var map = new byte[length];
            for (int i = 0; i < length; i++) map[i] = (byte)(seed + i * 7);
            return map;
        }

        static string NewId() => Guid.NewGuid().ToString();

        string RoomPath(string id) => Path.Combine(folder, id + ".room");

        [Test]
        public void Save_then_load_returns_the_same_room()
        {
            string id = NewId();
            RoomInfo saved = NewRoom(id, 4);
            byte[] map = NewMap(1000, 3);

            store.Save(saved, map);
            RoomLoadError error = store.Load(id, out RoomInfo loaded, out byte[] loadedMap, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.None, error);
            Assert.IsFalse(usedPrevious);
            Assert.AreEqual(saved.Id, loaded.Id);
            Assert.AreEqual(saved.OsVersion, loaded.OsVersion);
            Assert.AreEqual(saved.SavedUtc, loaded.SavedUtc);
            Assert.AreEqual(saved.SaveCount, loaded.SaveCount);
            Assert.AreEqual(saved.PlaneCount, loaded.PlaneCount);
            Assert.IsTrue(loaded.Creature.HasValue);
            PoseData expected = saved.Creature.Value;
            PoseData actual = loaded.Creature.Value;
            Assert.AreEqual(expected.Position.X, actual.Position.X);
            Assert.AreEqual(expected.Position.Y, actual.Position.Y);
            Assert.AreEqual(expected.Position.Z, actual.Position.Z);
            Assert.AreEqual(expected.Qx, actual.Qx);
            Assert.AreEqual(expected.Qy, actual.Qy);
            Assert.AreEqual(expected.Qz, actual.Qz);
            Assert.AreEqual(expected.Qw, actual.Qw);
            CollectionAssert.AreEqual(map, loadedMap);
        }

        [Test]
        public void Room_without_a_creature_loads_without_one()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1, withCreature: false), NewMap(10, 0));

            store.Load(id, out RoomInfo loaded, out _, out _);

            Assert.IsFalse(loaded.Creature.HasValue);
        }

        [Test]
        public void Date_comes_back_exactly_including_its_offset()
        {
            string id = NewId();
            RoomInfo room = NewRoom(id, 1);
            room.SavedUtc = new DateTimeOffset(2026, 12, 12, 21, 5, 7, TimeSpan.FromMinutes(-330)).AddTicks(4321);

            store.Save(room, NewMap(4, 0));
            store.Load(id, out RoomInfo loaded, out _, out _);

            Assert.AreEqual(room.SavedUtc.UtcTicks, loaded.SavedUtc.UtcTicks);
            Assert.AreEqual(room.SavedUtc.Offset, loaded.SavedUtc.Offset);
        }

        [Test]
        public void Load_of_unknown_room_is_NotFound()
        {
            RoomLoadError error = store.Load(NewId(), out RoomInfo info, out byte[] map, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.NotFound, error);
            Assert.IsNull(info);
            Assert.IsNull(map);
            Assert.IsFalse(usedPrevious);
        }

        [Test]
        public void Damaged_room_opens_the_previous_copy()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(500, 1));
            store.Save(NewRoom(id, 2), NewMap(500, 2));
            byte[] bytes = File.ReadAllBytes(RoomPath(id));
            bytes[bytes.Length / 2] ^= 0xFF;
            File.WriteAllBytes(RoomPath(id), bytes);

            RoomLoadError error = store.Load(id, out RoomInfo loaded, out byte[] map, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.None, error);
            Assert.IsTrue(usedPrevious);
            Assert.AreEqual(1, loaded.SaveCount);
            CollectionAssert.AreEqual(NewMap(500, 1), map);
        }

        [Test]
        public void Cut_off_room_opens_the_previous_copy()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(500, 1));
            store.Save(NewRoom(id, 2), NewMap(500, 2));
            byte[] bytes = File.ReadAllBytes(RoomPath(id));
            var cut = new byte[bytes.Length / 2];
            Array.Copy(bytes, cut, cut.Length);
            File.WriteAllBytes(RoomPath(id), cut);

            RoomLoadError error = store.Load(id, out RoomInfo loaded, out _, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.None, error);
            Assert.IsTrue(usedPrevious);
            Assert.AreEqual(1, loaded.SaveCount);
        }

        [Test]
        public void Damaged_with_no_previous_copy_is_Damaged()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(500, 1));
            byte[] bytes = File.ReadAllBytes(RoomPath(id));
            bytes[bytes.Length / 2] ^= 0xFF;
            File.WriteAllBytes(RoomPath(id), bytes);

            RoomLoadError error = store.Load(id, out RoomInfo info, out byte[] map, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.Damaged, error);
            Assert.IsNull(info);
            Assert.IsNull(map);
            Assert.IsFalse(usedPrevious);
        }

        [Test]
        public void Leftover_temporary_file_is_ignored()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(50, 1));
            File.WriteAllBytes(RoomPath(id) + ".tmp", new byte[] { 1, 2, 3 });
            string strayId = NewId();
            File.WriteAllBytes(RoomPath(strayId) + ".tmp", new byte[] { 9, 9 });

            RoomLoadError error = store.Load(id, out RoomInfo loaded, out _, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.None, error);
            Assert.IsFalse(usedPrevious);
            Assert.AreEqual(1, loaded.SaveCount);
            Assert.AreEqual(1, store.List().Count);
            Assert.AreEqual(RoomLoadError.NotFound, store.Load(strayId, out _, out _, out _));
        }

        [Test]
        public void Saving_again_replaces_the_room_and_keeps_the_old_one_as_previous()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(50, 1));
            store.Save(NewRoom(id, 2), NewMap(50, 2));

            store.Load(id, out RoomInfo loaded, out _, out bool usedPrevious);

            Assert.IsFalse(usedPrevious);
            Assert.AreEqual(2, loaded.SaveCount);
            Assert.IsTrue(File.Exists(RoomPath(id) + ".bak"));
            Assert.IsFalse(File.Exists(RoomPath(id) + ".tmp"));
        }

        [Test]
        public void Saving_over_a_damaged_room_keeps_the_good_previous_copy()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(50, 1));
            store.Save(NewRoom(id, 2), NewMap(50, 2));
            File.WriteAllBytes(RoomPath(id), new byte[] { 1, 2, 3 });

            store.Save(NewRoom(id, 3), NewMap(50, 3));
            store.Load(id, out RoomInfo newest, out _, out bool newestUsedPrevious);
            File.Delete(RoomPath(id));
            store.Load(id, out RoomInfo previous, out _, out bool previousUsedPrevious);

            Assert.AreEqual(3, newest.SaveCount);
            Assert.IsFalse(newestUsedPrevious);
            Assert.AreEqual(1, previous.SaveCount);
            Assert.IsTrue(previousUsedPrevious);
        }

        [Test]
        public void Room_with_only_a_previous_copy_still_opens_and_is_listed()
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(50, 1));
            store.Save(NewRoom(id, 2), NewMap(50, 2));
            File.Delete(RoomPath(id));

            RoomLoadError error = store.Load(id, out RoomInfo loaded, out _, out bool usedPrevious);

            Assert.AreEqual(RoomLoadError.None, error);
            Assert.IsTrue(usedPrevious);
            Assert.AreEqual(1, loaded.SaveCount);
            Assert.AreEqual(1, store.List().Count);
            Assert.AreEqual(id, store.List()[0].Id);
        }

        [Test]
        public void List_gives_each_readable_room_once_and_skips_damaged_ones()
        {
            string first = NewId();
            string second = NewId();
            string damaged = NewId();
            store.Save(NewRoom(first, 1), NewMap(20, 1));
            store.Save(NewRoom(first, 2), NewMap(20, 1));
            store.Save(NewRoom(second, 1), NewMap(20, 1));
            File.WriteAllBytes(RoomPath(damaged), new byte[] { 5, 6, 7 });

            var ids = new System.Collections.Generic.List<string>();
            foreach (RoomInfo info in store.List()) ids.Add(info.Id);

            CollectionAssert.AreEquivalent(new[] { first, second }, ids);
        }

        [Test]
        public void List_of_a_folder_that_does_not_exist_yet_is_empty()
        {
            Assert.IsEmpty(store.List());
        }

        [TestCase("")]
        [TestCase("../escape")]
        [TestCase("..\\escape")]
        [TestCase("not-a-guid")]
        [TestCase("{6f9619ff-8b86-d011-b42d-00c04fc964ff}")]
        [TestCase("6f9619ff8b86d011b42d00c04fc964ff.room")]
        public void An_id_that_is_not_a_plain_guid_is_refused(string id)
        {
            Assert.Throws<ArgumentException>(() => store.Save(NewRoom(id, 1), NewMap(4, 0)));
            Assert.Throws<ArgumentException>(() => store.Load(id, out _, out _, out _));
            Assert.IsFalse(Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length > 0);
        }

        [Test]
        public void An_id_without_dashes_is_accepted()
        {
            string id = Guid.NewGuid().ToString("N");
            store.Save(NewRoom(id, 1), NewMap(4, 0));

            Assert.AreEqual(RoomLoadError.None, store.Load(id, out RoomInfo loaded, out _, out _));
            Assert.AreEqual(id, loaded.Id);
        }

        [TestCase(long.MinValue)]
        [TestCase(long.MaxValue)]
        [TestCase(1L)]
        public void An_impossible_time_offset_inside_a_room_is_Damaged_not_a_crash(long offsetTicks)
        {
            string id = NewId();
            store.Save(NewRoom(id, 1), NewMap(8, 0));
            byte[] bytes = File.ReadAllBytes(RoomPath(id));
            // Magic, format, then two length-prefixed texts (the id and "26.1"), then the saved time.
            int offsetAt = 4 + 4 + 4 + id.Length + 4 + "26.1".Length + 8;
            Array.Copy(BitConverter.GetBytes(offsetTicks), 0, bytes, offsetAt, 8);
            int bodyLength = bytes.Length - 32;
            Array.Copy(SHA256.Create().ComputeHash(bytes, 0, bodyLength), 0, bytes, bodyLength, 32);
            File.WriteAllBytes(RoomPath(id), bytes);

            Assert.AreEqual(RoomLoadError.Damaged, store.Load(id, out _, out _, out _));
        }

        [Test]
        public void A_huge_length_inside_a_room_is_refused_without_allocating_it()
        {
            string id = NewId();
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("CHRM"));
                writer.Write(1);
                writer.Write(int.MaxValue);
            }
            byte[] body = stream.ToArray();
            var sealedBytes = new byte[body.Length + 32];
            Array.Copy(body, sealedBytes, body.Length);
            Array.Copy(SHA256.Create().ComputeHash(body), 0, sealedBytes, body.Length, 32);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(RoomPath(id), sealedBytes);

            Assert.AreEqual(RoomLoadError.Damaged, store.Load(id, out _, out _, out _));
        }
    }
}
