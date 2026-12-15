using System;
using System.IO;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class RoomRecognitionTests
    {
        [Test]
        public void At_launch_the_room_counts_as_a_fresh_scan()
        {
            var room = new RoomRecognition();
            room.Observe(false, false);
            Assert.IsFalse(room.IsRecognized, "not before tracking starts");

            room.Observe(true, false);

            Assert.IsTrue(room.IsRecognized);
            Assert.AreEqual(0, room.RoomNumber);
        }

        [Test]
        public void After_a_reset_nothing_is_recognized_until_a_scan_or_a_map()
        {
            var room = new RoomRecognition();
            room.SessionReset();

            room.Observe(false, false);
            room.Observe(true, false);

            Assert.IsFalse(room.IsRecognized);
        }

        [Test]
        public void A_map_is_recognized_only_after_relocalizing_and_tracking_again()
        {
            var room = new RoomRecognition();
            room.Observe(true, false);

            room.MapApplied();
            Assert.IsFalse(room.IsRecognized, "false the moment the map is applied");
            Assert.AreEqual(1, room.RoomNumber);

            room.Observe(true, false);
            Assert.IsFalse(room.IsRecognized, "tracking seen from before the apply does not count");
            room.Observe(false, false);
            Assert.IsFalse(room.IsRecognized, "not tracking and not relocalizing is not the map yet");
            room.Observe(true, false);
            Assert.IsFalse(room.IsRecognized);

            room.Observe(false, true);
            Assert.IsFalse(room.IsRecognized);
            room.Observe(true, false);
            Assert.IsTrue(room.IsRecognized);
        }

        [Test]
        public void Recognition_is_lost_while_relocalizing_after_an_interruption_and_comes_back()
        {
            var room = RecognizedMap();

            room.Observe(false, true);
            Assert.IsFalse(room.IsRecognized);
            room.Observe(true, false);
            Assert.IsTrue(room.IsRecognized);
            Assert.AreEqual(1, room.RoomNumber, "an interruption does not change the room");
        }

        [Test]
        public void Recognition_is_lost_whenever_tracking_is_lost()
        {
            var room = RecognizedMap();

            room.Observe(false, false);

            Assert.IsFalse(room.IsRecognized);
        }

        [Test]
        public void Applying_another_map_starts_the_wait_again_and_changes_the_room_number()
        {
            var room = RecognizedMap();

            room.MapApplied();

            Assert.IsFalse(room.IsRecognized);
            Assert.AreEqual(2, room.RoomNumber);
            room.Observe(true, false);
            Assert.IsFalse(room.IsRecognized);
        }

        [Test]
        public void A_fresh_scan_is_recognized_once_tracking_starts_again_and_changes_the_room_number()
        {
            var room = RecognizedMap();

            room.FreshScanStarted();

            Assert.IsFalse(room.IsRecognized);
            Assert.AreEqual(2, room.RoomNumber);
            room.Observe(true, false);
            Assert.IsFalse(room.IsRecognized, "the tracking seen before the reset does not count");
            room.Observe(false, false);
            room.Observe(true, false);
            Assert.IsTrue(room.IsRecognized);
        }

        [Test]
        public void A_reset_forgets_the_room_and_changes_the_room_number()
        {
            var room = RecognizedMap();

            room.SessionReset();

            Assert.IsFalse(room.IsRecognized);
            Assert.AreEqual(2, room.RoomNumber);
            room.Observe(false, false);
            room.Observe(true, false);
            Assert.IsFalse(room.IsRecognized, "after a reset there is no room to recognize until a scan or a map");
        }

        [Test]
        public void The_room_number_goes_up_every_time()
        {
            var room = new RoomRecognition();

            room.MapApplied();
            room.FreshScanStarted();
            room.SessionReset();
            room.MapApplied();

            Assert.AreEqual(4, room.RoomNumber);
        }

        static RoomRecognition RecognizedMap()
        {
            var room = new RoomRecognition();
            room.MapApplied();
            room.Observe(false, true);
            room.Observe(true, false);
            Assert.IsTrue(room.IsRecognized);
            return room;
        }
    }

    public class WorldMappingTests
    {
        [TestCase(MappingProgress.NotAvailable, false)]
        [TestCase(MappingProgress.Limited, false)]
        [TestCase(MappingProgress.Extending, true)]
        [TestCase(MappingProgress.Mapped, true)]
        public void A_room_can_be_saved_only_when_extending_or_mapped(MappingProgress progress, bool expected)
        {
            Assert.AreEqual(expected, WorldMapping.CanSave(progress));
        }

        [Test]
        public void An_unknown_status_cannot_be_saved()
        {
            Assert.IsFalse(WorldMapping.CanSave((MappingProgress)99));
        }
    }

    public class OsVersionTextTests
    {
        [TestCase("17.4.1", "17.4.1")]
        [TestCase("iOS 17.4", "17.4")]
        [TestCase("  26.1\n", "26.1")]
        [TestCase("Some iPad 17.5.1 (build 21F90)", "17.5.1")]
        [TestCase("26", "26")]
        [TestCase("", "unknown")]
        [TestCase(null, "unknown")]
        [TestCase("no number", "unknown")]
        public void Only_the_version_number_is_kept(string raw, string expected)
        {
            Assert.AreEqual(expected, OsVersionText.Normalize(raw));
        }
    }

    public class PeerLinkRulesTests
    {
        [Test]
        public void A_send_that_works_does_nothing_more()
        {
            var calls = 0;

            PeerLinkRules.RunSend(() => calls++);

            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Every_failure_of_a_send_becomes_an_IOException()
        {
            Exception[] failures =
            {
                new InvalidOperationException("not created"),
                new ArgumentException("bad data"),
                new ObjectDisposedException("session"),
                new NullReferenceException(),
                new Exception("NSError 7: Not connected"),
            };

            foreach (Exception failure in failures)
            {
                var thrown = Assert.Throws<IOException>(() => PeerLinkRules.RunSend(() => throw failure));
                Assert.AreSame(failure, thrown.InnerException);
                StringAssert.Contains(failure.Message, thrown.Message);
            }
        }

        [Test]
        public void An_IOException_passes_through_unchanged()
        {
            var original = new IOException("already one");

            var thrown = Assert.Throws<IOException>(() => PeerLinkRules.RunSend(() => throw original));

            Assert.AreSame(original, thrown);
        }

        [Test]
        public void Receiving_never_asks_for_data_from_an_empty_queue()
        {
            var dequeued = 0;
            var inbox = new InboxReader(() => 0, () => { dequeued++; return new byte[1]; });

            Assert.IsFalse(inbox.TryReceive(out byte[] data));

            Assert.IsNull(data);
            Assert.AreEqual(0, dequeued);
        }

        [Test]
        public void Receiving_gives_each_queued_message_once_in_order()
        {
            var queue = new System.Collections.Generic.Queue<byte[]>();
            queue.Enqueue(new byte[] { 1 });
            queue.Enqueue(new byte[] { 2, 2 });
            var inbox = new InboxReader(() => queue.Count, () => queue.Dequeue());

            Assert.IsTrue(inbox.TryReceive(out byte[] first));
            Assert.IsTrue(inbox.TryReceive(out byte[] second));
            Assert.IsFalse(inbox.TryReceive(out _));

            CollectionAssert.AreEqual(new byte[] { 1 }, first);
            CollectionAssert.AreEqual(new byte[] { 2, 2 }, second);
        }

        [Test]
        public void Drain_empties_the_queue()
        {
            var queue = new System.Collections.Generic.Queue<byte[]>(new[] { new byte[1], new byte[2], new byte[3] });
            var inbox = new InboxReader(() => queue.Count, () => queue.Dequeue());

            inbox.Drain();

            Assert.AreEqual(0, queue.Count);
        }

        [Test]
        public void A_message_that_cannot_be_read_is_skipped_not_thrown()
        {
            var inbox = new InboxReader(() => 1, () => null);

            Assert.IsFalse(inbox.TryReceive(out byte[] data));
            Assert.IsNull(data);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(5, true)]
        public void More_than_one_connected_peer_means_more_than_two_iPads(int connected, bool expected)
        {
            Assert.AreEqual(expected, PeerLinkRules.MoreThanTwoNearby(connected));
        }

        [Test]
        public void The_service_type_matches_the_Info_plist_bonjour_names()
        {
            Assert.AreEqual("creature-hunt", PeerLinkRules.ServiceType);
            StringAssert.Contains("_" + PeerLinkRules.ServiceType + "._tcp", "_creature-hunt._tcp");
        }

        [Test]
        public void The_peer_name_is_random_and_carries_no_device_name()
        {
            string first = PeerLinkRules.NewPeerName();
            string second = PeerLinkRules.NewPeerName();

            Assert.AreNotEqual(first, second);
            StringAssert.StartsWith("ipad-", first);
            Assert.LessOrEqual(first.Length, 63);
        }
    }
}
