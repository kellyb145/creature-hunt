using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>In Approving a grown-up looks at the area the game will use, and no creature exists yet.</summary>
    public enum GamePhase { Start, Scanning, Approving, Hunting, Paused, Party }

    /// <summary>Where the iPad is, which way it looks, and whether it knows its place in the room.</summary>
    public readonly struct SeekerLook
    {
        public readonly Vec3 Position;
        public readonly Vec3 Forward;
        public readonly bool Tracking;

        public SeekerLook(Vec3 position, Vec3 forward, bool tracking)
        {
            Position = position;
            Forward = forward;
            Tracking = tracking;
        }
    }

    /// <summary>Something the child should see or hear. New kinds go at the end.</summary>
    public enum CueKind { ScanStarted, HuntStarted, Found, TrickAgain, TooFar, Party, ApprovalAsked, ScanRestarted, WentToStart }

    public readonly struct Cue
    {
        public readonly CueKind Kind;

        /// <summary>The creature it is about, or 0.</summary>
        public readonly int CreatureId;

        public Cue(CueKind kind, int creatureId = 0)
        {
            Kind = kind;
            CreatureId = creatureId;
        }
    }

    /// <summary>
    /// The whole game without pictures. It is told the time, where the iPad is and what was tapped, and it says what there is
    /// to show. A button pressed at the wrong moment does nothing.
    /// </summary>
    public sealed class HuntGame
    {
        const byte Player = 0;

        // Three readings in a row are needed to believe a jump, so this spacing means the iPad must stay there for 0.6 s.
        const double SecondsBetweenSteps = 0.3;
        const double SecondsBetweenChecks = 0.5;

        // A check of a big room is about 700 parts. All at once it would make the picture stutter.
        const int CheckPartsPerTick = 40;
        const int RoundsRemembered = 2;

        /// <summary>How long a grown-up holds the button to approve the area.</summary>
        public const double SecondsToApprove = 2;

        // If the game stands still for a moment, that moment does not count as holding the button.
        const double LongestFrame = 0.25;
        const double TrickSeconds = 1.5;
        const double Rounding = 1e-6;

        // A creature counts as looked at when it is within 15 degrees of the middle of the picture.
        static readonly double LookingAt = Math.Cos(15 * Math.PI / 180);

        readonly IReadOnlyList<string> species;
        readonly int seed;
        readonly Queue<Cue> cues = new Queue<Cue>();
        readonly Queue<List<Vec3>> recent = new Queue<List<Vec3>>();
        readonly HashSet<int> cuedThisTick = new HashSet<int>();
        readonly Dictionary<int, double> trickEndsAt = new Dictionary<int, double>();

        SafeArea walked = new SafeArea();
        IReadOnlyList<RoomSurface> seen = new List<RoomSurface>();
        RoomModel room;
        RoomModel checking;
        LookTimer lookTimer = new LookTimer();
        Vec3 seeker;
        double now;
        double nextStepAt;
        double nextCheckAt;
        double heldSeconds;
        bool isHeld;
        bool foundPlaces;
        int rounds;
        GamePhase phase = GamePhase.Start;

        public GamePhase Phase
        {
            get => phase;
            private set
            {
                if (value != phase)
                    PhaseSince = now;
                phase = value;
            }
        }

        /// <summary>When the phase last changed.</summary>
        public double PhaseSince { get; private set; } = double.NegativeInfinity;

        public double Now => now;

        /// <summary>The room a grown-up is asked to approve, or null. Its Ground is the area the game will use.</summary>
        public RoomModel Proposed { get; private set; }

        /// <summary>How much of the holding is done, from 0 to 1.</summary>
        public float Approved => (float)Math.Min(1, heldSeconds / SecondsToApprove);

        /// <summary>The round being played, or null when there is none.</summary>
        public HuntRound Round { get; private set; }

        public Level Level { get; private set; } = Level.Easy;
        public RoundSize Size { get; private set; } = RoundSize.Short;
        public SeekerLook Look { get; private set; }

        /// <summary>True once the scan has found enough good places, while the iPad knows where it is. Worked out a little at a time.</summary>
        public bool CanFinishScan => Phase == GamePhase.Scanning && foundPlaces && Look.Tracking;

        /// <summary>True when a new round can start in the room already scanned.</summary>
        public bool CanPlayAgain => room != null && (Phase == GamePhase.Party || Phase == GamePhase.Start);

        public HuntGame(IReadOnlyList<string> species, int seed)
        {
            this.species = species;
            this.seed = seed;
        }

        /// <summary>Changes the level now. Creatures already hidden stay where they are.</summary>
        public void SetLevel(Level level)
        {
            Level = level;
            nextCheckAt = 0;
        }

        public void SetSize(RoundSize size)
        {
            Size = size;
            nextCheckAt = 0;
        }

        public void StartScan() => StartScan(CueKind.ScanStarted);

        void StartScan(CueKind why)
        {
            room = null;
            Proposed = null;
            checking = null;
            Round = null;
            recent.Clear();
            walked = new SafeArea();
            seen = new List<RoomSurface>();
            foundPlaces = false;
            // The surfaces are seen from here on, so a jump counts from here on. If starting the scan makes the iPad measure from
            // somewhere else, the scan starts once more by itself, this time from the new place.
            nextStepAt = now + SecondsBetweenSteps;
            if (Look.Tracking)
                walked.AddStep(Look.Position);
            nextCheckAt = 0;
            cues.Clear();
            Phase = GamePhase.Scanning;
            cues.Enqueue(new Cue(why));
        }

        /// <summary>Keeps the room as it is now and asks a grown-up to approve it. Nothing is hidden yet.</summary>
        public void FinishScan()
        {
            if (Phase != GamePhase.Scanning || !Look.Tracking)
                return;
            var scanned = new RoomModel(seen.ToArray(), walked);
            if (!Plan(scanned).CanPlay)
            {
                foundPlaces = false;
                return;
            }
            Proposed = scanned;
            heldSeconds = 0;
            isHeld = false;
            Phase = GamePhase.Approving;
            cues.Enqueue(new Cue(CueKind.ApprovalAsked));
        }

        /// <summary>
        /// Call with true when the grown-up's button goes down and with false when it is let go. Two seconds without a break
        /// approve the area, for every round until the next scan. The other choice is StartScan.
        /// </summary>
        public void HoldApprove(bool held)
        {
            held &= Phase == GamePhase.Approving;
            if (held == isHeld)
                return;
            isHeld = held;
            heldSeconds = 0;
        }

        /// <summary>Starts another round in the same room. If no round fits there any more, the room is scanned again.</summary>
        public void PlayAgain()
        {
            if (CanPlayAgain && Look.Tracking && !StartRound(room))
                StartScan();
        }

        public void GoToStart()
        {
            if (Phase == GamePhase.Start)
                return;
            Phase = GamePhase.Start;
            Round = null;
            Proposed = null;
            cues.Clear();
            cues.Enqueue(new Cue(CueKind.WentToStart));
        }

        /// <summary>
        /// Call when the app comes back after it was away, for however short a time. The iPad may have moved meanwhile and can
        /// come back with every place shifted and say nothing, so no place from before is used again.
        /// </summary>
        public void WasAway()
        {
            room = null;
            if (Phase != GamePhase.Start && Phase != GamePhase.Party)
                StartScan(CueKind.ScanRestarted);
        }

        public void Tick(double now, SeekerLook look, IReadOnlyList<RoomSurface> surfaces)
        {
            double passed = Math.Min(LongestFrame, Math.Max(0, now - this.now));
            this.now = now;
            Look = look;
            cuedThisTick.Clear();
            if (look.Tracking)
                seeker = look.Position;

            if (Phase == GamePhase.Scanning)
                Scan(surfaces);
            else if (Phase == GamePhase.Approving)
                WaitForApproval(passed);
            else if (Phase == GamePhase.Hunting)
                FindByLooking();
        }

        public void Tap(int creatureId)
        {
            if (Round == null || !Look.Tracking)
                return;
            HiddenCreature creature = Round.Creatures.FirstOrDefault(c => c.Id == creatureId);
            if (creature == null || cuedThisTick.Contains(creatureId))
                return;

            if (creature.IsFound)
            {
                // A trick is seen to its end before it can start again.
                if (!trickEndsAt.TryGetValue(creatureId, out double endsAt) || now >= endsAt - Rounding)
                    AddCreatureCue(CueKind.TrickAgain, creatureId);
            }
            else if (CatchRules.CanTap(MetersTo(creature)))
                Catch(creatureId);
            else
                AddCreatureCue(CueKind.TooFar, creatureId);
        }

        public bool TryTakeCue(out Cue cue) => cues.TryDequeue(out cue);

        void Scan(IReadOnlyList<RoomSurface> surfaces)
        {
            seen = surfaces;
            if (Look.Tracking && now >= nextStepAt)
            {
                nextStepAt = now + SecondsBetweenSteps;
                bool hadPlace = walked.Steps.Count > 0;
                if (walked.AddStep(Look.Position))
                {
                    StartScan(hadPlace ? CueKind.ScanRestarted : CueKind.ScanStarted);
                    return;
                }
            }
            if (checking == null && now >= nextCheckAt)
            {
                nextCheckAt = now + SecondsBetweenChecks;
                checking = new RoomModel(seen, walked);
            }
            if (checking == null || !checking.Ground.Continue(CheckPartsPerTick))
                return;
            foundPlaces = HuntMaker.CanPlay(checking, Level, seeker);
            checking = null;
        }

        void WaitForApproval(double passed)
        {
            // Without its place the iPad draws the area somewhere else, so nobody can judge it.
            heldSeconds = isHeld && Look.Tracking ? heldSeconds + passed : 0;
            if (heldSeconds < SecondsToApprove - Rounding)
                return;
            RoomModel approved = Proposed;
            Proposed = null;
            isHeld = false;
            if (StartRound(approved))
                room = approved;
            else
                StartScan();
        }

        bool StartRound(RoomModel where)
        {
            HuntPlan plan = Plan(where);
            if (!plan.CanPlay)
                return false;
            rounds++;
            Round = new HuntRound(plan.Creatures);
            recent.Enqueue(plan.Creatures.Select(creature => creature.Pose.Position).ToList());
            while (recent.Count > RoundsRemembered)
                recent.Dequeue();
            lookTimer = new LookTimer();
            trickEndsAt.Clear();
            Phase = GamePhase.Hunting;
            cues.Enqueue(new Cue(CueKind.HuntStarted));
            return true;
        }

        HuntPlan Plan(RoomModel where) => HuntMaker.Make(where, Level, RoundSizes.Count(Size), seeker, species,
            unchecked(seed * 7919 + rounds), recent.SelectMany(places => places).ToList());

        void FindByLooking()
        {
            HiddenCreature target = Look.Tracking ? LookedAt() : null;
            int? found = lookTimer.Tick(now, Level, target?.Id, target == null ? 0f : MetersTo(target));
            if (found != null)
                Catch(found.Value);
        }

        // The creature nearest to the middle of the picture, among those not found and near enough to count.
        HiddenCreature LookedAt()
        {
            HiddenCreature best = null;
            double bestCosine = LookingAt;
            foreach (HiddenCreature creature in Round.Creatures)
            {
                if (creature.IsFound || MetersTo(creature) > CatchRules.LookMeters)
                    continue;
                Vec3 p = creature.Pose.Position;
                double x = p.X - Look.Position.X;
                double y = p.Y + SpotFinder.CreatureHeight * creature.Scale / 2 - Look.Position.Y;
                double z = p.Z - Look.Position.Z;
                Vec3 f = Look.Forward;
                double lengths = Math.Sqrt((x * x + y * y + z * z) * ((double)f.X * f.X + (double)f.Y * f.Y + (double)f.Z * f.Z));
                double cosine = lengths == 0 ? 0 : (x * f.X + y * f.Y + z * f.Z) / lengths;
                if (cosine < bestCosine)
                    continue;
                best = creature;
                bestCosine = cosine;
            }
            return best;
        }

        // Along the floor, so that how high the iPad is held does not matter.
        float MetersTo(HiddenCreature creature) => Flat.Distance(Look.Position, creature.Pose.Position);

        void Catch(int creatureId)
        {
            Round.TryCatch(Player, creatureId, now);
            while (Round.TryTakeEvent(out HuntEvent found))
                AddCreatureCue(CueKind.Found, found.CreatureId);
            if (!Round.IsOver || Phase != GamePhase.Hunting)
                return;
            Phase = GamePhase.Party;
            cues.Enqueue(new Cue(CueKind.Party));
        }

        // One cue per creature per frame, so a whole hand on the screen does not cut its own reward short.
        void AddCreatureCue(CueKind kind, int creatureId)
        {
            if (!cuedThisTick.Add(creatureId))
                return;
            cues.Enqueue(new Cue(kind, creatureId));
            if (kind == CueKind.Found || kind == CueKind.TrickAgain)
                trickEndsAt[creatureId] = now + TrickSeconds;
        }
    }
}
