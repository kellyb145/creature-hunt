using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;

namespace CreatureHunt.Tests
{
    /// <summary>How exact the checks are, in meters.</summary>
    static class Exact
    {
        public const double Slack = 0.03;

        // Half the widest gap between two pieces of floor that may lie under a bush, log or box.
        public const double SeamMeters = 0.05;
    }

    // A flat rectangle seen from above, turned by any angle. Height is measured from the real floor.
    sealed class Slab
    {
        public double X, Z, HalfWidth, HalfDepth, Turn, Height;

        // How much it rises for each metre along its depth, and whether it came with no outline. It then stands for a circle.
        public double Slope;
        public bool HasNoOutline;

        public double Top => Height + Math.Abs(Slope) * HalfDepth;
        public double Bottom => Height - Math.Abs(Slope) * HalfDepth;

        (double, double) Local(double x, double z)
        {
            double dx = x - X, dz = z - Z, c = Math.Cos(Turn), s = Math.Sin(Turn);
            return (dx * c + dz * s, -dx * s + dz * c);
        }

        public double DistanceTo(double x, double z)
        {
            (double a, double b) = Local(x, z);
            if (HasNoOutline)
                return Math.Max(0, Math.Sqrt(a * a + b * b) - 1);
            double outA = Math.Max(0, Math.Abs(a) - HalfWidth), outB = Math.Max(0, Math.Abs(b) - HalfDepth);
            return Math.Sqrt(outA * outA + outB * outB);
        }

        /// <summary>How far a place is from the nearest edge, or less than 0 outside.</summary>
        public double MetersInside(double x, double z)
        {
            (double a, double b) = Local(x, z);
            return Math.Min(HalfWidth - Math.Abs(a), HalfDepth - Math.Abs(b));
        }

        public (double x, double z) Corner(int a, int b)
        {
            double c = Math.Cos(Turn), s = Math.Sin(Turn), la = a * HalfWidth, lb = b * HalfDepth;
            return (X + la * c - lb * s, Z + la * s + lb * c);
        }
    }

    // Something upright from one place to another.
    sealed class Panel
    {
        public double X1, Z1, X2, Z2;

        // From one end (0) to the other (1), each part with its own lowest and highest place. A doorway is a part that is
        // only there above the door.
        public (double from, double to, double bottom, double top)[] Parts;

        // The floor's own height is only known to a few centimetres.
        static bool IsTall((double from, double to, double bottom, double top) part) => part.top >= 1.5 - Exact.Slack && part.bottom <= 0.5 + Exact.Slack;

        // A creature reaches 0.25 m from its middle, and children step round a bush, log or box.
        public bool IsTooNear(double x, double z, bool hasProp) => Parts.Any(part =>
            DistanceTo(x, z, part.from, part.to) < (IsTall(part) ? hasProp ? 0.5 : 0.25 : hasProp ? 0.75 : 0.5) - Exact.Slack);

        public bool IsTallBetween(double ax, double az, double bx, double bz)
        {
            foreach ((double from, double to, double bottom, double top) part in Parts)
                if (IsTall(part) && IsBetween(ax, az, bx, bz, part.from, part.to))
                    return true;
            return false;
        }

        public double DistanceTo(double x, double z)
        {
            double nearest = double.PositiveInfinity;
            foreach ((double from, double to, double _, double _) in Parts)
                nearest = Math.Min(nearest, DistanceTo(x, z, from, to));
            return nearest;
        }

        double DistanceTo(double x, double z, double from, double to)
        {
            double dx = X2 - X1, dz = Z2 - Z1;
            double part = Math.Max(from, Math.Min(to, ((x - X1) * dx + (z - Z1) * dz) / (dx * dx + dz * dz)));
            return Math.Sqrt(Math.Pow(X1 + part * dx - x, 2) + Math.Pow(Z1 + part * dz - z, 2));
        }

        // Solves where the two lines meet.
        public bool IsBetween(double ax, double az, double bx, double bz, double from = 0, double to = 1)
        {
            double rx = bx - ax, rz = bz - az, sx = X2 - X1, sz = Z2 - Z1, d = rx * sz - rz * sx;
            if (Math.Abs(d) < 1e-12)
                return false;
            double t = ((X1 - ax) * sz - (Z1 - az) * sx) / d, u = ((X1 - ax) * rz - (Z1 - az) * rx) / d;
            return t >= 0 && t <= 1 && u >= from && u <= to;
        }
    }

