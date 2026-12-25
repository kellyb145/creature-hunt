using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Where creatures may go is a safety matter. The limits below are written out as numbers here on purpose, and not taken
    /// from the code, so loosening the code fails a test.
    /// </summary>
    public class SpotFinderTests
    {
        const float Rounding = 0.001f;

        static readonly Vec3 Seeker = new Vec3(-0.95f, 1.4f, -1.6f);

        static IReadOnlyList<Spot> SpotsIn(PracticeRoom room) =>
            SpotFinder.Find(RoomModelTests.ModelOf(room), room.Walk[room.Walk.Count - 1]);

        static IReadOnlyList<Spot> SpotsIn(params RoomSurface[] surfaces) =>
            SpotFinder.Find(new RoomModel(surfaces, WalkedAlongX(-1f, 1f)), new Vec3(-1, 1.4f, 0));

        static SafeArea WalkedAlongX(float from, float to)
        {
            var safe = new SafeArea();
            for (float x = from; x <= to + 0.01f; x += 0.25f)
                safe.AddStep(new Vec3(x, 1.4f, 0));
            return safe;
        }

        static RoomSurface Floor(float width, float depth) => RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, width, depth);

        // A wall along X at the given Z, facing back towards the middle.
        static RoomSurface Wall(float z, float width, SurfaceKind kind = SurfaceKind.Wall) => new RoomSurface("wall", kind,
            new Vec3(0, 1.2f, z), new Vec3(0, 0, -1), new[]
            {
                new Vec3(-width / 2, 0, z), new Vec3(width / 2, 0, z), new Vec3(width / 2, 2.4f, z), new Vec3(-width / 2, 2.4f, z),
            });

        static bool IsOver(Spot spot, float x, float z, float width, float depth, float margin = 0) =>
            Math.Abs(spot.Pose.Position.X - x) < width / 2 + margin - Rounding
            && Math.Abs(spot.Pose.Position.Z - z) < depth / 2 + margin - Rounding;

        [Test]
        public void No_spot_is_above_1_2_metres_in_any_room()
        {
            foreach (PracticeRoom room in PracticeRooms.All())
                foreach (Spot spot in SpotsIn(room))
                    Assert.LessOrEqual(spot.Pose.Position.Y + 0.30f, 1.2f + Rounding, room.Name);
        }

        [Test]
        public void A_table_too_high_for_a_creature_is_not_used()
        {
            RoomSurface Table(float y) => RoomModelTests.Flat("table", SurfaceKind.Table, 0, y, 0.5f, 1, 1);

            Assert.IsNotEmpty(SpotsIn(Floor(4, 4), Table(0.89f)).Where(spot => spot.On == SurfaceKind.Table));
            Assert.IsEmpty(SpotsIn(Floor(4, 4), Table(0.92f)).Where(spot => spot.On == SurfaceKind.Table));
        }

        [Test]
        public void Height_is_measured_from_the_floor_and_not_from_zero()
        {
            // Session space starts at the iPad, so the floor is usually about 1.4 m below zero.
            var safe = new SafeArea();
            safe.AddStep(new Vec3(0, 0, 0));
            var room = new RoomModel(new[]
            {
                RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, -1.4f, 0, 4, 4),
                RoomModelTests.Flat("table", SurfaceKind.Table, 0.5f, -0.4f, 0.5f, 1, 1),
            }, safe);

            IReadOnlyList<Spot> spots = SpotFinder.Find(room, new Vec3(0, 0, 0));

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => spot.On == SurfaceKind.Floor));
        }

        [Test]
        public void No_spot_is_outside_the_safe_area_or_behind_a_wall_in_any_room()
        {
            foreach (PracticeRoom room in PracticeRooms.All())
                foreach (Spot spot in SpotsIn(room))
                {
                    Vec3 p = spot.Pose.Position;
                    double toWalk = room.Walk.Min(step => Math.Sqrt(Math.Pow(step.X - p.X, 2) + Math.Pow(step.Z - p.Z, 2)));
                    Assert.LessOrEqual(toWalk, 1.0 + Rounding, room.Name);
                    float halfDepth = room.Name == "SmallRoom" ? 1f : 2.5f;
                    float halfWidth = room.Name == "SmallRoom" ? 1f : 2f;
                    Assert.Less(Math.Abs(p.X), halfWidth, room.Name);
                    Assert.Less(Math.Abs(p.Z), halfDepth, room.Name);
                }
        }

        [Test]
        public void Floor_on_the_far_side_of_a_wall_is_not_used([Values(SurfaceKind.Wall, SurfaceKind.Other)] SurfaceKind kind)
        {
            // The floor carries on under the wall, as when a doorway joins two rooms, and is still within a metre of the walk.
            IReadOnlyList<Spot> spots = SpotsIn(Floor(4, 6), Wall(0.4f, 4, kind));

            Assert.IsNotEmpty(spots);
            Assert.IsFalse(spots.Any(spot => spot.Pose.Position.Z > 0.4f));
        }

        [Test]
        public void Nothing_stands_on_a_seat_or_an_unlabeled_top()
        {
            foreach (Spot spot in SpotsIn(PracticeRooms.LivingRoom()))
            {
                Assert.AreNotEqual(SurfaceKind.Seat, spot.On);
                Assert.AreNotEqual(SurfaceKind.Other, spot.On);
                if (spot.On == SurfaceKind.Table)
                    Assert.IsTrue(IsOver(spot, 0, 0, 1.2f, 0.7f));
                else if (spot.On == SurfaceKind.Floor)
                    Assert.AreEqual(0f, spot.Pose.Position.Y, 0.01f);
            }
        }

        [Test]
        public void Nothing_is_on_the_floor_near_an_unlabeled_top()
        {
            foreach (PracticeRoom room in new[] { PracticeRooms.LivingRoom(), PracticeRooms.NoLabels(), PracticeRooms.StairsDown() })
                foreach (Spot spot in SpotsIn(room))
                {
                    Vec3 p = spot.Pose.Position;
                    double dx = Math.Max(0, Math.Abs(p.X - 1) - 0.3), dz = Math.Max(0, Math.Abs(p.Z + 2.2) - 0.3);
                    Assert.GreaterOrEqual(Math.Sqrt(dx * dx + dz * dz), 0.5 - Rounding, room.Name);
                }
        }

        [Test]
        public void A_table_beside_an_unlabeled_top_has_no_spots_near_it()
        {
            // A counter the iPad calls a table, with a stove it cannot name next to it.
            IReadOnlyList<Spot> spots = SpotsIn(Floor(6, 4), RoomModelTests.Flat("counter", SurfaceKind.Table, 0, 0.88f, 0.6f, 2, 0.8f),
                RoomModelTests.Flat("stove", SurfaceKind.Other, 1.3f, 0.9f, 0.6f, 0.6f, 0.8f));
            List<Spot> onCounter = spots.Where(spot => spot.On == SurfaceKind.Table).ToList();

            Assert.IsNotEmpty(onCounter);
            Assert.IsTrue(onCounter.All(spot => spot.Pose.Position.X <= 0.5f + Rounding));
        }

        [Test]
        public void No_wall_spot_is_above_or_beside_raised_things()
        {
            List<Spot> onWalls = SpotsIn(PracticeRooms.LivingRoom()).Where(spot => spot.On == SurfaceKind.Wall).ToList();

            Assert.IsNotEmpty(onWalls);
            foreach (Spot spot in onWalls)
            {
                Assert.That(spot.Pose.Position.Y, Is.InRange(0.3f - Rounding, 0.9f + Rounding));
                Assert.IsFalse(IsOver(spot, -1.6f, 0, 0.8f, 2, 0.35f), "near the seat");
                Assert.IsFalse(IsOver(spot, 1, -2.2f, 0.6f, 0.6f, 0.35f), "near the stove");
                bool besideSeat = spot.Pose.Position.X < -1.5f && Math.Abs(spot.Pose.Position.Z) < 1.5f - Rounding;
                bool besideStove = spot.Pose.Position.Z < -2f && Math.Abs(spot.Pose.Position.X - 1) < 0.8f - Rounding;
                Assert.IsFalse(besideSeat || besideStove);
            }
        }

        [Test]
        public void Only_a_named_wall_gets_wall_spots()
        {
            Assert.IsNotEmpty(SpotsIn(Floor(4, 1.6f), Wall(0.8f, 4)).Where(spot => spot.On == SurfaceKind.Wall));
            Assert.IsEmpty(SpotsIn(Floor(4, 1.6f), Wall(0.8f, 4, SurfaceKind.Other)).Where(spot => spot.On == SurfaceKind.Wall));
        }

        [Test]
        public void A_wall_with_no_floor_seen_in_front_of_it_is_not_used()
        {
            // Something is probably standing there that the iPad has not recognized.
            Assert.IsEmpty(SpotsIn(Floor(4, 0.8f), Wall(0.8f, 4)).Where(spot => spot.On == SurfaceKind.Wall));
        }

        [Test]
        public void Table_spots_are_near_the_edge()
        {
            var safe = new SafeArea();
            for (int i = 0; i <= 12; i++)
                safe.AddStep(new Vec3(-1.5f + i * 0.25f, 1.4f, -1.7f));
            RoomSurface table = RoomModelTests.Flat("table", SurfaceKind.Table, 0, 0.7f, 0, 3, 3);
            var room = new RoomModel(new[] { Floor(6, 6), table }, safe);

            List<Spot> onTable = SpotFinder.Find(room, new Vec3(0, 1.4f, -1.7f)).Where(spot => spot.On == SurfaceKind.Table).ToList();

            Assert.IsNotEmpty(onTable);
            foreach (Spot spot in onTable)
            {
                float fromEdge = 1.5f - Math.Max(Math.Abs(spot.Pose.Position.X), Math.Abs(spot.Pose.Position.Z));
                Assert.That(fromEdge, Is.InRange(0.10f - Rounding, 0.40f + Rounding));
            }
        }

        [Test]
        public void The_living_room_has_all_three_bands_and_under_table_spots()
        {
            IReadOnlyList<Spot> spots = SpotsIn(PracticeRooms.LivingRoom());

            foreach (Band band in new[] { Band.Open, Band.Tucked, Band.Tricky })
                Assert.IsNotEmpty(spots.Where(spot => spot.Band == band), band.ToString());
            Assert.IsNotEmpty(spots.Where(spot => spot.On == SurfaceKind.Table && spot.Band == Band.Open));
            Assert.IsNotEmpty(spots.Where(spot => spot.On == SurfaceKind.Floor && spot.Band == Band.Tucked && IsOver(spot, 0, 0, 1.2f, 0.7f)));
            Assert.IsNotEmpty(spots.Where(spot => spot.Band == Band.Tricky && spot.On == SurfaceKind.Floor && spot.Prop == PropKind.None),
                "a far corner");
        }

        [Test]
        public void Nothing_is_put_under_furniture_too_low_for_it()
        {
            RoomSurface Table(float y) => RoomModelTests.Flat("table", SurfaceKind.Table, 0, y, 0.5f, 1, 1);
            bool Under(Spot spot) => spot.On == SurfaceKind.Floor && IsOver(spot, 0, 0.5f, 1, 1);

            Assert.IsNotEmpty(SpotsIn(Floor(4, 4), Table(0.45f)).Where(Under));
            Assert.IsEmpty(SpotsIn(Floor(4, 4), Table(0.30f)).Where(Under));
        }

        [Test]
        public void A_bare_floor_still_has_all_three_bands()
        {
            IReadOnlyList<Spot> spots = SpotsIn(PracticeRooms.BareFloor());

            foreach (Band band in new[] { Band.Open, Band.Tucked, Band.Tricky })
                Assert.IsNotEmpty(spots.Where(spot => spot.Band == band), band.ToString());
            Assert.IsTrue(spots.All(spot => (spot.Prop == PropKind.None) == (spot.Band == Band.Open)));
            Assert.IsTrue(spots.All(spot => spot.InsideProp == (spot.Prop == PropKind.Box)));
        }

        [Test]
        public void No_spot_is_on_the_stairs()
        {
            IReadOnlyList<Spot> spots = SpotsIn(PracticeRooms.StairsDown());

            Assert.IsNotEmpty(spots);
            Assert.IsTrue(spots.All(spot => spot.Pose.Position.Y > -0.1f));
        }

        [Test]
        public void No_spot_is_at_the_top_of_the_stairs()
        {
            // The landing starts at z = 2.5.
            Assert.IsTrue(SpotsIn(PracticeRooms.StairsDown()).All(spot => spot.Pose.Position.Z <= 2.0f + Rounding));
        }

        [Test]
        public void No_floor_or_no_walk_gives_no_spots()
        {
            Assert.IsEmpty(SpotsIn(RoomModelTests.Flat("table", SurfaceKind.Table, 0, 0.7f, 0, 2, 2)));
            Assert.IsEmpty(SpotFinder.Find(new RoomModel(new[] { Floor(4, 4) }, new SafeArea()), Seeker));
        }

        [Test]
        public void Creatures_face_the_seeker_and_wall_ones_face_the_room()
        {
            foreach (Spot spot in SpotsIn(Floor(4, 1.6f), Wall(0.8f, 4)))
            {
                // Which way +Z points after the turn.
                float x = 2 * spot.Pose.Qy * spot.Pose.Qw, z = 1 - 2 * spot.Pose.Qy * spot.Pose.Qy;
                Vec3 p = spot.Pose.Position;
                if (spot.On == SurfaceKind.Wall)
                    Assert.AreEqual(-1f, z, 0.01f);
                else if (Math.Abs(p.X + 1) + Math.Abs(p.Z) > 0.1f)
                    Assert.Greater(x * (-1 - p.X) + z * (0 - p.Z), 0f);
            }
        }
    }
}
