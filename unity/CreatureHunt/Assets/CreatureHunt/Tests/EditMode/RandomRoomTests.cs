using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Thousands of made-up rooms, badly scanned: wrong, missing and swapped labels, holes in the floor, drops that were seen
    /// and drops that were not, gates, doorways and low parts in walls, things that lean, things without an outline, and an iPad
    /// that loses its place. Every creature is then checked against the room.
    /// The checker works out distances by itself, from tilted rectangles, and shares no code with the game on purpose.
    /// </summary>
    public class RandomRoomTests
    {
        const int Rooms = 500;
        const int RoomsWithJumps = 40;
        const int RoomsWithChild = 260, FirstRoomWithChild = 200000;
        const int FirstRoomWithJumps = 100000;
        const int RoomsWithColors = 100;
        const double Slack = 0.03;

        // Half the widest gap between two pieces of floor that may lie under a bush, log or box.
        const double SeamMeters = 0.05;

        static readonly GamePhase[] Phases = { GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party };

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
            static bool IsTall((double from, double to, double bottom, double top) part) => part.top >= 1.5 - Slack && part.bottom <= 0.5 + Slack;

            // A creature reaches 0.25 m from its middle, and children step round a bush, log or box.
            public bool IsTooNear(double x, double z, bool hasProp) => Parts.Any(part =>
                DistanceTo(x, z, part.from, part.to) < (IsTall(part) ? hasProp ? 0.5 : 0.25 : hasProp ? 0.75 : 0.5) - Slack);

            public bool IsTallBetween(double ax, double az, double bx, double bz) => Parts.Any(part => IsTall(part) && IsBetween(ax, az, bx, bz, part.from, part.to));

            public double DistanceTo(double x, double z) => Parts.Min(part => DistanceTo(x, z, part.from, part.to));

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
            public List<RoomSurface> Surfaces(double shiftX = 0, double shiftZ = 0) => Seen.Select((seen, i) =>
            {
                Vec3 P(double x, double y, double z) => new Vec3((float)(x + shiftX), (float)(FloorY + y), (float)(z + shiftZ));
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

            IEnumerable<Slab> SeenThings => Seen.Select(seen => seen.thing).OfType<Slab>().Where(slab => slab.Top > 0.10 || slab.Bottom < -0.10);
            IEnumerable<Panel> SeenPanels => Seen.Select(seen => seen.thing).OfType<Panel>();

            bool IsFloor(double x, double z) => Floor.Any(slab => slab.DistanceTo(x, z) <= 0);

            /// <summary>
            /// True when something big and flat lies lower than the floor, right beside the walk. One place on the walk is not
            /// enough, as the game leaves out a reading that came just before or after a wild one.
            /// </summary>
            bool IsFloorInDoubt(List<(double x, double z)> walk) => Seen.Select(seen => seen.thing).OfType<Slab>().Any(slab => slab.Slope == 0 && !slab.HasNoOutline
                && slab.Height < -0.15 && 4 * slab.HalfWidth * slab.HalfDepth > 0.31 && walk.Count(step => slab.DistanceTo(step.x, step.z) < 0.2) >= 4);

            /// <summary>What is wrong with a creature here, or null.</summary>
            public string Problem(double x, double y, double z, List<(double x, double z)> walk = null, bool hasProp = false)
            {
                double away = hasProp ? 0.75 : 0.5;
                walk ??= Walk;
                if (IsFloorInDoubt(walk))
                    return "the real floor may be lower";
                if (!Floor.Any(slab => slab.DistanceTo(x, z) <= 0 && Math.Abs(FloorY + slab.Height - y) < 0.001))
                    return "not on the floor";
                foreach (Slab thing in SeenThings)
                    if (thing.DistanceTo(x, z) < away - Slack)
                        return thing.Height < 0 ? "near a seen drop" : "near something raised";
                foreach (Panel panel in SeenPanels)
                    if (panel.IsTooNear(x, z, hasProp))
                        return "near something upright";
                for (double r = 0.05; r <= away - Slack; r += 0.05)
                    for (int i = 0; i < 24; i++)
                    {
                        double qx = x + r * Math.Cos(i * Math.PI / 12), qz = z + r * Math.Sin(i * Math.PI / 12);
                        // What is drawn stands on floor all over, not above a hole in it.
                        if (r <= (hasProp ? 0.36 : 0.21) && !IsFloor(qx, qz) && !IsFloorSeam(qx, qz))
                            return "part of it is off the floor";
                        if (!IsFloor(qx, qz) && !SeenPanels.Any(panel => panel.IsTallBetween(x, z, qx, qz)) && !IsSmallHole(qx, qz))
                            return "near an edge without a wall";
                    }
                return walk.Any(step => IsWay(step.x, step.z, x, z)) ? null : "no safe way there";
            }

            /// <summary>How far a child here is from the nearest thing to bump into. More than half a metre counts as that.</summary>
            public double FromThings(double x, double z) => SeenThings.Where(thing => thing.Height > 0 || thing.Top > 0.10).Select(thing => thing.DistanceTo(x, z))
                .Concat(SeenPanels.Select(panel => panel.DistanceTo(x, z))).Append(0.5).Min();

            /// <summary>How far a child here is from the nearest drop, seen or only possible, in the same way.</summary>
            public double FromDrops(double x, double z)
            {
                double nearest = SeenThings.Where(thing => thing.Bottom < -0.10).Select(thing => thing.DistanceTo(x, z)).Append(0.5).Min();
                for (double r = 0; r < nearest; r += 0.02)
                    for (int i = 0; i < 90; i++)
                    {
                        double qx = x + r * Math.Cos(i * Math.PI / 45), qz = z + r * Math.Sin(i * Math.PI / 45);
                        if (!IsFloor(qx, qz) && !SeenPanels.Any(panel => panel.IsTallBetween(x, z, qx, qz)) && !IsSmallHole(qx, qz))
                            return r;
                    }
                return nearest;
            }

            // Two pieces of floor that almost touch, by less than the game looks for.
            bool IsFloorSeam(double x, double z) => Floor.Any(slab => slab.DistanceTo(x, z) <= SeamMeters);

            // Some straight line through the place meets floor or a wall on both sides within 0.2 m in all.
            bool IsSmallHole(double x, double z)
            {
                double Until(double angle)
                {
                    double dx = Math.Cos(angle), dz = Math.Sin(angle);
                    for (double r = 0; r <= 0.22; r += 0.01)
                        if (IsFloor(x + r * dx, z + r * dz) || SeenPanels.Any(panel => panel.IsTallBetween(x, z, x + r * dx, z + r * dz)))
                            return r;
                    return 9;
                }
                return Enumerable.Range(0, 36).Any(i => Until(i * Math.PI / 36) + Until(i * Math.PI / 36 + Math.PI) <= 0.2 + Slack);
            }

            bool IsWay(double fromX, double fromZ, double x, double z)
            {
                double length = Math.Sqrt((x - fromX) * (x - fromX) + (z - fromZ) * (z - fromZ)), missing = 0;
                if (length > 1.0 + Slack || SeenPanels.Any(panel => panel.IsBetween(fromX, fromZ, x, z)))
                    return false;
                const int parts = 100;
                for (int i = 0; i <= parts; i++)
                {
                    double px = fromX + (x - fromX) * i / parts, pz = fromZ + (z - fromZ) * i / parts;
                    if (SeenThings.Any(thing => thing.DistanceTo(px, pz) <= 0))
                        return false;
                    missing = IsFloor(px, pz) ? 0 : missing + length / parts;
                    if (missing > 0.2 + Slack)
                        return false;
                }
                return true;
            }
        }

        static double Between(Random random, double from, double to) => from + random.NextDouble() * (to - from);

        static World Make(Random random)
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

        static string Placed(World world, IEnumerable<HiddenCreature> creatures, double shiftX = 0, double shiftZ = 0, List<(double x, double z)> walk = null)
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

        [Test]
        public void No_creature_is_in_a_doubtful_place_in_any_random_room()
        {
            int played = 0, checkedCount = 0;
            for (int seed = 0; seed < Rooms; seed++)
            {
                var random = new Random(seed);
                World world = Make(random);
                var safe = new SafeArea();
                // Now and then one reading is wild, the first one too. One within half a metre of the reading before it looks
                // just like walking, and nothing here can tell the two apart.
                (double x, double z) before = (99, 99);
                foreach ((double x, double z) in world.Walk)
                {
                    double wildX = x + Between(random, 0.6, 3), wildZ = z + Between(random, -3, 3);
                    if (random.Next(12) == 0 && Math.Sqrt(Math.Pow(wildX - before.x, 2) + Math.Pow(wildZ - before.z, 2)) > 0.51)
                        safe.AddStep(new Vec3((float)wildX, 0, (float)wildZ));
                    before = (x, z);
                    safe.AddStep(new Vec3((float)x, 0, (float)z));
                }
                var room = new RoomModel(world.Surfaces(), safe);
                foreach (Spot spot in SpotFinder.Find(room, new Vec3(0, 0, 0)))
                {
                    checkedCount++;
                    Vec3 p = spot.Pose.Position;
                    Assert.IsNull(world.Problem(p.X, p.Y, p.Z, hasProp: spot.Prop != PropKind.None), $"room {seed} at ({p.X}, {p.Z})");
                }
                HuntPlan plan = HuntMaker.Make(room, (Level)(seed % 3), 8, new Vec3(0, 0, 0), Species.All, seed, new List<Vec3>());
                Assert.IsNull(Placed(world, plan.Creatures), $"room {seed}");
                played += plan.CanPlay ? 1 : 0;
            }
            Console.WriteLine($"{Rooms} rooms, {played} could be played, {checkedCount} places checked");
            Assert.Greater(played, Rooms / 10, "with hardly any places this test would say nothing");
        }

        // One person with an iPad in a made-up room, from the scan to the party, while the iPad's idea of the room can shift.
        sealed class Player
        {
            const double Frame = 0.1, Speed = 1.2;

            public readonly HuntGame Game;
            readonly World world;
            readonly Random random;
            double now, x, z, shiftX, shiftZ, scannedX, scannedZ;
            int roomNumber, at;
            bool tracking = true;
            List<RoomSurface> surfaces;
            HuntRound isChecked;

            // Every place this person was during the scan, also between two points of the walk.
            List<(double x, double z)> walked = new List<(double, double)>();

            readonly List<CueKind> cues = new List<CueKind>();

            public int Played, Shifts;

            // Of the child that walks straight at things: how often it was told to, was shown a ring, or was led round.
            public int Straight, Rings, Led;

            public Player(World world, int seed)
            {
                this.world = world;
                random = new Random(seed);
                Game = new HuntGame(Species.All, seed);
                surfaces = world.Surfaces();
                (x, z) = world.Walk[0];
                Frames(2);
            }

            void Tick()
            {
                Game.Tick(now += Frame, new SeekerLook(new Vec3((float)(x + shiftX), 0, (float)(z + shiftZ)), new Vec3(0, 1, 0), tracking), surfaces, roomNumber);
                if (Game.Phase == GamePhase.Scanning)
                    walked.Add((x, z));
                cues.Clear();
                while (Game.TryTakeCue(out Cue cue))
                {
                    cues.Add(cue.Kind);
                    if (cue.Kind == CueKind.ScanStarted || cue.Kind == CueKind.GrownUpAsked)
                    {
                        walked = new List<(double, double)> { (x, z) };
                        // As the iPad does: everything is seen anew, from the place it has now.
                        roomNumber++;
                        surfaces = world.Surfaces(shiftX, shiftZ);
                        (scannedX, scannedZ) = (shiftX, shiftZ);
                    }
                }
                if (!Game.ShowsCreatures)
                    return;
                Assert.IsTrue(tracking);
                Assert.IsTrue(scannedX == shiftX && scannedZ == shiftZ, "creatures of an old place still show");
                if (isChecked != Game.Round)
                    Assert.IsNull(Placed(world, Game.Round.Creatures, shiftX, shiftZ, walked));
                isChecked = Game.Round;
            }

            void Frames(int count)
            {
                for (; count > 0; count--)
                    Tick();
            }

            void WalkTo(double toX, double toZ)
            {
                double length = Math.Sqrt((toX - x) * (toX - x) + (toZ - z) * (toZ - z)), fromX = x, fromZ = z;
                int frames = (int)Math.Ceiling(length / (Speed * Frame));
                for (int i = 1; i <= frames; i++)
                {
                    (x, z) = (fromX + (toX - fromX) * i / frames, fromZ + (toZ - fromZ) * i / frames);
                    Tick();
                }
            }

            // Back and forth over the walk.
            void WalkOn(int steps)
            {
                for (; steps > 0; steps--)
                {
                    int count = world.Walk.Count, next = ++at % (2 * count - 2);
                    (double toX, double toZ) = world.Walk[next < count ? next : 2 * count - 2 - next];
                    WalkTo(toX, toZ);
                }
            }

            /// <summary>Plays on until the game is in this phase. False when this room is not good enough.</summary>
            public bool GoTo(GamePhase phase)
            {
                if (phase == GamePhase.Start)
                {
                    Game.GoToStart();
                    Tick();
                    return true;
                }
                if (Game.Phase != GamePhase.Scanning)
                {
                    Game.ScanNow();
                    Tick();
                }
                (double x, double z) first = world.Walk[at = 0];
                WalkTo(first.x, first.z);
                WalkOn(phase == GamePhase.Scanning ? random.Next(1, 60) : 2 * world.Walk.Count);
                if (phase == GamePhase.Scanning)
                    return true;
                Game.FinishScan();
                if (phase == GamePhase.Approving || Game.Phase != GamePhase.Approving)
                    return Game.Phase == GamePhase.Approving;
                for (int i = 0; i < 1000 && !Game.IsAreaReady; i++)
                    Tick();
                Game.Solve();
                Game.HoldApprove(true);
                Frames(22);
                Assert.AreEqual(GamePhase.Hunting, Game.Phase);
                Played++;
                int left = phase == GamePhase.Party ? 0 : random.Next(1, Game.Round.Creatures.Count + 1);
                foreach (HiddenCreature creature in Game.Round.Creatures)
                {
                    if (Game.Round.Left <= left)
                        break;
                    WalkTo(creature.Pose.Position.X - shiftX, creature.Pose.Position.Z - shiftZ);
                    Game.Tap(creature.Id);
                }
                return true;
            }

            /// <summary>
            /// A child that does not know better: it touches what it sees, walks straight at it when told to come closer or when
            /// there is a ring, and otherwise goes the way the arrow points. It must never get nearer to anything than is safe,
            /// or than it already was.
            /// </summary>
            public void WalkStraightAtEverything(int goals)
            {
                Game.IsInView = _ => true;
                for (int goal = 0; goal < goals && Game.Phase == GamePhase.Hunting; goal++)
                {
                    // On its own it strolls anywhere, also close by things.
                    WalkOn(random.Next(12));
                    HiddenCreature[] left = Game.Round.Creatures.Where(creature => !creature.IsFound).ToArray();
                    HiddenCreature wanted = left[random.Next(left.Length)];
                    Vec3 p = wanted.Pose.Position;
                    double things = Math.Min(0.2, world.FromThings(x, z));
                    // Right by a wall one place sees past its end and the next does not, so the places around count too.
                    double drops = new[] { (0.0, 0.0), (0.06, 0.0), (-0.06, 0.0), (0.0, 0.06), (0.0, -0.06) }.Min(near => world.FromDrops(x + near.Item1, z + near.Item2));
                    (double, double) begin = (x, z);
                    void Check(string how)
                    {
                        string where = $"{how}, from {begin} at ({x:0.00}, {z:0.00}) to ({p.X:0.00}, {p.Z:0.00})";
                        Assert.GreaterOrEqual(world.FromThings(x, z), things - 0.04, "into something, " + where);
                        Assert.GreaterOrEqual(world.FromDrops(x, z), drops - 0.06, "to a drop, " + where);
                    }
                    bool StepTo(double toX, double toZ, string how)
                    {
                        double length = Math.Sqrt((toX - x) * (toX - x) + (toZ - z) * (toZ - z)), part = Math.Min(1, 0.05 / Math.Max(length, 1e-9));
                        (x, z) = (x + (toX - x) * part, z + (toZ - z) * part);
                        Tick();
                        Check(how);
                        return part < 1;
                    }

                    if (Flat.Distance(Game.Look.Position, p) > CatchRules.TapMeters)
                    {
                        Game.Tap(wanted.Id);
                        Tick();
                        if (cues.Contains(CueKind.TooFar))
                        {
                            Straight++;
                            while (Flat.Distance(Game.Look.Position, p) > 0.3f && StepTo(p.X, p.Z, "told to come closer"))
                            {
                            }
                            continue;
                        }
                    }
                    for (int i = 0; i < 200; i++)
                    {
                        Hints hints = Game.CurrentHints;
                        if (hints.BeatSeconds > 0)
                            Assert.IsTrue(hints.ShowArrow || hints.ShowRing, "a beat that leads nowhere");
                        if (hints.ShowRing)
                        {
                            Rings++;
                            Vec3 ring = Game.Round.Creatures.First(creature => creature.Id == hints.TargetId).Pose.Position;
                            while (StepTo(ring.X, ring.Z, "drawn by the ring"))
                            {
                            }
                            break;
                        }
                        if (!hints.ShowArrow)
                            break;
                        Led++;
                        // The iPad of this child looks up, so the arrow is measured from one fixed side of the room.
                        double angle = hints.ArrowDegrees * Math.PI / 180;
                        StepTo(x + Math.Sin(angle), z + Math.Cos(angle), "along the arrow");
                    }
                    if (random.Next(5) == 0 && Flat.Distance(Game.Look.Position, p) <= CatchRules.TapMeters)
                        Game.Tap(wanted.Id);
                }
            }

            /// <summary>The iPad's idea of the room shifts by more than a person could have walked.</summary>
            public void Shift()
            {
                GamePhase before = Game.Phase;
                int found = Game.Found, total = Game.Total;
                Shifts++;
                int how = random.Next(4);
                double lost = how == 0 ? 0 : how == 1 ? Between(random, 0.2, 2.1) : how == 2 ? Between(random, 2.5, 20) : 0;
                double least = how == 0 || how == 1 ? 0.3 + 1.5 * (lost + 2 * Frame) + 0.3 : 0.05;
                tracking = lost == 0;
                Frames((int)(lost / Frame));
                double far = least + Between(random, 0, 3), angle = Between(random, 0, 2 * Math.PI);
                (shiftX, shiftZ) = (shiftX + far * Math.Cos(angle), shiftZ + far * Math.Sin(angle));
                roomNumber += how == 3 ? 1 : 0;
                tracking = true;
                Tick();
                Assert.IsNull(Game.Round);
                Assert.IsNull(Game.Proposed);
                Assert.IsFalse(Game.CanPlayAgain);
                Assert.AreEqual(before == GamePhase.Start || before == GamePhase.Party ? before : GamePhase.AskingGrownUp, Game.Phase);
                Assert.AreEqual((found, total), (Game.Found, Game.Total));
            }

            /// <summary>Tracking is lost for a moment and comes back right.</summary>
            public void LoseForAMoment()
            {
                (GamePhase, HuntRound, RoomModel) before = (Game.Phase, Game.Round, Game.Proposed);
                tracking = false;
                Frames(random.Next(1, 20));
                tracking = true;
                Tick();
                Assert.AreEqual(before, (Game.Phase, Game.Round, Game.Proposed));
            }
        }

        [Test]
        public void No_creature_is_in_a_doubtful_place_whenever_the_iPad_loses_its_place()
        {
            int played = 0, shifts = 0;
            for (int seed = FirstRoomWithJumps; seed < FirstRoomWithJumps + RoomsWithJumps; seed++)
            {
                World world = Make(new Random(seed));
                if (world.Walk.Count < 40)
                    continue;
                var random = new Random(seed);
                var player = new Player(world, seed);
                try
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if (!player.GoTo(Phases[random.Next(Phases.Length)]))
                            break;
                        if (random.Next(2) == 0)
                            player.LoseForAMoment();
                        player.Shift();
                    }
                }
                catch (AssertionException problem)
                {
                    throw new AssertionException($"room {seed}: {problem.Message}");
                }
                played += player.Played;
                shifts += player.Shifts;
            }
            Console.WriteLine($"{played} rounds, {shifts} lost places");
            Assert.Greater(played, RoomsWithJumps / 5);
            Assert.Greater(shifts, RoomsWithJumps / 2);
        }

        [Test]
        public void From_every_color_all_hints_stay_on_colors_in_any_random_room()
        {
            int ways = 0, lines = 0, rooms = 0;
            for (int seed = 0; seed < RoomsWithColors; seed++)
            {
                World world = Make(new Random(seed));
                var safe = new SafeArea();
                foreach ((double x, double z) in world.Walk)
                    safe.AddStep(new Vec3((float)x, 0, (float)z));
                var room = new RoomModel(world.Surfaces(), safe);
                if (room.Ways.HidingPlaces.Count == 0)
                    continue;
                rooms++;
                (int w, int l) = new Colors(room).AssertAllHintsStayOnColor("room " + seed, eachStand: 7, eachPlace: 11);
                ways += w;
                lines += l;
            }
            Console.WriteLine($"{rooms} rooms: {ways} ways and {lines} straight lines, all on a color");
            Assert.Greater(rooms, RoomsWithColors / 5);
            Assert.Greater(ways, 1000);
        }

        [Test]
        public void A_child_that_walks_straight_at_what_it_sees_or_hears_about_is_never_sent_into_danger()
        {
            int played = 0, straight = 0, rings = 0, led = 0;
            for (int seed = FirstRoomWithChild; seed < FirstRoomWithChild + RoomsWithChild; seed++)
            {
                World world = Make(new Random(seed));
                if (world.Walk.Count < 40)
                    continue;
                var player = new Player(world, seed);
                player.Game.SetLevel((Level)(seed % 3));
                player.Game.SetSize(RoundSize.Long);
                try
                {
                    if (player.GoTo(GamePhase.Hunting))
                        player.WalkStraightAtEverything(25);
                }
                catch (AssertionException problem)
                {
                    throw new AssertionException($"room {seed}: {problem.Message}");
                }
                played += player.Played;
                straight += player.Straight;
                rings += player.Rings;
                led += player.Led;
            }
            Console.WriteLine($"{played} rooms: told to come closer {straight} times, drawn by a ring {rings} times, {led} steps along the arrow");
            Assert.Greater(played, RoomsWithChild / 5);
            Assert.Greater(straight, 50);
            Assert.Greater(rings, 50);
            Assert.Greater(led, 1000);
        }
    }
}