    // A room, what the scan made of it, and where the grown-up really walked.
    sealed class World
    {
        public readonly List<Slab> Floor = new List<Slab>();
        public readonly List<Slab> Things = new List<Slab>();
        public readonly List<Panel> Panels = new List<Panel>();
        public readonly List<(double x, double z)> Walk = new List<(double, double)>();
        public readonly List<(object thing, SurfaceKind label)> Seen = new List<(object, SurfaceKind)>();
        public double FloorY;

        // The surfaces as the iPad gives them when its idea of the room is shifted.
        public List<RoomSurface> Surfaces(double shiftX = 0, double shiftZ = 0, double shiftY = 0) => Seen.Select((seen, i) =>
        {
            Vec3 P(double x, double y, double z) => new Vec3((float)(x + shiftX), (float)(FloorY + y + shiftY), (float)(z + shiftZ));
            if (seen.thing is Slab slab)
            {
                double steep = Math.Sqrt(1 + slab.Slope * slab.Slope);
                return new RoomSurface("s" + i, seen.label, P(slab.X, slab.Height, slab.Z), new Vec3((float)(Math.Sin(slab.Turn) * slab.Slope / steep),
                        (float)(1 / steep), (float)(-Math.Cos(slab.Turn) * slab.Slope / steep)),
                    slab.HasNoOutline ? new Vec3[0] : new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(c =>
                    {
                        (double x, double z) = slab.Corner(c.Item1, c.Item2);
                        return P(x, slab.Height + c.Item2 * slab.HalfDepth * slab.Slope, z);
                    }).ToArray());
            }
            var panel = (Panel)seen.thing;
            double dx = panel.X2 - panel.X1, dz = panel.Z2 - panel.Z1, length = Math.Sqrt(dx * dx + dz * dz);
            return new RoomSurface("p" + i, seen.label, P((panel.X1 + panel.X2) / 2, 1, (panel.Z1 + panel.Z2) / 2),
                new Vec3((float)(-dz / length), 0, (float)(dx / length)),
                // There along the bottom and back along the top.
                panel.Parts.SelectMany(part => new[] { (part.from, part.bottom), (part.to, part.bottom) })
                    .Concat(panel.Parts.Reverse().SelectMany(part => new[] { (part.to, part.top), (part.from, part.top) }))
                    .Select(c => P(panel.X1 + dx * c.Item1, c.Item2, panel.Z1 + dz * c.Item1)).ToArray());
        }).ToList();

        // Everything here is asked millions of times, so it is sorted once and then gone through with plain loops.
        Slab[] seenThings;
        Panel[] seenPanels;

        Slab[] SeenThings => seenThings ??= Seen.Select(seen => seen.thing).OfType<Slab>().Where(slab => slab.Top > 0.10 || slab.Bottom < -0.10).ToArray();
        Panel[] SeenPanels => seenPanels ??= Seen.Select(seen => seen.thing).OfType<Panel>().ToArray();

        bool IsFloor(double x, double z)
        {
            for (int i = 0; i < Floor.Count; i++)
                if (Floor[i].MetersInside(x, z) >= 0)
                    return true;
            return false;
        }

        bool IsWallBetween(double fromX, double fromZ, double x, double z)
        {
            foreach (Panel panel in SeenPanels)
                if (panel.IsTallBetween(fromX, fromZ, x, z))
                    return true;
            return false;
        }

        /// <summary>
        /// True when something big and flat lies lower than the floor, right beside the walk. One place on the walk is not
        /// enough, as the game leaves out a reading that came just before or after a wild one.
        /// </summary>
        bool IsFloorInDoubt(List<(double x, double z)> walk) => Seen.Select(seen => seen.thing).OfType<Slab>().Any(slab => slab.Slope == 0 && !slab.HasNoOutline
            && slab.Height < -0.15 && 4 * slab.HalfWidth * slab.HalfDepth > 0.31 && walk.Count(step => slab.DistanceTo(step.x, step.z) < 0.2) >= 4);

