using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>The help a child gets during a hunt, and that all its clocks stand still when nobody hunts.</summary>
    public class HuntGameHintTests
    {
        const double Frame = 0.05;

        // A child with an iPad in the living room, moved by the test.
        sealed class Child
        {
            public readonly HuntGame Game = new HuntGame(Species.InHunt, 4);
            public readonly PracticeRoom Room = PracticeRooms.LivingRoom();
            public readonly List<(double at, CueKind kind)> Cues = new List<(double, CueKind)>();
            public double Now;
            public Vec3 At;

            public Child(Level level)
            {
                At = Room.Walk[0];
                Game.SetLevel(level);
                Game.StartScan();
                Scan();
                Approve();
                Cues.Clear();
                Now = 0.001 * Math.Round(Now * 1000);
            }

            public void Scan()
            {
                Stand(1);
                foreach (Vec3 step in Room.Walk)
                    GoTo(step);
                Stand(1);
            }

            public void Approve()
            {
                Game.FinishScan();
                Game.AnswerSum(Game.Sum.Product);
                Game.HoldApprove(true);
                Stand(2.05);
                Game.HoldApprove(false);
                Assert.AreEqual(GamePhase.Hunting, Game.Phase);
            }

            public void Tick(bool tracking = true)
            {
                Now += Frame;
                Game.Tick(Now, new SeekerLook(At, new Vec3(0, 1, 0.2f), tracking), Room.Surfaces);
                while (Game.TryTakeCue(out Cue cue))
                    Cues.Add((Now, cue.Kind));
            }

            public void Stand(double seconds, bool tracking = true)
            {
                for (int i = (int)Math.Round(seconds / Frame); i > 0; i--)
                    Tick(tracking);
            }

            public void GoTo(Vec3 to)
            {
                const float step = (float)Frame;
                for (to = new Vec3(to.X, At.Y, to.Z); Flat.Distance(At, to) > step; Tick())
                    At = SafeWayBetween(At, to, step / Flat.Distance(At, to));
                At = to;
                Tick();
            }

            static Vec3 SafeWayBetween(Vec3 a, Vec3 b, float part) => new Vec3(a.X + (b.X - a.X) * part, a.Y, a.Z + (b.Z - a.Z) * part);

            public IEnumerable<double> When(CueKind kind) => Cues.Where(cue => cue.kind == kind).Select(cue => cue.at);
        }

        [Test]
        public void Standing_still_on_Easy_brings_the_arrow_after_20_seconds_and_then_beats()
        {
            var child = new Child(Level.Easy);
            double from = child.Now;
            child.Stand(19.8);
            Assert.IsEmpty(child.Cues);
            Assert.IsFalse(child.Game.CurrentHints.ShowArrow);
            child.Stand(10);

            Assert.AreEqual(20, child.When(CueKind.ArrowShown).Single() - from, 0.15, "told once");
            Assert.IsTrue(child.Game.CurrentHints.ShowArrow);
            Assert.GreaterOrEqual(child.When(CueKind.Beat).Count(), 5);
            Assert.GreaterOrEqual(child.When(CueKind.Beat).Min(), child.When(CueKind.ArrowShown).Single());
        }

        [Test]
        public void Going_along_the_arrow_brings_the_beats_closer_together()
        {
            var child = new Child(Level.Easy);
            child.Stand(21);
            child.Cues.Clear();
            Vec3 creature = child.Game.Round.Creatures.First(c => c.Id == child.Game.CurrentHints.TargetId).Pose.Position;
            for (int i = 0; i < 400 && Flat.Distance(child.At, creature) > 0.6f; i++)
            {
                double angle = child.Game.CurrentHints.ArrowDegrees * Math.PI / 180;
                child.At = new Vec3(child.At.X + 0.02f * (float)Math.Sin(angle), child.At.Y, child.At.Z + 0.02f * (float)Math.Cos(angle));
                child.Tick();
            }

            Assert.IsTrue(child.Game.CurrentHints.IsHere);
            double[] beats = child.When(CueKind.Beat).ToArray();
            Assert.Greater(beats.Length, 3);
            for (int i = 2; i < beats.Length; i++)
                Assert.LessOrEqual(beats[i] - beats[i - 1], beats[i - 1] - beats[i - 2] + Frame + 0.001);
            Assert.Less(beats[beats.Length - 1] - beats[beats.Length - 2], beats[1] - beats[0]);
        }

        [Test]
        public void Hard_changed_to_Easy_after_30_seconds_brings_the_arrow_in_the_same_tick()
        {
            var child = new Child(Level.Hard);
            child.Stand(30);
            Assert.IsEmpty(child.When(CueKind.ArrowShown));
            child.Game.SetLevel(Level.Easy);
            child.Tick();

            Assert.AreEqual(child.Now, child.When(CueKind.ArrowShown).Single());
        }

        [Test]
        public void A_find_hides_the_arrow_and_it_is_told_again_the_next_time()
        {
            var child = new Child(Level.Easy);
            child.Stand(21);
            HiddenCreature nearest = child.Game.Round.Creatures.First(c => c.Id == child.Game.CurrentHints.TargetId);
            child.GoTo(nearest.Pose.Position);
            child.Game.Tap(nearest.Id);
            child.Stand(1);
            Assert.IsFalse(child.Game.CurrentHints.ShowArrow);
            child.Stand(20);
            Assert.AreEqual(2, child.When(CueKind.ArrowShown).Count());
        }

        [Test]
        public void There_is_no_help_when_nobody_hunts()
        {
            var child = new Child(Level.Easy);
            child.Stand(25);
            child.Game.GoToStart();
            Assert.IsFalse(child.Game.CurrentHints.ShowArrow, "at once");
            child.Cues.Clear();
            Walk(child, 100);
            Assert.IsFalse(child.Cues.Any(IsHelp), "at the start");

            child.Game.PlayAgain();
            foreach (HiddenCreature creature in child.Game.Round.Creatures)
            {
                child.GoTo(creature.Pose.Position);
                child.Game.Tap(creature.Id);
            }
            Assert.AreEqual(GamePhase.Party, child.Game.Phase);
            child.Cues.Clear();
            Walk(child, 100);
            Assert.IsFalse(child.Cues.Any(IsHelp), "at the party");
        }

        static bool IsHelp((double at, CueKind kind) cue) => cue.kind == CueKind.Beat || cue.kind == CueKind.LookUp || cue.kind == CueKind.ArrowShown;

        static void Walk(Child child, double seconds)
        {
            for (double end = child.Now + seconds; child.Now < end;)
                foreach (Vec3 step in child.Room.Walk)
                    child.GoTo(step);
        }

        [Test]
        public void A_walking_child_is_told_to_look_up_every_45_seconds_of_hunting()
        {
            var child = new Child(Level.Hard);
            double from = child.Now;
            Walk(child, 100);
            Assert.AreEqual(2, child.When(CueKind.LookUp).Count());
            Assert.AreEqual(45, child.When(CueKind.LookUp).First() - from, 1);
        }

        [Test]
        public void Time_without_tracking_counts_for_no_hint_and_no_reminder()
        {
            var child = new Child(Level.Easy);
            for (int i = 0; i < 10; i++)
            {
                child.Stand(1);
                child.Stand(2, tracking: false);
                Assert.IsNull(child.Game.CurrentHints.TargetId);
            }
            Assert.IsEmpty(child.When(CueKind.ArrowShown));
            child.Stand(9.5);
            Assert.IsEmpty(child.When(CueKind.ArrowShown));
            child.Stand(1);
            Assert.AreEqual(1, child.When(CueKind.ArrowShown).Count());
        }

        [Test]
        public void A_robot_that_only_follows_the_hints_finishes_every_playable_room([Values] Level level, [Values] RoundSize size)
        {
            const double frame = 0.05;
            foreach (PracticeRoom room in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                var game = new HuntGame(Species.InHunt, 6);
                game.SetLevel(level);
                game.SetSize(size);
                var robot = new RobotPlayer(game, room, followsHints: true);
                for (double now = 0; now < 1500 && game.Phase != GamePhase.Party; now += frame)
                {
                    robot.Tick(now);
                    game.Tick(now, robot.Look, room.Surfaces);
                    if (game.Phase != GamePhase.Hunting)
                        continue;
                    Vec3 at = robot.Look.Position;
                    Assert.IsFalse(room.Surfaces.Any(s => s.IsUp && s.Center.Y > 0.1f && s.Covers(at)), room.Name + ": led through furniture");
                    Assert.IsTrue(room.Surfaces.Any(s => s.Id == "floor" && s.Covers(at)), room.Name + ": led off the floor");
                }
                Assert.AreEqual(GamePhase.Party, game.Phase, room.Name);
            }
        }
    }
}
