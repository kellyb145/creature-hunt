using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// A creature has wings and a tail, and a bush, log or box takes room too. The numbers are written out here on purpose:
    /// CreatureLookTests checks that no creature or prop is bigger than they say.
    /// </summary>
    public class RoomForBodiesTests
    {
        const float Rounding = 0.001f;
        const double Body = 0.25, Prop = 0.40, RoundProp = 0.75;

        static RoomSurface Level(string id, SurfaceKind kind, float y, float minX, float maxX, float minZ, float maxZ) =>
            RoomModelTests.Flat(id, kind, (minX + maxX) / 2, y, (minZ + maxZ) / 2, maxX - minX, maxZ - minZ);

        static RoomSurface Upright(string id, float z, float minX, float maxX, float top) =>
            new RoomSurface(id, SurfaceKind.Wall, new Vec3((minX + maxX) / 2, top / 2, z), new Vec3(0, 0, -1), new[]
                { new Vec3(minX, 0, z), new Vec3(minX, top, z), new Vec3(maxX, top, z), new Vec3(maxX, 0, z) });

        // The walk is along X at z = 0, and the floor ends far away except at the side that is tried.
        static IReadOnlyList<Spot> SpotsIn(params RoomSurface[] surfaces)
        {
            var safe = new SafeArea();
            for (int i = 0; i <= 12; i++)
                safe.AddStep(new Vec3(-1.5f + i * 0.25f, 1.4f, 0));
            IReadOnlyList<Spot> spots = SpotFinder.Find(new RoomModel(surfaces, safe), new Vec3(0, 1.4f, 0));
            Assert.IsNotEmpty(spots.Where(spot => spot.Prop != PropKind.None), "no prop anywhere, so this would say nothing");
            return spots;
        }

        static float Highest(IEnumerable<Spot> spots, bool withProp) =>
            spots.Where(spot => (spot.Prop != PropKind.None) == withProp).Max(spot => spot.Pose.Position.Z);

        [Test]
        public void A_creature_beside_a_wall_has_room_for_its_wings_and_tail()
        {
            foreach (float wall in new[] { 0.6f, 0.65f, 0.7f, 0.74f, 0.76f, 0.9f })
                foreach (Spot spot in SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, wall), Upright("wall", wall, -3, 3, 2.4f)))
                    Assert.LessOrEqual(spot.Pose.Position.Z, wall - Body + Rounding, $"wall at {wall}");
        }

        [Test]
        public void No_part_of_a_creature_is_off_the_floor_that_was_seen()
        {
            // The scan stopped a little before the wall. What lies between is not known.
            foreach (Spot spot in SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 0.7f), Upright("wall", 0.88f, -3, 3, 2.4f)))
                Assert.LessOrEqual(spot.Pose.Position.Z, 0.7 - Body + Rounding);
        }

        [Test]
        public void A_prop_keeps_further_from_an_open_edge_than_a_creature_alone()
        {
            IReadOnlyList<Spot> spots = SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 1));

            Assert.AreEqual(0.5f, Highest(spots, false), Rounding);
            Assert.AreEqual(0.25f, Highest(spots, true), Rounding);
        }

        [Test]
        public void A_prop_keeps_further_from_a_seen_drop()
        {
            // Too small a drop to put the floor itself in doubt.
            IReadOnlyList<Spot> spots = SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3),
                Level("drop", SurfaceKind.Other, -0.5f, -0.2f, 0.2f, 1, 1.4f));

            foreach (Spot spot in spots.Where(spot => spot.Prop != PropKind.None))
                Assert.GreaterOrEqual(Away(spot, -0.2, 0.2, 1, 1.4), RoundProp - Rounding);
        }

        [Test]
        public void A_prop_keeps_further_from_a_stove_or_a_gate([Values] bool isGate)
        {
            RoomSurface thing = isGate ? Upright("gate", 1, -0.5f, 0.5f, 0.8f) : Level("stove", SurfaceKind.Table, 0.9f, -0.5f, 0.5f, 1, 1.6f);
            foreach (Spot spot in SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 3), thing).Where(spot => spot.Prop != PropKind.None))
                Assert.GreaterOrEqual(Away(spot, -0.5, 0.5, 1, isGate ? 1 : 1.6), RoundProp - Rounding);
        }

        [Test]
        public void A_prop_stands_on_floor_that_was_seen_all_over()
        {
            // A hole of 0.18 m that is forgiven on the way, right where the bush would stand.
            IReadOnlyList<Spot> spots = SpotsIn(Level("near", SurfaceKind.Floor, 0, -3, 3, -3, 0.30f), Level("far", SurfaceKind.Floor, 0, -3, 3, 0.48f, 3));

            foreach (Spot spot in spots.Where(spot => spot.Prop != PropKind.None))
                Assert.IsTrue(spot.Pose.Position.Z <= 0.30 - Prop + 0.02 || spot.Pose.Position.Z >= 0.48 + Prop - 0.02, $"{spot.Pose.Position.Z}");
        }

        [Test]
        public void Where_a_prop_does_not_fit_the_creature_can_still_stand_in_the_open()
        {
            IReadOnlyList<Spot> spots = SpotsIn(Level("floor", SurfaceKind.Floor, 0, -3, 3, -3, 1));

            Assert.IsTrue(spots.Any(spot => spot.Band == Band.Open && spot.Pose.Position.Z > 0.4f));
            Assert.IsFalse(spots.Any(spot => spot.Band != Band.Open && spot.Pose.Position.Z > 0.4f));
        }

        [Test]
        public void Every_practice_room_that_had_props_still_has_them()
        {
            foreach (PracticeRoom room in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
                foreach (PropKind prop in new[] { PropKind.Bush, PropKind.Log, PropKind.Box })
                    Assert.IsTrue(SpotFinder.Find(RoomModelTests.ModelOf(room), room.Walk[0]).Any(spot => spot.Prop == prop), $"{room.Name}: {prop}");
        }

        static double Away(Spot spot, double minX, double maxX, double minZ, double maxZ)
        {
            Vec3 p = spot.Pose.Position;
            double dx = Math.Max(0, Math.Max(minX - p.X, p.X - maxX)), dz = Math.Max(0, Math.Max(minZ - p.Z, p.Z - maxZ));
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