        /// <summary>What is wrong with a creature here, or null.</summary>
        public string Problem(double x, double y, double z, List<(double x, double z)> walk = null, bool hasProp = false, double heightSlack = 0.001)
        {
            double away = hasProp ? 0.75 : 0.5;
            walk ??= Walk;
            if (IsFloorInDoubt(walk))
                return "the real floor may be lower";
            if (!Floor.Any(slab => slab.DistanceTo(x, z) <= 0 && Math.Abs(FloorY + slab.Height - y) < heightSlack))
                return "not on the floor";
            foreach (Slab thing in SeenThings)
                if (thing.DistanceTo(x, z) < away - Exact.Slack)
                    return thing.Height < 0 ? "near a seen drop" : "near something raised";
            foreach (Panel panel in SeenPanels)
                if (panel.IsTooNear(x, z, hasProp))
                    return "near something upright";
            for (double r = 0.05; r <= away - Exact.Slack; r += 0.05)
                for (int i = 0; i < 24; i++)
                {
                    double qx = x + r * Math.Cos(i * Math.PI / 12), qz = z + r * Math.Sin(i * Math.PI / 12);
                    // What is drawn stands on floor all over, not above a hole in it.
                    if (r <= (hasProp ? 0.36 : 0.21) && !IsFloor(qx, qz) && !IsFloorSeam(qx, qz))
                        return "part of it is off the floor";
                    if (!IsFloor(qx, qz) && !IsWallBetween(x, z, qx, qz) && !IsSmallHole(qx, qz))
                        return "near an edge without a wall";
                }
            return walk.Any(step => IsWay(step.x, step.z, x, z)) ? null : "no safe way there";
        }

        /// <summary>How far a child here is from the nearest thing to bump into. More than half a metre counts as that.</summary>
        public double FromThings(double x, double z)
        {
            double nearest = 0.5;
            foreach (Slab thing in SeenThings)
                if (thing.Height > 0 || thing.Top > 0.10)
                    nearest = Math.Min(nearest, thing.DistanceTo(x, z));
            foreach (Panel panel in SeenPanels)
                nearest = Math.Min(nearest, panel.DistanceTo(x, z));
            return nearest;
        }

        /// <summary>How far a child here is from the nearest drop, seen or only possible, in the same way.</summary>
        public double FromDrops(double x, double z)
        {
            double nearest = 0.5;
            foreach (Slab thing in SeenThings)
                if (thing.Bottom < -0.10)
                    nearest = Math.Min(nearest, thing.DistanceTo(x, z));
            // Well inside one piece of floor there is no edge to look for.
            foreach (Slab slab in Floor)
                if (slab.MetersInside(x, z) >= nearest)
                    return nearest;
            for (double r = 0; r < nearest; r += 0.02)
                for (int i = 0; i < 90; i++)
                {
                    double qx = x + r * Math.Cos(i * Math.PI / 45), qz = z + r * Math.Sin(i * Math.PI / 45);
                    if (!IsFloor(qx, qz) && !IsWallBetween(x, z, qx, qz) && !IsSmallHole(qx, qz))
                        return r;
                }
            return nearest;
        }

        // Two pieces of floor that almost touch, by less than the game looks for.
        bool IsFloorSeam(double x, double z)
        {
            foreach (Slab slab in Floor)
                if (slab.DistanceTo(x, z) <= Exact.SeamMeters)
                    return true;
            return false;
        }

        // Some straight line through the place meets floor or a wall on both sides within 0.2 m in all.
        bool IsSmallHole(double x, double z)
        {
            double Until(double angle)
            {
                double dx = Math.Cos(angle), dz = Math.Sin(angle);
                for (double r = 0; r <= 0.22; r += 0.01)
                    if (IsFloor(x + r * dx, z + r * dz) || IsWallBetween(x, z, x + r * dx, z + r * dz))
                        return r;
                return 9;
            }
            for (int i = 0; i < 36; i++)
            {
                double one = Until(i * Math.PI / 36);
                if (one < 9 && one + Until(i * Math.PI / 36 + Math.PI) <= 0.2 + Exact.Slack)
                    return true;
            }
            return false;
        }

