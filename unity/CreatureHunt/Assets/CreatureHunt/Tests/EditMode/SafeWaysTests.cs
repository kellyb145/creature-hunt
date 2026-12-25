using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>The arrow and the footprints send a child along these ways, so each piece of each way is looked at here.</summary>
    public class SafeWaysTests
    {
        static RoomModel Scanned(PracticeRoom practice)
        {
            var safe = new SafeArea();
            foreach (Vec3 step in practice.Walk)
                safe.AddStep(step, isWatched: true);
            return new RoomModel(practice.Surfaces, safe);
        }

        // Its own geometry, a centimeter at a time, from the first safe point on.
        static void AssertIsSafe(RoomModel room, SafeWay way, string name)
        {
            for (int i = 1; i < way.Points.Count; i++)
            {
                Vec3 a = way.Points[i - 1], b = way.Points[i];
                Assert.IsFalse(room.Uprights.Any(upright => Flat.Crosses(a, b, upright)), name + ": through a wall or a gate");
                int parts = (int)Math.Ceiling(Flat.Distance(a, b) / 0.01f);
                for (int part = 0; part <= parts; part++)
                {
                    float at = parts == 0 ? 0 : (float)part / parts;
                    var here = new Vec3(a.X + (b.X - a.X) * at, 0, a.Z + (b.Z - a.Z) * at);
                    Assert.IsFalse(room.Raised.Any(thing => thing.Covers(here)), name + ": over furniture");
                    Assert.IsTrue(room.Floors.Any(floor => floor.Covers(here)), name + ": over floor nobody saw");
                    Assert.IsTrue(room.Lower.All(drop => Flat.DistanceTo(drop, here) >= Math.Min(0.49f, Flat.DistanceTo(drop, way.Points[0]) - 0.01f)),
                        name + ": near a drop");
                }
            }
        }

        [Test]
        public void Every_way_in_the_practice_rooms_is_safe_from_wherever_a_child_stands()
        {
            foreach (PracticeRoom practice in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                RoomModel room = Scanned(practice);
                List<Vec3> places = room.Ground.Places.Where((_, i) => i % 7 == 0).ToList();
                RoomSurface floor = room.Floors[0];
                int found = 0, stands = 0;
                for (float x = floor.Outline.Min(p => p.X) + 0.07f; x < floor.Outline.Max(p => p.X); x += 0.23f)
                    for (float z = floor.Outline.Min(p => p.Z) + 0.07f; z < floor.Outline.Max(p => p.Z); z += 0.23f)
                    {
                        var child = new Vec3(x, 1, z);
                        if (room.Raised.Any(thing => thing.Covers(child)))
                            continue;
                        stands++;
                        bool any = false;
                        foreach (Vec3 place in places)
                        {
                            SafeWay way = room.Ways.Find(child, place);
                            if (way == null)
                                continue;
                            any = true;
                            Assert.AreEqual(0, Vec3.Distance(place, way.Points[way.Points.Count - 1]), 0.001f);
                            AssertIsSafe(room, way, $"{practice.Name} from {x:0.00}, {z:0.00}");
                        }
                        if (any)
                            found++;
                    }
                Assert.Greater(found, stands * 0.9f, practice.Name + ": hardly anywhere is a way found");
            }
        }

        [Test]
        public void From_the_walk_every_place_in_the_practice_rooms_has_a_way()
        {
            foreach (PracticeRoom practice in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                RoomModel room = Scanned(practice);
                foreach (Vec3 step in practice.Walk)
                    foreach (Vec3 place in room.Ground.Places)
                        Assert.IsNotNull(room.Ways.Find(step, place), $"{practice.Name} from {step.X}, {step.Z} to {place.X}, {place.Z}");
            }
        }

        [Test]
        public void From_over_a_table_or_beyond_the_seen_floor_there_is_no_way()
        {
            RoomModel room = Scanned(PracticeRooms.LivingRoom());
            Vec3 place = room.Ground.Places[0];
            Assert.IsNull(room.Ways.Find(new Vec3(0, 1, 0), place), "over the table");
            Assert.IsNull(room.Ways.Find(new Vec3(0, 1, 2.8f), place), "behind the wall");
            Assert.IsNull(room.Ways.Find(new Vec3(float.NaN, 1, 0), place));

            RoomModel bare = Scanned(PracticeRooms.BareFloor());
            Assert.IsNull(bare.Ways.Find(new Vec3(0, 1, 1.9f), bare.Ground.Places[0]), "0.4 m past the edge of the floor");
        }

        [Test]
        public void A_child_near_a_drop_is_led_away_from_it()
        {
            RoomModel room = Scanned(PracticeRooms.StairsDown());
            var child = new Vec3(1, 1, 2.3f);
            foreach (Vec3 place in room.Ground.Places)
                if (room.Ways.Find(child, place) is SafeWay way)
                    Assert.LessOrEqual(way.Points[1].Z, 2.01f);
            Assert.IsNotNull(room.Ways.Find(child, room.Ground.Places.First(p => p.X > 0 && p.Z > 1)));
        }

        [Test]
        public void Small_holes_between_two_pieces_of_floor_do_not_stop_the_way_but_a_wide_one_does([Values(0.05f, 0.15f, 0.19f, 0.6f)] float gap)
        {
            var safe = new SafeArea();
            for (float z = -2; z <= 2; z += 0.25f)
                safe.AddStep(new Vec3(0, 1.4f, z), isWatched: true);
            foreach (float shift in new[] { 0f, 0.03f, 0.06f, 0.09f })
            {
                var room = new RoomModel(new[]
                {
                    RoomModelTests.Flat("one", SurfaceKind.Floor, 0, 0, shift - gap / 2 - 1.5f, 4, 3),
                    RoomModelTests.Flat("two", SurfaceKind.Floor, 0, 0, shift + gap / 2 + 1.5f, 4, 3),
                }, safe);
                Assert.AreEqual(gap < 0.2f, room.Ways.Find(new Vec3(0, 1, -1.5f), new Vec3(0, 0, 1.5f)) != null, $"shifted by {shift}");
            }
        }

        [Test]
        public void The_work_can_be_spread_over_many_frames()
        {
            RoomModel room = Scanned(PracticeRooms.LivingRoom());
            Assert.IsFalse(room.Ways.Continue(10));
            int frames = 1;
            while (!room.Ways.Continue(40))
                frames++;
            Assert.That(frames, Is.InRange(10, 60), "a grown-up needs at least 2 seconds to approve");
        }
    }
}
