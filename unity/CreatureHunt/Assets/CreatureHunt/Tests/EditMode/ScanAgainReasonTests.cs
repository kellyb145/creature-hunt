using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>Whoever is asked to scan again without having asked for it is told why, and nobody else.</summary>
    public class ScanAgainReasonTests
    {
        static Child In(GamePhase phase)
        {
            var child = new Child();
            child.Game.ScanNow();
            child.Scan();
            if (phase == GamePhase.Approving)
                child.Game.FinishScan();
            if (phase == GamePhase.Hunting || phase == GamePhase.Party)
                child.Approve();
            if (phase == GamePhase.Party)
            {
                child.FindAll();
                child.Stand(2);
            }
            Assert.AreEqual(phase, child.Game.Phase);
            Assert.AreEqual(ScanAgainReason.None, child.Game.WhyScanAgain);
            return child;
        }

        static void AssertAsked(Child child, ScanAgainReason why)
        {
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.AreEqual(why, child.Game.WhyScanAgain);
        }

        [Test]
        public void A_loss_is_the_reason_whichever_guard_saw_it(
            [Values(GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting)] GamePhase phase, [Values("long", "jump", "new room", "corrected")] string how)
        {
            Child child = In(phase);
            switch (how)
            {
                case "long":
                    child.Stand(3, tracking: false);
                    break;
                case "jump":
                    child.At = new Vec3(child.At.X + 3, child.At.Y, child.At.Z);
                    child.Tick();
                    break;
                case "new room":
                    child.RoomNumber++;
                    child.Tick();
                    break;
                case "corrected" when phase == GamePhase.Scanning:
                    Assert.Pass("nothing is watched yet");
                    break;
                case "corrected":
                    child.Game.WatchedPlaces = child.Game.PlacesToWatch.Select(p => new Vec3(p.X + 0.3f, p.Y, p.Z)).ToList();
                    child.Tick();
                    break;
            }
            AssertAsked(child, ScanAgainReason.LostPlace);
            // It is still there when the grown-up comes, and gone once the new scan begins.
            child.Stand(20);
            AssertAsked(child, ScanAgainReason.LostPlace);
            child.Game.AgreeToScan();
            Assert.AreEqual(ScanAgainReason.None, child.Game.WhyScanAgain);
            child.Scan();
            child.Game.AskToScan();
            AssertAsked(child, ScanAgainReason.None);
        }

        [Test]
        public void Time_away_is_a_reason_of_its_own([Values(GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting)] GamePhase phase)
        {
            Child child = In(phase);
            child.Game.WasAway(2);
            child.Tick();
            AssertAsked(child, ScanAgainReason.Interrupted);
        }

        [Test]
        public void A_first_scan_and_one_that_somebody_asked_for_have_no_reason()
        {
            var child = new Child();
            child.Stand(3, tracking: false);
            child.Game.WasAway(5);
            child.Tick();
            child.Game.AskToScan();
            AssertAsked(child, ScanAgainReason.None);
            child.Game.WasAway(5);
            child.Tick();
            AssertAsked(child, ScanAgainReason.None);
            foreach (GamePhase phase in new[] { GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting })
            {
                child = In(phase);
                child.Game.AskToScan();
                AssertAsked(child, ScanAgainReason.None);
            }
        }

        [Test]
        public void After_going_home_a_new_scan_is_a_normal_one()
        {
            Child child = In(GamePhase.Hunting);
            child.Game.WasAway(2);
            child.Game.GoToStart();
            child.Stand(1);
            MainButton.Press(child.Game);
            AssertAsked(child, ScanAgainReason.None);

            // At home nothing is going on that could be interrupted.
            child = In(GamePhase.Hunting);
            child.Game.GoToStart();
            child.Game.WasAway(2);
            child.Stand(1);
            MainButton.Press(child.Game);
            AssertAsked(child, ScanAgainReason.None);
        }

        [Test]
        public void Who_wants_to_play_again_in_a_room_that_was_lost_at_the_party_is_told_too([Values] bool isAway)
        {
            Child child = In(GamePhase.Party);
            if (isAway)
                child.Game.WasAway(2);
            else
                child.Stand(3, tracking: false);
            child.Stand(1);
            Assert.AreEqual(GamePhase.Party, child.Game.Phase);
            MainButton.Press(child.Game);
            AssertAsked(child, isAway ? ScanAgainReason.Interrupted : ScanAgainReason.LostPlace);
        }

        [Test]
        public void Who_pressed_play_while_the_place_was_lost_is_told_too()
        {
            Child child = In(GamePhase.Party);
            child.Game.GoToStart();
            child.Stand(1);
            child.Stand(1, tracking: false);
            MainButton.Press(child.Game);
            Assert.IsTrue(child.Game.WaitsToPlay);
            child.Stand(3, tracking: false);
            AssertAsked(child, ScanAgainReason.LostPlace);
        }
    }
}
