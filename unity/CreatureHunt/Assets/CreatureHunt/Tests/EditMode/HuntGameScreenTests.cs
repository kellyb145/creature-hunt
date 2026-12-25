using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>What the game tells the screens: how good the scan is, who was found, and when the party begins.</summary>
    public class HuntGameScreenTests
    {
        [Test]
        public void The_scan_is_called_good_once_and_not_as_soon_as_it_could_be_finished()
        {
            var child = new Child();
            child.Game.StartScan();
            while (!child.Game.CanFinishScan)
                child.Stand(0.1);
            child.Stand(1);
            Assert.IsEmpty(child.When(CueKind.ScanGood));
            Assert.Less(child.Game.ScanFill, 1);

            child.Scan();
            Assert.AreEqual(1, child.Game.ScanFill);
            child.Stand(30);
            Assert.AreEqual(1, child.When(CueKind.ScanGood).Count());

            child.Game.StartScan();
            Assert.AreEqual(0, child.Game.ScanFill);
        }

        [Test]
        public void Who_stands_still_in_a_scan_that_could_be_finished_is_told_after_20_seconds()
        {
            var child = new Child();
            child.Game.StartScan();
            while (!child.Game.CanFinishScan)
                child.Stand(0.1);
            double from = child.Now;
            child.Stand(25);
            Assert.AreEqual(20, child.When(CueKind.ScanGood).Single() - from, 1);
        }

        [Test]
        public void A_room_with_nowhere_to_hide_never_looks_full()
        {
            var child = new Child(PracticeRooms.AlmostNothing());
            child.Game.StartScan();
            child.Scan();
            child.Stand(60);
            Assert.LessOrEqual(child.Game.ScanFill, ScanProgress.MostBeforeReady);
            Assert.IsEmpty(child.When(CueKind.ScanGood));
        }

        [Test]
        public void The_last_find_is_seen_and_then_no_creature_is_left_in_the_room()
        {
            Child child = Child.Hunting(Level.Easy);
            child.FindAll();
            Assert.AreEqual(GamePhase.Party, child.Game.Phase);
            child.Stand(1.5);
            Assert.IsTrue(child.Game.ShowsCreatures);
            Assert.IsFalse(child.Game.IsDancing);
            Assert.IsEmpty(child.When(CueKind.PartyDance));

            child.Stand(0.2);
            Assert.IsTrue(child.Game.IsDancing);
            Assert.IsFalse(child.Game.ShowsCreatures, "a child may run to one");
            child.Cues.Clear();
            child.Game.Tap(child.Game.Round.Creatures[3].Id);
            child.Stand(30);
            Assert.IsEmpty(child.Cues);

            child.Game.PlayAgain();
            Assert.IsFalse(child.Game.IsDancing);
            Assert.IsTrue(child.Game.ShowsCreatures);
        }

        [Test]
        public void The_party_goes_on_when_the_room_is_lost()
        {
            Child child = Child.Hunting(Level.Easy);
            child.FindAll();
            child.Game.WasAway();
            child.Stand(5, tracking: false);
            Assert.IsTrue(child.Game.IsDancing);
            Assert.AreEqual(4, child.Game.FoundSpecies.Count);
        }

        [Test]
        public void Who_was_found_is_remembered_in_that_order_until_the_next_hunt()
        {
            Child child = Child.Hunting(Level.Easy);
            HiddenCreature first = child.Game.Round.Creatures[2], second = child.Game.Round.Creatures[0];
            child.Find(first);
            child.Find(second);
            CollectionAssert.AreEqual(new[] { first.Species, second.Species }, child.Game.FoundSpecies);

            child.Game.StartScan();
            child.Scan();
            child.Approve();
            CollectionAssert.AreEqual(new[] { first.Species, second.Species }, child.Game.FoundSpecies, "a new scan keeps the finds");
            child.FindAll();
            Assert.AreEqual(4, child.Game.FoundSpecies.Count);
            child.Game.PlayAgain();
            Assert.IsEmpty(child.Game.FoundSpecies);
        }

        [Test]
        public void Play_pressed_while_the_iPad_is_lost_starts_as_soon_as_it_is_back()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Game.GoToStart();
            child.Stand(1.5, tracking: false);
            child.Game.PlayAgain();
            Assert.IsTrue(child.Game.WaitsToPlay);
            Assert.AreEqual(GamePhase.Start, child.Game.Phase);
            child.Tick();
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase);
            Assert.IsFalse(child.Game.WaitsToPlay);

            child.Game.GoToStart();
            child.Stand(1.5, tracking: false);
            child.Game.PlayAgain();
            child.Stand(3, tracking: false);
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase, "the room is given up, so it needs a new scan");
        }
    }
}
