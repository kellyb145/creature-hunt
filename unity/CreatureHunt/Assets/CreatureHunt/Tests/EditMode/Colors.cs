using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>What a grown-up sees colored on the floor of a room, worked out from the pieces that are drawn.</summary>
    sealed class Colors
    {
        // Two pieces that touch leave no gap, whatever the rounding.
        const float Rounding = 0.001f, Bucket = 0.5f;

        readonly Dictionary<(int, int), List<(Vec3 middle, float width, float depth)>> pieces = new Dictionary<(int, int), List<(Vec3, float, float)>>();
        readonly RoomModel room;

        public readonly IReadOnlyList<(Vec3 middle, float width, float depth)> Yellow;

        public Colors(RoomModel room)
        {
            this.room = room;
            Yellow = room.Ways.OtherFloor.Select(piece => (piece.Middle, piece.Width, piece.Depth)).ToList();
            foreach ((Vec3 middle, float width, float depth) piece in Yellow.Concat(room.Ways.HidingPlaces.Select(p => (p, SafeGround.Grid, SafeGround.Grid))))
            {
                (int x, int z) = BucketOf(piece.middle);
                if (!pieces.TryGetValue((x, z), out var here))
                    pieces[(x, z)] = here = new List<(Vec3, float, float)>();
                here.Add(piece);
            }
        }

        static (int, int) BucketOf(Vec3 p) => ((int)Math.Floor(p.X / Bucket), (int)Math.Floor(p.Z / Bucket));

        public bool Covers(Vec3 p)
        {
            (int x, int z) = BucketOf(p);
            for (int i = x - 1; i <= x + 1; i++)
                for (int j = z - 1; j <= z + 1; j++)
                    if (pieces.TryGetValue((i, j), out var here) && here.Any(piece =>
                        Math.Abs(p.X - piece.middle.X) <= piece.width / 2 + Rounding && Math.Abs(p.Z - piece.middle.Z) <= piece.depth / 2 + Rounding))
                        return true;
            return false;
        }

        /// <summary>
        /// From many colored places, also right at the edge of the color: every way to a hiding place, and every straight line a child
        /// may be told to walk, lies over color all along.
        /// </summary>
        /// <returns>How many ways and straight lines were looked at.</returns>
        public (int ways, int lines) AssertAllHintsStayOnColor(string name, int eachStand = 1, int eachPlace = 9)
        {
            const float inside = 0.98f, apart = 0.03f;
            int ways = 0, lines = 0, number = 0;
            List<Vec3> places = room.Ways.HidingPlaces.Where((_, i) => i % eachPlace == 0).ToList();
            foreach ((Vec3 middle, float width, float depth) in pieces.Values.SelectMany(here => here))
                foreach ((float x, float z) in new[] { (0f, 0f), (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                {
                    if (number++ % eachStand != 0)
                        continue;
                    var child = new Vec3(middle.X + x * width / 2 * inside, 1, middle.Z + z * depth / 2 * inside);
                    foreach (Vec3 place in places)
                    {
                        SafeWay way = room.Ways.Find(child, place);
                        for (float along = 0; way != null && along <= way.Meters; along += apart)
                            Assert.IsTrue(Covers(way.At(along)), Where(name + ": the way", child, place, way.At(along)));
                        ways += way == null ? 0 : 1;
                        if (!room.Ways.IsStraightSafe(child, place))
                            continue;
                        lines++;
                        int parts = (int)Math.Ceiling(Flat.Distance(child, place) / apart);
                        for (int i = 0; i <= parts; i++)
                        {
                            float part = (float)i / Math.Max(1, parts);
                            var here = new Vec3(child.X + (place.X - child.X) * part, 0, child.Z + (place.Z - child.Z) * part);
                            Assert.IsTrue(Covers(here), Where(name + ": the straight line", child, place, here));
                        }
                    }
                }
            return (ways, lines);
        }

        static string Where(string what, Vec3 from, Vec3 to, Vec3 here) =>
            $"{what} from {from.X:0.000}, {from.Z:0.000} to {to.X:0.000}, {to.Z:0.000} has no color at {here.X:0.000}, {here.Z:0.000}";
    }
}
