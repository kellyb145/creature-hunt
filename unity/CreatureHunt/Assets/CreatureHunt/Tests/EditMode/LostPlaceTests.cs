using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// What happens in each phase when the iPad loses its place. After that every creature would be somewhere else in the real
    /// room, so none may be shown until the room was scanned and approved again.
    /// </summary>
    public class LostPlaceTests
    {
        const double Frame = 0.05;
        static readonly Vec3 Ahead = new Vec3(0, 1, 0);

        // Someone walking about with the iPad, one frame at a time.
        sealed class Walker
        {
            public readonly HuntGame Game = new HuntGame(Species.All, 3);
            public readonly PracticeRoom Room = PracticeRooms.LivingRoom();
            public double Now;
            public Vec3 At;
            public int RoomNumber;
            public IReadOnlyList<RoomSurface> Seen;

            public Walker()
            {
                At = Room.Walk[0];
                Seen = Room.Surfaces;
            }

            public void Stand(double seconds, bool tracking = true)
            {
                for (double end = Now + seconds - Frame / 2; Now < end;)
                    Game.Tick(Now += Frame, new SeekerLook(At, Ahead, tracking), Seen, RoomNumber);
            }

            public void WalkTo(Vec3 to, double speed = 1)
            {
                to = new Vec3(to.X, 1.4f, to.Z);
                while (Flat.Distance(At, to) > 0.001f)
                {
                    float part = (float)Math.Min(1, speed * Frame / Flat.Distance(At, to));
                    At = new Vec3(At.X + (to.X - At.X) * part, 1.4f, At.Z + (to.Z - At.Z) * part);
                    Stand(Frame);
                }
            }

            public void Jump(float x, float y = 0, float z = 0) => At = new Vec3(At.X + x, At.Y + y, At.Z + z);

            public void ScanRoom()
            {
                Stand(1);
                foreach (Vec3 step in Room.Walk)
                    WalkTo(step);
                Stand(1);
            }

            public void Approve()
            {
                Game.FinishScan();
                Assert.AreEqual(GamePhase.Approving, Game.Phase);
                for (int i = 0; i < 100 && !Game.IsAreaReady; i++)
                    Stand(Frame);
                Game.Solve();
                Game.HoldApprove(true);
                Stand(2.2);
                Game.HoldApprove(false);
            }

            public void Find(HiddenCreature creature)
            {
                WalkTo(creature.Pose.Position);
                Stand(0.1);
                Game.Tap(creature.Id);
                Assert.IsTrue(creature.IsFound);
            }

            public void GoTo(GamePhase phase)
            {
                Stand(0.2);
                Game.ScanNow();
                ScanRoom();
                if (phase == GamePhase.Approving)
                    Game.FinishScan();
                if (phase != GamePhase.Scanning && phase != GamePhase.Approving)
                    Approve();
                if (phase == GamePhase.Start)
                    Game.GoToStart();
                if (phase == GamePhase.Party)
                {
                    foreach (HiddenCreature creature in Game.Round.Creatures)
                        Find(creature);
                    // Until the dance has begun.
                    Stand(2);
                }
                Assert.AreEqual(phase, Game.Phase);
                Cues();
            }

            public List<CueKind> Cues()
            {
                var cues = new List<CueKind>();
                while (Game.TryTakeCue(out Cue cue))
                    cues.Add(cue.Kind);
                return cues;
            }
        }

        static Walker In(GamePhase phase)
        {
            var walker = new Walker();
            walker.GoTo(phase);
            return walker;
        }

        static void AssertNothingIsKept(Walker walker, GamePhase before)
        {
            Assert.IsNull(walker.Game.Round, "no creature is left to show or to tap");
            Assert.IsNull(walker.Game.Proposed);
            Assert.IsFalse(walker.Game.CanPlayAgain);
            Assert.AreEqual(before == GamePhase.Start || before == GamePhase.Party ? before : GamePhase.AskingGrownUp, walker.Game.Phase);
            walker.Game.Tap(1);
            Assert.IsFalse(walker.Cues().Any(cue => cue != CueKind.GrownUpAsked), "a tap answers nothing");
        }

        [Test]
        public void A_jump_ends_everything_at_once(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase phase,
            [Values(0.6f, 3f)] float meters, [Values] bool up)
        {
            Walker walker = In(phase);
            walker.Jump(up ? 0 : meters, up ? meters : 0);
            walker.Stand(Frame);

            AssertNothingIsKept(walker, phase);
        }

        [Test]
        public void Tracking_lost_for_long_ends_everything_even_before_it_comes_back(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase phase)
        {
            Walker walker = In(phase);
            walker.Stand(3, tracking: false);
            AssertNothingIsKept(walker, phase);

            walker.Jump(8);
            walker.Stand(1);
            AssertNothingIsKept(walker, phase);
        }

        [Test]
        public void After_a_short_loss_that_comes_back_too_far_away_everything_ends(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase phase)
        {
            // Nobody walks 1.6 m in half a second.
            Walker walker = In(phase);
            walker.Stand(0.5, tracking: false);
            walker.Jump(1.6f);
            walker.Stand(Frame);

            AssertNothingIsKept(walker, phase);
        }

        [Test]
        public void After_a_short_loss_that_comes_back_nearby_everything_goes_on(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase phase,
            [Values(0.5, 1.0, 2.0)] double seconds)
        {
            // Walking on at 0.9 m/s meanwhile.
            Walker walker = In(phase);
            HuntRound round = walker.Game.Round;
            walker.Stand(seconds, tracking: false);
            walker.Jump(0, 0, (float)(0.9 * seconds));
            walker.Stand(2);

            Assert.AreEqual(phase, walker.Game.Phase);
            Assert.AreSame(round, walker.Game.Round);
            // From one second on the child is told to look around, but not where nobody needs the iPad's place.
            bool isTold = seconds >= 1 && phase != GamePhase.Start && phase != GamePhase.Party;
            CollectionAssert.AreEqual(isTold ? new[] { CueKind.Lost } : new CueKind[0], walker.Cues());
            Assert.AreEqual(phase == GamePhase.Start || phase == GamePhase.Party, walker.Game.CanPlayAgain);
            if (phase == GamePhase.Scanning)
                Assert.IsTrue(walker.Game.CanFinishScan);
        }

        [Test]
        public void A_shift_spread_over_a_few_frames_is_a_jump_too()
        {
            // 0.2 m in each of 6 frames: 4 m/s.
            Walker walker = In(GamePhase.Hunting);
            for (int i = 0; i < 6; i++)
            {
                walker.Jump(0.2f);
                walker.Stand(Frame);
            }

            AssertNothingIsKept(walker, GamePhase.Hunting);
        }

        [Test]
        public void Small_corrections_of_the_map_add_up([Values] bool up)
        {
            Walker walker = In(GamePhase.Hunting);
            void Shift(float meters)
            {
                walker.Jump(up ? 0 : meters, up ? meters : 0);
                walker.Stand(20);
            }
            Shift(0.18f);
            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
            Shift(-0.18f);
            Shift(0.18f);
            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase, "one that is taken back is gone");
            Shift(0.18f);

            Assert.IsNull(walker.Game.Round, "now every creature is 0.36 m from its place");
        }

        // How many readings PlaceGuard took before it said that the place is lost. At most ten seconds of them.
        static double? LostAfter(double framesPerSecond, Func<double, Vec3> place)
        {
            var guard = new PlaceGuard();
            for (int i = 0; i < 10 * framesPerSecond; i++)
                if (guard.Tick(i / framesPerSecond, place(i / framesPerSecond), true))
                    return i / framesPerSecond;
            return null;
        }

        [Test]
        public void Even_corrections_of_10_cm_add_up_while_the_child_walks([Values(30, 60)] int framesPerSecond)
        {
            // One every two seconds: the third makes 30 cm. The iPad moves at 0.8 m/s meanwhile.
            double? lost = LostAfter(framesPerSecond, now => new Vec3((float)(0.1 * Math.Floor(now / 2)), 1.4f, (float)(0.8 * now)));
            Assert.That(lost, Is.InRange(4.0, 6.1));
        }

        [Test]
        public void Swinging_the_iPad_is_no_correction_at_any_speed_of_the_screen([Values(20, 30, 60)] int framesPerSecond, [Values] bool stutters)
        {
            // Stuttering, every fifth reading only gives the one before it again.
            Vec3 Swing(double now) => new Vec3(0.4f * (float)(1 - Math.Cos(now * (stutters ? 2 : 4) * Math.PI)), 1.4f, 0);
            Assert.IsNull(LostAfter(framesPerSecond, now =>
            {
                int frame = (int)Math.Round(now * framesPerSecond);
                return Swing((stutters && frame % 5 == 4 ? frame - 1 : frame) / (double)framesPerSecond);
            }));
        }

        [Test]
        public void A_place_that_glides_away_faster_than_anyone_runs_is_lost([Values(30, 60)] int framesPerSecond)
        {
            // 1.2 m in 0.3 seconds, so smoothly that no step looks like a correction.
            double? lost = LostAfter(framesPerSecond, now => new Vec3(0.6f * (float)(1 - Math.Cos(Math.PI * Math.Min(1, now / 0.3))), 1.4f, 0));
            Assert.That(lost, Is.LessThan(0.5));
        }

        [Test]
        public void Small_shifts_during_short_losses_add_up_too()
        {
            Walker walker = In(GamePhase.Hunting);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
                walker.Stand(0.3, tracking: false);
                // Nobody walks further than 0.53 m in that time.
                walker.Jump(0.68f);
                walker.Stand(5);
            }

            Assert.IsNull(walker.Game.Round);
        }

        [Test]
        public void An_iPad_that_is_swung_about_is_no_correction()
        {
            // 80 cm to the side and back, twice a second: up to 5 m/s, faster than anyone runs.
            Walker walker = In(GamePhase.Hunting);
            Vec3 middle = walker.At;
            for (int i = 0; i < 200; i++)
            {
                walker.At = new Vec3(middle.X + 0.4f * (float)(1 - Math.Cos(i * Frame * 4 * Math.PI)), middle.Y, middle.Z);
                walker.Stand(Frame);
            }

            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
        }

        [Test]
        public void A_running_child_is_no_jump()
        {
            Walker walker = In(GamePhase.Hunting);
            walker.WalkTo(new Vec3(0.9f, 0, 1.6f), speed: 2.5);
            walker.WalkTo(new Vec3(-0.9f, 0, -1.6f), speed: 2.5);

            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
        }

        [Test]
        public void PlayAgain_needs_tracking()
        {
            Walker walker = In(GamePhase.Party);
            walker.Stand(0.5, tracking: false);
            walker.Game.PlayAgain();
            Assert.AreEqual(GamePhase.Party, walker.Game.Phase);

            walker.Stand(0.5);
            walker.Game.PlayAgain();
            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
        }

        [Test]
        public void A_new_scan_forgets_the_old_room_and_its_creatures()
        {
            Walker walker = In(GamePhase.Hunting);
            walker.Game.ScanNow();
            Assert.IsNull(walker.Game.Round);

            walker.Game.GoToStart();
            Assert.IsFalse(walker.Game.CanPlayAgain, "that room was given up when the new scan began");
        }

        [Test]
        public void Going_away_during_the_party_leaves_no_creature_to_tap()
        {
            Walker walker = In(GamePhase.Party);
            walker.Game.WasAway();
            walker.Stand(2);

            AssertNothingIsKept(walker, GamePhase.Party);
        }

        [Test]
        public void Losing_tracking_now_and_then_while_walking_does_not_restart_the_scan([Values(0.4, 0.6, 1.0)] double speed, [Values(0.5, 1.0, 2.0)] double lost)
        {
            var floor = new[] { RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 8, 8) };
            var game = new HuntGame(Species.All, 1);
            game.ScanNow();
            int restarts = -1;
            for (double now = 0; now < 60; now += 1 / 30.0)
            {
                double angle = now * speed / 2.5;
                game.Tick(now, new SeekerLook(new Vec3(2.5f * (float)Math.Cos(angle), 1.4f, 2.5f * (float)Math.Sin(angle)), Ahead, now % 10 < 10 - lost), floor);
                while (game.TryTakeCue(out Cue cue))
                    if (cue.Kind == CueKind.ScanStarted || cue.Kind == CueKind.GrownUpAsked)
                        restarts++;
            }

            Assert.AreEqual(0, restarts);
        }

        [Test]
        public void A_new_room_number_ends_everything(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase phase)
        {
            Walker walker = In(phase);
            walker.RoomNumber++;
            walker.Stand(Frame);

            AssertNothingIsKept(walker, phase);
        }

        [Test]
        public void A_new_room_number_from_the_scans_own_start_is_no_reason_to_start_again()
        {
            var walker = new Walker();
            walker.Stand(0.2);
            walker.Game.ScanNow();
            walker.Cues();
            walker.RoomNumber++;
            // A new room can also be measured from somewhere else.
            walker.Jump(5);
            walker.Stand(3);

            Assert.IsEmpty(walker.Cues());
        }

        [Test]
        public void A_second_new_room_number_starts_the_scan_again_even_right_at_its_beginning()
        {
            var walker = new Walker();
            walker.Stand(0.2);
            walker.Game.ScanNow();
            walker.RoomNumber++;
            walker.Stand(0.3);
            walker.Cues();
            walker.RoomNumber++;
            walker.Stand(Frame);
            CollectionAssert.AreEqual(new[] { CueKind.ScanStarted }, walker.Cues());

            walker.RoomNumber++;
            walker.Stand(3);
            Assert.IsEmpty(walker.Cues(), "that number was the new scan's own");
        }

        [Test]
        public void A_scan_that_starts_while_tracking_is_lost_starts_once_more_if_anything_was_seen_meanwhile([Values] bool seesWhileLost)
        {
            // What was seen before the iPad knew its place again may lie anywhere.
            Walker walker = In(GamePhase.Hunting);
            if (!seesWhileLost)
                walker.Seen = new RoomSurface[0];
            walker.Stand(10, tracking: false);
            CollectionAssert.AreEqual(new[] { CueKind.GrownUpAsked }, walker.Cues().Where(cue => cue != CueKind.Lost));
            walker.Game.AgreeToScan();
            walker.Stand(20, tracking: false);
            CollectionAssert.AreEqual(new[] { CueKind.ScanStarted }, walker.Cues().Where(cue => cue != CueKind.Lost));

            walker.Jump(4);
            walker.Stand(Frame);
            CollectionAssert.AreEqual(seesWhileLost ? new[] { CueKind.ScanStarted } : new CueKind[0], walker.Cues());
            walker.Seen = walker.Room.Surfaces;
            walker.Stand(5);
            Assert.IsEmpty(walker.Cues());
        }

        [Test]
        public void While_tracking_is_lost_no_creature_shows_and_no_tap_counts()
        {
            Walker walker = In(GamePhase.Hunting);
            HiddenCreature creature = walker.Game.Round.Creatures[0];
            walker.WalkTo(creature.Pose.Position);
            Assert.IsTrue(walker.Game.ShowsCreatures);
            walker.Stand(1, tracking: false);
            Assert.IsFalse(walker.Game.ShowsCreatures);
            walker.Game.Tap(creature.Id);
            Assert.IsFalse(creature.IsFound);

            walker.Stand(0.1);
            Assert.IsTrue(walker.Game.ShowsCreatures);
            walker.Game.Tap(creature.Id);
            Assert.IsTrue(creature.IsFound);
        }

        [Test]
        public void A_place_that_is_no_number_counts_as_lost()
        {
            Walker walker = In(GamePhase.Hunting);
            Vec3 place = walker.At;
            walker.At = new Vec3(float.NaN, 1.4f, 0);
            walker.Stand(1);
            Assert.IsFalse(walker.Game.ShowsCreatures);

            walker.At = place;
            walker.Stand(1);
            Assert.AreEqual(GamePhase.Hunting, walker.Game.Phase);
        }

        [Test]
        public void Finds_are_kept_and_only_the_others_hide_again([Values] bool twice)
        {
            Walker walker = In(GamePhase.Hunting);
            Assert.AreEqual(4, walker.Game.Total);
            List<HiddenCreature> before = walker.Game.Round.Creatures.ToList();
            walker.Find(before[0]);
            for (int i = 0; i < (twice ? 2 : 1); i++)
            {
                walker.Jump(0, 0.6f);
                walker.Stand(Frame);
                Assert.AreEqual(1, walker.Game.Found);
                Assert.AreEqual(4, walker.Game.Total);
                walker.Jump(0, -0.6f);
                walker.Game.AgreeToScan();
                walker.ScanRoom();
                walker.Game.FinishScan();
                Assert.IsNull(walker.Game.Round, "a grown-up has to approve again");
                walker.Game.ScanNow();
                walker.ScanRoom();
                walker.Approve();
                Assert.AreEqual(1, walker.Game.Found);
                Assert.AreEqual(4, walker.Game.Total);
            }

            CollectionAssert.AreEquivalent(before.Skip(1).Select(c => c.Species), walker.Game.Round.Creatures.Select(c => c.Species));
            foreach (HiddenCreature creature in walker.Game.Round.Creatures)
                walker.Find(creature);
            Assert.AreEqual(GamePhase.Party, walker.Game.Phase);
            Assert.AreEqual(4, walker.Game.Found);

            walker.Stand(1);
            walker.Game.PlayAgain();
            Assert.AreEqual(0, walker.Game.Found, "the next round is a whole new one");
            Assert.AreEqual(4, walker.Game.Total);
        }

        [Test]
        public void One_creature_left_can_be_hidden_again([Values] Level level)
        {
            var walker = new Walker();
            walker.Game.SetLevel(level);
            walker.GoTo(GamePhase.Hunting);
            HiddenCreature last = walker.Game.Round.Creatures[3];
            foreach (HiddenCreature creature in walker.Game.Round.Creatures.Take(3))
                walker.Find(creature);
            walker.Stand(3, tracking: false);
            walker.Game.AgreeToScan();
            walker.ScanRoom();
            walker.Approve();

            Assert.AreEqual(last.Species, walker.Game.Round.Creatures.Single().Species);
            Assert.AreEqual((3, 4), (walker.Game.Found, walker.Game.Total));
        }

        [Test]
        public void Stopping_gives_up_the_finds()
        {
            Walker walker = In(GamePhase.Hunting);
            walker.Find(walker.Game.Round.Creatures[0]);
            walker.Game.ScanNow();
            walker.Game.GoToStart();
            Assert.AreEqual(0, walker.Game.Total);

            walker.Game.ScanNow();
            walker.ScanRoom();
            walker.Approve();
            Assert.AreEqual(4, walker.Game.Round.Creatures.Count);
            Assert.AreEqual(0, walker.Game.Found);
        }

        [Test]
        public void The_game_says_when_the_floor_is_in_doubt()
        {
            var surfaces = new[]
            {
                RoomModelTests.Flat("bed", SurfaceKind.Floor, 0, 0, 0, 3, 3), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, -0.45f, 2, 3, 1),
            };
            var game = new HuntGame(Species.All, 1);
            game.ScanNow();
            for (double now = 0; now < 6; now += Frame)
                game.Tick(now, new SeekerLook(new Vec3(0, 1.4f, (float)Math.Min(1.3, now / 2)), Ahead, true), surfaces);

            Assert.IsTrue(game.IsFloorInDoubt);
            Assert.IsFalse(game.CanFinishScan);
        }
    }
}
