using System;
using System.IO;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public enum TickOrder { HostFirst, GuestFirst, HostTenToOne, GuestTenToOne }

    public class SharedSessionTests
    {
        const int Rounds = 80;

        /// <summary>Two iPads on a pretend link, each ticking on its own.</summary>
        sealed class Rig
        {
            public readonly LoopbackNetwork Net = new LoopbackNetwork();
            public readonly FakeTracker HostTracker = new FakeTracker();
            public readonly FakeTracker GuestTracker = new FakeTracker();
            public readonly TestLog HostLog = new TestLog();
            public readonly TestLog GuestLog = new TestLog();
            public readonly SharedSession Host;
            public readonly SharedSession Guest;
            public readonly byte[] Map;
            public double Now;
            public TickOrder Order = TickOrder.HostFirst;

            public Rig(int mapLength = 200000, bool connect = true, bool guestIsHost = false, bool hostIsGuest = false)
            {
                Map = MapTransferTests.NewMap(mapLength, 99);
                Host = new SharedSession(Net.A, HostTracker, HostLog);
                Guest = new SharedSession(Net.B, GuestTracker, GuestLog);
                if (hostIsGuest) Host.Join(); else Host.Host(Map);
                if (guestIsHost) Guest.Host(Map); else Guest.Join();
                if (connect) Net.Connect();
            }

            public void Round()
            {
                Now += 0.1;
                switch (Order)
                {
                    case TickOrder.HostFirst:
                        Host.Tick(Now);
                        Guest.Tick(Now);
                        break;
                    case TickOrder.GuestFirst:
                        Guest.Tick(Now);
                        Host.Tick(Now);
                        break;
                    case TickOrder.HostTenToOne:
                        for (int i = 0; i < 10; i++) Host.Tick(Now);
                        Guest.Tick(Now);
                        break;
                    default:
                        for (int i = 0; i < 10; i++) Guest.Tick(Now);
                        Host.Tick(Now);
                        break;
                }
            }

            public void Run(int rounds = Rounds)
            {
                for (int i = 0; i < rounds; i++) Round();
            }

            public void RunUntil(Func<bool> condition, int maxRounds = 400)
            {
                for (int i = 0; i < maxRounds; i++)
                {
                    if (condition()) return;
                    Round();
                }
                Assert.Fail("The condition was not reached. Host " + Host.State + ", guest " + Guest.State);
            }

            public void AssertTogether()
            {
                Assert.AreEqual(SharedState.Together, Host.State, "host");
                Assert.AreEqual(SharedState.Together, Guest.State, "guest");
            }

            public void AssertSameCreature()
            {
                Assert.IsTrue(Host.Creature.HasValue, "host has a creature");
                Assert.IsTrue(Guest.Creature.HasValue, "guest has a creature");
                AssertPose(Host.Creature.Value, Guest.Creature.Value);
            }
        }

        static PoseData Pose(float x) => new PoseData(new Vec3(x, 0.5f, -2f), 0f, 0.7071f, 0f, 0.7071f);

        static void AssertPose(PoseData expected, PoseData actual)
        {
            Assert.AreEqual(expected.Position.X, actual.Position.X);
            Assert.AreEqual(expected.Position.Y, actual.Position.Y);
            Assert.AreEqual(expected.Position.Z, actual.Position.Z);
            Assert.AreEqual(expected.Qx, actual.Qx);
            Assert.AreEqual(expected.Qy, actual.Qy);
            Assert.AreEqual(expected.Qz, actual.Qz);
            Assert.AreEqual(expected.Qw, actual.Qw);
        }

        static int Occurrences(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + 1, StringComparison.Ordinal))
                count++;
            return count;
        }

        static Rig TogetherRig(TickOrder order = TickOrder.HostFirst)
        {
            var rig = new Rig { Order = order };
            rig.Host.PlaceCreature(Pose(1f));
            rig.Run();
            rig.AssertTogether();
            return rig;
        }

        // ---- the brief's cases ----

        [TestCase(TickOrder.HostFirst)]
        [TestCase(TickOrder.GuestFirst)]
        [TestCase(TickOrder.HostTenToOne)]
        [TestCase(TickOrder.GuestTenToOne)]
        public void Both_iPads_end_up_Together_with_the_same_creature(TickOrder order)
        {
            var rig = new Rig { Order = order };
            rig.Host.PlaceCreature(Pose(1f));

            rig.Run();

            rig.AssertTogether();
            rig.AssertSameCreature();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
            Assert.AreEqual(0, rig.HostTracker.AppliedMaps.Count);
            Assert.AreEqual(1f, rig.Host.Progress);
            Assert.AreEqual(1f, rig.Guest.Progress);
        }

        [TestCase(TickOrder.HostFirst)]
        [TestCase(TickOrder.GuestFirst)]
        [TestCase(TickOrder.HostTenToOne)]
        [TestCase(TickOrder.GuestTenToOne)]
        public void Different_iPadOS_versions_stop_before_any_map(TickOrder order)
        {
            var rig = new Rig { Order = order };
            rig.HostTracker.OsVersion = "26.1";
            rig.GuestTracker.OsVersion = "26.2";

            rig.Run();

            Assert.AreEqual(SharedState.VersionMismatch, rig.Host.State);
            Assert.AreEqual(SharedState.VersionMismatch, rig.Guest.State);
            Assert.AreEqual("26.2", rig.Host.PeerOsVersion);
            Assert.AreEqual("26.1", rig.Guest.PeerOsVersion);
            Assert.AreEqual(0, rig.GuestTracker.AppliedMaps.Count);
            Assert.AreEqual(0, rig.Net.A.SentCount(MessageKind.MapChunk));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Drop_during_map_restarts_the_transfer(bool loseInFlight)
        {
            var rig = new Rig(mapLength: 1000000);
            rig.RunUntil(() => rig.Guest.Progress > 0.2f);
            Assert.AreEqual(SharedState.WaitingForMap, rig.Guest.State);
            Assert.AreEqual(SharedState.SendingMap, rig.Host.State);

            rig.Net.Drop(loseInFlight);
            rig.Run(3);

            Assert.AreEqual(SharedState.PeerLost, rig.Host.State);
            Assert.AreEqual(SharedState.PeerLost, rig.Guest.State);
            Assert.AreEqual(0, rig.GuestTracker.AppliedMaps.Count);

            int chunksBefore = rig.Net.A.SentCount(MessageKind.MapChunk);
            Assert.Less(chunksBefore, 16, "the drop came before the whole map was sent");

            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(chunksBefore + 16, rig.Net.A.SentCount(MessageKind.MapChunk), "all 16 chunks are sent again");
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [Test]
        public void Drop_while_Together_keeps_the_creature()
        {
            Rig rig = TogetherRig();
            PoseData placed = rig.Host.Creature.Value;
            int creatureMessages = rig.Net.A.SentCount(MessageKind.Creature);

            rig.Net.Drop(true);
            rig.Run(3);

            Assert.AreEqual(SharedState.PeerLost, rig.Host.State);
            Assert.AreEqual(SharedState.PeerLost, rig.Guest.State);
            AssertPose(placed, rig.Host.Creature.Value);
            AssertPose(placed, rig.Guest.Creature.Value);

            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            rig.AssertSameCreature();
            Assert.Greater(rig.Net.A.SentCount(MessageKind.Creature), creatureMessages, "the creature is sent again");
        }

        [Test]
        public void Offsets_reach_both_logs()
        {
            Rig rig = TogetherRig();
            rig.Now += 10;
            rig.Run(1);

            rig.Host.ReportOffset(0.12f);
            rig.Guest.ReportOffset(0.25f);
            rig.Run();

            foreach (TestLog log in new[] { rig.HostLog, rig.GuestLog })
            {
                string text = log.ToText();
                Assert.AreEqual(1, Occurrences(text, "Offset first:"), text);
                Assert.AreEqual(1, Occurrences(text, "Offset second:"), text);
                StringAssert.Contains("12.0 cm", text);
                StringAssert.Contains("25.0 cm", text);
            }
        }

        [Test]
        public void Unreadable_message_is_ignored()
        {
            // Big enough that the guest is still receiving when the junk arrives.
            var rig = new Rig(mapLength: 5000000);
            var random = new byte[200];
            new Random(5).NextBytes(random);
            byte[] hello = PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, true, "26.1", false, new byte[0]);
            var cut = new byte[hello.Length - 2];
            Array.Copy(hello, cut, cut.Length);
            var longer = new byte[hello.Length + 1];
            Array.Copy(hello, longer, hello.Length);
            byte[][] junk =
            {
                new byte[0],
                random,
                new byte[3],
                cut,
                longer,
                PeerMessages.EncodeHello(2, true, "26.1", false, new byte[0]),
                PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, true, new string('x', 5000), false, new byte[0]),
                PeerMessages.EncodeHello(PeerMessages.ProtocolNumber, true, "26.1", false, new byte[7]),
                PeerMessages.EncodeGuestStatus((GuestPhase)0, 1),
                PeerMessages.EncodeGuestStatus((GuestPhase)9, 1),
                PeerMessages.EncodeGuestStatus(GuestPhase.Recognized, -1),
                PeerMessages.EncodeGuestStatus(GuestPhase.Recognized, int.MaxValue),
                new byte[] { (byte)'C', (byte)'H', (byte)MessageKind.GuestStatus },
            };

            foreach (byte[] message in junk) rig.Net.B.Deliver(message);
            foreach (byte[] message in junk) rig.Net.A.Deliver(message);
            rig.RunUntil(() => rig.Host.State == SharedState.SendingMap);
            foreach (byte[] message in junk) rig.Net.A.Deliver(message);
            foreach (byte[] message in junk) rig.Net.B.Deliver(message);
            rig.Host.Tick(rig.Now);
            Assert.AreEqual(SharedState.SendingMap, rig.Host.State, "junk does not move the host on");
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
        }

        // ---- the rulings ----

        [TestCase(true, true, TickOrder.HostFirst)]
        [TestCase(true, false, TickOrder.GuestFirst)]
        [TestCase(false, true, TickOrder.HostFirst)]
        [TestCase(false, false, TickOrder.GuestFirst)]
        [TestCase(true, true, TickOrder.HostTenToOne)]
        [TestCase(false, false, TickOrder.GuestTenToOne)]
        public void A_short_drop_only_one_iPad_notices_still_ends_with_both_Together_and_the_same_creature(
            bool hostNotices, bool loseInFlight, TickOrder order)
        {
            Rig rig = TogetherRig(order);
            rig.Host.PlaceCreature(Pose(3f));
            rig.Run(2);

            rig.Net.Glitch(hostNotices ? rig.Net.A : rig.Net.B, loseInFlight);
            rig.Run();

            rig.AssertTogether();
            rig.AssertSameCreature();
            AssertPose(Pose(3f), rig.Guest.Creature.Value);
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
        }

        [TestCase(TickOrder.HostFirst)]
        [TestCase(TickOrder.GuestFirst)]
        [TestCase(TickOrder.GuestTenToOne)]
        public void Hellos_do_not_bounce_for_ever(TickOrder order)
        {
            Rig rig = TogetherRig(order);
            int hostHellos = rig.Net.A.SentCount(MessageKind.Hello);
            int guestHellos = rig.Net.B.SentCount(MessageKind.Hello);

            rig.Run(100);

            Assert.AreEqual(hostHellos, rig.Net.A.SentCount(MessageKind.Hello));
            Assert.AreEqual(guestHellos, rig.Net.B.SentCount(MessageKind.Hello));
        }

        [Test]
        public void Two_hosts_are_told_so_and_no_map_is_sent()
        {
            var rig = new Rig(hostIsGuest: false, guestIsHost: true);

            rig.Run();

            Assert.AreEqual(SharedState.SameRole, rig.Host.State);
            Assert.AreEqual(SharedState.SameRole, rig.Guest.State);
            Assert.AreEqual(0, rig.Net.A.SentCount(MessageKind.MapChunk));
            Assert.AreEqual(0, rig.Net.B.SentCount(MessageKind.MapChunk));
        }

        [Test]
        public void Two_guests_are_told_so_and_no_map_is_sent()
        {
            var rig = new Rig(hostIsGuest: true, guestIsHost: false);

            rig.Run();

            Assert.AreEqual(SharedState.SameRole, rig.Host.State);
            Assert.AreEqual(SharedState.SameRole, rig.Guest.State);
            Assert.AreEqual(0, rig.GuestTracker.AppliedMaps.Count);
            Assert.AreEqual(0, rig.HostTracker.AppliedMaps.Count);
        }

        [Test]
        public void Reconnect_after_Together_does_not_apply_the_map_again_and_the_guest_has_the_creature_again()
        {
            Rig rig = TogetherRig();
            rig.Net.Drop(true);
            rig.Run(3);
            int chunksBefore = rig.Net.A.SentCount(MessageKind.MapChunk);
            int creaturesBefore = rig.Net.A.SentCount(MessageKind.Creature);

            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            Assert.AreEqual(chunksBefore, rig.Net.A.SentCount(MessageKind.MapChunk), "the map is not sent again");
            Assert.Greater(rig.Net.A.SentCount(MessageKind.Creature), creaturesBefore);
            rig.AssertSameCreature();
        }

        [Test]
        public void A_creature_placed_before_anyone_joins_arrives()
        {
            var rig = new Rig(connect: false);
            rig.Host.PlaceCreature(Pose(2f));
            rig.Run(3);
            Assert.IsFalse(rig.Guest.Creature.HasValue);

            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            AssertPose(Pose(2f), rig.Guest.Creature.Value);
        }

        [Test]
        public void A_creature_moved_while_the_guest_is_away_arrives_on_reconnect()
        {
            Rig rig = TogetherRig();
            rig.Net.Drop(true);
            rig.Run(3);

            rig.Host.PlaceCreature(Pose(7f));
            rig.Run(3);
            AssertPose(Pose(1f), rig.Guest.Creature.Value);

            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            AssertPose(Pose(7f), rig.Guest.Creature.Value);
        }

        [Test]
        public void A_creature_moved_while_Together_arrives_at_once()
        {
            Rig rig = TogetherRig();

            rig.Host.PlaceCreature(Pose(9f));
            rig.Run(3);

            AssertPose(Pose(9f), rig.Guest.Creature.Value);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void An_offset_reported_while_the_other_iPad_is_away_reaches_both_logs_exactly_once(bool hostReports)
        {
            Rig rig = TogetherRig();
            rig.Now += 5;
            rig.Run(1);
            rig.Net.Drop(true);
            rig.Run(3);

            if (hostReports) rig.Host.ReportOffset(0.2f); else rig.Guest.ReportOffset(0.2f);
            rig.Run(5);
            string own = (hostReports ? rig.HostLog : rig.GuestLog).ToText();
            string other = (hostReports ? rig.GuestLog : rig.HostLog).ToText();
            Assert.AreEqual(1, Occurrences(own, "20.0 cm"), "own log has it at once");
            Assert.AreEqual(0, Occurrences(other, "20.0 cm"), "the other log waits");

            rig.Net.Connect();
            rig.Run();

            Assert.AreEqual(1, Occurrences(rig.HostLog.ToText(), "20.0 cm"));
            Assert.AreEqual(1, Occurrences(rig.GuestLog.ToText(), "20.0 cm"));
        }

        [Test]
        public void Seconds_in_the_logs_keep_counting_from_the_first_Together_across_a_reconnect()
        {
            Rig rig = TogetherRig();
            rig.Now = 100;
            rig.Net.Drop(true);
            rig.Run(3);
            rig.Now = 250;
            rig.Net.Connect();
            rig.Run();
            rig.Now = 309.9;
            rig.Run(1);

            rig.Host.ReportOffset(0.1f);
            rig.Guest.ReportOffset(0.1f);
            rig.Run(10);

            Assert.AreEqual(Verdict.Pass, rig.HostLog.SameSpot(), rig.HostLog.ToText());
            Assert.AreEqual(Verdict.Pass, rig.GuestLog.SameSpot(), rig.GuestLog.ToText());
        }

        [Test]
        public void Bad_offsets_are_refused_here_and_ignored_from_the_other_iPad()
        {
            Rig rig = TogetherRig();
            rig.Run(2);

            foreach (float bad in new[] { float.NaN, -0.1f, float.PositiveInfinity, float.NegativeInfinity })
                Assert.Catch<ArgumentException>(() => rig.Host.ReportOffset(bad));
            rig.Net.A.Deliver(PeerMessages.EncodeOffset(10, float.NaN));
            rig.Net.A.Deliver(PeerMessages.EncodeOffset(10, -1f));
            rig.Net.A.Deliver(PeerMessages.EncodeOffset(double.NaN, 0.1f));
            rig.Net.A.Deliver(PeerMessages.EncodeOffset(-5, 0.1f));
            rig.Run(3);

            Assert.AreEqual(0, Occurrences(rig.HostLog.ToText(), "Offset"));
            Assert.AreEqual(Verdict.NotEnoughData, rig.HostLog.SameSpot());
        }

        [Test]
        public void An_offset_before_the_first_Together_throws()
        {
            var rig = new Rig(connect: false);

            Assert.Throws<InvalidOperationException>(() => rig.Host.ReportOffset(0.1f));
            Assert.Throws<InvalidOperationException>(() => rig.Guest.ReportOffset(0.1f));
        }

        [Test]
        public void Only_the_host_places_the_creature()
        {
            var rig = new Rig(connect: false);

            Assert.Throws<InvalidOperationException>(() => rig.Guest.PlaceCreature(Pose(1f)));
            Assert.Throws<ArgumentException>(() => rig.Host.PlaceCreature(new PoseData(new Vec3(float.NaN, 0, 0), 0, 0, 0, 1)));
            Assert.IsNull(rig.Guest.Creature);
            Assert.Throws<InvalidOperationException>(() => new SharedSession(new LoopbackNetwork().A, new FakeTracker(), new TestLog()).PlaceCreature(Pose(1f)));
        }

        [Test]
        public void Bad_chunks_arriving_during_the_transfer_are_ignored()
        {
            var rig = new Rig(mapLength: 1000000);
            rig.RunUntil(() => rig.Guest.State == SharedState.WaitingForMap);
            byte[] checksum = MapTransfer.Checksum(new byte[] { 1 });
            var bad = new[]
            {
                new MapChunk(checksum, int.MaxValue, 65536, 32768, 0, new byte[65536]),
                new MapChunk(checksum, 300, 100, 3, -1, new byte[100]),
                new MapChunk(checksum, 300, 100, 3, 3, new byte[100]),
                new MapChunk(checksum, 300, 100, 4, 0, new byte[100]),
                new MapChunk(checksum, 300, 100, 3, 0, new byte[7]),
            };

            foreach (MapChunk chunk in bad) rig.Net.B.Deliver(PeerMessages.EncodeChunk(chunk));
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [Test]
        public void Data_left_over_from_before_a_drop_does_not_corrupt_the_next_transfer()
        {
            var rig = new Rig(mapLength: 1000000);
            rig.RunUntil(() => rig.Guest.Progress > 0.3f);

            rig.Net.Drop(false);
            rig.Run(3);
            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [Test]
        public void Data_left_over_from_before_a_drop_that_arrives_after_the_reconnect_does_not_corrupt_the_next_transfer()
        {
            var rig = new Rig(mapLength: 1000000);
            rig.RunUntil(() => rig.Guest.Progress > 0.3f);
            // The guest has not yet read what the host sent just before the drop.
            rig.Host.Tick(rig.Now + 0.01);
            Assert.Greater(rig.Net.B.Queued, 0);

            rig.Net.Drop(false);
            rig.Host.Tick(rig.Now + 0.02);
            Assert.AreEqual(SharedState.PeerLost, rig.Host.State);
            Assert.AreEqual(SharedState.WaitingForMap, rig.Guest.State, "the guest saw nothing");
            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [Test]
        public void Tick_sends_at_most_4_chunks_per_call()
        {
            var rig = new Rig(mapLength: 2000000);
            int most = 0;
            int before = 0;

            for (int i = 0; i < 100 && rig.Host.State != SharedState.LiningUp && rig.Host.State != SharedState.Together; i++)
            {
                rig.Guest.Tick(rig.Now += 0.1);
                rig.Host.Tick(rig.Now);
                int now = rig.Net.A.SentCount(MessageKind.MapChunk);
                most = Math.Max(most, now - before);
                before = now;
            }

            Assert.AreEqual(4, most);
            Assert.AreEqual(31, before, "2,000,000 bytes is 31 chunks of 65,536");
        }

        [TestCase(typeof(InvalidOperationException))]
        [TestCase(typeof(IOException))]
        public void A_link_whose_Send_throws_does_not_make_Tick_throw_and_the_pair_recovers(Type failure)
        {
            Rig rig = TogetherRig();
            rig.Now += 5;
            rig.Run(1);
            rig.Net.A.SendFailure = (Exception)Activator.CreateInstance(failure);
            rig.Host.ReportOffset(0.15f);

            Assert.DoesNotThrow(() => rig.Run(20));
            Assert.AreEqual(SharedState.PeerLost, rig.Host.State);

            rig.Net.A.SendFailure = null;
            rig.Run();

            rig.AssertTogether();
            rig.AssertSameCreature();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            Assert.AreEqual(1, Occurrences(rig.HostLog.ToText(), "15.0 cm"));
            Assert.AreEqual(1, Occurrences(rig.GuestLog.ToText(), "15.0 cm"));
        }

        [Test]
        public void A_link_whose_Send_throws_from_the_start_recovers_when_it_stops()
        {
            var rig = new Rig();
            rig.Net.A.SendFailure = new InvalidOperationException();
            rig.Net.B.SendFailure = new IOException();

            Assert.DoesNotThrow(() => rig.Run(20));
            Assert.AreEqual(SharedState.Connecting, rig.Host.State);

            rig.Net.A.SendFailure = null;
            rig.Net.B.SendFailure = null;
            rig.Run();

            rig.AssertTogether();
        }

        [Test]
        public void After_VersionMismatch_rejoining_with_a_matching_version_works()
        {
            var rig = new Rig();
            rig.GuestTracker.OsVersion = "26.2";
            rig.Run();
            Assert.AreEqual(SharedState.VersionMismatch, rig.Host.State);

            rig.Net.Drop(true);
            rig.Run(3);
            Assert.AreEqual(SharedState.PeerLost, rig.Host.State);
            Assert.AreEqual(SharedState.PeerLost, rig.Guest.State);
            rig.GuestTracker.OsVersion = "26.1";
            rig.Net.Connect();
            rig.Run();

            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
        }

        [Test]
        public void The_guest_is_not_Together_until_its_tracker_says_the_room_is_recognized()
        {
            var rig = new Rig();
            rig.GuestTracker.RecognizeOnApply = false;

            rig.Run();

            Assert.AreEqual(SharedState.LiningUp, rig.Guest.State);
            Assert.AreEqual(SharedState.LiningUp, rig.Host.State);
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);

            rig.GuestTracker.IsRecognized = true;
            rig.Run();

            rig.AssertTogether();
        }

        [Test]
        public void An_iPad_that_never_heard_the_other_is_Connecting_after_a_drop_not_PeerLost()
        {
            var rig = new Rig();
            rig.Host.Tick(0.1);
            Assert.AreEqual(SharedState.Connecting, rig.Host.State);

            rig.Net.Drop(true);
            rig.Host.Tick(0.2);

            Assert.AreEqual(SharedState.Connecting, rig.Host.State);
        }

        [Test]
        public void A_map_damaged_on_the_way_is_sent_again()
        {
            var rig = new Rig(mapLength: 300000);
            bool damagedOne = false;
            rig.Net.A.Tamper = message =>
            {
                if (damagedOne || !PeerMessages.TryGetKind(message, out MessageKind kind) || kind != MessageKind.MapChunk)
                    return message;
                damagedOne = true;
                var copy = (byte[])message.Clone();
                copy[copy.Length - 1] ^= 0xFF;
                return copy;
            };

            rig.Run();

            Assert.IsTrue(damagedOne);
            rig.AssertTogether();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [Test]
        public void Host_and_Join_can_only_be_called_once_and_Host_needs_a_map()
        {
            var session = new SharedSession(new LoopbackNetwork().A, new FakeTracker(), new TestLog());

            Assert.Throws<ArgumentException>(() => session.Host(new byte[0]));
            Assert.Throws<ArgumentException>(() => session.Host(null));
            Assert.AreEqual(SharedState.Idle, session.State);
            session.Join();
            Assert.Throws<InvalidOperationException>(() => session.Join());
            Assert.Throws<InvalidOperationException>(() => session.Host(new byte[] { 1 }));
        }

        // ---- found in review: things go missing and nobody notices ----

        [TestCase(TickOrder.HostFirst)]
        [TestCase(TickOrder.GuestFirst)]
        [TestCase(TickOrder.HostTenToOne)]
        [TestCase(TickOrder.GuestTenToOne)]
        public void A_drop_neither_iPad_notices_during_the_map_still_ends_Together(TickOrder order)
        {
            var rig = new Rig(mapLength: 5000000) { Order = order };
            rig.Host.PlaceCreature(Pose(4f));
            rig.RunUntil(() => rig.Guest.Progress > 0.1f);
            rig.Host.Tick(rig.Now + 0.01);
            Assert.Greater(rig.Net.B.Queued, 0, "something is on the way");

            rig.Net.DropUnseen();
            rig.Run(200);

            rig.AssertTogether();
            rig.AssertSameCreature();
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[0]);
        }

        [TestCase(true, MessageKind.Hello)]
        [TestCase(false, MessageKind.Hello)]
        [TestCase(true, MessageKind.MapChunk)]
        [TestCase(false, MessageKind.GuestStatus)]
        [TestCase(true, MessageKind.Creature)]
        public void Any_one_message_can_go_missing(bool fromHost, MessageKind kind)
        {
            foreach (TickOrder order in Enum.GetValues(typeof(TickOrder)))
            {
                var rig = new Rig { Order = order };
                LoopbackLink sender = fromHost ? rig.Net.A : rig.Net.B;
                sender.LoseNext(kind);
                rig.Host.PlaceCreature(Pose(4f));

                rig.Run(200);

                Assert.IsNull(sender.Tamper, "the message was lost");
                rig.AssertTogether();
                rig.AssertSameCreature();
                Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            }
        }

        [Test]
        public void Both_first_Hellos_can_go_missing()
        {
            var rig = new Rig();
            rig.Net.A.LoseNext(MessageKind.Hello);
            rig.Net.B.LoseNext(MessageKind.Hello);

            rig.Run(100);

            rig.AssertTogether();
        }

        [Test]
        public void A_creature_moved_while_Together_arrives_even_if_the_message_is_lost()
        {
            Rig rig = TogetherRig();
            rig.Net.A.LoseNext(MessageKind.Creature);

            rig.Host.PlaceCreature(Pose(9f));
            rig.Run(40);

            Assert.IsNull(rig.Net.A.Tamper, "the message was lost");
            AssertPose(Pose(9f), rig.Guest.Creature.Value);
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void An_offset_lost_on_the_way_still_reaches_the_other_log_once(bool hostReports, bool dropIsSeen)
        {
            Rig rig = TogetherRig();
            rig.Now += 5;
            rig.Run(1);
            SharedSession reporter = hostReports ? rig.Host : rig.Guest;
            reporter.ReportOffset(0.2f);
            reporter.Tick(rig.Now + 0.01);

            if (dropIsSeen)
            {
                rig.Net.Drop(true);
                rig.Run(3);
                rig.Net.Connect();
            }
            else
            {
                rig.Net.DropUnseen();
            }
            rig.Run(100);

            Assert.AreEqual(1, Occurrences(rig.HostLog.ToText(), "20.0 cm"), rig.HostLog.ToText());
            Assert.AreEqual(1, Occurrences(rig.GuestLog.ToText(), "20.0 cm"), rig.GuestLog.ToText());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_short_drop_only_one_iPad_notices_during_the_map_still_ends_Together(bool hostNotices)
        {
            foreach (TickOrder order in Enum.GetValues(typeof(TickOrder)))
            {
                var rig = new Rig(mapLength: 5000000) { Order = order };
                rig.RunUntil(() => rig.Guest.Progress > 0.1f);

                rig.Net.Glitch(hostNotices ? rig.Net.A : rig.Net.B, true);
                rig.Run(200);

                rig.AssertTogether();
                Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
            }
        }

        // ---- found in review: the guest's room ----

        [TestCase(true)]
        [TestCase(false)]
        public void A_guest_whose_room_was_replaced_is_sent_the_map_again(bool whileAway)
        {
            Rig rig = TogetherRig();
            if (whileAway)
            {
                rig.Net.Drop(true);
                rig.Run(3);
            }

            rig.GuestTracker.StartFreshScan();
            rig.Run(1);
            Assert.AreNotEqual(SharedState.Together, rig.Guest.State);
            if (whileAway) rig.Net.Connect();
            rig.Run(100);

            rig.AssertTogether();
            rig.AssertSameCreature();
            Assert.AreEqual(2, rig.GuestTracker.AppliedMaps.Count);
        }

        [Test]
        public void A_guest_that_loses_its_place_is_LiningUp_on_both_until_it_finds_it_again()
        {
            Rig rig = TogetherRig();

            rig.GuestTracker.IsRecognized = false;
            rig.Run(3);

            Assert.AreEqual(SharedState.LiningUp, rig.Guest.State);
            Assert.AreEqual(SharedState.LiningUp, rig.Host.State);

            rig.Host.PlaceCreature(Pose(6f));
            rig.GuestTracker.IsRecognized = true;
            rig.Run(3);

            rig.AssertTogether();
            AssertPose(Pose(6f), rig.Guest.Creature.Value);
            Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count);
        }

        [Test]
        public void A_map_the_guest_cannot_use_is_reported_on_both_and_not_sent_over_and_over()
        {
            var rig = new Rig();
            rig.GuestTracker.RefuseMaps = true;

            rig.Run();

            Assert.AreEqual(SharedState.MapRefused, rig.Guest.State);
            Assert.AreEqual(SharedState.MapRefused, rig.Host.State);
            int chunks = rig.Net.A.SentCount(MessageKind.MapChunk);
            rig.Run(200);
            Assert.AreEqual(chunks, rig.Net.A.SentCount(MessageKind.MapChunk));
        }

        // ---- found in review: big maps on a slow link ----

        [Test]
        public void The_host_waits_for_a_guest_that_is_not_reading()
        {
            var rig = new Rig(mapLength: 5000000);
            rig.RunUntil(() => rig.Guest.State == SharedState.WaitingForMap);
            int readByGuest = (int)Math.Round(rig.Guest.Progress * 77);

            for (int i = 0; i < 200; i++) rig.Host.Tick(rig.Now += 0.01);

            Assert.LessOrEqual(rig.Net.A.SentCount(MessageKind.MapChunk), readByGuest + 32, "at most 2 MB is on the way");
            Assert.AreEqual(SharedState.SendingMap, rig.Host.State, "the guest does not have the map yet");
            Assert.Less(rig.Host.Progress, 1f);
        }

        [Test]
        public void A_slow_transfer_is_left_alone()
        {
            var rig = new Rig(mapLength: 5000000);
            rig.RunUntil(() => rig.Guest.State == SharedState.WaitingForMap);
            int hellos = rig.Net.B.SentCount(MessageKind.Hello);

            for (int i = 0; i < 200 && rig.Guest.State != SharedState.Together; i++)
            {
                rig.Now += 1;
                rig.Net.B.ReadsLeft = 1;
                rig.Run(1);
            }
            rig.Net.B.ReadsLeft = null;
            rig.Run(5);

            rig.AssertTogether();
            Assert.AreEqual(hellos, rig.Net.B.SentCount(MessageKind.Hello), "the guest never had to ask again");
            Assert.AreEqual(77, rig.Net.A.SentCount(MessageKind.MapChunk), "each chunk was sent once");
        }

        // ---- found in review: whatever happens, they find each other again ----

        [Test]
        public void After_any_mix_of_trouble_they_end_up_Together_and_agreeing()
        {
            for (int seed = 0; seed < 400; seed++)
            {
                var random = new Random(seed);
                var rig = new Rig { Order = (TickOrder)random.Next(4) };
                bool roomReplaced = false;
                var kinds = (MessageKind[])Enum.GetValues(typeof(MessageKind));

                for (int step = 0; step < 60; step++)
                {
                    LoopbackLink link = random.Next(2) == 0 ? rig.Net.A : rig.Net.B;
                    SharedSession session = random.Next(2) == 0 ? rig.Host : rig.Guest;
                    switch (random.Next(11))
                    {
                        case 0: rig.Net.DropUnseen(); break;
                        case 1: rig.Net.Drop(random.Next(2) == 0); break;
                        case 2: case 3: rig.Net.Connect(); break;
                        case 4: rig.Net.Glitch(link, random.Next(2) == 0); break;
                        case 5: link.LoseNext(kinds[random.Next(kinds.Length)]); break;
                        case 6: link.SendFailure = link.SendFailure == null ? new IOException() : null; break;
                        case 7: rig.Host.PlaceCreature(Pose(step)); break;
                        case 8: if (session.State == SharedState.Together) session.ReportOffset(0.001f * (step + 1)); break;
                        case 9: if (random.Next(4) == 0) { rig.GuestTracker.StartFreshScan(); roomReplaced = true; } break;
                        default: for (int i = 0; i < 20; i++) session.Tick(rig.Now += 0.1); break;
                    }
                    rig.Run(random.Next(4));
                }

                rig.Net.Connect();
                rig.Net.A.SendFailure = rig.Net.B.SendFailure = null;
                rig.Net.A.Tamper = rig.Net.B.Tamper = null;
                rig.Host.PlaceCreature(Pose(100f));
                rig.Run(250);

                string when = "seed " + seed;
                Assert.AreEqual(SharedState.Together, rig.Host.State, when + ", host");
                Assert.AreEqual(SharedState.Together, rig.Guest.State, when + ", guest");
                AssertPose(Pose(100f), rig.Guest.Creature.Value);
                CollectionAssert.AreEqual(rig.Map, rig.GuestTracker.AppliedMaps[rig.GuestTracker.AppliedMaps.Count - 1], when);
                if (!roomReplaced) Assert.AreEqual(1, rig.GuestTracker.AppliedMaps.Count, when);
                CollectionAssert.AreEquivalent(rig.HostLog.ToText().Split('\n'), rig.GuestLog.ToText().Split('\n'), when);
            }
        }
    }
}
