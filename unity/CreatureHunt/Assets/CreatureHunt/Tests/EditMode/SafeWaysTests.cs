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

        static RoomModel RoomOf(IEnumerable<Vec3> walk, params RoomSurface[] surfaces)
        {
            var safe = new SafeArea();
            foreach (Vec3 step in walk)
                safe.AddStep(step, isWatched: true);
            return new RoomModel(surfaces, safe);
        }

        static IEnumerable<Vec3> Line(float x, float fromZ, float toZ)
        {
            for (float z = fromZ; z <= toZ; z += 0.25f)
                yield return new Vec3(x, 1.4f, z);
        }

        static RoomSurface Upright(string id, float x, float fromZ, float toZ, float top) => new RoomSurface(id, SurfaceKind.Wall,
            new Vec3(x, top / 2, (fromZ + toZ) / 2), new Vec3(1, 0, 0),
            new[] { new Vec3(x, 0, fromZ), new Vec3(x, top, fromZ), new Vec3(x, top, toZ), new Vec3(x, 0, toZ) });

        static bool IsIn(Vec3 middle, float side, Vec3 p) => Math.Abs(p.X - middle.X) <= side / 2 && Math.Abs(p.Z - middle.Z) <= side / 2;

        // Every place on every way from everywhere in a room, a few centimeters apart, with the child's place it belongs to.
        static IEnumerable<(Vec3 child, Vec3 here)> AllWays(RoomModel room, float apart = 0.37f)
        {
            List<Vec3> places = room.Ways.HidingPlaces.Where((_, i) => i % 9 == 0).ToList();
            foreach (RoomSurface floor in room.Floors)
                for (float x = floor.Outline.Min(p => p.X) + 0.07f; x < floor.Outline.Max(p => p.X); x += apart)
                    for (float z = floor.Outline.Min(p => p.Z) + 0.07f; z < floor.Outline.Max(p => p.Z); z += apart)
                        foreach (Vec3 place in places)
                            if (room.Ways.Find(new Vec3(x, 1, z), place) is SafeWay way)
                                for (float along = 0; along < way.Meters; along += 0.08f)
                                    yield return (new Vec3(x, 1, z), way.At(along));
        }

        [Test]
        public void From_every_colored_place_all_hints_lead_over_colored_floor_only()
        {
            foreach (PracticeRoom practice in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                (int ways, int lines) = new Colors(Scanned(practice)).AssertAllHintsStayOnColor(practice.Name, eachStand: 7);
                Assert.Greater(ways, 100, practice.Name);
                Assert.Greater(lines, 100, practice.Name);
            }
        }

        [Test]
        public void Where_only_a_line_has_room_that_line_is_colored_and_the_way_keeps_to_it([Values(0f, 0.01f, -0.02f)] float beside)
        {
            // 0.45 m between two things, and more room before and behind them.
            RoomModel room = RoomOf(Line(0, -2.5f, 2.5f), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 6, 6),
                RoomModelTests.Flat("stove", SurfaceKind.Other, 1.225f, 0.9f, 0, 2, 1), RoomModelTests.Flat("counter", SurfaceKind.Table, -1.225f, 0.9f, 0, 2, 1));
            var colors = new Colors(room);
            CollectionAssert.IsNotEmpty(colors.Yellow.Where(piece => piece.width == SafeWays.NarrowWidth));
            SafeWay way = room.Ways.Find(new Vec3(beside, 1, 0), new Vec3(0, 0, 1.5f));
            Assert.IsNotNull(way);
            for (float along = 0; along <= way.Meters; along += 0.01f)
                Assert.IsTrue(colors.Covers(way.At(along)), $"{along:0.00} m");
            colors.AssertAllHintsStayOnColor("aisle", eachStand: 3);
        }

        [Test]
        public void Yellow_keeps_its_distance_from_furniture_walls_and_drops()
        {
            foreach (PracticeRoom practice in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                RoomModel room = Scanned(practice);
                foreach ((Vec3 middle, float width, float depth) in new Colors(room).Yellow)
                    foreach ((float x, float z) in new[] { (0f, 0f), (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                    {
                        var p = new Vec3(middle.X + x * width / 2, 0, middle.Z + z * depth / 2);
                        // Between things too close for a whole square there is only a line, 5 cm wide.
                        float line = width < SafeWays.Grid || depth < SafeWays.Grid ? 0.026f : 0.001f;
                        foreach (RoomSurface thing in room.Raised.Concat(room.Uprights))
                            Assert.GreaterOrEqual(Flat.DistanceTo(thing, p), 0.2f - line, $"{practice.Name}: {thing.Id} at {p.X:0.00}, {p.Z:0.00}");
                        Assert.IsTrue(room.Ground.IsAwayFromDrops(p, 0.5f - line), $"{practice.Name}: a drop at {p.X:0.00}, {p.Z:0.00}");
                    }
            }
        }

        [Test]
        public void A_narrow_aisle_by_the_stove_is_shown_and_is_not_green()
        {
            // 0.7 m between a stove and a counter: no creature hides there, but children may be led through.
            RoomModel room = RoomOf(Line(0, -2.5f, 2.5f), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 6, 6),
                RoomModelTests.Flat("stove", SurfaceKind.Other, 1.35f, 0.9f, 0, 2, 1), RoomModelTests.Flat("counter", SurfaceKind.Table, -1.35f, 0.9f, 0, 2, 1));
            var aisle = new Vec3(0, 0, 0);
            Assert.IsNotNull(room.Ways.Find(new Vec3(0, 1, -1.5f), new Vec3(0, 0, 1.5f)));
            Assert.IsFalse(room.Ways.HidingPlaces.Any(place => IsIn(place, SafeGround.Grid, aisle)));
            Assert.IsTrue(new Colors(room).Covers(aisle));
        }

        [Test]
        public void A_way_keeps_to_green_floor_when_that_is_only_a_little_longer()
        {
            // A stove beside the straight line, with a wide open room on its other side.
            RoomModel room = RoomOf(Line(0, -2, 2).Concat(Line(-1, -2, 2)), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 6, 6),
                RoomModelTests.Flat("stove", SurfaceKind.Other, 0.6f, 0.9f, 0, 0.7f, 0.7f));
            Vec3 from = new Vec3(0, 1, -1.75f), to = new Vec3(0, 0, 1.75f);
            Assert.IsTrue(room.Ways.IsStraightSafe(from, to), "it may go straight, 0.25 m from the stove");

            SafeWay way = room.Ways.Find(from, to);

            Assert.Less(way.Meters, 3.5f * 1.1f);
            for (float along = 0; along < way.Meters; along += 0.05f)
                Assert.GreaterOrEqual(Flat.DistanceTo(room.Raised[0], way.At(along)), 0.3f);
        }

        [Test]
        public void Creatures_hide_only_in_places_joined_by_safe_ways()
        {
            // Two rooms with a gate between them. Somebody walked in both.
            RoomModel room = RoomOf(Line(1.5f, -2, 2).Concat(Line(-1.25f, -0.5f, 0.5f)), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 6, 6),
                Upright("gate", 0, -3, 3, 0.8f));
            Assert.IsTrue(room.Ground.Places.Any(place => place.X < 0), "good places on both sides");

            Assert.IsNotEmpty(room.Ways.HidingPlaces);
            Assert.IsTrue(room.Ways.HidingPlaces.All(place => place.X > 0), "the side with more of them");
            Assert.IsTrue(room.Ways.OtherFloor.All(piece => piece.Middle.X > 0));
            foreach (Level level in new[] { Level.Easy, Level.Medium, Level.Hard })
                for (int seed = 0; seed < 20; seed++)
                    Assert.IsTrue(HuntMaker.Make(room, level, 8, new Vec3(1.5f, 1.4f, 0), Species.All, seed, new List<Vec3>())
                        .Creatures.All(creature => creature.Pose.Position.X > 0));
        }

        [Test]
        public void From_safe_ground_a_way_keeps_its_distance_from_furniture_gates_and_open_edges()
        {
            // A table, a gate, and a floor that ends in nothing on all sides: stairs may begin there.
            RoomModel room = RoomOf(Line(0, -1.75f, 1.75f).Concat(Line(1.5f, -1.75f, 1.75f)), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0.75f, 0, 0, 3.6f, 4.4f),
                RoomModelTests.Flat("table", SurfaceKind.Table, 0.75f, 0.7f, -0.9f, 0.5f, 0.5f), Upright("gate", 0.75f, 0.4f, 1.2f, 0.8f));
            IReadOnlyList<Vec3> floor = room.Floors[0].Outline;
            int seen = 0;
            foreach ((Vec3 child, Vec3 here) in AllWays(room, 0.16f))
            {
                if (!room.Ways.IsStraightSafe(child, child))
                    continue;
                seen++;
                Assert.GreaterOrEqual(Flat.DistanceTo(room.Raised[0], here), 0.19f, "the table");
                Assert.GreaterOrEqual(Flat.DistanceTo(room.Uprights[0], here), 0.19f, "the gate");
                Assert.GreaterOrEqual(Flat.EdgeDistance(floor, here), 0.48f, $"the open edge at {here.X}, {here.Z} from {child.X}, {child.Z}");
            }
            Assert.Greater(seen, 1000);
        }

        [Test]
        public void The_way_back_never_goes_nearer_to_an_open_edge_or_to_furniture_than_the_child_is()
        {
            // Safe ground in the middle, and a child near the open edge, with a box beside the straight way back.
            RoomModel room = RoomOf(Line(0, -1.5f, 1.5f), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 5, 5),
                RoomModelTests.Flat("box", SurfaceKind.Other, 1.6f, 0.4f, 0.3f, 0.3f, 0.3f));
            IReadOnlyList<Vec3> floor = room.Floors[0].Outline;
            int seen = 0;
            for (float x = -2.4f; x < 2.45f; x += 0.16f)
                for (float z = -2.4f; z < 2.45f; z += 0.16f)
                {
                    var child = new Vec3(x, 1, z);
                    if (room.Raised[0].Covers(child) || room.Ways.IsStraightSafe(child, child))
                        continue;
                    float edge = Math.Min(0.48f, Flat.EdgeDistance(floor, child) - 0.01f), box = Math.Min(0.19f, Flat.DistanceTo(room.Raised[0], child) - 0.02f);
                    foreach (Vec3 place in room.Ways.HidingPlaces.Where((_, i) => i % 9 == 0))
                        if (room.Ways.Find(child, place) is SafeWay way)
                            for (float along = 0; along < way.Meters; along += 0.05f)
                            {
                                seen++;
                                Assert.GreaterOrEqual(Flat.EdgeDistance(floor, way.At(along)), edge, $"the edge, from {x:0.0}, {z:0.0}");
                                Assert.GreaterOrEqual(Flat.DistanceTo(room.Raised[0], way.At(along)), box, $"the box, from {x:0.0}, {z:0.0}");
                            }
                }
            Assert.Greater(seen, 1000);
        }

        [Test]
        public void The_way_back_never_goes_nearer_to_lower_ground_than_the_child_is()
        {
            // The floor goes on over it, as when the iPad draws a floor too large.
            RoomModel room = RoomOf(Line(0, -1.5f, 1.5f), RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 5, 5),
                RoomModelTests.Flat("cellar", SurfaceKind.Other, 1.4f, -0.5f, 0.3f, 0.3f, 0.3f));
            Assert.AreEqual(1, room.Lower.Count);
            var random = new Random(3);
            Vec3 Anywhere() => new Vec3((float)(random.NextDouble() * 4 - 1.5), 0, (float)(random.NextDouble() * 4 - 2));
            int seen = 0;
            for (int i = 0; i < 20000; i++)
            {
                Vec3 from = Anywhere(), to = Anywhere();
                if (!room.Ground.CanGoBack(from, to))
                    continue;
                seen++;
                float keep = Math.Min(0.5f, Flat.DistanceTo(room.Lower[0], from)) - 0.03f;
                for (float part = 0; part <= 1; part += 0.05f)
                    Assert.GreaterOrEqual(Flat.DistanceTo(room.Lower[0], SafeWay.Between(from, to, part)), keep, $"{from} to {to}");
            }
            Assert.Greater(seen, 500);
        }

        [Test]
        public void What_a_way_goes_over_is_never_taken_for_far_away()
        {
            var random = new Random(4);
            float Near(float middle, float by) => middle + (float)(random.NextDouble() * 2 - 1) * by;
            int over = 0;
            for (int i = 0; i < 20000; i++)
            {
                Vec3 a = new Vec3(Near(0, 2), 0, Near(0, 2)), b = new Vec3(Near(a.X, 2), 0, Near(a.Z, 2));
                RoomSurface[] things = { RoomModelTests.Flat("one", SurfaceKind.Other, Near(b.X, 0.5f), 0.4f, Near(b.Z, 0.5f), 0.2f, 0.6f),
                    RoomModelTests.Flat("other", SurfaceKind.Other, Near(0, 3), 0.4f, Near(0, 3), 1, 0.1f) };
                bool expected = things.Any(thing => Flat.GoesOver(a, b, thing.Outline));
                Assert.AreEqual(expected, SafeGround.GoesOverAny(things, a, b), $"{a} to {b}");
                over += expected ? 1 : 0;
            }
            Assert.Greater(over, 1000);
        }

        [Test]
        public void The_way_back_slides_along_an_open_edge_only_when_it_gets_no_nearer()
        {
            // The floor narrows: straight back to the safe ground would cut the corner where it ends.
            RoomModel room = RoomOf(Line(0, -1.5f, 0), new RoomSurface("floor", SurfaceKind.Floor, new Vec3(0, 0, 0), new Vec3(0, 1, 0), new[]
            {
                new Vec3(-2, 0, -2.5f), new Vec3(2, 0, -2.5f), new Vec3(2, 0, 0.2f), new Vec3(1.1f, 0, 0.2f), new Vec3(1.1f, 0, -0.4f),
                new Vec3(0.75f, 0, -0.4f), new Vec3(0.75f, 0, 1.2f), new Vec3(-2, 0, 1.2f),
            }));
            IReadOnlyList<Vec3> floor = room.Floors[0].Outline;
            for (float x = 1.15f; x < 1.96f; x += 0.05f)
                for (float z = -0.6f; z < 0.16f; z += 0.05f)
                {
                    var child = new Vec3(x, 1, z);
                    float edge = Math.Min(0.48f, Flat.EdgeDistance(floor, child) - 0.01f);
                    foreach (Vec3 place in room.Ways.HidingPlaces.Where((_, i) => i % 4 == 0))
                        if (room.Ways.Find(child, place) is SafeWay way)
                            for (float along = 0; along < way.Meters; along += 0.02f)
                                Assert.GreaterOrEqual(Flat.EdgeDistance(floor, way.At(along)), edge, $"from {x:0.00}, {z:0.00}");
                }
        }

        [Test]
        public void A_way_never_leaves_the_floor_near_where_the_grown_up_walked()
        {
            // A walk with a corner in it: straight across is floor that nobody looked at.
            List<Vec3> walk = Line(-2.5f, -2.5f, 2.5f).ToList();
            for (float x = -2.5f; x <= 2.5f; x += 0.25f)
                walk.Add(new Vec3(x, 1.4f, 2.5f));
            RoomModel room = RoomOf(walk, RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 8, 8));

            SafeWay way = room.Ways.Find(new Vec3(-2.5f, 1, -2.5f), new Vec3(2.5f, 0, 2.5f));

            for (float along = 0; along < way.Meters; along += 0.05f)
                Assert.LessOrEqual(walk.Min(step => Flat.Distance(step, way.At(along))), 1.01f);
            Assert.IsFalse(room.Ways.IsStraightSafe(new Vec3(-2.5f, 1, -2.5f), new Vec3(2.5f, 0, 2.5f)));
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
            Assert.IsFalse(room.Ways.ContinueFloor(5));
            frames = 1;
            while (!room.Ways.ContinueFloor(5))
                frames++;
            Assert.That(frames, Is.InRange(3, 60));
        }
    }
}
