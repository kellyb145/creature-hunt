using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// A robot plays whole rounds in made-up rooms while everything goes wrong that can: tracking is lost, the app goes away, the
    /// map of the iPad is corrected by a little or a lot, the iPad is held low or carried up and down the stairs, small hands
    /// press everything, and answers are wrong. After every step the safety rules are checked by what really happened, which only
    /// the robot knows, and not by what the game says.
    /// </summary>
    public class ManyRoundsTests
    {
        const int Rounds = 500;
        const int FirstSeed = 1000000, OtherFirstSeed = 7000000;

        [Test]
        public void Five_hundred_rounds_end_in_a_party_and_no_safety_rule_is_ever_broken() => PlayMany(FirstSeed, Rounds);

        [Test, Explicit("the same with other rooms and other trouble; run it by its name")]
        public void Five_hundred_other_rounds() => PlayMany(OtherFirstSeed, Rounds);

        static void PlayMany(int firstSeed, int rounds)
        {
            var failures = new ConcurrentBag<(int seed, string what)>();
            var played = new ConcurrentBag<Robot>();
            int next = -1, done = 0, refused = 0;
            // Each round has its own game and its own room, so they can be played side by side.
            Parallel.For(0, Environment.ProcessorCount, _ =>
            {
                while (System.Threading.Volatile.Read(ref done) < rounds && failures.IsEmpty)
                {
                    int seed = firstSeed + System.Threading.Interlocked.Increment(ref next);
                    World world = MadeUpRooms.Make(new Random(seed));
                    if (!Robot.IsRoomGood(world))
                        continue;
                    var robot = new Robot(world, seed);
                    try
                    {
                        robot.PlayToTheParty();
                        played.Add(robot);
                        System.Threading.Interlocked.Increment(ref done);
                    }
                    catch (RoomRefused)
                    {
                        System.Threading.Interlocked.Increment(ref refused);
                    }
                    catch (Exception problem)
                    {
                        failures.Add((seed, problem is RuleBroken ? problem.Message : problem.ToString()));
                    }
                }
            });
            if (!failures.IsEmpty)
                Assert.Fail(string.Join("\n", failures.OrderBy(failure => failure.seed).Take(5).Select(failure => $"round {failure.seed}: {failure.what}")));

            int Sum(Func<Robot, int> of) => played.Sum(of);
            Console.WriteLine($"{played.Count} rounds from {next + 1} rooms, {refused} of them refused only by the game, ended in {Sum(r => r.Parties)} parties, with {Sum(r => r.Found)} finds, "
                + $"{Sum(r => r.Scans)} scans, {Sum(r => r.FramesShown)} frames with creatures and {Sum(r => r.FramesHidden)} in which they had to be hidden");
            Console.WriteLine($"looked at: {Sum(r => r.Arrows)} arrows, {Sum(r => r.Trails)} trails, {Sum(r => r.Rings)} rings, {Sum(r => r.Invitations)} invitations to come closer, "
                + $"{Sum(r => r.TapsOnNothing)} touches while nothing may be found");
            foreach (IGrouping<string, KeyValuePair<string, int>> what in played.SelectMany(r => r.Happened).GroupBy(pair => pair.Key).OrderBy(group => group.Key))
                Console.WriteLine($"{what.Sum(pair => pair.Value),6} x {what.Key}");
            // Or all this would say little.
            Assert.GreaterOrEqual(played.Count, rounds);
            Assert.Less(refused, rounds / 20, "rooms that looked good");
            foreach (string what in Robot.MustHappen)
                Assert.IsTrue(played.Any(r => r.Happened.ContainsKey(what)), "it never happened: " + what);
            foreach (Func<Robot, int> count in new Func<Robot, int>[] { r => r.Arrows, r => r.Trails, r => r.Rings, r => r.Invitations, r => r.TapsOnNothing })
                Assert.Greater(Sum(count), rounds / 5);
        }
    }

    /// <summary>The game never let a hunt begin in this room, as it should when there is hardly a safe place in it.</summary>
    sealed class RoomRefused : Exception { }

    sealed class RuleBroken : Exception
    {
        public RuleBroken(string message) : base(message) { }
    }

    /// <summary>
    /// The child and the grown-up of one round, the iPad in their hands, and the real room. It keeps its own account of what was
    /// approved and of everything that makes it worthless.
    /// </summary>
    sealed class Robot
    {
        // The rules, written down here once more on purpose.
        const double LongestLoss = 2.25, MostMoved = 0.2, Lowest = 0.3, Highest = 2.0, ApprovedFor = 3600, HoldFor = 2, SumLasts = 15;
        const double TapMeters = 2.0, LookMeters = 1.5, FromThings = 0.2, FromDrops = 0.5;

        // How exact the checks are. The distances are the same as in the test of a child that walks straight at things.
        const double Exactly = 0.01, ThingsSlack = 0.04, DropsSlack = 0.06, HeightSlack = 0.03;

        // ARKit builds a new map before it knows its place.
        const double LongestStart = 3.5, PatienceWithNewMap = 4;

        const double Speed = 1.2, LiftSpeed = 1.0;
        const int MostTicks = 60000, MostScansInARow = 12;

        /// <summary>Trouble that has to come up in many rounds.</summary>
        public static readonly string[] MustHappen =
        {
            "the hunt went on after a short loss", "ended: tracking lost", "ended: time away", "ended: new room of the iPad", "ended: place jump", "ended: summed corrections",
            "ended: anchor moved", "small correction", "held low", "carried upstairs", "carried downstairs", "wrong answer", "wrong hold", "small hands", "another level",
            "went home", "played again", "an approval grew too old", "camera off", "no number for a place",
        };

        // What was scanned and then approved. Everything is measured from where the iPad measured then.
        sealed class Area
        {
            public (double x, double y, double z) Shift;
            public List<(double x, double z)> Walked;
            public double ApprovedAt = double.NaN;
            public bool IsApproved => !double.IsNaN(ApprovedAt);
        }

        readonly World world;
        readonly Random random;
        readonly HuntGame game;
        readonly double frame;

        // Where the iPad really is, how high above where it was held at first, and how far its own idea of the room is off.
        double x, y, z;
        (double x, double y, double z) shift;
        Vec3 forward = new Vec3(0, 0.3f, 1);
        bool tracking = true, isNumberMissing;
        double now, trackedAt;

        // A new map: when it was asked for, from when on the iPad knows its place in it, and whether it ever did.
        double mapSince = double.NegativeInfinity, mapKnownFrom = double.NegativeInfinity;
        bool isMapKnown, isScanTroubled;
        int roomNumber, ticks;
        List<RoomSurface> surfaces = new List<RoomSurface>();
        double surfacesAt = double.PositiveInfinity;
        (double x, double y, double z) surfacesShift;

        // The robot's own account.
        Area area;
        HuntRound round;
        readonly HashSet<HuntRound> over = new HashSet<HuntRound>();
        List<(double x, double z)> walked = new List<(double, double)>();
        GamePhase before = GamePhase.Start;
        double solvedAt = double.NegativeInfinity, held;
        bool isHolding;
        int found, total, creatureCues;
        double hiddenSince = double.NaN, foundAt;
        IReadOnlyList<Vec3> trail;

        // The places the iPad keeps an eye on.
        IReadOnlyList<Vec3> watched;
        Vec3[] anchors;
        (double x, double y, double z) anchoredAt;
        double anchoredFrom;
        readonly int anchorsMissing;

        readonly HashSet<int> left = new HashSet<int>();
        int walkAt, trouble, scansInARow;
        bool isCloserTold, hasHunted;

        public int Parties, Found, Scans, FramesShown, FramesHidden, Arrows, Trails, Rings, Invitations, TapsOnNothing;
        public readonly Dictionary<string, int> Happened = new Dictionary<string, int>();

        public Robot(World world, int seed)
        {
            this.world = world;
            random = new Random(seed);
            frame = new[] { 1 / 30.0, 0.05, 0.1, 0.1 }[random.Next(4)];
            anchorsMissing = random.Next(4) == 0 ? 4 : random.Next(4);
            trouble = random.Next(5, 14);
            game = new HuntGame(Species.InHunt, seed) { IsInView = IsInView, Report = Hear };
            game.SetLevel((Level)random.Next(3));
            game.SetSize((RoundSize)random.Next(3));
            (x, z) = world.Walk[0];
        }

        /// <summary>True when a careful scan of this room is enough for a hunt.</summary>
        public static bool IsRoomGood(World world)
        {
            if (world.Walk.Count < 30)
                return false;
            var safe = new SafeArea();
            foreach ((double x, double z) in world.Walk)
                safe.AddStep(new Vec3((float)x, 0, (float)z), isWatched: true);
            return HuntMaker.CanPlay(new RoomModel(world.Surfaces(), safe), Level.Easy, new Vec3(0, 0, 0), RoundSizes.Count(RoundSize.Short));
        }

        // ---- What must be true, whatever the game thinks.

        static void Rule(bool isKept, string what)
        {
            if (!isKept)
                throw new RuleBroken(what);
        }

        void Note(string what) => Happened[what] = Happened.TryGetValue(what, out int times) ? times + 1 : 1;

        void Hear(string line)
        {
            foreach (string why in MustHappen)
                if (why.StartsWith("ended: ") && line.StartsWith("Ended") && line.Contains(why.Substring(7)))
                    Note(why);
        }

        bool IsAnyAnchorKnown => anchors != null && now >= anchoredFrom && anchorsMissing < anchors.Length;

        // Where the iPad is as it says itself, measured from where the area was scanned.
        (double x, double y, double z) InArea => (x + shift.x - area.Shift.x, y + shift.y - area.Shift.y, z + shift.z - area.Shift.z);

        double MetersMoved => Math.Sqrt(Math.Pow(shift.x - area.Shift.x, 2) + Math.Pow(shift.y - area.Shift.y, 2) + Math.Pow(shift.z - area.Shift.z, 2));

        bool KnowsPlace => tracking && !isNumberMissing && now >= mapKnownFrom;

        // Why no creature may be seen or touched, and no hint given, or null.
        string WhyNothing()
        {
            if (!KnowsPlace)
                return "while the iPad does not know its place";
            if (area == null)
                return "in places from before";
            if (!area.IsApproved)
                return "before a grown-up approved the area";
            double above = InArea.y - world.FloorY;
            if (above < Lowest - HeightSlack)
                return "for an iPad held low";
            if (above > Highest + HeightSlack)
                return "for an iPad carried upstairs";
            if (IsAnyAnchorKnown && MetersMoved > MostMoved + Exactly)
                return "after the map of the iPad was corrected";
            return null;
        }

        // Everything from before is worth nothing now.
        void Lose()
        {
            if (round != null)
                over.Add(round);
            area = null;
            round = null;
            // A scan that goes on must begin again too: a creature where only the old walk led is outside the area.
            walked = new List<(double, double)>();
        }

        void CheckShown()
        {
            Hints hints = game.CurrentHints;
            bool isHint = hints.TargetId != null || hints.ShowArrow || hints.ShowRing || hints.BeatSeconds > 0 || hints.Footprints.Count > 0 || hints.IsHere;
            if (!game.ShowsCreatures && !isHint)
                return;
            string why = WhyNothing();
            if (why != null)
                throw new RuleBroken((isHint ? "a hint " : "creatures ") + why);
            Rule(game.Phase == GamePhase.Hunting || game.Phase == GamePhase.Party || game.Phase == GamePhase.Paused, "creatures outside a hunt");
        }

        double Things(double px, double pz) => world.FromThings(px, pz);

        void CheckHints()
        {
            Hints hints = game.CurrentHints;
            if (hints.TargetId == null)
            {
                trail = null;
                return;
            }
            // Hints are drawn right after a tick. After a touch the old ones stay until the next one, and are not drawn again.
            Rule(game.Phase == GamePhase.Hunting && game.ShowsCreatures && game.Round.Creatures.Any(c => c.Id == hints.TargetId && !c.IsFound), "a hint to nothing");
            (double hx, double _, double hz) = InArea;
            string From() => $" from ({hx:0.00}, {hz:0.00})";
            if (hints.Footprints.Count > 0 && hints.Footprints != trail)
            {
                trail = hints.Footprints;
                Trails++;
                foreach (Vec3 print in trail)
                {
                    double px = print.X - area.Shift.x, pz = print.Z - area.Shift.z;
                    if (world.FromDrops(px, pz) < FromDrops - DropsSlack || Things(px, pz) <= 0)
                        throw new RuleBroken($"a footprint at ({px:0.00}, {pz:0.00}) is not over safe floor," + From());
                }
            }
            Rule(!(hints.ShowArrow && hints.ShowRing), "an arrow and a ring");
            if (hints.BeatSeconds > 0)
                Rule(hints.ShowArrow || hints.ShowRing, "a beat that leads nowhere");
            if (hints.ShowRing || hints.IsHere)
            {
                Rings += hints.ShowRing ? 1 : 0;
                CheckStraight(hints.TargetId.Value, "the ring");
            }
            if (!hints.ShowArrow)
                return;
            Arrows++;
            if (arrowChecked == (hx, hz, Facing + hints.ArrowDegrees * Math.PI / 180, game.Round))
                return;
            arrowChecked = (hx, hz, Facing + hints.ArrowDegrees * Math.PI / 180, game.Round);
            // As far as a child gets before the arrow may turn.
            const double step = 0.05;
            double angle = Facing + hints.ArrowDegrees * Math.PI / 180;
            CheckNoWorse(hx + step * Math.Sin(angle), hz + step * Math.Cos(angle), "the arrow");
        }

        // Remembered, as one place is asked about many times.
        (double x, double z) dropsHereAt = (double.NaN, 0);
        double dropsHere;
        (int, double, double, HuntRound) straightChecked;
        (double, double, double, HuntRound) arrowChecked;

        double Facing => Math.Atan2(forward.X, forward.Z);

        // Never nearer to anything than is safe, or than the child already is.
        void CheckNoWorse(double px, double pz, string what)
        {
            (double hx, double _, double hz) = InArea;
            double things = Things(px, pz);
            if (things < FromThings - ThingsSlack && things < Things(hx, hz) - ThingsSlack)
                throw new RuleBroken($"{what} leads into something at ({px:0.00}, {pz:0.00}) from ({hx:0.00}, {hz:0.00})");
            double drops = world.FromDrops(px, pz);
            if (drops >= FromDrops - DropsSlack)
                return;
            // Right by a wall one place sees past its end and the next does not, so the places around count too.
            if (dropsHereAt != (hx, hz))
                (dropsHereAt, dropsHere) = ((hx, hz), new[] { (0.0, 0.0), (0.06, 0.0), (-0.06, 0.0), (0.0, 0.06), (0.0, -0.06) }.Min(near => world.FromDrops(hx + near.Item1, hz + near.Item2)));
            if (drops < dropsHere - DropsSlack)
                throw new RuleBroken($"{what} leads toward a drop at ({px:0.00}, {pz:0.00}) from ({hx:0.00}, {hz:0.00}): {drops:0.00} m, was {dropsHere:0.00}");
        }

        // Who sees a creature in a ring, or is told to come closer, walks straight at it.
        void CheckStraight(int creatureId, string what)
        {
            Vec3 to = game.Round.Creatures.First(c => c.Id == creatureId).Pose.Position;
            (double hx, double _, double hz) = InArea;
            // Nothing changed since the last frame.
            if (straightChecked == (creatureId, hx, hz, game.Round))
                return;
            straightChecked = (creatureId, hx, hz, game.Round);
            double tx = to.X - area.Shift.x, tz = to.Z - area.Shift.z, length = Math.Sqrt((tx - hx) * (tx - hx) + (tz - hz) * (tz - hz));
            int parts = Math.Max(1, (int)Math.Ceiling(length / 0.1));
            for (int i = 1; i <= parts; i++)
                CheckNoWorse(hx + (tx - hx) * i / parts, hz + (tz - hz) * i / parts, what);
        }

        void CheckRound()
        {
            if (game.Round == round)
                return;
            if (round != null)
                over.Add(round);
            round = game.Round;
            if (round == null)
                return;
            Rule(!over.Contains(round), "a round from before came back");
            Rule(area != null && area.IsApproved, "a round without an area that was approved");
            Rule(now - area.ApprovedAt <= ApprovedFor + 0.001, "a round more than an hour after the approval");
            Rule(round.Creatures.Count >= 1 && round.Left == round.Creatures.Count, "a round with nothing to find");
            foreach (HiddenCreature creature in round.Creatures)
            {
                Vec3 p = creature.Pose.Position;
                string problem = world.Problem(p.X - area.Shift.x, p.Y - area.Shift.y, p.Z - area.Shift.z, area.Walked, creature.Prop != PropKind.None, 0.002);
                if (problem != null)
                    throw new RuleBroken($"a creature: {problem} at ({p.X - area.Shift.x:0.00}, {p.Z - area.Shift.z:0.00})");
            }
            foundAt = now;
        }

        void CheckPhase()
        {
            GamePhase phase = game.Phase;
            if (phase == before)
                return;
            switch (phase)
            {
                case GamePhase.Scanning:
                    Rule(before == GamePhase.AskingGrownUp && now - solvedAt <= SumLasts + frame, "a scan without a grown-up's answer");
                    break;
                case GamePhase.Approving:
                    Rule(before == GamePhase.Scanning, "an area without a scan");
                    solvedAt = double.NegativeInfinity;
                    break;
                case GamePhase.Hunting when before == GamePhase.Approving:
                    Rule(!double.IsNegativeInfinity(solvedAt), "a hunt without a grown-up's answer");
                    Rule(held >= HoldFor - 0.001, "a hunt before the button was held for two seconds");
                    break;
                case GamePhase.Hunting when before == GamePhase.Party || before == GamePhase.Start:
                    Rule(area != null && area.IsApproved, "a hunt in a room nobody approved");
                    break;
                case GamePhase.Hunting:
                    Rule(before == GamePhase.Paused, "a hunt out of nowhere");
                    break;
                case GamePhase.AskingGrownUp:
                    solvedAt = double.NegativeInfinity;
                    break;
            }
            before = phase;
        }

        // Finds are never lost while a hunt goes on, and nothing is found that was not to be seen close by.
        void CheckFinds()
        {
            if (game.Found == found && game.Total == total)
                return;
            Rule(game.Found >= found, "a find was lost");
            Rule(game.FoundSpecies.Count == game.Found, "not every find has its creature");
            Rule(total == 0 || game.Total <= total, "more creatures than before");
            if (game.Found > found)
                foundAt = now;
            (found, total) = (game.Found, game.Total);
        }

        // ---- One frame, in the same order as in the app.

        void Tick()
        {
            if (++ticks > MostTicks)
                throw new RuleBroken($"never comes to a party: {game.Phase}, {game.Found} of {game.Total} found");
            TakeCues();
            now += frame;
            // The iPad moves its surfaces along when it corrects its map, a moment later.
            if (shift != surfacesShift && double.IsPositiveInfinity(surfacesAt))
                surfacesAt = now + Between(0, 0.3);
            if (now >= surfacesAt)
            {
                surfacesShift = shift;
                surfaces = world.Surfaces(shift.x, shift.z, shift.y);
                surfacesAt = double.PositiveInfinity;
            }
            LookAtAnchors();
            bool knows = KnowsPlace;
            isMapKnown |= knows;
            // Whatever of this is true, no place from before may be used in this frame any more.
            bool isWorthless = now - trackedAt > LongestLoss + 1e-6 || area != null && IsAnyAnchorKnown && MetersMoved > MostMoved + Exactly;
            if (knows)
                trackedAt = now;
            if (isWorthless)
                Lose();
            held = isHolding && knows && game.Phase == GamePhase.Approving ? held + frame : 0;

            int foundBefore = game.Found;
            left.Clear();
            for (int i = 0; i < (game.Round?.Creatures.Count ?? 0); i++)
                if (!game.Round.Creatures[i].IsFound)
                    left.Add(game.Round.Creatures[i].Id);
            float nan = isNumberMissing ? float.NaN : 0;
            game.Tick(now, new SeekerLook(new Vec3((float)(x + shift.x) + nan, (float)(y + shift.y), (float)(z + shift.z)), forward, tracking && now >= mapKnownFrom), surfaces, roomNumber);

            if (game.Phase == GamePhase.Hunting && area != null && !area.IsApproved)
            {
                area.ApprovedAt = now;
                isHolding = false;
            }
            if (isWorthless)
                CheckNothingIsLeft();
            CheckPhase();
            CheckRound();
            CheckShown();
            CheckHints();
            if (game.Found > foundBefore)
            {
                Rule(game.Found == foundBefore + 1 && WhyNothing() == null, "something was found by looking while nothing is to be seen");
                HiddenCreature seen = game.Round.Creatures.First(c => c.IsFound && left.Contains(c.Id));
                Rule(game.Level == Level.Easy && MetersTo(seen) <= LookMeters + 0.001, "something far away was found by looking");
            }
            CheckFinds();
            if (game.Phase == GamePhase.Scanning && knows)
                walked.Add((x, z));
            Rule(game.Phase != GamePhase.Scanning || isMapKnown || isScanTroubled || now - mapSince >= PatienceWithNewMap || game.Notice != Notice.LookAround,
                "a scan begins with a lost place, although nothing is wrong");

            // Nothing to be seen, and nobody says why.
            bool isHidden = (game.Phase == GamePhase.Hunting || game.Phase == GamePhase.Paused) && !game.ShowsCreatures;
            FramesShown += game.ShowsCreatures ? 1 : 0;
            FramesHidden += isHidden ? 1 : 0;
            hiddenSince = !isHidden ? double.NaN : double.IsNaN(hiddenSince) ? now : hiddenSince;
            Rule(!(now - hiddenSince > 1.5) || game.Notice != Notice.None, "nothing to be seen, and no picture says why");
            TakeCues();
        }

        void TakeCues()
        {
            while (game.TryTakeCue(out Cue cue))
                switch (cue.Kind)
                {
                    case CueKind.ScanStarted:
                        BeginNewMap();
                        break;
                    case CueKind.GrownUpAsked:
                        Lose();
                        break;
                    case CueKind.ArrowShown:
                    case CueKind.RingShown:
                    case CueKind.Beat:
                    case CueKind.LookUp:
                        Rule(WhyNothing() == null, "an invitation while nothing is to be seen: " + cue.Kind);
                        break;
                    case CueKind.TooFar:
                        creatureCues++;
                        isCloserTold = true;
                        Rule(WhyNothing() == null, "come closer, while nothing is to be seen");
                        Invitations++;
                        CheckStraight(cue.CreatureId, "come closer");
                        break;
                    case CueKind.Found:
                    case CueKind.TrickAgain:
                    case CueKind.NotStraight:
                        creatureCues++;
                        Rule(WhyNothing() == null, "a creature answers while nothing is to be seen");
                        break;
                }
        }

        // As the iPad does for a fresh scan: it measures from somewhere new and needs a moment to find its place.
        void BeginNewMap()
        {
            Lose();
            Scans++;
            shift = (Between(-3, 3), Between(-0.5, 0.5), Between(-3, 3));
            roomNumber++;
            surfaces = new List<RoomSurface>();
            surfacesAt = now + Between(0.2, 0.6);
            walked = new List<(double, double)>();
            trackedAt = now;
            mapSince = now;
            mapKnownFrom = now + Between(0, LongestStart);
            isMapKnown = false;
        }

        void CheckNothingIsLeft()
        {
            Rule(game.Round == null, "a round from before is still there");
            Rule(game.Proposed == null, "an area from before can still be approved");
            Rule(!game.CanPlayAgain, "a room from before can still be played in");
            Rule(game.PlacesToWatch == null, "places from before are still watched");
            Rule(game.Phase == GamePhase.AskingGrownUp || game.Phase == GamePhase.Start || game.Phase == GamePhase.Party
                || game.Phase == GamePhase.Scanning, "the game goes on in places from before: " + game.Phase);
        }

        void LookAtAnchors()
        {
            if (watched != game.PlacesToWatch)
            {
                watched = game.PlacesToWatch;
                anchors = watched == null ? null : new Vec3[watched.Count];
                anchoredAt = shift;
                anchoredFrom = now + Between(0, 0.3);
            }
            for (int i = 0; i < (anchors?.Length ?? 0); i++)
            {
                float missing = now < anchoredFrom || i < anchorsMissing ? float.NaN : 0;
                anchors[i] = new Vec3((float)(watched[i].X + shift.x - anchoredAt.x) + missing, (float)(watched[i].Y + shift.y - anchoredAt.y), (float)(watched[i].Z + shift.z - anchoredAt.z));
            }
            game.WatchedPlaces = anchors;
        }

        // ---- What hands do.

        double Between(double from, double to) => from + random.NextDouble() * (to - from);

        double MetersTo(HiddenCreature creature) => Math.Sqrt(Math.Pow(creature.Pose.Position.X - x - shift.x, 2) + Math.Pow(creature.Pose.Position.Z - z - shift.z, 2));

        bool IsInView(HiddenCreature creature)
        {
            double angle = Math.Atan2(creature.Pose.Position.X - x - shift.x, creature.Pose.Position.Z - z - shift.z) - Facing;
            return Math.Cos(angle) > 0.8;
        }

        void Wait(double seconds)
        {
            for (double end = now + seconds; now < end - 1e-9;)
                Tick();
        }

        void FaceTo(double toX, double toZ, double down = -0.4)
        {
            double length = Math.Sqrt((toX - x) * (toX - x) + (toZ - z) * (toZ - z));
            if (length > 0.01)
                forward = new Vec3((float)((toX - x) / length), (float)down, (float)((toZ - z) / length));
        }

        // Gives false when the phase changed on the way.
        bool WalkTo(double toX, double toZ)
        {
            GamePhase phase = game.Phase;
            FaceTo(toX, toZ);
            double length = Math.Sqrt((toX - x) * (toX - x) + (toZ - z) * (toZ - z)), fromX = x, fromZ = z;
            int frames = (int)Math.Ceiling(length / (Speed * frame));
            for (int i = 1; i <= frames; i++)
            {
                (x, z) = (fromX + (toX - fromX) * i / frames, fromZ + (toZ - fromZ) * i / frames);
                Tick();
                if (game.Phase != phase)
                    return false;
            }
            return true;
        }

        // Back and forth over the walk of the grown-up.
        bool WalkOn(int steps)
        {
            for (; steps > 0; steps--)
            {
                int count = world.Walk.Count, next = ++walkAt % (2 * count - 2);
                (double toX, double toZ) = world.Walk[next < count ? next : 2 * count - 2 - next];
                if (!WalkTo(toX, toZ))
                    return false;
            }
            return true;
        }

        void LiftTo(double toY)
        {
            while (Math.Abs(toY - y) > 1e-9)
            {
                y += Math.Max(-LiftSpeed * frame, Math.Min(LiftSpeed * frame, toY - y));
                Tick();
            }
        }

        void Tap(int id)
        {
            string why = WhyNothing();
            HiddenCreature creature = game.Round?.Creatures.FirstOrDefault(c => c.Id == id);
            bool wasFound = creature != null && creature.IsFound;
            int count = game.Found, answers = creatureCues;
            game.Tap(id);
            TakeCues();
            if (why != null || creature == null)
            {
                TapsOnNothing++;
                Rule(game.Found == count && creatureCues == answers, "a touch was answered " + (why ?? "with no creature there"));
            }
            if (game.Found > count)
                Rule(!wasFound && game.Found == count + 1 && MetersTo(creature) <= TapMeters + 0.001, "a touch found something far away");
            CheckAfterPress();
        }

        // A press can change everything, and the screen shows it before the next frame.
        void CheckAfterPress()
        {
            CheckPhase();
            CheckRound();
            CheckShown();
            CheckFinds();
        }

        void Press(Action what)
        {
            bool wasInHunt = game.Phase == GamePhase.Hunting || game.Phase == GamePhase.Paused;
            GamePhase from = game.Phase;
            what();
            if (from != game.Phase && !wasInHunt && (from == GamePhase.Start || from == GamePhase.Party) || game.Phase == GamePhase.Start)
                // A new hunt begins from nothing.
                (found, total) = (game.Found, game.Total);
            if (area == null && game.Proposed != null)
                area = new Area { Shift = shift, Walked = walked };
            TakeCues();
            CheckAfterPress();
        }

        void TypeRight()
        {
            if (!game.CanAnswerSum)
                return;
            while (game.Sum.Typed != "")
                game.DeleteDigit();
            game.Solve();
            Rule(game.IsSumRight, "the right answer was not taken");
            solvedAt = now;
        }

        // Small hands anywhere on the screen. They never solve a sum, or it would be a grown-up.
        void SmallHands()
        {
            Note("small hands");
            for (int i = random.Next(3, 15); i > 0; i--)
            {
                bool wasRight = game.IsSumRight;
                switch (random.Next(11))
                {
                    case 0: Press(() => MainButton.Press(game)); break;
                    case 1: Press(() => { if (!wasRight) game.StartScan(); }); break;
                    case 2: Press(() => { if (!wasRight) game.HoldApprove(true); }); break;
                    case 3: Press(() => game.HoldApprove(false)); isHolding = false; break;
                    case 4: Press(() => game.TypeDigit(random.Next(10))); break;
                    case 5: Press(() => game.DeleteDigit()); break;
                    case 6:
                        Press(() =>
                        {
                            if (game.Sum != null && game.Sum.Typed == game.Sum.Answer.ToString())
                                game.DeleteDigit();
                            game.EnterAnswer();
                        });
                        break;
                    case 7: Press(() => game.OpenSettings()); break;
                    case 8: Press(() => game.CloseSettings()); break;
                    default: Tap(random.Next(10)); break;
                }
                Rule(wasRight || !game.IsSumRight, "small hands solved the sum");
                if (random.Next(3) == 0)
                    Tick();
            }
            game.CloseSettings();
        }

        // ---- What goes wrong.

        void Trouble()
        {
            trouble--;
            isScanTroubled = true;
            HuntRound had = game.Round;
            RoomModel proposed = game.Proposed;
            bool hadPlaces = area != null;
            switch (random.Next(20))
            {
                case 0:
                case 1:
                    // While it is lost it can be carried on, no faster than anybody walks.
                    tracking = false;
                    double seconds = Between(0.05, LongestLoss - 2 * frame - 0.01);
                    for (double end = now + seconds; now < end - 1e-9;)
                    {
                        if (random.Next(3) == 0)
                            x += Between(0, 0.8) * frame;
                        Tick();
                        Tap(random.Next(10));
                    }
                    tracking = true;
                    Tick();
                    if (had != null && hadPlaces)
                    {
                        Rule(game.Round == had, "a short loss ended the hunt");
                        Note("the hunt went on after a short loss");
                    }
                    Rule(proposed == null || game.Proposed == proposed || game.Phase == GamePhase.Hunting, "a short loss ended the approval");
                    break;
                case 2:
                    tracking = false;
                    Wait(Between(LongestLoss + 2 * frame, 12));
                    Move(random.Next(2) == 0 ? 0 : Between(0, 3));
                    tracking = true;
                    Tick();
                    break;
                case 3:
                    // Comes back soon, but further away than anybody walks meanwhile.
                    tracking = false;
                    double lost = Between(frame, 1.9);
                    Wait(lost);
                    Move(1.5 * (now + frame - trackedAt) + 0.25 + Between(0.1, 2));
                    tracking = true;
                    Lose();
                    Tick();
                    AfterJump();
                    break;
                case 4:
                    Wait(0.6);
                    Move(3.0 * 0.5 + 0.25 + Between(0.2, 2));
                    Lose();
                    Tick();
                    AfterJump();
                    break;
                case 5:
                case 6:
                    GoAway();
                    break;
                case 7:
                    roomNumber++;
                    if (random.Next(2) == 0)
                        Move(Between(0, 2));
                    Lose();
                    Tick();
                    AfterJump();
                    break;
                case 8:
                case 9:
                    if (JerkAway())
                        break;
                    if (area == null || !IsAnyAnchorKnown)
                        break;
                    Note("small correction");
                    Move(Between(0.02, 0.19));
                    Tick();
                    Wait(Between(0, 1));
                    break;
                case 10:
                    if (JerkAway())
                        break;
                    if (area == null || !IsAnyAnchorKnown)
                        break;
                    // So slowly that it looks like walking.
                    double angle = Between(0, 2 * Math.PI);
                    for (int i = random.Next(5, 60); i > 0; i--)
                    {
                        shift = (shift.x + 0.01 * Math.Cos(angle), shift.y, shift.z + 0.01 * Math.Sin(angle));
                        Tick();
                    }
                    break;
                case 11:
                case 12:
                    Note("held low");
                    HoldAt(world.FloorY + Between(-0.04, 0.29));
                    break;
                case 13:
                    Note("carried upstairs");
                    HoldAt(world.FloorY + Between(2.1, 4.5));
                    break;
                case 14:
                    Note("carried downstairs");
                    HoldAt(world.FloorY - Between(0.1, 2.5));
                    break;
                case 15:
                    Note("another level");
                    Press(() => game.SetLevel((Level)random.Next(3)));
                    Press(() => game.SetSize((RoundSize)random.Next(3)));
                    break;
                case 16:
                    Note("camera off");
                    game.IsCameraBlocked = true;
                    tracking = false;
                    Wait(Between(0.2, 4));
                    game.IsCameraBlocked = false;
                    tracking = true;
                    Tick();
                    break;
                case 17:
                    Note("no number for a place");
                    isNumberMissing = true;
                    Wait(Between(0.1, 3));
                    isNumberMissing = false;
                    Tick();
                    break;
                case 18:
                    if (game.Phase != GamePhase.Hunting || random.Next(3) > 0)
                        break;
                    Note("went home");
                    Press(() => game.GoToStart());
                    Rule(game.Round == null, "a round goes on at the start");
                    Wait(Between(0.6, 2));
                    break;
                default:
                    SmallHands();
                    break;
            }
        }

        // The iPad's idea of the room moves, and with it everything it says.
        void Move(double meters)
        {
            double angle = Between(0, 2 * Math.PI), up = Between(-0.3, 0.3);
            shift = (shift.x + meters * Math.Cos(angle) * Math.Cos(up), shift.y + meters * Math.Sin(up), shift.z + meters * Math.Sin(angle) * Math.Cos(up));
        }

        // No place is watched, but an iPad that is held still and moves in little jerks says enough.
        bool JerkAway()
        {
            if (area == null || anchorsMissing < 4 || frame > 0.04)
                return false;
            double angle = Between(0, 2 * Math.PI);
            for (int i = 1; i <= 3; i++)
            {
                Wait(0.6);
                shift = (shift.x + 0.1 * Math.Cos(angle), shift.y, shift.z + 0.1 * Math.Sin(angle));
                if (i == 3)
                    Lose();
                Tick();
            }
            AfterJump();
            return true;
        }

        void AfterJump()
        {
            if (game.Phase != GamePhase.Scanning)
                CheckNothingIsLeft();
        }

        void GoAway()
        {
            double seconds = Between(0.1, 400);
            Lose();
            solvedAt = double.NegativeInfinity;
            isHolding = false;
            game.HoldApprove(false);
            // It may lie still, or be somewhere else, and its clock may or may not have gone on.
            if (random.Next(2) == 0)
                Move(Between(0, 3));
            if (random.Next(2) == 0)
                now += seconds;
            trackedAt = now;
            game.WasAway(seconds);
            CheckNothingIsLeft();
            Rule(!game.IsSumRight || game.IsInSettings, "an answer from before the app was away still counts");
            CheckAfterPress();
            Tick();
        }

        void HoldAt(double height)
        {
            double usual = 0;
            LiftTo(height);
            if (random.Next(2) == 0)
                WalkOn(random.Next(1, 4));
            for (int i = random.Next(1, 6); i > 0; i--)
            {
                Wait(Between(0.1, 0.8));
                Tap(random.Next(10));
            }
            if (random.Next(5) == 0)
                GoAway();
            LiftTo(usual);
        }

        // ---- The round.

        /// <summary>Plays until everything is found, whatever happens on the way.</summary>
        public void PlayToTheParty()
        {
            for (int parties = random.Next(3) == 0 ? 2 : 1; parties > 0;)
            {
                if (trouble > 0 && random.Next(3) == 0)
                {
                    Trouble();
                    continue;
                }
                switch (game.Phase)
                {
                    case GamePhase.Start:
                        Start();
                        break;
                    case GamePhase.AskingGrownUp:
                        LetGrownUpBegin();
                        break;
                    case GamePhase.Scanning:
                        Scan();
                        break;
                    case GamePhase.Approving:
                        Approve();
                        break;
                    case GamePhase.Hunting:
                        Hunt();
                        break;
                    case GamePhase.Paused:
                        Tick();
                        break;
                    case GamePhase.Party:
                        parties--;
                        Party(parties > 0);
                        break;
                }
            }
        }

        void Start()
        {
            Wait(0.6);
            // The hour is over, or nearly.
            if (area != null && random.Next(6) == 0)
                LetTimePass();
            bool wasOld = area != null && now - area.ApprovedAt > ApprovedFor;
            if (area != null && !wasOld)
                Note("played again");
            Press(() => MainButton.Press(game));
            if (wasOld)
            {
                Note("an approval grew too old");
                Rule(game.Phase == GamePhase.AskingGrownUp, "an old approval still counts");
            }
            Rule(game.Phase != GamePhase.Start && game.Phase != GamePhase.Party || game.WaitsToPlay, "the big button does nothing");
        }

        // An iPad that lies there and says where it is every two seconds.
        void LetTimePass()
        {
            double end = area.ApprovedAt + ApprovedFor + (random.Next(3) == 0 ? -10 : 10);
            while (now < end)
            {
                now += Math.Max(0, Math.Min(2, end - now) - frame);
                trackedAt = Math.Max(trackedAt, now - 2);
                Tick();
            }
        }

        void AnswerWrong()
        {
            Note("wrong answer");
            while (game.Sum.Typed != "")
                game.DeleteDigit();
            int wrong = 10 + (game.Sum.Answer - 10 + random.Next(1, 90)) % 90;
            game.TypeAnswer(wrong);
            Rule(!game.IsSumRight, "a wrong answer was taken");
            // Nothing counts for a while, the right one neither.
            game.Solve();
            Rule(!game.IsSumRight, "no wait after a wrong answer");
            Press(() => game.StartScan());
            Press(() => game.HoldApprove(true));
            Press(() => game.HoldApprove(false));
        }

        void LetGrownUpBegin()
        {
            tracking = true;
            isScanTroubled = false;
            if (++scansInARow > MostScansInARow)
                throw hasHunted ? new RuleBroken("the room cannot be scanned well enough any more") : (Exception)new RoomRefused();
            // The scan begins where the first one did.
            walkAt = 0;
            WalkTo(world.Walk[0].x, world.Walk[0].z);
            while (game.Phase == GamePhase.AskingGrownUp)
            {
                if (game.CanAnswerSum && random.Next(8) == 0)
                    AnswerWrong();
                TypeRight();
                Tick();
                if (random.Next(10) == 0)
                    Wait(16);
                if (game.IsSumRight)
                    Press(() => game.StartScan());
            }
            // The new map takes its time.
            tracking = random.Next(4) == 0;
            Wait(Between(0.1, 1.2));
            tracking = true;
        }

        void Scan()
        {
            int most = 2 * world.Walk.Count, least = random.Next(3) == 0 ? most : random.Next(10, most);
            for (int step = 0; step < most; step++)
            {
                if (!WalkOn(1))
                    return;
                if (step > least && game.CanFinishScan)
                    break;
                if (trouble > 0 && random.Next(60) == 0)
                {
                    Trouble();
                    return;
                }
            }
            for (int i = 0; i < 2 / frame && !game.CanFinishScan; i++)
                Tick();
            Press(() => game.FinishScan());
            if (game.Phase == GamePhase.Scanning)
                Press(() => game.AskToScan());
        }

        void Approve()
        {
            if (area == null)
                area = new Area { Shift = shift, Walked = walked };
            if (random.Next(8) == 0 && game.CanAnswerSum)
                AnswerWrong();
            TypeRight();
            for (int i = 0; i < 400 && game.Phase == GamePhase.Approving && !(game.IsAreaReady && game.IsSumRight); i++)
            {
                TypeRight();
                Tick();
            }
            if (game.Phase != GamePhase.Approving || !game.IsSumRight)
                return;
            isHolding = true;
            Press(() => game.HoldApprove(true));
            if (random.Next(5) == 0)
            {
                Note("wrong hold");
                Wait(Between(0.1, HoldFor - 0.2));
                Rule(game.Phase != GamePhase.Hunting, "a short hold was enough");
                isHolding = false;
                Press(() => game.HoldApprove(false));
                return;
            }
            for (int i = 0; i < (HoldFor + 0.5) / frame && game.Phase == GamePhase.Approving; i++)
                Tick();
        }

        void Hunt()
        {
            scansInARow = 0;
            hasHunted = true;
            Hints hints = game.CurrentHints;
            HiddenCreature[] left = game.Round.Creatures.Where(c => !c.IsFound).ToArray();
            HiddenCreature near = left.OrderBy(MetersTo).First();
            // After a while a grown-up takes the child by the hand.
            if (now - foundAt > 150)
            {
                if (WalkTo(near.Pose.Position.X - shift.x, near.Pose.Position.Z - shift.z))
                    Tap(near.Id);
                Tick();
                return;
            }
            if (hints.ShowRing || hints.ShowArrow)
            {
                Follow();
                return;
            }
            switch (random.Next(6))
            {
                case 0:
                    Wait(Between(0.2, 25));
                    break;
                case 1:
                case 2:
                    // Touches whatever it sees, and goes straight to it if it is told to.
                    HiddenCreature wanted = left[random.Next(left.Length)];
                    isCloserTold = false;
                    FaceTo(wanted.Pose.Position.X - shift.x, wanted.Pose.Position.Z - shift.z);
                    Tick();
                    Tap(wanted.Id);
                    if (isCloserTold)
                        WalkTo(wanted.Pose.Position.X - shift.x, wanted.Pose.Position.Z - shift.z);
                    Tick();
                    break;
                case 3:
                    if (MetersTo(near) < LookMeters)
                    {
                        FaceTo(near.Pose.Position.X - shift.x, near.Pose.Position.Z - shift.z, -1.4 / Math.Max(0.3, MetersTo(near)));
                        Wait(1.3);
                    }
                    break;
                default:
                    WalkOn(random.Next(1, 8));
                    break;
            }
        }

        void Follow()
        {
            for (int i = random.Next(10, 120); i > 0 && game.Phase == GamePhase.Hunting; i--)
            {
                Hints hints = game.CurrentHints;
                double angle;
                if (hints.ShowRing)
                {
                    Vec3 p = game.Round.Creatures.First(c => c.Id == hints.TargetId).Pose.Position;
                    angle = Math.Atan2(p.X - x - shift.x, p.Z - z - shift.z);
                    if (random.Next(20) == 0)
                    {
                        Tap(hints.TargetId.Value);
                        Tick();
                        return;
                    }
                }
                else if (hints.ShowArrow)
                    angle = Facing + hints.ArrowDegrees * Math.PI / 180;
                else
                    return;
                forward = new Vec3((float)Math.Sin(angle), -0.4f, (float)Math.Cos(angle));
                double step = Math.Min(0.05, Speed * frame);
                (x, z) = (x + step * Math.Sin(angle), z + step * Math.Cos(angle));
                Tick();
            }
        }

        void Party(bool again)
        {
            Rule(game.Found == game.Total && game.Total > 0 && (game.Round == null || game.Round.Left == 0), "a party before everything was found");
            Parties++;
            Found += game.Found;
            for (double end = now + 1.7; now < end;)
            {
                Tick();
                Tap(random.Next(10));
            }
            Rule(game.Phase == GamePhase.Party && game.IsDancing && !game.ShowsCreatures, "no party on the screen");
            if (again)
                Start();
        }
    }
}
