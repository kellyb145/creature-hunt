using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// The ways an independent review got a creature into a dangerous place. Every one of these failed before it was fixed.
    /// The walk is along X at z = 0 unless a test says otherwise, with the iPad 1.4 m up.
    /// </summary>
    public class SafetyReviewTests
    {
        const float Rounding = 0.01f;

        static RoomSurface Level(string id, SurfaceKind kind, float y, float minX, float maxX, float minZ, float maxZ) =>
            RoomModelTests.Flat(id, kind, (minX + maxX) / 2, y, (minZ + maxZ) / 2, maxX - minX, maxZ - minZ);

        // Something upright along X at the given Z, facing the walk.
        static RoomSurface Upright(string id, SurfaceKind kind, float z, float minX, float maxX, float top) =>
            new RoomSurface(id, kind, new Vec3((minX + maxX) / 2, top / 2, z), new Vec3(0, 0, -1), new[]
                { new Vec3(minX, 0, z), new Vec3(minX, top, z), new Vec3(maxX, top, z), new Vec3(maxX, 0, z) });

        static SafeArea Walked(float ipad, params (float x, float z)[] corners)
        {
            var safe = new SafeArea();
            for (int i = 0; i + 1 < corners.Length; i++)
            {
                (float x, float z) a = corners[i], b = corners[i + 1];
                int parts = (int)Math.Ceiling(Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.z - a.z) * (b.z - a.z)) / 0.25);
                for (int part = 0; part <= parts; part++)
                    safe.AddStep(new Vec3(a.x + (b.x - a.x) * part / parts, ipad, a.z + (b.z - a.z) * part / parts));
            }
            return safe;
        }

        static SafeArea WalkedAlongX(float z = 0) => Walked(1.4f, (-1.5f, z), (1.5f, z));

        static IReadOnlyList<Spot> SpotsIn(SafeArea safe, params RoomSurface[] surfaces) =>
            SpotFinder.Find(new RoomModel(surfaces, safe), new Vec3(0, 1.4f, 0));

        static float Z(Spot spot) => spot.Pose.Position.Z;

        // 1. The way to a spot crosses a seen drop.
        [Test]
        public void Nothing_hides_across_a_drop_that_was_seen([Values] bool walkedAtTheEdge)
        {
            // Seen in small pieces, as one big one so near would put the floor itself in doubt.
            float start = walkedAtTheEdge ? 0.06f : 0.15f;
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(0.05f), Level("near", SurfaceKind.Floor, 0, -2, 2, -3, start),
                Level("far", SurfaceKind.Floor, 0, -2, 2, 0.5f, 3.5f), Level("drop 1", SurfaceKind.Other, -0.2f, -2, -1.4f, start, 0.5f),
                Level("drop 2", SurfaceKind.Other, -0.2f, -1.4f, -0.8f, start, 0.5f), Level("drop 3", SurfaceKind.Other, -0.2f, -0.8f, -0.2f, start, 0.5f),
                Level("drop 4", SurfaceKind.Other, -0.2f, -0.2f, 0.4f, start, 0.5f), Level("drop 5", SurfaceKind.Other, -0.2f, 0.4f, 1, start, 0.5f),
                Level("drop 6", SurfaceKind.Other, -0.2f, 1, 1.6f, start, 0.5f), Level("drop 7", SurfaceKind.Other, -0.2f, 1.6f, 2, start, 0.5f));

            Assert.IsNotEmpty(spots);
            Assert.IsFalse(spots.Any(spot => Z(spot) > 0));
        }

        // 2. Places that were never scanned.
        [Test]
        public void Nothing_hides_across_a_gap_that_was_not_seen()
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(-0.1f), Level("near", SurfaceKind.Floor, 0, -2, 2, -3, 0),
                Level("far", SurfaceKind.Floor, 0, -2, 2, 0.3f, 3.6f));

            Assert.IsNotEmpty(spots);
            Assert.IsFalse(spots.Any(spot => Z(spot) > 0));
        }

        [Test]
        public void A_small_hole_in_the_scan_does_not_cut_the_room_in_two()
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(-0.1f), Level("near", SurfaceKind.Floor, 0, -2, 2, -3, 0),
                Level("far", SurfaceKind.Floor, 0, -2, 2, 0.1f, 3.6f));

            Assert.IsTrue(spots.Any(spot => Z(spot) > 0.3f));
        }

        [Test]
        public void Nothing_is_near_an_edge_of_the_floor_that_has_no_wall()
        {
            // Stairs down could begin where the floor ends.
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -2, 2, -0.9f, 0.9f));

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => Math.Abs(Z(spot)) <= 0.4f + Rounding && Math.Abs(spot.Pose.Position.X) <= 1.5f + Rounding));
        }

        [Test]
        public void A_wall_at_the_floors_edge_makes_it_safe_but_a_low_fence_does_not([Values(0.75f, 1.2f, 2.4f)] float height)
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.75f),
                Upright("edge", SurfaceKind.Wall, 0.8f, -3, 3, height));

            Assert.AreEqual(height > 2, spots.Any(spot => Z(spot) > 0.3f));
        }

        [Test]
        public void A_corner_where_two_walls_meet_is_no_open_edge()
        {
            // The walls stand on two edges of the floor.
            var side = new RoomSurface("side", SurfaceKind.Wall, new Vec3(1, 1.2f, 0), new Vec3(-1, 0, 0), new[]
                { new Vec3(1, 0, -3), new Vec3(1, 2.4f, -3), new Vec3(1, 2.4f, 0.75f), new Vec3(1, 0, 0.75f) });
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 1, -3, 0.75f),
                Upright("back", SurfaceKind.Wall, 0.75f, -3, 1, 2.4f), side);

            Assert.IsTrue(spots.Any(spot => Z(spot) > 0.4f && spot.Pose.Position.X > 0.7f));
        }

        [Test]
        public void A_gap_in_the_wall_is_kept_away_from()
        {
            // A doorway from x = -0.5 to 0.5, where the floor ends.
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.75f),
                Upright("left", SurfaceKind.Wall, 0.75f, -3, -0.5f, 2.4f), Upright("right", SurfaceKind.Wall, 0.75f, 0.5f, 3, 2.4f));

            Assert.IsTrue(spots.Any(spot => Z(spot) > 0.3f), "the walls themselves are fine");
            foreach (Spot spot in spots)
            {
                double dx = Math.Max(0, Math.Abs(spot.Pose.Position.X) - 0.5), dz = 0.75 - Z(spot);
                Assert.GreaterOrEqual(Math.Sqrt(dx * dx + dz * dz), 0.5 - Rounding);
            }
        }

        // 3. A bed or a table as the floor.
        [Test]
        public void A_bed_that_was_walked_round_is_not_the_floor(
            [Values(SurfaceKind.Other, SurfaceKind.Floor)] SurfaceKind kind, [Values(1.5f, 1.7f)] float ipad)
        {
            SafeArea safe = Walked(ipad, (-1.1f, -1), (-1.1f, 1.2f), (1.1f, 1.2f), (1.1f, -1));

            Assert.IsEmpty(SpotsIn(safe, Level("bed", kind, 0.45f, -0.8f, 0.8f, -1, 1)));
            Assert.IsEmpty(SpotsIn(safe, Level("bed", kind, 0.45f, -0.8f, 0.8f, -1, 1),
                Level("patch", SurfaceKind.Floor, 0, -2.25f, -1.55f, -1.95f, -1.25f)));
        }

        [Test]
        public void A_bed_the_iPad_was_held_over_is_not_the_floor_when_real_floor_was_seen_below()
        {
            // Two thirds of the walk is over the bed's edge, the rest over a strip of real floor.
            IReadOnlyList<Spot> spots = SpotsIn(Walked(1.6f, (-1.5f, 0), (1.5f, 0)), Level("bed", SurfaceKind.Floor, 0.45f, -0.5f, 3, -0.2f, 2),
                Level("strip", SurfaceKind.Floor, 0, -3, -0.6f, -0.5f, 0.5f));

            Assert.IsFalse(spots.Any(spot => spot.Pose.Position.Y > 0.1f));
        }

        [Test]
        public void A_dining_table_that_was_walked_round_is_not_the_floor()
        {
            Assert.IsEmpty(SpotsIn(Walked(1.75f, (-1, -0.7f), (1, -0.7f), (1, 0.7f)), Level("table", SurfaceKind.Other, 0.74f, -0.8f, 0.8f, -0.5f, 0.5f)));
        }

        // 4 and 7. Labels are not believed until a real iPad has shown that they are right.
        [Test]
        public void A_stove_called_a_table_gets_no_creatures_on_under_or_beside_it()
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3),
                Level("stove", SurfaceKind.Table, 0.9f, -0.3f, 0.3f, 0.5f, 1.1f));

            Assert.IsNotEmpty(spots);
            foreach (Spot spot in spots)
            {
                double dx = Math.Max(0, Math.Abs(spot.Pose.Position.X) - 0.3), dz = Math.Max(0, Math.Abs(Z(spot) - 0.8) - 0.3);
                Assert.GreaterOrEqual(Math.Sqrt(dx * dx + dz * dz), 0.5 - Rounding);
            }
        }

        [Test]
        public void An_oven_front_called_a_wall_gets_no_creatures_on_or_beside_it()
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3),
                Upright("oven", SurfaceKind.Wall, 0.8f, -0.8f, 0.8f, 1.3f));

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => spot.On == SurfaceKind.Floor));
            Assert.IsFalse(spots.Any(spot => Math.Abs(spot.Pose.Position.X) <= 0.8f && Z(spot) > 0.3f + Rounding));
        }

        [Test]
        public void Every_practice_room_uses_only_the_floor()
        {
            foreach (PracticeRoom room in PracticeRooms.All())
                Assert.IsTrue(SpotFinder.Find(RoomModelTests.ModelOf(room), room.Walk[0]).All(spot => spot.On == SurfaceKind.Floor), room.Name);
        }

        // 5. Gates and cupboards.
        [Test]
        public void Anything_upright_blocks_the_way(
            [Values(0.35f, 0.75f, 0.99f, 2f)] float height, [Values] SurfaceKind kind)
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(-0.4f), Level("floor", SurfaceKind.Floor, 0, -2, 2, -2.5f, 2.5f),
                Upright("gate", kind, 0, -2, 2, height));

            Assert.IsNotEmpty(spots);
            Assert.IsFalse(spots.Any(spot => Z(spot) > 0));
        }

        // 6. Wrong places while scanning.
        [Test]
        public void One_wrong_reading_of_almost_a_metre_does_not_join_the_safe_area()
        {
            var safe = new SafeArea();
            foreach (float x in new[] { 0, 0, 0, 0.99f, 0, 0 })
                safe.AddStep(new Vec3(x, 1.4f, 0));

            Assert.IsTrue(safe.Contains(new Vec3(0.9f, 0, 0)));
            Assert.IsFalse(safe.Contains(new Vec3(1.1f, 0, 0)));
        }

        [Test]
        public void A_wrong_first_reading_does_not_join_the_safe_area()
        {
            var safe = new SafeArea();
            safe.AddStep(new Vec3(6, 1.4f, 0));
            for (int i = 0; i < 10; i++)
                safe.AddStep(new Vec3(i * 0.4f, 1.4f, 0));

            Assert.IsFalse(safe.Contains(new Vec3(6, 0, 0)));
            Assert.IsTrue(safe.Contains(new Vec3(2, 0, 0)));
        }

        [Test]
        public void After_a_jump_that_lasts_the_places_from_before_are_forgotten()
        {
            // What was walked before now lies somewhere else in the real room.
            var safe = new SafeArea();
            for (int i = 0; i < 5; i++)
                safe.AddStep(new Vec3(i * 0.3f, 1.4f, 0));
            for (int i = 0; i < 5; i++)
                safe.AddStep(new Vec3(6 + i * 0.3f, 1.4f, 0));

            Assert.IsFalse(safe.Contains(new Vec3(0, 0, 0)));
            Assert.IsTrue(safe.Contains(new Vec3(6, 0, 0)));
        }

        // 8. Small steps down.
        [Test]
        public void A_step_down_of_more_than_ten_centimetres_is_a_drop([Values(0.12f, 0.15f, 0.16f)] float down)
        {
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -2, 2, -3, 1),
                Level("step", SurfaceKind.Floor, -down, -2, 2, 1, 3));

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => Z(spot) <= 0.5f + Rounding));
            Assert.AreEqual(1, new RoomModel(new[] { Level("floor", SurfaceKind.Floor, 0, -2, 2, -3, 1),
                Level("step", SurfaceKind.Floor, -down, -2, 2, 1, 3) }, WalkedAlongX()).Lower.Count);
        }

        [Test]
        public void Two_floors_that_are_each_near_a_third_are_not_level_with_each_other()
        {
            // 0.08 up, 0 and 0.08 down: the first to the last is a step of 0.16.
            var room = new RoomModel(new[] { Level("up", SurfaceKind.Floor, 0.08f, -2, 2, -3, -0.5f), Level("middle", SurfaceKind.Floor, 0, -2, 2, -0.5f, 0.5f),
                Level("down", SurfaceKind.Floor, -0.08f, -2, 2, 0.5f, 3) }, WalkedAlongX());

            CollectionAssert.AreEquivalent(new[] { "up", "middle" }, room.Floors.Select(floor => floor.Id));
            CollectionAssert.AreEquivalent(new[] { "down" }, room.Lower.Select(floor => floor.Id));
        }

        [Test]
        public void Even_a_narrow_drop_that_was_seen_is_not_crossed()
        {
            // Narrower than a hole in the scan may be, but this one is known to be a drop.
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(-0.2f), Level("near", SurfaceKind.Floor, 0, -3, 3, -3, 0),
                Level("far", SurfaceKind.Floor, 0, -3, 3, 0.1f, 3.6f), Level("drop 1", SurfaceKind.Other, -0.4f, -3, -1, 0, 0.1f),
                Level("drop 2", SurfaceKind.Other, -0.4f, -1, 1, 0, 0.1f), Level("drop 3", SurfaceKind.Other, -0.4f, 1, 3, 0, 0.1f));

            Assert.IsNotEmpty(spots);
            Assert.IsFalse(spots.Any(spot => Z(spot) > 0));
        }

        [Test]
        public void The_way_does_not_pass_close_by_a_drop()
        {
            // The place at (0, 0.5) is 0.5 m from the hole, but the way there from (0, -0.5) passes 0.22 m beside it.
            var safe = new SafeArea();
            for (int i = 0; i < 3; i++)
                safe.AddStep(new Vec3(0, 1.4f, -0.5f));
            RoomSurface hole = Level("hole", SurfaceKind.Other, -0.5f, 0.22f, 0.7f, -0.05f, 0.05f);
            IReadOnlyList<Spot> spots = SpotsIn(safe, Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3), hole);

            Assert.IsTrue(spots.Any(spot => Math.Abs(spot.Pose.Position.X + 0.5f) < Rounding && Z(spot) > 0.2f), "farther from it is fine");
            Assert.IsFalse(spots.Any(spot => Math.Abs(spot.Pose.Position.X) < Rounding && Z(spot) > 0.4f));
        }

        [Test]
        public void A_short_wall_does_not_hide_the_edge_behind_it()
        {
            // The floor ends 0.2 m behind a wall that is only 0.2 m wide, so the edge is a few steps round it.
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(-0.5f), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.45f),
                Upright("post", SurfaceKind.Wall, 0.2f, -0.1f, 0.1f, 2.4f));

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => Z(spot) <= -0.05f + Rounding));
        }

        [Test]
        public void A_wall_seen_only_high_up_does_not_make_the_floors_edge_safe()
        {
            // Stairs may go down under it.
            var above = new RoomSurface("above", SurfaceKind.Wall, new Vec3(0, 1.8f, 0.8f), new Vec3(0, 0, -1), new[]
                { new Vec3(-3, 1.2f, 0.8f), new Vec3(-3, 2.4f, 0.8f), new Vec3(3, 2.4f, 0.8f), new Vec3(3, 1.2f, 0.8f) });
            IReadOnlyList<Spot> spots = SpotsIn(WalkedAlongX(), Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.75f), above);

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => Z(spot) <= 0.25f + Rounding));
        }

        [Test]
        public void A_bed_under_a_third_of_the_walk_is_not_the_floor()
        {
            Assert.IsEmpty(SpotsIn(Walked(1.6f, (-1.5f, 0), (1.5f, 0)), Level("bed", SurfaceKind.Floor, 0.45f, 0.5f, 3, -1, 1)));
        }
    }
}