        bool IsWay(double fromX, double fromZ, double x, double z)
        {
            double length = Math.Sqrt((x - fromX) * (x - fromX) + (z - fromZ) * (z - fromZ)), missing = 0;
            if (length > 1.0 + Exact.Slack || SeenPanels.Any(panel => panel.IsBetween(fromX, fromZ, x, z)))
                return false;
            const int parts = 100;
            for (int i = 0; i <= parts; i++)
            {
                double px = fromX + (x - fromX) * i / parts, pz = fromZ + (z - fromZ) * i / parts;
                foreach (Slab thing in SeenThings)
                    if (thing.DistanceTo(px, pz) <= 0)
                        return false;
                missing = IsFloor(px, pz) ? 0 : missing + length / parts;
                if (missing > 0.2 + Exact.Slack)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Makes rooms and bad scans of them: wrong, missing and swapped labels, holes in the floor, drops that were seen and drops
    /// that were not, gates, doorways and low parts in walls, things that lean, and things without an outline. It works out
    /// distances by itself, from tilted rectangles, and shares no code with the game on purpose.
    /// </summary>
    static class MadeUpRooms
    {
        public static double Between(Random random, double from, double to) => from + random.NextDouble() * (to - from);

        public static World Make(Random random)
        {
            var world = new World { FloorY = -Between(random, 1.2, 1.6) };
            double width = Between(random, 2, 6), depth = Between(random, 2, 6), turn = Between(random, 0, Math.PI);
            (double x, double z) Turned(double a, double b) => (a * Math.Cos(turn) - b * Math.Sin(turn), a * Math.Sin(turn) + b * Math.Cos(turn));
            Slab Slab(double a0, double a1, double b0, double b1, double height, double extraTurn = 0)
            {
                (double x, double z) = Turned((a0 + a1) / 2, (b0 + b1) / 2);
                return new Slab { X = x, Z = z, HalfWidth = (a1 - a0) / 2, HalfDepth = (b1 - b0) / 2, Turn = turn + extraTurn, Height = height };
            }
            Panel Panel(double a0, double b0, double a1, double b1, double bottom, double top)
            {
                (double x1, double z1) = Turned(a0, b0);
                (double x2, double z2) = Turned(a1, b1);
                return new Panel { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Parts = new[] { (0.0, 1.0, bottom, top) } };
            }
            SurfaceKind AnyLabel() => (SurfaceKind)random.Next(5);
            void See(object thing, SurfaceKind label) => world.Seen.Add((thing, random.Next(4) == 0 ? AnyLabel() : label));

            // The floor, in up to three pieces. Between them is a small hole of the scan, or a wide one, or a drop that was seen.
            SurfaceKind floorLabel = random.Next(4) == 0 ? SurfaceKind.Other : SurfaceKind.Floor;
            double from = -depth / 2;
            for (int pieces = 1 + random.Next(3); pieces > 0; pieces--)
            {
                double to = pieces == 1 ? depth / 2 : Between(random, from, depth / 2);
                if (to - from < 0.3)
                    continue;
                Slab piece = Slab(-width / 2, width / 2, from, to, Between(random, -0.02, 0.02));
                world.Floor.Add(piece);
                world.Seen.Add((piece, floorLabel));
                double gap = random.Next(2) == 0 ? Between(random, 0, 0.18) : Between(random, 0.25, 0.7);
                if (pieces > 1 && random.Next(3) == 0)
                    See(Slab(-width / 2, width / 2, to, to + gap, -Between(random, 0.13, 1.5)), AnyLabel());
                from = to + gap;
            }

            // Each side of the room: a wall, a wall with a doorway, a gate, stairs that were seen, or an edge that nobody noticed.
            for (int side = 0; side < 4; side++)
            {
                bool isAlong = side < 2;
                double half = (isAlong ? width : depth) / 2, away = (isAlong ? depth : width) / 2 * (side % 2 == 0 ? 1 : -1);
                Panel Side(double p, double q, double top) => isAlong ? Panel(p, away, q, away, 0, top) : Panel(away, p, away, q, 0, top);
                int what = random.Next(8);
                if (what >= 6)
                {
                    // One outline with a doorway in it, or with a part as low as a railing, or that is only there higher up.
                    double begin = random.Next(4) == 0 ? 0 : Between(random, 0, 0.6), end = random.Next(4) == 0 ? 1 : begin + Between(random, 0.15, 0.4);
                    int kind = random.Next(3);
                    double bottom = kind == 0 ? Between(random, 1.9, 2.2) : kind == 1 ? 0 : Between(random, 0.6, 1.4), top = kind == 1 ? Between(random, 0.1, 1.4) : 2.4;
                    Panel whole = Side(-half, half, 2.4);
                    whole.Parts = new[] { (0, begin, 0, 2.4), (begin, end, bottom, top), (end, 1, 0, 2.4) }.Where(part => part.Item2 > part.Item1).ToArray();
                    See(whole, SurfaceKind.Wall);
                }
                if (what <= 1)
                    See(Side(-half, half, 2.4), SurfaceKind.Wall);
                if (what == 2)
                {
                    double door = Between(random, -half, half - 0.7);
                    if (door > -half + 0.1)
                        See(Side(-half, door, 2.4), SurfaceKind.Wall);
                    if (door + 0.7 < half - 0.1)
                        See(Side(door + 0.7, half, 2.4), SurfaceKind.Wall);
                }
                if (what == 3)
                    See(Side(-half, half, Between(random, 0.4, 1.4)), AnyLabel());
                if (what == 4)
                {
                    double down = -Between(random, 0.13, 1.2), edge = Math.Abs(away), sign = Math.Sign(away);
                    double near = sign > 0 ? edge : -edge - 1;
                    See(isAlong ? Slab(-half, half, near, near + 1, down) : Slab(near, near + 1, -half, half, down), SurfaceKind.Floor);
                }
            }

            // Tables, beds and stoves with any label at all, some of them not on straight, and gates across the room.
            for (int i = random.Next(6); i > 0; i--)
            {
                double a = Between(random, -width / 2, width / 2), b = Between(random, -depth / 2, depth / 2);
                double w = Between(random, 0.2, 1.1), d = Between(random, 0.2, 1.1);
                Slab thing = Slab(a - w, a + w, b - d, b + d, random.Next(6) == 0 ? -Between(random, 0.13, 0.5) : Between(random, 0.13, 1.3), Between(random, 0, 1.5));
                world.Things.Add(thing);
                See(thing, AnyLabel());
            }
            for (int i = random.Next(3); i > 0; i--)
            {
                double a = Between(random, -width / 2, width / 2), b = Between(random, -depth / 2, depth / 2), length = Between(random, 0.5, 3);
                See(random.Next(2) == 0 ? Panel(a, b, a + length, b, 0, Between(random, 0.35, 2.4)) : Panel(a, b, a, b + length, 0, Between(random, 0.35, 2.4)), AnyLabel());
            }

            // Things that slope or lean, things so low that they are easy to miss, and things without an outline.
            if (random.Next(3) == 0)
            {
                double a = Between(random, -width / 2, width / 2), b = Between(random, -depth / 2, depth / 2);
                Slab thing = Slab(a - 0.4, a + 0.4, b - 0.4, b + 0.4, Between(random, -0.6, 0.8), Between(random, 0, 1.5));
                thing.Slope = Math.Tan(Between(random, 13, 75) * Math.PI / 180) * (random.Next(2) == 0 ? 1 : -1);
                world.Things.Add(thing);
                See(thing, AnyLabel());
            }
            if (random.Next(3) == 0)
            {
                double a = Between(random, -width / 2, width / 2), b = Between(random, -depth / 2, depth / 2);
                See(Panel(a, b, a + Between(random, 0.2, 2), b, 0, Between(random, 0.03, 0.3)), AnyLabel());
            }
            if (random.Next(6) == 0)
            {
                double a = Between(random, -width / 2, width / 2), b = Between(random, -depth / 2, depth / 2);
                Slab thing = Slab(a - 0.1, a + 0.1, b - 0.1, b + 0.1, random.Next(3) == 0 ? -Between(random, 0.13, 1) : Between(random, 0.13, 1.3));
                thing.HasNoOutline = true;
                See(thing, AnyLabel());
            }

            // The grown-up walks about on the first piece of floor, round the things.
            Slab start = world.Floor[0];
            bool IsFree(double x, double z) => start.DistanceTo(x, z) <= 0 && world.Things.All(thing => thing.DistanceTo(x, z) > 0.05);
            for (int tries = 0; tries < 400 && world.Walk.Count < 80; tries++)
            {
                double x, z;
                if (world.Walk.Count == 0)
                {
                    (x, z) = Turned(Between(random, -width / 2, width / 2), Between(random, -depth / 2, depth / 2));
                }
                else
                {
                    (double lastX, double lastZ) = world.Walk[world.Walk.Count - 1];
                    double angle = Between(random, 0, 2 * Math.PI), step = Between(random, 0.1, 0.4);
                    (x, z) = (lastX + step * Math.Cos(angle), lastZ + step * Math.Sin(angle));
                }
                if (IsFree(x, z))
                    world.Walk.Add((x, z));
            }
            return world;
        }

        /// <summary>What is wrong with the first of these creatures that is in a doubtful place, or null.</summary>
        public static string Placed(World world, IEnumerable<HiddenCreature> creatures, double shiftX = 0, double shiftZ = 0, List<(double x, double z)> walk = null)
        {
            foreach (HiddenCreature creature in creatures)
            {
                Vec3 p = creature.Pose.Position;
                string problem = world.Problem(p.X - shiftX, p.Y, p.Z - shiftZ, walk, creature.Prop != PropKind.None);
                if (problem != null)
                    return $"{problem} at ({p.X - shiftX:0.00}, {p.Z - shiftZ:0.00})";
            }
            return null;
        }
    }
}
