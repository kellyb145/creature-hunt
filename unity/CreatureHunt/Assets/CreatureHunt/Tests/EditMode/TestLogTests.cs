using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class TestLogTests
    {
        [Test]
        public void SameSpot_needs_a_five_minute_reading_from_both_ipads()
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.10f);
            Assert.AreEqual(Verdict.NotEnoughData, log.SameSpot());
            log.AddOffset("second", 299, 0.10f);
            Assert.AreEqual(Verdict.NotEnoughData, log.SameSpot());
            log.AddOffset("second", 300, 0.30f);
            Assert.AreEqual(Verdict.Pass, log.SameSpot());
        }

        [Test]
        public void SameSpot_needs_two_different_devices_not_two_readings()
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.10f);
            log.AddOffset("first", 400, 0.10f);
            Assert.AreEqual(Verdict.NotEnoughData, log.SameSpot());
        }

        [Test]
        public void SameSpot_fails_on_any_reading_over_30_cm()
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.10f);
            log.AddOffset("second", 310, 0.10f);
            log.AddOffset("second", 60, 0.31f);
            Assert.AreEqual(Verdict.Fail, log.SameSpot());
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void SameSpot_never_passes_on_a_reading_that_is_not_a_distance(float meters)
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.10f);
            log.AddOffset("second", 310, meters);
            Assert.AreEqual(Verdict.Fail, log.SameSpot());
        }

        [Test]
        public void Reopen_passes_with_four_of_the_last_five_within_30_seconds()
        {
            var log = new TestLog();
            log.AddReopen("first", 20, 12, true);
            log.AddReopen("first", 20, 30, true);
            log.AddReopen("first", 20, 30, false);
            log.AddReopen("first", 20, 9, true);
            Assert.AreEqual(Verdict.NotEnoughData, log.Reopen("first"));
            log.AddReopen("first", 20, 15, true);
            Assert.AreEqual(Verdict.Pass, log.Reopen("first"));
            log.AddReopen("first", 20, 31, true);
            Assert.AreEqual(Verdict.Fail, log.Reopen("first"));
        }

        [Test]
        public void Reopen_ignores_tries_on_a_room_saved_under_8_hours_ago()
        {
            var log = new TestLog();
            for (var i = 0; i < 5; i++) log.AddReopen("first", 7.9, 5, true);
            Assert.AreEqual(Verdict.NotEnoughData, log.Reopen("first"));
            for (var i = 0; i < 5; i++) log.AddReopen("first", 8, 5, true);
            Assert.AreEqual(Verdict.Pass, log.Reopen("first"));
        }

        [Test]
        public void Reopen_is_judged_per_device()
        {
            var log = new TestLog();
            for (var i = 0; i < 5; i++) log.AddReopen("first", 9, 5, true);
            Assert.AreEqual(Verdict.Pass, log.Reopen("first"));
            Assert.AreEqual(Verdict.NotEnoughData, log.Reopen("second"));
        }

        [Test]
        public void Distance_is_the_straight_line_between_two_points()
        {
            Assert.AreEqual(5f, Vec3.Distance(new Vec3(0, 0, 0), new Vec3(3, 4, 0)), 1e-6f);
        }

        static TestLog FullLog()
        {
            var log = new TestLog();
            log.AddOffset("first", 310, 0.125f);
            log.AddOffset("second", 305.5, 0.2f);
            log.AddReopen("first", 9.25, 12.5, true);
            log.AddReopen("second", 30, 40, false);
            log.AddSave("first", 3, 7, 123456);
            log.SetFurniture("sofa", 2);
            return log;
        }

        [Test]
        public void Log_survives_saving_and_loading()
        {
            TestLog log = FullLog();

            TestLog loaded = TestLog.FromBytes(log.ToBytes());

            Assert.AreEqual(log.ToText(), loaded.ToText());
            StringAssert.Contains("sofa", loaded.ToText());
            StringAssert.Contains("12.5", loaded.ToText());
        }

        [Test]
        public void Unreadable_log_becomes_an_empty_log()
        {
            string empty = new TestLog().ToText();
            var random = new byte[300];
            new Random(1234).NextBytes(random);
            byte[] valid = FullLog().ToBytes();
            var cut = new byte[valid.Length / 2];
            Array.Copy(valid, cut, cut.Length);
            var flipped = (byte[])valid.Clone();
            flipped[flipped.Length / 2] ^= 0xFF;

            Assert.AreEqual(empty, TestLog.FromBytes(random).ToText());
            Assert.AreEqual(empty, TestLog.FromBytes(new byte[64]).ToText());
            Assert.AreEqual(empty, TestLog.FromBytes(new byte[0]).ToText());
            Assert.AreEqual(empty, TestLog.FromBytes(null).ToText());
            Assert.AreEqual(empty, TestLog.FromBytes(cut).ToText());
            Assert.AreEqual(empty, TestLog.FromBytes(flipped).ToText());
        }

        [Test]
        public void A_huge_length_inside_a_log_is_refused_without_allocating_it()
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("CHTL"));
                writer.Write(1);
                writer.Write(int.MaxValue);
            }
            byte[] body = stream.ToArray();
            var sealedBytes = new byte[body.Length + 32];
            Array.Copy(body, sealedBytes, body.Length);
            Array.Copy(SHA256.Create().ComputeHash(body), 0, sealedBytes, body.Length, 32);

            Assert.AreEqual(new TestLog().ToText(), TestLog.FromBytes(sealedBytes).ToText());
        }

        [Test]
        public void Text_and_saved_log_do_not_depend_on_the_device_language()
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                TestLog log = FullLog();

                string text = log.ToText();

                StringAssert.Contains("12.5", text);
                StringAssert.DoesNotContain("12,5", text);
                Assert.AreEqual(text, TestLog.FromBytes(log.ToBytes()).ToText());
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }
    }
}
