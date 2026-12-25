using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;
using static CreatureHunt.Tests.MadeUpRooms;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// Thousands of made-up rooms, badly scanned: wrong, missing and swapped labels, holes in the floor, drops that were seen
    /// and drops that were not, gates, doorways and low parts in walls, things that lean, things without an outline, and an iPad
    /// that loses its place. Every creature is then checked against the room as MadeUpRooms knows it.
    /// </summary>
    public class RandomRoomTests
    {
        const int Rooms = 500;
        const int RoomsWithJumps = 40;
        const int RoomsWithChild = 260, FirstRoomWithChild = 200000;
        const int FirstRoomWithJumps = 100000;
        const int RoomsWithColors = 100;

        static readonly GamePhase[] Phases = { GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party };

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
