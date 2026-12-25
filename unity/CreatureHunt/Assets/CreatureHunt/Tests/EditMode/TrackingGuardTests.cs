using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class TrackingGuardTests
    {
        static TrackingGuard Playing()
        {
            var guard = new TrackingGuard();
            Assert.AreEqual(GuardState.Fine, guard.Tick(0, true));
            return guard;
        }

        [Test]
        public void A_flicker_of_lost_tracking_is_ignored()
        {
            TrackingGuard guard = Playing();
            Assert.AreEqual(GuardState.Fine, guard.Tick(0.9, false));
            Assert.AreEqual(GuardState.Lost, guard.Tick(1.0, false));
            Assert.AreEqual(GuardState.Lost, guard.Tick(19.9, false));
            Assert.AreEqual(GuardState.LostLong, guard.Tick(20, false));
            Assert.AreEqual(GuardState.Fine, guard.Tick(20.1, true));
            Assert.AreEqual(GuardState.Fine, guard.Tick(21, false), "each loss counts for itself");
        }

        [Test]
        public void Any_time_away_means_a_new_scan([Values(0.0, 0.5, 10.0)] double seconds)
        {
            TrackingGuard guard = Playing();
            guard.WentAway(1);
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(1, true));
            guard.CameBack(1 + seconds, 0);
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(1.1 + seconds, true));
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(30, true), "until the scan begins");

            guard.ScanStarted();
            Assert.AreEqual(GuardState.Fine, guard.Tick(30.1, true));
        }

        [Test]
        public void Time_away_does_not_count_as_a_loss()
        {
            TrackingGuard guard = Playing();
            guard.WentAway(1);
            guard.CameBack(100, 0);
            guard.ScanStarted();
            Assert.AreEqual(GuardState.Fine, guard.Tick(100.5, false));
        }

        [Test]
        public void Another_room_number_means_a_new_scan()
        {
            TrackingGuard guard = Playing();
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(1, true, 1));
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(2, true, 1));
        }

        [Test]
        public void The_scans_own_new_room_is_expected_but_not_a_second_one()
        {
            TrackingGuard guard = Playing();
            guard.ScanStarted();
            Assert.AreEqual(GuardState.Fine, guard.Tick(0.5, false, 1));
            Assert.AreEqual(GuardState.Fine, guard.Tick(1.5, true, 1));
            Assert.AreEqual(GuardState.MustRescan, guard.Tick(2, true, 2));
        }
    }
}
