using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>What the child sees and hears when the iPad does not know its place, when the room is poor, and when the camera is off.</summary>
    public class PauseTests
    {
        [Test]
        public void Lost_tracking_pauses_and_comes_back_by_itself()
        {
            Child child = Child.Hunting(Level.Easy);
            HuntRound round = child.Game.Round;
            List<Vec3> places = round.Creatures.Select(creature => creature.Pose.Position).ToList();
            child.Stand(0.8, tracking: false);
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase, "a moment is nothing to tell");
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Stand(0.4, tracking: false);
            Assert.AreEqual(GamePhase.Paused, child.Game.Phase);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice);
            Assert.AreEqual(1, child.When(CueKind.Lost).Count());
            Assert.IsFalse(child.Game.ShowsCreatures);

            child.Tick();
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            Assert.AreSame(round, child.Game.Round);
            CollectionAssert.AreEqual(places, round.Creatures.Select(creature => creature.Pose.Position));
            Assert.IsTrue(child.Game.ShowsCreatures);
        }

        [Test]
        public void Paused_time_does_not_bring_the_arrow_sooner()
        {
            // No loss may last longer than 2.25 s, so a minute of pauses is made of many.
            Child child = Child.Hunting(Level.Easy);
            child.Stand(10);
            for (int i = 0; i < 30; i++)
            {
                child.Stand(2, tracking: false);
                Assert.AreEqual(GamePhase.Paused, child.Game.Phase);
                child.Tick();
            }
            child.Stand(8 - 30 * Child.Frame + 0.4);
            Assert.IsEmpty(child.When(CueKind.ArrowShown));
            child.Stand(3);
            Assert.AreEqual(1, child.When(CueKind.ArrowShown).Count());
        }

        [Test]
        public void No_reminder_and_no_beat_comes_in_a_pause()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Stand(22);
            Assert.IsNotEmpty(child.When(CueKind.Beat));
            child.Cues.Clear();
            child.Stand(2.2, tracking: false);
            CollectionAssert.AreEqual(new[] { CueKind.Lost }, child.Cues.Select(cue => cue.kind));
            Assert.IsFalse(child.Game.CurrentHints.ShowArrow);
            child.Tick();
            Assert.IsTrue(child.Game.CurrentHints.ShowArrow, "what was shown before comes back");
        }

        [Test]
        public void A_tap_while_paused_finds_nothing()
        {
            Child child = Child.Hunting(Level.Easy);
            HiddenCreature creature = child.Game.Round.Creatures[0];
            child.GoTo(creature.Pose.Position);
            child.Stand(1.5, tracking: false);
            child.Game.Tap(creature.Id);
            Assert.IsFalse(creature.IsFound);
            child.Tick();
            child.Game.Tap(creature.Id);
            Assert.IsTrue(creature.IsFound);
        }

        [Test]
        public void After_any_time_away_the_old_places_are_never_used()
        {
            Child child = Child.Hunting(Level.Easy);
            HuntRound before = child.Game.Round;
            child.Game.WasAway();
            child.Tick();
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.AreEqual(Notice.ScanAgain, child.Game.Notice);
            Assert.IsNull(child.Game.Round);
            child.Scan();
            child.Approve();
            Assert.AreNotSame(before, child.Game.Round);
            Assert.AreEqual(4, child.Game.Round.Left);
        }

        [Test]
        public void Finds_survive_a_new_scan([Values] bool fromPause)
        {
            Child child = Child.Hunting(Level.Easy);
            child.Find(child.Game.Round.Creatures[0]);
            child.Find(child.Game.Round.Creatures[1]);
            string[] found = child.Game.FoundSpecies.ToArray();
            if (fromPause)
                child.Stand(3, tracking: false);
            else
                child.Game.WasAway();
            child.Tick();
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.AreEqual((2, 4), (child.Game.Found, child.Game.Total));
            child.Scan();
            child.Approve();
            Assert.AreEqual(2, child.Game.Round.Left);
            Assert.AreEqual((2, 4), (child.Game.Found, child.Game.Total));
            CollectionAssert.AreEqual(found, child.Game.FoundSpecies);
            child.FindAll();
            Assert.AreEqual(GamePhase.Party, child.Game.Phase);
        }

        [Test]
        public void One_creature_left_can_be_hidden_again_in_a_poor_room()
        {
            Child child = Child.Hunting(Level.Easy);
            foreach (HiddenCreature creature in child.Game.Round.Creatures.Take(3))
                child.Find(creature);
            child.Game.WasAway();
            child.Tick();
            // Only a little of the room is walked this time.
            child.Stand(1);
            foreach (Vec3 step in child.Room.Walk)
            {
                if (child.Game.CanFinishScan)
                    break;
                child.GoTo(step);
            }
            child.Approve();
            Assert.AreEqual(1, child.Game.Round.Creatures.Count);
        }

        [Test]
        public void A_room_that_is_too_poor_keeps_scanning_and_says_so()
        {
            var child = new Child(PracticeRooms.AlmostNothing());
            child.Game.StartScan();
            double from = child.Now;
            for (int i = 0; child.Now < 95; i++)
            {
                child.GoTo(child.Room.Walk[i % child.Room.Walk.Count]);
                child.Tick();
                Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            }
            double[] told = child.When(CueKind.ScanMore).Select(at => at - from).ToArray();
            Assert.AreEqual(2, told.Length);
            Assert.AreEqual(60, told[0], 0.5);
            Assert.AreEqual(90, told[1], 0.5);
        }

        [Test]
        public void Time_without_tracking_does_not_make_the_room_poor()
        {
            var child = new Child(PracticeRooms.AlmostNothing());
            child.Game.StartScan();
            child.Stand(1);
            for (int i = 0; i < 40; i++)
            {
                child.Stand(2, tracking: false);
                child.Tick();
            }
            Assert.IsEmpty(child.When(CueKind.ScanMore));
            Assert.IsNotEmpty(child.When(CueKind.Lost));
        }

        [Test]
        public void Going_away_at_Start_or_Party_drops_the_room([Values] bool atParty)
        {
            Child child = Child.Hunting(Level.Easy);
            if (atParty)
                child.FindAll();
            else
                child.Game.GoToStart();
            child.Stand(3);
            child.Game.WasAway();
            child.Tick();
            Assert.AreEqual(atParty ? GamePhase.Party : GamePhase.Start, child.Game.Phase);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            Assert.IsFalse(child.Game.CanPlayAgain);
            MainButton.Press(child.Game);
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
        }

        [Test]
        public void Going_away_while_approving_starts_the_scan_over()
        {
            var child = new Child();
            child.Game.StartScan();
            child.Scan();
            child.Game.FinishScan();
            child.Game.AnswerSum(child.Game.Sum.Product);
            child.Game.HoldApprove(true);
            child.Stand(1);
            child.Game.WasAway();
            child.Stand(3);
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.IsNull(child.Game.Round);
            Assert.IsFalse(child.Game.IsSumRight);
        }

        [Test]
        public void Going_away_during_a_scan_starts_that_scan_over()
        {
            var child = new Child();
            child.Game.StartScan();
            child.Scan();
            Assert.IsTrue(child.Game.CanFinishScan);
            child.Game.WasAway();
            child.Tick();
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.IsFalse(child.Game.CanFinishScan);
            Assert.AreEqual(0, child.Game.ScanFill);
            Assert.AreEqual(Notice.ScanAgain, child.Game.Notice);
        }

        [Test]
        public void After_a_long_loss_first_scan_again_and_then_look_around()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Stand(2.5, tracking: false);
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.AreEqual(Notice.ScanAgain, child.Game.Notice);
            // ARKit gives the new room its own number, and that is no second restart.
            child.RoomNumber++;
            child.Stand(3, tracking: false);
            Assert.AreEqual(Notice.ScanAgain, child.Game.Notice);
            child.Cues.Clear();
            child.Stand(12, tracking: false);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice);
            Assert.AreEqual(2, child.When(CueKind.Lost).Count(), "now, and once more after 10 seconds");
            child.Stand(1);
            Assert.AreEqual(Notice.None, child.Game.Notice);
        }

        [Test]
        public void A_new_scan_gives_the_iPad_a_moment_before_it_counts_as_lost()
        {
            var child = new Child();
            child.Game.StartScan();
            child.Stand(3.5, tracking: false);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Stand(1, tracking: false);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice);
        }

        [Test]
        public void Nobody_is_told_to_look_around_where_the_place_does_not_matter()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Game.GoToStart();
            child.Cues.Clear();
            child.Stand(2, tracking: false);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Game.PlayAgain();
            child.Tick(tracking: false);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice, "now somebody wants to play");
        }

        [Test]
        public void A_camera_that_is_off_is_told_at_once_and_every_30_seconds()
        {
            var child = new Child();
            child.Game.IsCameraBlocked = true;
            child.Stand(35, tracking: false);
            Assert.AreEqual(Notice.CameraOff, child.Game.Notice);
            Assert.AreEqual(2, child.When(CueKind.CameraOff).Count());
            Assert.IsEmpty(child.When(CueKind.Lost));
            child.Game.IsCameraBlocked = false;
            child.Tick();
            Assert.AreEqual(Notice.None, child.Game.Notice);
        }

        [Test]
        public void A_floor_in_doubt_is_told_and_only_a_new_scan_is_offered()
        {
            var surfaces = new List<RoomSurface>
            {
                RoomModelTests.Flat("bed", SurfaceKind.Floor, 0, 0, 0, 3, 3), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, -0.45f, 2, 3, 1),
            };
            var child = new Child(new PracticeRoom("doubt", surfaces, new[] { new Vec3(0, 1.4f, 0), new Vec3(0, 1.4f, 1.3f) }));
            child.Game.StartScan();
            child.GoTo(child.Room.Walk[1]);
            while (!child.Game.IsFloorInDoubt && child.Now < 10)
                child.Tick();
            Assert.IsTrue(child.Game.IsFloorInDoubt);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Stand(3.1);
            Assert.AreEqual(Notice.FloorInDoubt, child.Game.Notice);
            child.Stand(60);
            Assert.AreEqual(3, child.When(CueKind.FloorInDoubt).Count());
            Assert.IsEmpty(child.When(CueKind.ScanMore), "more of the room does not help");
        }
    }
}
