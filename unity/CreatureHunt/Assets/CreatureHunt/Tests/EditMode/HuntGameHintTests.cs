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
        const double Frame = Child.Frame;

        [Test]
        public void Standing_still_on_Easy_brings_the_arrow_after_20_seconds_and_then_beats()
        {
            var child = Child.Hunting(Level.Easy);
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
            var child = Child.Hunting(Level.Easy);
            child.Stand(21);
            child.Cues.Clear();
            Vec3 creature = child.Game.Round.Creatures.First(c => c.Id == child.Game.CurrentHints.TargetId).Pose.Position;
            for (int i = 0; i < 400 && Flat.Distance(child.At, creature) > 0.6f; i++)
            {
                double angle = child.Game.CurrentHints.ArrowDegrees * Math.PI / 180;
                child.At = new Vec3(child.At.X + 0.02f * (float)Math.Sin(angle), child.At.Y, child.At.Z + 0.02f * (float)Math.Cos(angle));
                child.Tick();
            }

            Assert.LessOrEqual(Flat.Distance(child.At, creature), 0.6f);
            double[] beats = child.When(CueKind.Beat).ToArray();
            Assert.Greater(beats.Length, 3);
            for (int i = 2; i < beats.Length; i++)
                Assert.LessOrEqual(beats[i] - beats[i - 1], beats[i - 1] - beats[i - 2] + Frame + 0.001);
            Assert.Less(beats[beats.Length - 1] - beats[beats.Length - 2], beats[1] - beats[0]);
        }

        [Test]
        public void Hard_changed_to_Easy_after_30_seconds_brings_the_arrow_in_the_same_tick()
        {
            var child = Child.Hunting(Level.Hard);
            child.Stand(30);
            Assert.IsEmpty(child.When(CueKind.ArrowShown));
            child.Game.SetLevel(Level.Easy);
            child.Tick();

            Assert.AreEqual(child.Now, child.When(CueKind.ArrowShown).Single());
        }

        [Test]
        public void A_find_hides_the_arrow_and_it_is_told_again_the_next_time()
        {
            var child = Child.Hunting(Level.Easy);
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
        public void Go_closer_is_said_only_when_the_child_can_walk_straight_there()
        {
            int straight = 0, round = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var child = new Child(seed: seed);
                child.Game.SetLevel(Level.Hard);
                child.Game.SetSize(RoundSize.Long);
                child.Game.StartScan();
                child.Scan();
                child.Approve();
                foreach (Vec3 stand in child.Room.Walk.Where((_, i) => i % 9 == 0))
                {
                    child.GoTo(stand);
                    foreach (HiddenCreature creature in child.Game.Round.Creatures)
                    {
                        if (creature.IsFound || Flat.Distance(child.At, creature.Pose.Position) <= CatchRules.TapMeters)
                            continue;
                        child.Cues.Clear();
                        child.Game.Tap(creature.Id);
                        child.Tick();
                        // Its own look at the room: a child is 0.2 m wide on either side.
                        bool isBlocked = child.Room.Surfaces.Any(thing => thing.Center.Y > 0.1f && thing.IsUp && NearestTo(thing, child.At, creature.Pose.Position) < 0.15f);
                        bool isTold = child.When(CueKind.TooFar).Any();
                        Assert.IsFalse(isBlocked && isTold, $"seed {seed} from {child.At.X}, {child.At.Z} to {creature.Pose.Position.X}, {creature.Pose.Position.Z}");
                        Assert.AreNotEqual(isTold, child.When(CueKind.NotStraight).Any());
                        if (!isTold)
                        {
                            round++;
                            Assert.IsTrue(child.Game.CurrentHints.ShowArrow, "at once, also on Hard");
                            Assert.AreEqual(creature.Id, child.Game.CurrentHints.TargetId);
                        }
                        else
                        {
                            straight++;
                        }
                    }
                }
            }
            Assert.Greater(straight, 10);
            Assert.Greater(round, 10);
        }

        static float NearestTo(RoomSurface thing, Vec3 from, Vec3 to) =>
            Enumerable.Range(0, 101).Min(i => Flat.DistanceTo(thing, new Vec3(from.X + (to.X - from.X) * i / 100, 0, from.Z + (to.Z - from.Z) * i / 100)));

        [Test]
        public void The_ring_and_the_arrow_are_told_apart_and_only_when_they_are_there()
        {
            var child = Child.Hunting(Level.Easy);
            bool isInView = true;
            child.Game.IsInView = _ => isInView;
            // Close to a creature with nothing in between, and with all others farther away.
            child.GoTo(child.Room.Walk.First(step => child.Game.Round.Creatures.Any(near => Flat.Distance(step, near.Pose.Position) < 1.4f
                && child.Room.Surfaces.All(thing => !thing.IsUp || thing.Center.Y < 0.1f || NearestTo(thing, step, near.Pose.Position) > 0.3f)
                && child.Game.Round.Creatures.All(other => other == near || Flat.Distance(step, other.Pose.Position) > Flat.Distance(step, near.Pose.Position) + 0.6f))));
            child.Stand(25);
            Assert.IsTrue(child.Game.CurrentHints.ShowRing);
            Assert.AreEqual(1, child.When(CueKind.RingShown).Count());
            Assert.IsEmpty(child.When(CueKind.ArrowShown), "no arrow is there to follow");

            isInView = false;
            child.Stand(5);
            Assert.IsTrue(child.Game.CurrentHints.ShowArrow);
            Assert.AreEqual(1, child.When(CueKind.ArrowShown).Count(), "now it is there");
            isInView = true;
            child.Stand(5);
            Assert.AreEqual(1, child.When(CueKind.RingShown).Count(), "each only once for each find");
        }

        [Test]
        public void There_is_no_help_when_nobody_hunts()
        {
            var child = Child.Hunting(Level.Easy);
            child.Stand(25);
            child.Game.GoToStart();
            Assert.IsFalse(child.Game.CurrentHints.ShowArrow, "at once");
            child.Cues.Clear();
            Walk(child, 100);
            Assert.IsFalse(child.Cues.Any(IsHelp), "at the start");

            child.Game.PlayAgain();
            child.FindAll();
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
            var child = Child.Hunting(Level.Hard);
            double from = child.Now;
            Walk(child, 100);
            Assert.AreEqual(2, child.When(CueKind.LookUp).Count());
            Assert.AreEqual(45, child.When(CueKind.LookUp).First() - from, 1);
        }

        [Test]
        public void Time_without_tracking_counts_for_no_hint_and_no_reminder()
        {
            var child = Child.Hunting(Level.Easy);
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
