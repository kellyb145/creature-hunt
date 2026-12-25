using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class RoomModelTests
    {
        internal static RoomModel ModelOf(PracticeRoom room, bool tableAndWallSpots = false)
        {
            var safe = new SafeArea();
            foreach (Vec3 step in room.Walk)
                safe.AddStep(step);
            return new RoomModel(room.Surfaces, safe, tableAndWallSpots);
        }

        internal static RoomSurface Flat(string id, SurfaceKind kind, float x, float y, float z, float width, float depth) =>
            new RoomSurface(id, kind, new Vec3(x, y, z), new Vec3(0, 1, 0), new[]
            {
                new Vec3(x - width / 2, y, z - depth / 2), new Vec3(x + width / 2, y, z - depth / 2),
                new Vec3(x + width / 2, y, z + depth / 2), new Vec3(x - width / 2, y, z + depth / 2),
            });

        [Test]
        public void Floor_height_comes_from_the_label()
        {
            Assert.AreEqual(0f, ModelOf(PracticeRooms.LivingRoom()).FloorY!.Value, 0.01f);
        }

        [Test]
        public void A_label_beats_a_lower_unnamed_surface()
        {
            var room = new RoomModel(new[]
            {
                Flat("floor", SurfaceKind.Floor, 0, 0, 0, 2, 2),
                Flat("pit", SurfaceKind.Other, 5, -1, 0, 4, 4),
            }, Walked(new Vec3(0, 1.4f, 0)));

            Assert.AreEqual(0f, room.FloorY!.Value, 0.01f);
        }

        [Test]
        public void Without_labels_the_low_large_surface_is_the_floor()
        {
            RoomModel room = ModelOf(PracticeRooms.NoLabels());

            Assert.AreEqual(0f, room.FloorY!.Value, 0.01f);
            Assert.AreEqual(1, room.Floors.Count);
            Assert.IsEmpty(room.Tables);
            Assert.IsEmpty(room.Seats);
        }

        [Test]
        public void Without_labels_a_small_or_too_high_surface_is_not_the_floor()
        {
            SafeArea safe = Walked(new Vec3(0, 1.4f, 0));

            Assert.IsNull(new RoomModel(new[] { Flat("small", SurfaceKind.Other, 0, 0, 0, 0.9f, 0.9f) }, safe).FloorY);
            Assert.IsNull(new RoomModel(new[] { Flat("high", SurfaceKind.Other, 0, 1f, 0, 2, 2) }, safe).FloorY);
        }

        [Test]
        public void A_lower_landing_is_not_floor()
        {
            RoomModel room = ModelOf(PracticeRooms.StairsDown());

            Assert.IsNotEmpty(room.Floors);
            Assert.IsFalse(room.Floors.Any(floor => floor.Center.Y < -0.1f));
            Assert.AreEqual(1, room.Lower.Count);
        }

        [Test]
        public void An_unlabeled_raised_top_is_raised_but_not_a_table()
        {
            RoomModel room = ModelOf(PracticeRooms.LivingRoom());

            Assert.AreEqual(3, room.Raised.Count);
            Assert.AreEqual(1, room.Tables.Count);
            Assert.AreEqual(1, room.Seats.Count);
        }

        [Test]
        public void An_unnamed_low_surface_on_a_named_floor_is_not_floor()
        {
            var room = new RoomModel(new[]
            {
                Flat("floor", SurfaceKind.Floor, 0, 0, 0, 4, 4),
                Flat("unnamed", SurfaceKind.Other, 1, 0.08f, 1, 1, 1),
            }, Walked(new Vec3(0, 1.4f, 0)));

            CollectionAssert.AreEqual(new[] { "floor" }, room.Floors.Select(floor => floor.Id));
        }

        [Test]
        public void Tall_unnamed_uprights_block_but_are_not_walls()
        {
            RoomModel named = ModelOf(PracticeRooms.LivingRoom());
            RoomModel unnamed = ModelOf(PracticeRooms.NoLabels());

            Assert.AreEqual(4, named.Walls.Count);
            Assert.AreEqual(4, named.Uprights.Count);
            Assert.AreEqual(0, unnamed.Walls.Count);
            Assert.AreEqual(4, unnamed.Uprights.Count);
        }

        [Test]
        public void Even_a_very_low_unnamed_upright_counts()
        {
            RoomSurface Side(float top) => new RoomSurface("side", SurfaceKind.Other, new Vec3(0, top / 2, 0), new Vec3(1, 0, 0), new[]
                { new Vec3(0, 0, -1), new Vec3(0, 0, 1), new Vec3(0, top, 1), new Vec3(0, top, -1) });

            Assert.AreEqual(1, new RoomModel(new[] { Side(0.1f) }, new SafeArea()).Uprights.Count);
            Assert.AreEqual(1, new RoomModel(new[] { Side(0.35f) }, new SafeArea()).Uprights.Count);
        }

        [Test]
        public void No_surfaces_gives_no_floor()
        {
            var room = new RoomModel(new List<RoomSurface>(), new SafeArea());

            Assert.IsNull(room.FloorY);
            Assert.IsEmpty(room.Floors);
        }

        [Test]
        public void Area_and_direction_come_from_the_shape()
        {
            RoomSurface top = Flat("top", SurfaceKind.Table, 3, 0.7f, -2, 1.2f, 0.7f);

            Assert.AreEqual(0.84f, top.Area, 0.001f);
            Assert.IsTrue(top.IsUp);
            Assert.IsFalse(top.IsUpright);
        }

        static SafeArea Walked(params Vec3[] steps)
        {
            var safe = new SafeArea();
            foreach (Vec3 step in steps)
                for (int i = 0; i < 3; i++)
                    safe.AddStep(step);
            return safe;
        }
    }
}
