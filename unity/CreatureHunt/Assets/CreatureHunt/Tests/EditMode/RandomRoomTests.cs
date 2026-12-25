using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Thousands of made-up rooms, badly scanned: wrong, missing and swapped labels, holes in the floor, drops that were seen
    /// and drops that were not, gates, and an iPad that loses its place. Every creature is then checked against the room.
    /// The checker works out distances by itself, from tilted rectangles, and shares no code with the game on purpose.
    /// </summary>
    public class RandomRoomTests
    {
        const int Rooms = 500;
        const int RoomsWithJumps = 40;
        const double Slack = 0.03;

        // A flat rectangle seen from above, turned by any angle. Height is measured from the real floor.
        sealed class Slab
        {
            public double X, Z, HalfWidth, HalfDepth, Turn, Height;

            (double, double) Local(double x, double z)
            {
                double dx = x - X, dz = z - Z, c = Math.Cos(Turn), s = Math.Sin(Turn);
                return (dx * c + dz * s, -dx * s + dz * c);
            }

            public double DistanceTo(double x, double z)
            {
                (double a, double b) = Local(x, z);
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
            public double X1, Z1, X2, Z2, Bottom, Top;

            // The floor's own height is only known to a few centimetres.
            public bool IsTall => Top >= 1.5 - Slack && Bottom <= 0.5;

            public double DistanceTo(double x, double z)
            {
                double dx = X2 - X1, dz = Z2 - Z1;
                double part = Math.Max(0, Math.Min(1, ((x - X1) * dx + (z - Z1) * dz) / (dx * dx + dz * dz)));
                return Math.Sqrt(Math.Pow(X1 + part * dx - x, 2) + Math.Pow(Z1 + part * dz - z, 2));
            }

            // Solves where the two lines meet.
            public bool IsBetween(double ax, double az, double bx, double bz)
            {
                double rx = bx - ax, rz = bz - az, sx = X2 - X1, sz = Z2 - Z1, d = rx * sz - rz * sx;
                if (Math.Abs(d) < 1e-12)
                    return false;
                double t = ((X1 - ax) * sz - (Z1 - az) * sx) / d, u = ((X1 - ax) * rz - (Z1 - az) * rx) / d;
                return t >= 0 && t <= 1 && u >= 0 && u <= 1;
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
                    return new RoomSurface("s" + i, seen.label, P(slab.X, slab.Height, slab.Z), new Vec3(0, 1, 0),
                        new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(c => slab.Corner(c.Item1, c.Item2)).Select(c => P(c.x, slab.Height, c.z)).ToArray());
                var panel = (Panel)seen.thing;
                double dx = panel.X2 - panel.X1, dz = panel.Z2 - panel.Z1, length = Math.Sqrt(dx * dx + dz * dz);
                return new RoomSurface("p" + i, seen.label, P((panel.X1 + panel.X2) / 2, (panel.Bottom + panel.Top) / 2, (panel.Z1 + panel.Z2) / 2),
                    new Vec3((float)(-dz / length), 0, (float)(dx / length)), new[] { P(panel.X1, panel.Bottom, panel.Z1),
                        P(panel.X2, panel.Bottom, panel.Z2), P(panel.X2, panel.Top, panel.Z2), P(panel.X1, panel.Top, panel.Z1) });
            }).ToList();

            IEnumerable<Slab> SeenThings => Seen.Select(seen => seen.thing).OfType<Slab>().Where(slab => Math.Abs(slab.Height) > 0.10);
            IEnumerable<Panel> SeenPanels => Seen.Select(seen => seen.thing).OfType<Panel>();

            bool IsFloor(double x, double z) => Floor.Any(slab => slab.DistanceTo(x, z) <= 0);

            /// <summary>What is wrong with a creature here, or null.</summary>
            public string Problem(double x, double y, double z)
            {
                if (!Floor.Any(slab => slab.DistanceTo(x, z) <= 0 && Math.Abs(FloorY + slab.Height - y) < 0.001))
                    return "not on the floor";
                foreach (Slab thing in SeenThings)
                    if (thing.DistanceTo(x, z) < 0.5 - Slack)
                        return thing.Height < 0 ? "near a seen drop" : "near something raised";
                foreach (Panel panel in SeenPanels)
                    if (panel.DistanceTo(x, z) < (panel.IsTall ? 0.15 : 0.5) - Slack)
                        return "near something upright";
                for (double r = 0.05; r <= 0.5 - Slack; r += 0.05)
                    for (int i = 0; i < 24; i++)
                    {
                        double qx = x + r * Math.Cos(i * Math.PI / 12), qz = z + r * Math.Sin(i * Math.PI / 12);
                        if (!IsFloor(qx, qz) && !SeenPanels.Any(panel => panel.IsTall && panel.IsBetween(x, z, qx, qz)) && !IsSmallHole(qx, qz))
                            return "near an edge without a wall";
                    }
                return Walk.Any(step => IsWay(step.x, step.z, x, z)) ? null : "no safe way there";
            }

            // Some straight line through the place meets floor or a wall on both sides within 0.2 m in all.
            bool IsSmallHole(double x, double z)
            {
                double Until(double angle)
                {
                    double dx = Math.Cos(angle), dz = Math.Sin(angle);
                    for (double r = 0; r <= 0.22; r += 0.01)
                        if (IsFloor(x + r * dx, z + r * dz) || SeenPanels.Any(panel => panel.IsTall && panel.IsBetween(x, z, x + r * dx, z + r * dz)))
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
                return new Panel { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Bottom = bottom, Top = top };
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
                int what = random.Next(6);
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

        static string Placed(World world, IEnumerable<HiddenCreature> creatures, double shiftX = 0, double shiftZ = 0)
        {
            foreach (HiddenCreature creature in creatures)
            {
                Vec3 p = creature.Pose.Position;
                string problem = world.Problem(p.X - shiftX, p.Y, p.Z - shiftZ);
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
                foreach (Spot spot in SpotFinder.Find(room, new Vec3(0, 0, 0)).Where(spot => spot.Band == Band.Tucked))
                {
                    checkedCount++;
                    Vec3 p = spot.Pose.Position;
                    Assert.IsNull(world.Problem(p.X, p.Y, p.Z), $"room {seed} at ({p.X}, {p.Z})");
                }
                HuntPlan plan = HuntMaker.Make(room, (Level)(seed % 3), 8, new Vec3(0, 0, 0), Species.All, seed, new List<Vec3>());
                Assert.IsNull(Placed(world, plan.Creatures), $"room {seed}");
                played += plan.CanPlay ? 1 : 0;
            }
            Console.WriteLine($"{Rooms} rooms, {played} could be played, {checkedCount} places checked");
            Assert.Greater(played, Rooms / 10, "with hardly any places this test would say nothing");
        }

        [Test]
        public void No_creature_is_in_a_doubtful_place_after_the_iPad_lost_its_place()
        {
            int played = 0, restarted = 0;
            for (int seed = 0; seed < RoomsWithJumps; seed++)
            {
                var random = new Random(seed + 100000);
                World world = Make(random);
                if (world.Walk.Count < 40)
                    continue;
                var game = new HuntGame(Species.All, seed);
                game.StartScan();
                double shiftX = 0, shiftZ = 0, now = 0;
                int jumpAt = random.Next(100, 500);
                List<RoomSurface> surfaces = world.Surfaces();
                // Back and forth along the walk, 0.3 s for each step, with one jump that lasts.
                for (int i = 0; i < 900 && game.Phase == GamePhase.Scanning; i++)
                {
                    if (i == jumpAt)
                        (shiftX, shiftZ) = (Between(random, 0.9, 3), Between(random, -3, 3));
                    int at = i / 3 % (2 * world.Walk.Count - 2);
                    (double x, double z) = world.Walk[at < world.Walk.Count ? at : 2 * world.Walk.Count - 2 - at];
                    now += 0.1;
                    game.Tick(now, new SeekerLook(new Vec3((float)(x + shiftX), 0, (float)(z + shiftZ)), new Vec3(0, -1, 0), true), surfaces);
                    while (game.TryTakeCue(out Cue cue))
                        if (i > 0 && (cue.Kind == CueKind.ScanRestarted || cue.Kind == CueKind.ScanStarted))
                        {
                            restarted++;
                            surfaces = world.Surfaces(shiftX, shiftZ);
                        }
                    if (i > jumpAt + 100)
                        game.FinishScan();
                }
                if (game.Phase != GamePhase.Approving)
                    continue;
                game.AnswerSum(game.Sum?.Product ?? 0);
                game.HoldApprove(true);
                for (int i = 0; i < 25; i++)
                    game.Tick(now += 0.1, game.Look, surfaces);
                Assert.AreEqual(GamePhase.Hunting, game.Phase);
                Assert.IsNull(Placed(world, game.Round.Creatures, shiftX, shiftZ), $"room {seed}");
                played++;
            }
            Console.WriteLine($"{played} rounds after {restarted} jumps");
            Assert.Greater(played, RoomsWithJumps / 10);
            Assert.GreaterOrEqual(restarted, played);
        }
    }
}
