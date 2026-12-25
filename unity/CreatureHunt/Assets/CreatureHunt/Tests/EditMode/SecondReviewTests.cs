using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// The holes a second independent review found in the room rules. The walk is along X at z = 0 with the iPad 1.4 m up, on
    /// a floor that ends at z = 0.75 or goes on to z = 3.
    /// </summary>
    public class SecondReviewTests
    {
        const float Rounding = 0.01f;
        static readonly RoomSurface EndsAtWall = Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.75f);
        static readonly RoomSurface Big = Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3);

        static RoomSurface Level(string id, SurfaceKind kind, float y, float minX, float maxX, float minZ, float maxZ) =>
            RoomModelTests.Flat(id, kind, (minX + maxX) / 2, y, (minZ + maxZ) / 2, maxX - minX, maxZ - minZ);

        // Upright along X at the given Z, with any outline of (x, height).
        static RoomSurface Drawn(string id, SurfaceKind kind, float z, params (float x, float y)[] outline) =>
            new RoomSurface(id, kind, new Vec3(outline.Average(p => p.x), outline.Average(p => p.y), z), new Vec3(0, 0, -1),
                outline.Select(p => new Vec3(p.x, p.y, z)).ToArray());

        static RoomSurface Upright(string id, SurfaceKind kind, float z, float minX, float maxX, float low, float high) =>
            Drawn(id, kind, z, (minX, low), (minX, high), (maxX, high), (maxX, low));

        // Leans back over Z: straight up at normalY = 0, lying flat at 1. The middle is at the given height.
        static RoomSurface Leaning(string id, SurfaceKind kind, float height, float normalY, float minX, float maxX, float minZ, float maxZ)
        {
            float level = (float)Math.Sqrt(1 - normalY * normalY), middle = (minZ + maxZ) / 2;
            Vec3 P(float x, float z) => new Vec3(x, height - (z - middle) * level / normalY, z);
            return new RoomSurface(id, kind, P((minX + maxX) / 2, middle), new Vec3(0, normalY, level),
                new[] { P(minX, minZ), P(minX, maxZ), P(maxX, maxZ), P(maxX, minZ) });
        }

        static SafeArea Walked(float ipad, params (float x, float z)[] corners)
        {
            var safe = new SafeArea();
            for (int i = 0; i + 1 < corners.Length; i++)
                for (int part = 0; part <= 15; part++)
                    safe.AddStep(new Vec3(corners[i].x + (corners[i + 1].x - corners[i].x) * part / 15, ipad,
                        corners[i].z + (corners[i + 1].z - corners[i].z) * part / 15));
            return safe;
        }

        static IReadOnlyList<Vec3> Places(params RoomSurface[] surfaces) =>
            new RoomModel(surfaces, Walked(1.4f, (-1.5f, 0), (1.5f, 0))).Ground.Places;

        static double From(Vec3 p, float minX, float maxX, float minZ, float maxZ)
        {
            double dx = Math.Max(0, Math.Max(minX - p.X, p.X - maxX)), dz = Math.Max(0, Math.Max(minZ - p.Z, p.Z - maxZ));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // 2. One tall part made a whole wall outline count as tall.
        [Test]
        public void A_doorway_cut_out_of_one_wall_is_an_open_edge([Values(2.1f, 2.4f)] float doorHeight)
        {
            // 2.4 leaves a strip 0.1 m high over the opening.
            RoomSurface wall = Drawn("wall", SurfaceKind.Wall, 0.75f, (-3, 0), (-3, 2.5f), (3, 2.5f), (3, 0), (0.5f, 0), (0.5f, doorHeight),
                (-0.5f, doorHeight), (-0.5f, 0));
            IReadOnlyList<Vec3> places = Places(EndsAtWall, wall);

            Assert.IsTrue(places.Any(p => p.Z > 0.3f && Math.Abs(p.X) > 1.2f), "the wall beside the door is fine");
            Assert.IsTrue(places.All(p => From(p, -0.5f, 0.5f, 0.75f, 0.75f) >= 0.5 - Rounding));
        }

        [Test]
        public void A_wall_protects_only_where_it_is_tall_itself()
        {
            RoomSurface railing = Drawn("wall", SurfaceKind.Wall, 0.75f, (-3, 0), (-3, 2.4f), (-1, 2.4f), (-1, 0.8f), (3, 0.8f), (3, 0));
            RoomSurface high = Drawn("wall", SurfaceKind.Wall, 0.75f, (-3, 0), (-3, 2.4f), (3, 2.4f), (3, 1.2f), (-1, 1.2f), (-1, 0));
            // Passes 1.5 m at x = -0.88.
            RoomSurface sloping = Drawn("wall", SurfaceKind.Wall, 0.75f, (-3, 0), (-3, 2.4f), (3, 0), (3, 0));
            foreach (RoomSurface wall in new[] { railing, high, sloping })
            {
                IReadOnlyList<Vec3> places = Places(EndsAtWall, wall);
                Assert.IsTrue(places.Any(p => p.Z > 0.3f && p.X < -1.3f), "beside the tall part");
                Assert.IsFalse(places.Any(p => p.Z > 0.3f && p.X > -0.7f), "beside the rest");
            }
        }

        [Test]
        public void A_window_low_in_the_wall_is_an_opening_too()
        {
            // The outline goes round a hole from 0.4 m up to 2 m, joined to the outside by a thin cut.
            RoomSurface wall = Drawn("wall", SurfaceKind.Wall, 0.75f, (-3, 0), (-3, 2.4f), (0, 2.4f), (0, 2), (-0.5f, 2), (-0.5f, 0.4f),
                (0.5f, 0.4f), (0.5f, 2), (0.001f, 2), (0.001f, 2.4f), (3, 2.4f), (3, 0));

            Assert.IsFalse(Places(EndsAtWall, wall).Any(p => From(p, -0.5f, 0.5f, 0.75f, 0.75f) < 0.5 - Rounding));
        }

        // 4. A bed drawn bigger than it is.
        [Test]
        public void With_a_lower_floor_beside_the_walk_the_game_does_not_guess([Values(0.45f, 0.12f)] float bedHeight)
        {
            SafeArea safe = Walked(1.6f, (-1.1f, -1.3f), (-1.1f, 1.3f), (1.1f, 1.3f), (1.1f, -1.3f));
            var room = new RoomModel(new[] { Level("bed", SurfaceKind.Floor, bedHeight, -1.2f, 1.2f, -1.4f, 1.4f),
                Level("floor", SurfaceKind.Floor, 0, -3, -1.25f, -2, 2) }, safe);

            Assert.IsNull(room.FloorY);
            Assert.IsEmpty(room.Ground.Places);
        }

        [Test]
        public void Stairs_that_the_walk_kept_away_from_leave_no_doubt()
        {
            Assert.IsNotEmpty(Places(EndsAtWall, Level("landing", SurfaceKind.Floor, -0.6f, -3, 3, 0.75f, 3)));
        }

        // 5. Things that were ignored because the game could not tell what they are.
        [Test]
        public void A_low_upright_blocks([Values(0.12f, 0.25f, 0.29f)] float height)
        {
            IReadOnlyList<Vec3> places = Places(Big, Upright("side", SurfaceKind.Other, 0.3f, -3, 3, 0, height));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => p.Z <= -0.2f + Rounding));
        }

        [Test]
        public void A_low_hearth_and_a_small_step_down_are_not_floor(
            [Values(0.09f, 0.06f, -0.09f)] float height, [Values(SurfaceKind.Other, SurfaceKind.Table)] SurfaceKind kind)
        {
            IReadOnlyList<Vec3> places = Places(Big, Level("hearth", kind, height, -1, 1, 0.6f, 1.2f));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => From(p, -1, 1, 0.6f, 1.2f) >= 0.5 - Rounding));
        }

        [Test]
        public void An_unnamed_hearth_is_not_floor_when_nothing_has_a_name()
        {
            IReadOnlyList<Vec3> places = Places(Level("floor", SurfaceKind.Other, 0, -3, 3, -3, 3), Level("hearth", SurfaceKind.Other, 0.09f, -1, 1, 0.6f, 1.6f));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => From(p, -1, 1, 0.6f, 1.6f) >= 0.5 - Rounding));
        }

        [Test]
        public void An_unnamed_surface_at_the_floors_own_height_changes_nothing()
        {
            Assert.AreEqual(Places(Big).Count, Places(Big, Level("rug", SurfaceKind.Other, 0.02f, -1, 1, 0.3f, 1.2f)).Count);
        }

        [Test]
        public void A_thing_that_leans_or_slopes_blocks(
            [Values(0.25f, 0.45f, 0.7f, 0.85f, 0.93f)] float normalY, [Values] SurfaceKind kind)
        {
            IReadOnlyList<Vec3> places = Places(Big, Leaning("lid", kind, 0.5f, normalY, -1, 1, 0.6f, 1.2f));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => From(p, -1, 1, 0.6f, 1.2f) >= 0.5 - Rounding));
        }

        [Test]
        public void A_slope_down_seen_through_the_floor_is_a_drop()
        {
            IReadOnlyList<Vec3> places = Places(Big, Leaning("stairs", SurfaceKind.Other, -0.6f, 0.85f, -3, 3, 0.6f, 2.5f));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => p.Z <= 0.1f + Rounding));
        }

        [Test]
        public void A_sloping_floor_is_no_floor()
        {
            Assert.IsEmpty(Places(Leaning("floor", SurfaceKind.Floor, 0, 0.92f, -3, 3, -3, 3)));
        }

        [Test]
        public void A_ceiling_that_faces_down_blocks_nothing()
        {
            var ceiling = new RoomSurface("ceiling", SurfaceKind.Other, new Vec3(0, 2.4f, 0), new Vec3(0, -1, 0),
                Level("", SurfaceKind.Other, 2.4f, -3, 3, -3, 3).Outline);

            Assert.AreEqual(Places(Big).Count, Places(Big, ceiling).Count);
        }

        [Test]
        public void A_thing_without_an_outline_blocks_a_circle_round_it(
            [Values(0, 1, 2)] int points, [Values(SurfaceKind.Table, SurfaceKind.Wall, SurfaceKind.Other)] SurfaceKind kind, [Values] bool upright)
        {
            var middle = new Vec3(0, 0.74f, 1.2f);
            var thing = new RoomSurface("thing", kind, middle, upright ? new Vec3(0, 0, -1) : new Vec3(0, 1, 0), Enumerable.Repeat(middle, points).ToArray());
            IReadOnlyList<Vec3> places = Places(Big, thing);

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => Flat.Distance(p, middle) >= 1.4));
        }

        [Test]
        public void Something_without_an_outline_blocks_to_all_sides_whichever_way_it_faces([Values] bool upright)
        {
            var middle = new Vec3(1, 0.4f, -1.5f);
            var thing = new RoomSurface("thing", SurfaceKind.Other, middle, upright ? new Vec3(0, 0, 1) : new Vec3(0, 1, 0), new Vec3[0]);
            IReadOnlyList<Vec3> places = Places(Level("floor", SurfaceKind.Floor, 0, -3, 3, -4, 4), thing);

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => Flat.Distance(p, middle) >= 1.5f - Rounding));
        }

        [Test]
        public void A_floor_without_an_outline_is_no_floor()
        {
            Assert.IsEmpty(Places(new RoomSurface("floor", SurfaceKind.Floor, new Vec3(0, 0, 0), new Vec3(0, 1, 0), new Vec3[0])));
        }

        // Found by the random rooms: the open part of the floor's side was so short that no point of it was looked at.
        [Test]
        public void An_opening_counts_from_the_very_end_of_the_wall([Values(0.21f, 0.22f, 0.24f)] float wallEnd)
        {
            RoomSurface Wall(string id, float from, float to) => new RoomSurface(id, SurfaceKind.Wall, new Vec3(1, 1.2f, (from + to) / 2), new Vec3(-1, 0, 0),
                new[] { new Vec3(1, 0, from), new Vec3(1, 0, to), new Vec3(1, 2.4f, to), new Vec3(1, 2.4f, from) });
            IReadOnlyList<Vec3> places = Places(Level("near", SurfaceKind.Floor, 0, -3, 1, -3, 0.25f), Level("far", SurfaceKind.Floor, 0, -3, 1, 0.44f, 3),
                Wall("wall 1", -3, wallEnd), Wall("wall 2", 1, 3));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => Flat.Distance(p, new Vec3(1, 0, wallEnd)) >= 0.47f), "0.5 m, less the space between two points of an edge");
        }

        // 7. This rule could be taken out without any test noticing.
        [Test]
        public void A_creature_stands_on_one_piece_of_floor_with_its_whole_body()
        {
            // The seam is narrow enough to walk over. Places lie 0.25 m apart, and the one at 0.25 is on floor but at its edge.
            IReadOnlyList<Vec3> places = Places(Level("near", SurfaceKind.Floor, 0, -3, 3, -3, 0.3f), Level("far", SurfaceKind.Floor, 0.05f, -3, 3, 0.35f, 3));

            Assert.IsTrue(places.Any(p => p.Z > 0.4f));
            Assert.IsTrue(places.Any(p => p.Z < 0.1f));
            Assert.IsTrue(places.All(p => p.Z <= 0.15f + Rounding || p.Z >= 0.5f - Rounding));
        }

        [Test]
        public void Something_with_another_name_is_no_floor_even_at_the_floors_height(
            [Values(SurfaceKind.Table, SurfaceKind.Seat, SurfaceKind.Other)] SurfaceKind kind)
        {
            IReadOnlyList<Vec3> places = Places(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.4f), Level("something", kind, 0.03f, -3, 3, 0.4f, 3));

            Assert.IsNotEmpty(places);
            Assert.IsTrue(places.All(p => p.Z <= -0.1f + Rounding), "where the named floor ends is an open edge");
        }
    }
}
