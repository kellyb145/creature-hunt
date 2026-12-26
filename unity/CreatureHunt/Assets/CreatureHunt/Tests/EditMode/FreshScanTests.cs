using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Every scan makes ARKit start a new map, and until that stands the iPad does not know its place. That is no trouble, so
    /// nobody may be told to stand still.
    /// </summary>
    public class FreshScanTests
    {
        DirectorInARoom hunt;

        [SetUp]
        public void Begin()
        {
            hunt = new DirectorInARoom(isPretend: true);
            hunt.Wait(1);
        }

        [TearDown]
        public void End() => hunt.Dispose();

        HashSet<Notice> NoticesIn(double seconds)
        {
            var seen = new HashSet<Notice>();
            for (int i = 0; i < seconds * 20; i++)
            {
                hunt.Frame();
                seen.Add(hunt.Game.Notice);
            }
            return seen;
        }

        bool IsLostTold => hunt.Voice.Said.Contains(VoiceLines.Text(VoiceLine.ScanLost));

        [Test]
        public void The_practice_room_needs_a_moment_for_a_new_map_as_ARKit_does()
        {
            Assert.IsTrue(hunt.Pretend.IsTracking);
            hunt.Game.ScanNow();
            hunt.Frame();
            Assert.IsFalse(hunt.Pretend.IsTracking);
            hunt.Wait(1.8);
            Assert.IsFalse(hunt.Pretend.IsTracking);
            hunt.Wait(0.3);
            Assert.IsTrue(hunt.Pretend.IsTracking);
        }

        [Test]
        public void A_normal_scan_does_not_begin_with_a_lost_place([Values(0.5, 1.5, 2.5, 3.5)] double secondsToStart)
        {
            hunt.Pretend.SecondsToStart = secondsToStart;
            int room = hunt.Pretend.RoomNumber;
            hunt.Game.ScanNow();
            HashSet<Notice> notices = NoticesIn(12);
            CollectionAssert.AreEqual(new[] { Notice.None }, notices);
            Assert.IsFalse(IsLostTold);
            Assert.AreEqual(room + 1, hunt.Pretend.RoomNumber, "the scan began more than once");
        }

        [Test]
        public void A_real_loss_later_in_the_scan_is_told_after_a_second([Values(0.5, 1.5, 2.5, 3.5)] double secondsToStart)
        {
            hunt.Pretend.SecondsToStart = secondsToStart;
            hunt.Game.ScanNow();
            // As soon as the walk has begun.
            hunt.Wait(secondsToStart + 1.2);
            hunt.Pretend.TrackingLost = true;
            CollectionAssert.AreEqual(new[] { Notice.None }, NoticesIn(0.9));
            hunt.Wait(0.2);
            Assert.AreEqual(Notice.LookAround, hunt.Game.Notice);
            hunt.Pretend.TrackingLost = false;
            hunt.Wait(8);
            hunt.Pretend.TrackingLost = true;
            hunt.Wait(1.1);
            Assert.AreEqual(Notice.LookAround, hunt.Game.Notice);
        }

        [Test]
        public void A_scan_that_has_to_begin_once_more_gets_the_same_patience_again()
        {
            // The place was lost when the button was held, and some floor is there in the first good frame. So there is a second map.
            var child = new Child();
            child.Stand(1, tracking: false);
            child.Game.ScanNow();
            child.RoomNumber++;
            child.Stand(3, tracking: false);
            child.Cues.Clear();
            child.Tick();
            Assert.AreEqual(1, child.When(CueKind.ScanStarted).Count());
            child.RoomNumber++;
            child.Stand(3.5, tracking: false);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Stand(1, tracking: false);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice);
        }

        [Test]
        public void A_new_map_that_never_stands_is_told_after_four_seconds()
        {
            hunt.Pretend.SecondsToStart = 60;
            hunt.Game.ScanNow();
            CollectionAssert.AreEqual(new[] { Notice.None }, NoticesIn(3.9));
            hunt.Wait(0.3);
            Assert.AreEqual(Notice.LookAround, hunt.Game.Notice);
            hunt.Wait(6);
            Assert.IsTrue(IsLostTold);
        }
    }
}
