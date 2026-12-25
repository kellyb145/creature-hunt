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
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.IsNull(child.Game.Round);
            child.Game.AgreeToScan();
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
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.AreEqual((2, 4), (child.Game.Found, child.Game.Total));
            child.Game.AgreeToScan();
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
            child.Game.AgreeToScan();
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
            child.Game.ScanNow();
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
            child.Game.ScanNow();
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
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
        }

        [Test]
        public void Going_away_while_approving_needs_a_new_scan()
        {
            var child = new Child();
            child.Game.ScanNow();
            child.Scan();
            child.Game.FinishScan();
            child.Game.Solve();
            child.Game.HoldApprove(true);
            child.Stand(1);
            child.Game.WasAway();
            child.Stand(3);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.IsNull(child.Game.Round);
            Assert.IsFalse(child.Game.IsSumRight);
        }

        [Test]
        public void Going_away_during_a_scan_ends_that_scan()
        {
            var child = new Child();
            child.Game.ScanNow();
            child.Scan();
            Assert.IsTrue(child.Game.CanFinishScan);
            child.Game.WasAway();
            child.Tick();
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.IsFalse(child.Game.CanFinishScan);
            child.Game.AgreeToScan();
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.IsFalse(child.Game.CanFinishScan);
            Assert.AreEqual(0, child.Game.ScanFill);
        }

        [Test]
        public void After_a_long_loss_a_grown_up_is_asked_first_and_then_to_look_around()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Stand(12, tracking: false);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.AreEqual(Notice.None, child.Game.Notice, "it is a screen of its own");
            child.Game.AgreeToScan();
            // ARKit gives the new room its own number, and that is no second restart.
            child.RoomNumber++;
            child.Stand(3, tracking: false);
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
            Assert.AreEqual(Notice.None, child.Game.Notice);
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
            child.Game.ScanNow();
            child.Stand(3.5, tracking: false);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            child.Stand(1, tracking: false);
            Assert.AreEqual(Notice.LookAround, child.Game.Notice);
        }

        // Straight up or down from where it is, a little in each frame.
        static void MoveTo(Child child, float height, float inFrame = 0.02f)
        {
            while (Math.Abs(child.At.Y - height) > 0.001f)
            {
                child.At = new Vec3(child.At.X, child.At.Y + Math.Max(-inFrame, Math.Min(inFrame, height - child.At.Y)), child.At.Z);
                child.Tick();
            }
        }

        [Test]
        public void Held_low_over_the_approved_floor_the_iPad_only_asks_to_be_lifted([Values(0.25f, 0.1f, -0.02f)] float height)
        {
            // On the lap of a child who sits on the floor, or put down there, where the floor is known to a few centimeters only.
            Child child = Child.Hunting(Level.Easy);
            child.Stand(22);
            HuntRound round = child.Game.Round;
            HiddenCreature creature = round.Creatures[0];
            child.GoTo(creature.Pose.Position);
            MoveTo(child, 0.31f);
            Assert.IsTrue(child.Game.ShowsCreatures);
            child.Cues.Clear();
            MoveTo(child, height);
            Assert.IsFalse(child.Game.ShowsCreatures);
            Assert.IsNull(child.Game.CurrentHints.TargetId);
            child.Stand(1.1);
            Assert.AreEqual(Notice.HoldUp, child.Game.Notice);
            child.Stand(20);
            child.Game.Tap(creature.Id);
            Assert.IsFalse(creature.IsFound);
            CollectionAssert.AreEqual(new[] { CueKind.HeldLow, CueKind.HeldLow }, child.Cues.Select(cue => cue.kind), "now, and again after 15 seconds");

            MoveTo(child, 0.4f);
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase, "it goes on by itself");
            Assert.AreEqual(Notice.None, child.Game.Notice);
            Assert.AreSame(round, child.Game.Round);
            Assert.IsTrue(child.Game.ShowsCreatures);
        }

        [Test]
        public void Low_and_not_surely_over_the_approved_floor_a_grown_up_is_called([Values] bool isStairway)
        {
            // Down the stairs behind the living room, half a second for each step, with the iPad 0.8 m above the child's feet. Or
            // held low where nobody walked during the scan.
            var child = new Child(PracticeRooms.StairsDown());
            child.Game.SetLevel(Level.Easy);
            child.Game.ScanNow();
            child.Scan();
            child.Approve();
            child.Stand(22);
            child.GoTo(new Vec3(0.75f, 0, 1.9f));
            MoveTo(child, 0.8f);
            child.Cues.Clear();
            for (float z = 1.9f; z < 4.5f; z += 0.025f)
            {
                float step = isStairway ? -0.18f * (float)Math.Ceiling(Math.Max(0, z - 2.5f) / 0.25f) : 0;
                child.At = new Vec3(0.75f, Math.Max(child.At.Y - 0.05f, isStairway ? 0.8f + step : 0.2f), z);
                child.Tick();
                Assert.AreNotEqual(Notice.HoldUp, child.Game.Notice, $"at {z:0.00} m, {child.At.Y:0.00} m high");
                if (child.At.Y < 0.3f)
                    Assert.IsFalse(child.Game.ShowsCreatures);
            }
            Assert.AreEqual(Notice.GetGrownUp, child.Game.Notice);
            Assert.IsEmpty(child.When(CueKind.HeldLow));
            Assert.IsNotEmpty(child.When(CueKind.WrongHeight));
        }

        [Test]
        public void The_log_says_what_ended_or_paused_a_hunt_and_by_how_much()
        {
            var log = new List<string>();
            Child Begin()
            {
                Child child = Child.Hunting(Level.Easy);
                child.Stand(1);
                log.Clear();
                child.Game.Report = log.Add;
                return child;
            }
            void Expect(string words, string number)
            {
                Assert.AreEqual(1, log.Count, words + ": " + string.Join(" / ", log));
                StringAssert.StartsWith(words, log[0]);
                StringAssert.Contains(number, log[0]);
                log.Clear();
            }

            Child hunt = Begin();
            hunt.At = new Vec3(hunt.At.X + 1.5f, hunt.At.Y, hunt.At.Z);
            hunt.Tick();
            Expect("Ended in Hunting: place jump", "1.50 m");
            hunt.At = new Vec3(hunt.At.X + 1.5f, hunt.At.Y, hunt.At.Z);
            hunt.Tick();
            Assert.IsEmpty(log, "nothing was going on any more");

            hunt = Begin();
            for (int i = 0; i < 3; i++)
            {
                hunt.At = new Vec3(hunt.At.X, hunt.At.Y, hunt.At.Z + 0.19f);
                hunt.Now += 0.03 - Child.Frame;
                hunt.Tick();
                hunt.Stand(1);
            }
            Expect("Ended in Hunting: summed corrections", "0.38 m");

            hunt = Begin();
            hunt.Game.WatchedPlaces = hunt.Game.PlacesToWatch.Select(p => new Vec3(p.X + 0.3f, p.Y, p.Z)).ToArray();
            hunt.Tick();
            Expect("Ended in Hunting: anchor", "0.30 m");

            hunt = Begin();
            hunt.RoomNumber++;
            hunt.Tick();
            Expect("Ended in Hunting: new room", "");

            hunt = Begin();
            hunt.Stand(1.2, tracking: false);
            Expect("Paused: tracking", "1.0");
            hunt.Stand(0.1);
            Expect("Goes on", " s");
            hunt.Stand(2.5, tracking: false);
            Assert.AreEqual(2, log.Count);
            StringAssert.StartsWith("Ended in Paused: tracking", log[1]);
            StringAssert.Contains("2.25 s", log[1]);
            log.Clear();

            hunt = Begin();
            MoveTo(hunt, 0.2f);
            hunt.Stand(1.2);
            Expect("Paused: height", "0.20 m");
            MoveTo(hunt, 0.5f);
            log.Clear();
            MoveTo(hunt, 2.4f);
            hunt.Stand(1.2);
            Expect("Paused: height", " m");

            hunt = Begin();
            hunt.Game.WasAway(12.3);
            Expect("Ended in Hunting: time away", "12.3 s");
        }

        [Test]
        public void From_low_to_below_the_floor_a_grown_up_is_called_at_once_and_nothing_but_the_right_height_ends_it()
        {
            Child child = Child.Hunting(Level.Easy);
            MoveTo(child, 0.2f);
            child.Stand(2);
            Assert.AreEqual(Notice.HoldUp, child.Game.Notice);
            child.Cues.Clear();
            MoveTo(child, -0.1f);
            Assert.AreEqual(Notice.GetGrownUp, child.Game.Notice);
            CollectionAssert.AreEqual(new[] { CueKind.WrongHeight }, child.Cues.Select(cue => cue.kind));
            MoveTo(child, 0.2f);
            child.Stand(1);
            Assert.AreEqual(Notice.GetGrownUp, child.Game.Notice, "on the way up the stairs again");
            MoveTo(child, 0.5f);
            Assert.AreEqual(Notice.None, child.Game.Notice);
            Assert.IsTrue(child.Game.ShowsCreatures);
        }

        [Test]
        public void Off_the_approved_floor_nothing_shows_and_a_grown_up_is_called([Values(2.7f, 1.0f, -1.5f)] float up)
        {
            // Upstairs, on the fifth step, and down in the cellar. The iPad is held at 1.4 m.
            Child child = Child.Hunting(Level.Easy);
            child.Stand(22);
            Assert.IsTrue(child.Game.CurrentHints.ShowArrow);
            HuntRound round = child.Game.Round;
            HiddenCreature creature = round.Creatures[0];
            child.GoTo(creature.Pose.Position);
            child.Cues.Clear();
            float usual = child.At.Y;
            while (Math.Abs(child.At.Y - usual - up) > 0.01f)
            {
                child.At = new Vec3(child.At.X, child.At.Y + Math.Sign(up) * 0.02f, child.At.Z);
                child.Tick();
                float above = child.At.Y - child.Game.PlacesToWatch[0].Y;
                Assert.AreEqual(above >= 0.3f && above <= 2.0f, child.Game.ShowsCreatures, $"{above:0.00} m above the floor");
                if (!child.Game.ShowsCreatures)
                    Assert.IsNull(child.Game.CurrentHints.TargetId);
            }
            child.Cues.Clear();
            child.Stand(40);
            child.Game.Tap(creature.Id);
            Assert.IsFalse(creature.IsFound);
            Assert.AreEqual(Notice.GetGrownUp, child.Game.Notice);
            Assert.That(child.Cues.Select(cue => cue.kind).Distinct().ToArray(), Is.EqualTo(new[] { CueKind.WrongHeight }));
            Assert.That(child.Cues.Count, Is.InRange(2, 3), "again and again");

            for (float to = usual; Math.Abs(child.At.Y - to) > 0.01f; child.Tick())
                child.At = new Vec3(child.At.X, child.At.Y - Math.Sign(up) * 0.02f, child.At.Z);
            child.Tick();
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase, "it goes on by itself");
            Assert.AreEqual(Notice.None, child.Game.Notice);
            Assert.AreSame(round, child.Game.Round);
            child.Game.Tap(creature.Id);
            Assert.IsTrue(creature.IsFound);
        }

        [Test]
        public void Looking_finds_nothing_off_the_approved_floor()
        {
            Child child = Child.Hunting(Level.Easy);
            Vec3 p = child.Game.Round.Creatures[0].Pose.Position;
            child.GoTo(new Vec3(p.X - 0.5f, 0, p.Z));
            for (int i = 0; i < 100; i++)
            {
                child.At = new Vec3(child.At.X, Math.Min(2.3f, child.At.Y + 0.05f), child.At.Z);
                child.Now += Child.Frame;
                child.Game.Tick(child.Now, new SeekerLook(child.At, new Vec3(0.5f, -child.At.Y, 0), child.At.Y > 2.05f), child.Room.Surfaces, child.RoomNumber);
            }
            Assert.AreEqual(4, child.Game.Round.Left);
        }

        [Test]
        public void An_iPad_that_is_put_low_for_a_moment_is_nothing_to_tell()
        {
            Child child = Child.Hunting(Level.Easy);
            void To(float y)
            {
                while (Math.Abs(child.At.Y - y) > 0.01f)
                {
                    child.At = new Vec3(child.At.X, child.At.Y + Math.Max(-0.1f, Math.Min(0.1f, y - child.At.Y)), child.At.Z);
                    child.Tick();
                }
            }
            To(0.25f);
            Assert.IsFalse(child.Game.ShowsCreatures);
            child.Stand(0.5);
            To(0.33f);
            Assert.IsFalse(child.Game.ShowsCreatures, "right at the edge it would flicker");
            To(0.6f);
            Assert.IsTrue(child.Game.ShowsCreatures);
            Assert.IsEmpty(child.When(CueKind.WrongHeight));
            Assert.IsEmpty(child.When(CueKind.HeldLow));
        }

        [Test]
        public void Before_every_scan_a_grown_up_is_asked_and_nothing_starts_without_one([Values] bool inHunt)
        {
            Child child = inHunt ? Child.Hunting(Level.Easy) : new Child();
            child.Stand(1);
            if (inHunt)
                child.Game.WasAway();
            else
                MainButton.Press(child.Game);
            child.Stand(47);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            CollectionAssert.AreEqual(Enumerable.Repeat(CueKind.GrownUpAsked, 4), child.Cues.Select(cue => cue.kind), "every 15 seconds");
            MainButton.Press(child.Game);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            child.Game.StartScan();
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase, "a child can hold a button, but not solve the sum");
            child.Game.AgreeToScan();
            Assert.AreEqual(GamePhase.Scanning, child.Game.Phase);
        }

        [Test]
        public void StartScan_does_nothing_unless_a_grown_up_was_asked()
        {
            Child child = Child.Hunting(Level.Easy);
            child.Game.StartScan();
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase);
            child.Game.GoToStart();
            child.Game.StartScan();
            Assert.AreEqual(GamePhase.Start, child.Game.Phase);
        }

        [Test]
        public void An_approval_lasts_an_hour_but_never_ends_a_hunt([Values] bool fromStart)
        {
            Child child = Child.Hunting(Level.Easy);
            void Pass(double minutes)
            {
                for (double end = child.Now + minutes * 60; child.Now < end; child.Now += 1)
                    child.Tick();
            }
            Pass(50);
            child.Game.GoToStart();
            child.Game.PlayAgain();
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase);
            Pass(11);
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase, "not in the middle of a hunt");
            if (fromStart)
                child.Game.GoToStart();
            else
                child.FindAll();
            child.Stand(2);
            MainButton.Press(child.Game);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.IsFalse(child.Game.CanPlayAgain);
            child.Game.AgreeToScan();
            child.Scan();
            child.Approve();
            Assert.AreEqual(4, child.Game.Round.Left);
        }

        [Test]
        public void A_place_that_moved_away_from_where_it_was_put_ends_the_hunt()
        {
            Child child = Child.Hunting(Level.Easy);
            List<Vec3> put = child.Game.PlacesToWatch.ToList();
            Assert.AreEqual(4, put.Count);
            void Show(Func<Vec3, int, Vec3> now)
            {
                child.Game.WatchedPlaces = put.Select(now).ToList();
                child.Stand(1);
            }
            Show((p, i) => new Vec3(float.NaN, float.NaN, float.NaN));
            Show((p, i) => new Vec3(p.X + 0.1f, p.Y, p.Z - 0.1f));
            Show((p, i) => new Vec3(p.X - 0.15f, p.Y, p.Z));
            Assert.AreEqual(GamePhase.Hunting, child.Game.Phase);
            Show((p, i) => i == 2 ? new Vec3(p.X, p.Y + 0.21f, p.Z) : p);
            Assert.IsNull(child.Game.Round);
            Assert.AreEqual(GamePhase.AskingGrownUp, child.Game.Phase);
            Assert.IsNull(child.Game.PlacesToWatch);
            child.Game.AgreeToScan();
            child.Scan();
            child.Game.WatchedPlaces = null;
            child.Approve();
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
            child.Game.ScanNow();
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
