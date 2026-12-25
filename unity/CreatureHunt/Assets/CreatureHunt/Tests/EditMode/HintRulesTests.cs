using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HintRulesTests
    {
        const float IpadHeight = 1.4f;

        static RoomSurface Level(string id, SurfaceKind kind, float x, float y, float z, float width, float depth) =>
            new RoomSurface(id, kind, new Vec3(x, y, z), new Vec3(0, 1, 0), new[]
            {
                new Vec3(x - width / 2, y, z - depth / 2), new Vec3(x - width / 2, y, z + depth / 2),
                new Vec3(x + width / 2, y, z + depth / 2), new Vec3(x + width / 2, y, z - depth / 2),
            });

        // A floor 20 m long and 20 m wide, walked from one end to the other along its middle.
        static RoomModel Hall(params RoomSurface[] more) => Walked(new[] { 0f }, more);

        static RoomModel Walked(IEnumerable<float> lanes, params RoomSurface[] more)
        {
            var safe = new SafeArea();
            foreach (float x in lanes)
                for (float z = -9; z <= 9; z += 0.25f)
                    safe.AddStep(new Vec3(x, IpadHeight, z), isWatched: true);
            return new RoomModel(more.Append(Level("floor", SurfaceKind.Floor, 0, 0, 0, 20, 20)).ToList(), safe);
        }

        // Someone walked up and down until all of it was near the walk, so every way is a straight one.
        static readonly RoomModel PlainHall = Walked(new[] { -6f, -4.5f, -3, -1.5f, 0, 1.5f, 3, 4.5f, 6 });

        static RoomSurface Gate(float z, float fromX, float toX) => new RoomSurface("gate", SurfaceKind.Other, new Vec3((fromX + toX) / 2, 0.4f, z),
            new Vec3(0, 0, -1), new[] { new Vec3(fromX, 0, z), new Vec3(fromX, 0.8f, z), new Vec3(toX, 0.8f, z), new Vec3(toX, 0, z) });

        static HuntRound Round(params (float x, float z)[] places) => new HuntRound(places.Select((place, i) =>
            new HiddenCreature(i + 1, "cat", new PoseData(new Vec3(place.x, 0, place.z), 0, 0, 0, 1), Band.Open, PropKind.None, false, 1)).ToList());

        static SeekerLook At(float x, float z) => new SeekerLook(new Vec3(x, IpadHeight, z), new Vec3(0, 0, 1), true);

        static SeekerLook Facing(float x, float y, float z) => new SeekerLook(new Vec3(0, IpadHeight, 0), new Vec3(x, y, z), true);

        static Hints After(double seconds, Level level, SeekerLook look, HuntRound round, RoomModel room = null, System.Func<HiddenCreature, bool> isInView = null)
        {
            var rules = new HintRules();
            rules.Tick(0, level, look, round, room ?? PlainHall, isInView);
            return rules.Tick(seconds, level, look, round, room ?? PlainHall, isInView);
        }

        [TestCase(Core.Level.Easy, 2.9f, true)]
        [TestCase(Core.Level.Easy, 3.1f, false)]
        [TestCase(Core.Level.Medium, 1.9f, true)]
        [TestCase(Core.Level.Medium, 2.1f, false)]
        [TestCase(Core.Level.Hard, 0.9f, true)]
        [TestCase(Core.Level.Hard, 1.1f, false)]
        public void Footprints_appear_at_the_levels_distance(Level level, float meters, bool shown)
        {
            Assert.AreEqual(shown ? 5 : 0, After(0, level, At(0, 0), Round((0, meters))).Footprints.Count);
        }

        [Test]
        public void Footprints_go_on_the_floor_from_just_ahead_to_the_creature()
        {
            IReadOnlyList<Vec3> prints = After(0, Core.Level.Easy, At(0, 0), Round((0, 2.6f))).Footprints;

            CollectionAssert.AreEqual(new[] { 0.6f, 1.1f, 1.6f, 2.1f, 2.6f }, prints.Select(p => p.Z), new Near());
            Assert.IsTrue(prints.All(p => p.Y == 0 && p.X == 0));
        }

        [Test]
        public void Footprints_stay_where_they_are_until_the_child_really_moves()
        {
            var rules = new HintRules();
            HuntRound round = Round((0, 2.6f));
            IReadOnlyList<Vec3> first = rules.Tick(0, Core.Level.Easy, At(0, 0), round, PlainHall).Footprints;

            Assert.AreSame(first, rules.Tick(0.1, Core.Level.Easy, At(0, 0.2f), round, PlainHall).Footprints);
            Assert.AreEqual(0.9f, rules.Tick(0.2, Core.Level.Easy, At(0, 0.3f), round, PlainHall).Footprints[0].Z, 0.001f);
        }

        [Test]
        public void Right_beside_the_creature_no_footprint_leads_away_from_it()
        {
            Assert.AreEqual(0, After(0, Core.Level.Easy, At(0, 0), Round((0, 0.5f))).Footprints.Count);
        }

        [Test]
        public void Footprints_go_round_a_table_and_not_under_it()
        {
            RoomModel room = Hall(Level("table", SurfaceKind.Table, 0, 0.7f, 1.6f, 0.6f, 0.3f));
            Hints hints = After(20, Core.Level.Easy, At(0, 0), Round((0, 2.5f)), room);

            Assert.AreEqual(5, hints.Footprints.Count);
            Assert.IsTrue(hints.Footprints.All(p => Flat.DistanceTo(room.Raised[0], p) >= 0.1f), "a child has a body too");
            Assert.IsTrue(hints.ShowArrow);
            Assert.That(System.Math.Abs(hints.ArrowDegrees), Is.InRange(10, 40), "it points past the table's corner");
        }

        [Test]
        public void Without_a_safe_way_there_is_no_help_at_all_not_even_the_sound()
        {
            // The first is further than 1 m from the walk, the second behind a gate across all the ground that was walked. A beat
            // that quickens would lead the child straight to that gate.
            foreach ((RoomModel room, HuntRound round) in new[] { (Hall(), Round((1.8f, 0))), (Hall(Gate(1.3f, -3, 3)), Round((0, 2.6f))) })
                foreach (float z in new[] { 0, 0.5f, 1, 1.2f })
                {
                    Hints hints = After(200, Core.Level.Easy, At(0, z), round, room);
                    Assert.IsNull(hints.TargetId);
                    Assert.IsFalse(hints.ShowArrow || hints.ShowRing || hints.IsHere);
                    Assert.AreEqual(0, hints.Footprints.Count);
                    Assert.AreEqual(0, hints.BeatSeconds);
                }
        }

        [Test]
        public void A_creature_behind_the_corner_of_a_table_is_not_here_and_keeps_its_arrow()
        {
            // 1 m away in a straight line, which goes over the table.
            RoomModel room = Hall(Level("table", SurfaceKind.Table, 0.35f, 0.7f, 0.5f, 0.6f, 0.4f));
            Hints hints = After(20, Core.Level.Easy, At(0.1f, 0), Round((0.1f, 1.25f)), room, _ => true);
            Assert.IsFalse(hints.IsHere);
            Assert.IsFalse(hints.ShowRing, "the ring would draw the child into the table");
            Assert.IsTrue(hints.ShowArrow);
        }

        [Test]
        public void Near_the_creature_the_ring_takes_the_place_of_the_arrow_only_while_the_child_sees_it()
        {
            HuntRound round = Round((0, 1.2f));
            Hints seen = After(20, Core.Level.Easy, At(0, 0), round, null, _ => true), unseen = After(20, Core.Level.Easy, At(0, 0), round, null, _ => false);
            Assert.IsTrue(seen.ShowRing && !seen.ShowArrow);
            Assert.IsTrue(!unseen.ShowRing && unseen.ShowArrow);
            Hints early = After(19, Core.Level.Easy, At(0, 0), round, null, _ => true), far = After(20, Core.Level.Easy, At(0, 0), Round((0, 1.6f)), null, _ => true);
            Assert.IsFalse(early.ShowRing || early.ShowArrow);
            Assert.IsTrue(!far.ShowRing && far.ShowArrow);
        }

        [Test]
        public void The_arrow_leads_at_once_to_a_creature_the_child_asked_for_until_the_next_find()
        {
            RoomModel gate = Hall(Gate(1.3f, -3, 0.2f));
            HuntRound round = Round((0, 2.75f), (0, -1), (0, -4));
            var rules = new HintRules();
            Hints Tick(double now) => rules.Tick(now, Core.Level.Hard, At(0, 0), round, gate);
            Assert.AreEqual(2, Tick(0).TargetId);

            Assert.IsTrue(rules.LeadTo(1, At(0, 0).Position));
            Assert.AreEqual(1, Tick(1).TargetId);
            Assert.IsTrue(Tick(1.1).ShowArrow);
            Assert.That(Tick(1.2).ArrowDegrees, Is.InRange(10, 60), "round the end of the gate");

            round.TryCatch(0, 1, 2);
            Assert.AreEqual(2, Tick(2).TargetId);
            Assert.IsFalse(Tick(2.1).ShowArrow, "everybody waits again");
        }

        [Test]
        public void Without_a_way_asking_for_a_creature_brings_no_arrow()
        {
            RoomModel gate = Hall(Gate(1.3f, -3, 3));
            HuntRound round = Round((0, 2.75f), (0, -1));
            var rules = new HintRules();
            rules.Tick(0, Core.Level.Easy, At(0, 0), round, gate);
            Assert.IsFalse(rules.LeadTo(1, At(0, 0).Position));
            Assert.IsFalse(rules.Tick(1, Core.Level.Easy, At(0, 0), round, gate).ShowArrow);
        }

        [Test]
        public void No_footprint_is_drawn_over_a_hole_in_the_floor()
        {
            // The scan left out a strip narrower than 0.2 m. The way goes over it, as the floor surely goes on there.
            var safe = new SafeArea();
            for (float z = -4; z <= 4; z += 0.25f)
                safe.AddStep(new Vec3(0, IpadHeight, z), isWatched: true);
            var room = new RoomModel(new[] { Level("one", SurfaceKind.Floor, 0, 0, -1.95f, 6, 6), Level("two", SurfaceKind.Floor, 0, 0, 4.2f, 6, 6) }, safe);
            int seen = 0, left = 0;
            for (float z = -0.8f; z < 0.6f; z += 0.05f)
            {
                IReadOnlyList<Vec3> prints = After(0, Core.Level.Easy, At(0, z), Round((0, 2)), room).Footprints;
                seen += prints.Count;
                left += 5 - prints.Count;
                Assert.IsTrue(prints.All(print => room.Floors.Any(floor => floor.Covers(print))));
            }
            Assert.Greater(seen, 0);
            Assert.Greater(left, 0, "some would lie in the hole");
        }

        [Test]
        public void The_way_goes_round_a_gate_and_a_drop()
        {
            RoomModel gate = Hall(Gate(1.3f, -3, 0.2f));
            Hints round = After(20, Core.Level.Easy, At(0, 0), Round((0, 2.75f)), gate);
            Assert.That(round.ArrowDegrees, Is.InRange(10, 45));
            Assert.IsTrue(round.Footprints.All(p => Flat.DistanceTo(gate.Uprights[0], p) >= 0.1f));

            RoomModel pit = Hall(Level("pit", SurfaceKind.Other, 1.5f, -1, 1.6f, 0.4f, 0.4f));
            Assert.IsNotNull(pit.FloorY);
            Hints past = After(20, Core.Level.Easy, At(0.9f, 0), Round((0.875f, 2.875f)), pit);
            Assert.GreaterOrEqual(past.Footprints.Count, 4);
            Assert.IsTrue(past.Footprints.All(p => Flat.DistanceTo(pit.Lower[0], p) >= 0.499f));
            Assert.Less(past.ArrowDegrees, 0, "away from the pit");
        }

        [Test]
        public void The_creature_with_the_shortest_way_comes_first_and_not_the_one_behind_the_gate()
        {
            RoomModel room = Hall(Gate(1f, -3, 3));
            Assert.AreEqual(2, After(0, Core.Level.Easy, At(0, 0), Round((0, 1.5f), (0, -3)), room).TargetId);
        }

        [Test]
        public void Within_a_meter_and_a_half_of_the_creature_it_is_here()
        {
            Assert.IsFalse(After(20, Core.Level.Easy, At(0, 0), Round((0, 1.55f))).IsHere);
            Assert.IsTrue(After(20, Core.Level.Easy, At(0, 0), Round((0, 1.45f))).IsHere);
        }

        [Test]
        public void Every_footprint_in_the_practice_rooms_is_safe()
        {
            foreach (PracticeRoom practice in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                var safe = new SafeArea();
                foreach (Vec3 step in practice.Walk)
                    safe.AddStep(step, isWatched: true);
                var room = new RoomModel(practice.Surfaces, safe);
                HuntPlan plan = HuntMaker.Make(room, Core.Level.Easy, 2, practice.Walk[0], Species.All, 3, new List<Vec3>());
                var round = new HuntRound(plan.Creatures);
                int seen = 0;
                foreach (Vec3 step in practice.Walk)
                    foreach (Vec3 print in After(0, Core.Level.Easy, new SeekerLook(step, new Vec3(0, 0, 1), true), round, room).Footprints)
                    {
                        seen++;
                        Assert.IsTrue(safe.Contains(print) && room.Lower.All(drop => Flat.DistanceTo(drop, print) >= 0.499f), practice.Name);
                        Assert.IsFalse(room.Raised.Any(surface => surface.Covers(print)), practice.Name);
                    }
                Assert.Greater(seen, 0, practice.Name);
            }
        }

        [TestCase(Core.Level.Easy, 20)]
        [TestCase(Core.Level.Medium, 60)]
        [TestCase(Core.Level.Hard, 120)]
        public void The_arrow_waits_for_the_level(Level level, double seconds)
        {
            Assert.IsFalse(After(seconds - 0.1, level, At(0, 0), Round((0, 5))).ShowArrow);
            Assert.IsTrue(After(seconds, level, At(0, 0), Round((0, 5))).ShowArrow);
        }

        [Test]
        public void The_arrow_waits_for_the_level_then_hides_after_a_find()
        {
            var rules = new HintRules();
            HuntRound round = Round((0, 5), (0, -5));
            bool Shows(double now) => rules.Tick(now, Core.Level.Easy, At(0, 0), round, PlainHall).ShowArrow;

            Assert.IsFalse(Shows(0));
            Assert.IsFalse(Shows(19.9));
            Assert.IsTrue(Shows(20));
            round.TryCatch(0, 1, 25);
            Assert.IsFalse(Shows(25));
            Assert.IsFalse(Shows(44.9));
            Assert.IsTrue(Shows(45));
        }

        [Test]
        public void A_new_round_and_a_restart_start_the_wait_again()
        {
            var rules = new HintRules();
            bool Shows(double now, HuntRound round) => rules.Tick(now, Core.Level.Easy, At(0, 0), round, PlainHall).ShowArrow;
            HuntRound first = Round((0, 5)), second = Round((0, 5));

            Shows(0, first);
            Assert.IsTrue(Shows(30, first));
            Assert.IsFalse(Shows(31, second));
            Assert.IsTrue(Shows(51, second));
            rules.Restart(52);
            Assert.IsFalse(Shows(71.9, second));
            Assert.IsTrue(Shows(72, second));
        }

        [Test]
        public void Going_from_Hard_to_Easy_after_30_seconds_shows_the_arrow_at_once()
        {
            var rules = new HintRules();
            HuntRound round = Round((0, 5));
            rules.Tick(0, Core.Level.Hard, At(0, 0), round, PlainHall);
            Assert.IsFalse(rules.Tick(30, Core.Level.Hard, At(0, 0), round, PlainHall).ShowArrow);
            Assert.IsTrue(rules.Tick(30.03, Core.Level.Easy, At(0, 0), round, PlainHall).ShowArrow);
        }

        [TestCase(0f, 5f, 0f)]
        [TestCase(5f, 0f, 90f)]
        [TestCase(-5f, 0f, -90f)]
        [TestCase(4f, -4f, 135f)]
        public void The_arrow_points_right_for_a_creature_on_the_right(float x, float z, float degrees)
        {
            Assert.AreEqual(degrees, After(20, Core.Level.Easy, At(0, 0), Round((x, z))).ArrowDegrees, 1f);
        }

        [Test]
        public void The_arrow_goes_by_where_the_child_faces_also_with_the_iPad_tilted_down()
        {
            // Facing right, with a creature straight ahead in the room: it is on the left.
            Assert.AreEqual(-90f, After(20, Core.Level.Easy, Facing(0.5f, -0.86f, 0), Round((0, 5))).ArrowDegrees, 1f);
            // Turning past the back goes the short way round.
            Assert.AreEqual(20f, After(20, Core.Level.Easy, Facing(-0.1736f, 0, -0.9848f), Round((-2.5f, -4.33f))).ArrowDegrees, 1f);
        }

        [Test]
        public void With_the_iPad_flat_the_arrow_keeps_the_last_known_way()
        {
            var rules = new HintRules();
            HuntRound round = Round((0, 5));
            rules.Tick(0, Core.Level.Easy, Facing(1, 0, 0), round, PlainHall);
            Assert.AreEqual(-90f, rules.Tick(20, Core.Level.Easy, Facing(-0.01f, -1, 0.02f), round, PlainHall).ArrowDegrees, 1f);
        }

        [Test]
        public void The_beat_quickens_as_the_child_gets_closer()
        {
            double Beat(float meters) => After(20, Core.Level.Easy, At(0, 0), Round((0, meters))).BeatSeconds;

            Assert.AreEqual(1.6, Beat(6), 0.001);
            Assert.AreEqual(1.6, Beat(8), 0.001);
            Assert.AreEqual((1.6 + 0.25) / 2, Beat(3.25f), 0.001, "evenly");
            Assert.AreEqual(0.25, Beat(0.5f), 0.001);
            Assert.AreEqual(0.25, Beat(0.1f), 0.001);
            for (float meters = 0.6f; meters < 6; meters += 0.1f)
                Assert.Less(Beat(meters - 0.1f), Beat(meters));
        }

        [Test]
        public void There_is_no_beat_without_the_arrow() => Assert.AreEqual(0, After(19, Core.Level.Easy, At(0, 0), Round((0, 5))).BeatSeconds);

        [Test]
        public void The_target_is_the_nearest_creature_not_yet_found()
        {
            HuntRound round = Round((0, 4), (0, -2), (0, 3));
            Assert.AreEqual(2, After(0, Core.Level.Easy, At(0, 0), round).TargetId);
            round.TryCatch(0, 2, 0);
            Assert.AreEqual(3, After(0, Core.Level.Easy, At(0, 0), round).TargetId);
        }

        [Test]
        public void The_target_does_not_flicker_between_two_equal_creatures()
        {
            var rules = new HintRules();
            HuntRound round = Round((0, 3), (0, -3));
            int? Target(float z) => rules.Tick(0, Core.Level.Easy, At(0, z), round, PlainHall).TargetId;

            Assert.AreEqual(1, Target(0.05f));
            Assert.AreEqual(1, Target(-0.05f));
            Assert.AreEqual(1, Target(-0.24f), "the other is only 0.48 m nearer");
            Assert.AreEqual(2, Target(-0.26f));
            Assert.AreEqual(2, Target(0.24f));
            Assert.AreEqual(1, Target(0.26f));
        }

        [Test]
        public void There_are_no_hints_when_all_are_found_or_the_iPad_is_lost()
        {
            HuntRound round = Round((0, 1));
            var lost = new SeekerLook(new Vec3(0, IpadHeight, 0), new Vec3(0, 0, 1), false);
            foreach (Hints none in new[] { After(200, Core.Level.Easy, lost, round), After(200, Core.Level.Easy, At(0, 0), Round()) })
            {
                Assert.IsNull(none.TargetId);
                Assert.IsFalse(none.ShowArrow);
                Assert.AreEqual(0, none.Footprints.Count);
                Assert.AreEqual(0, none.BeatSeconds);
            }
        }

        sealed class Near : System.Collections.IComparer
        {
            public int Compare(object a, object b) => System.Math.Abs((float)a - (float)b) < 0.001f ? 0 : 1;
        }
    }
}
