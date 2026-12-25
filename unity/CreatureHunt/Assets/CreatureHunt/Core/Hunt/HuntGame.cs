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
    public enum CueKind { ScanStarted, HuntStarted, Found, TrickAgain, TooFar, Party, ApprovalAsked, ScanRestarted, WentToStart,
        ArrowShown, Beat, LookUp, ScanGood, PartyDance,
        Lost, ScanMore, FloorInDoubt, CameraOff, RingShown,
        /// <summary>A creature too far away was touched, and the child must not walk straight to it.</summary>
        NotStraight }

    /// <summary>A big picture in the middle of the screen about something that has to be done first.</summary>
    public enum Notice { None, LookAround, ScanAgain, MoreRoom, FloorInDoubt, CameraOff }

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

        const double SecondsBetweenSteps = 0.3;
        const double SecondsBetweenChecks = 0.5;

        // A check of a big room is about 700 parts. All at once it would make the picture stutter.
        const int CheckPartsPerTick = 40;

        // The ways through the room take about 35 frames, and the rest of the floor to show about 25, while the grown-up solves the sum.
        const int WayPartsPerTick = 40;

        // Looking for the way back from one place is more work.
        const int FloorPartsPerTick = 20;
        const int RoundsRemembered = 2;

        /// <summary>How long no answer counts after a wrong one. It doubles each time, or tapping at random would soon be right.</summary>
        public const double SecondsAfterWrongAnswer = 3;

        const double LongestWaitForAnswer = 60;

        /// <summary>How long a grown-up holds the button to approve the area.</summary>
        public const double SecondsToApprove = 2;

        // If the game stands still for a moment, that moment does not count as holding the button.
        const double LongestFrame = 0.25;
        const double TrickSeconds = 1.5;

        // At the start of a scan the iPad always needs a moment to find its place.
        const double SecondsUntilLostInNewScan = 4;
        const double SecondsBetweenReminders = 10;
        const double SecondsUntilScanMore = 60, SecondsBetweenScanMore = 30;
        const double SecondsOfNotice = 4;

        // While a floor is only just coming into sight the game may doubt for a moment.
        const double SecondsUntilDoubtIsTold = 3;
        const double SecondsBetweenDoubts = 30;
        const double SecondsBetweenCameraOff = 30;

        /// <summary>How long the last find is seen in the room before the party begins on the screen.</summary>
        public const double SecondsUntilDance = 1.6;

        // A scan that could be finished for this long is good enough, also in a room that never fills the picture.
        const double SecondsUntilGoodEnough = 20;
        const double Rounding = 1e-6;

        // A creature counts as looked at when it is within 15 degrees of the middle of the picture.
        static readonly double LookingAt = Math.Cos(15 * Math.PI / 180);

        readonly IReadOnlyList<string> species;
        readonly int seed;
        readonly Queue<Cue> cues = new Queue<Cue>();
        readonly Queue<List<Vec3>> recent = new Queue<List<Vec3>>();
        readonly HashSet<int> cuedThisTick = new HashSet<int>();
        readonly Dictionary<int, double> trickEndsAt = new Dictionary<int, double>();

        readonly PlaceGuard guard = new PlaceGuard();
        readonly HintRules hints = new HintRules();
        readonly LookUpReminder lookUp = new LookUpReminder();

        // Seconds of hunting. This clock stands still in every pause, scan and approval, and all hints and reminders go by it.
        double played;
        double foundAt = double.NegativeInfinity;
        double beatAt;
        bool isArrowTold, isRingTold;
        bool goesOn;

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
        readonly Random sums;
        GrownUpSum sum;
        bool isSumRight;
        int wrongAnswers;
        double nextAnswerAt = double.NegativeInfinity;
        bool foundPlaces;
        ScanProgress progress = new ScanProgress();
        double readySince = double.NaN;
        bool isScanGood;
        bool waitsToPlay;
        TrackingGuard tracking = new TrackingGuard();
        double lostToldAt = double.NegativeInfinity;
        double scanBegan = double.NegativeInfinity;
        bool isScanRestarted;

        // Seconds of scanning without enough places, and in doubt about the floor. Neither goes on while the iPad is lost.
        double poorSeconds, doubtSeconds;
        double nextScanMoreAt, nextDoubtAt;
        double moreRoomUntil = double.NegativeInfinity;
        double cameraToldAt = double.NegativeInfinity;
        int rounds;
        int roomNumber;

        // Starting a scan makes the room new, so one change of its number is only the scan's own beginning.
        bool expectsNewRoom;

        // True from the start of a scan until the iPad first knows its place.
        bool isBlind;

        // When a hunt has to start over in a new scan: the creatures still to be found, and how many were found already.
        List<string> stillToFind;
        int foundBefore;
        readonly List<string> foundSpecies = new List<string>();
        GamePhase phase = GamePhase.Start;

        public GamePhase Phase
        {
            get => phase;
            private set
            {
                if (value != phase)
                {
                    PhaseSince = now;
                    IsDancing = false;
                    waitsToPlay = false;
                }
                phase = value;
            }
        }

        /// <summary>When the phase last changed.</summary>
        public double PhaseSince { get; private set; } = double.NegativeInfinity;

        public double Now => now;

        /// <summary>The room a grown-up is asked to approve, or null. Its Ground is the area the game will use.</summary>
        public RoomModel Proposed { get; private set; }

        /// <summary>True once all the floor of Proposed is known that has to be shown. Nobody can approve it before.</summary>
        public bool IsAreaReady { get; private set; }

        /// <summary>The sum a grown-up solves before the hold counts, or null when nobody is asked to approve.</summary>
        public GrownUpSum Sum => Proposed == null ? null : sum;

        /// <summary>True once the sum for this area was solved. Only then does holding the button do anything.</summary>
        public bool IsSumRight => Proposed != null && isSumRight;

        /// <summary>False for a while after a wrong answer, and while the iPad does not know its place.</summary>
        public bool CanAnswerSum => Sum != null && !isSumRight && Look.Tracking && now >= nextAnswerAt;

        /// <summary>How much of the holding is done, from 0 to 1.</summary>
        public float Approved => (float)Math.Min(1, heldSeconds / SecondsToApprove);

        /// <summary>The round being played, or null when there is none.</summary>
        public HuntRound Round { get; private set; }

        /// <summary>
        /// False while the iPad does not know its place: creatures would be drawn somewhere else in the real room. False at the
        /// party too, or a child may run to them.
        /// </summary>
        public bool ShowsCreatures => Round != null && Look.Tracking && !IsDancing;

        /// <summary>True when the party is going on, which is only on the screen.</summary>
        public bool IsDancing { get; private set; }

        /// <summary>The species found in this hunt, in that order, also from before the room had to be scanned again.</summary>
        public IReadOnlyList<string> FoundSpecies => foundSpecies;

        /// <summary>What to show big in the middle of the screen now.</summary>
        public Notice Notice { get; private set; }

        /// <summary>Set to true while the camera may not be used, for example because it was turned off in Settings.</summary>
        public bool IsCameraBlocked { get; set; }

        /// <summary>How full the picture of the scan is, from 0 to 1.</summary>
        public float ScanFill { get; private set; }

        /// <summary>True once the scan is good enough to stop. It could be finished before that, but then creatures hide close together.</summary>
        public bool IsScanGood => isScanGood && CanFinishScan;

        /// <summary>The room as it was last checked during this scan, or null.</summary>
        public RoomModel Checked { get; private set; }

        /// <summary>True when somebody wants to play and the iPad has to find its place first.</summary>
        public bool WaitsToPlay => waitsToPlay;

        /// <summary>Tells whether a creature is on the screen, for the ring round it.</summary>
        public Func<HiddenCreature, bool> IsInView { get; set; }

        /// <summary>What helps the child now. Empty when no hunt is going on or the iPad does not know its place.</summary>
        public Hints CurrentHints { get; private set; }

        /// <summary>How many were found, also before the room had to be scanned again.</summary>
        public int Found => foundBefore + (Round == null ? 0 : Round.Creatures.Count - Round.Left);

        /// <summary>How many there are in all, or 0 when no hunt is going on.</summary>
        public int Total => foundBefore + (Round?.Creatures.Count ?? stillToFind?.Count ?? 0);

        /// <summary>True while scanning when the game cannot tell which surface is the floor. Only a new scan helps.</summary>
        public bool IsFloorInDoubt { get; private set; }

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
            sums = new Random(seed);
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

        /// <summary>Forgets the room and scans anew. Creatures already found in a hunt that is going on stay found.</summary>
        public void StartScan() => StartScan(CueKind.ScanStarted);

        void StartScan(CueKind why)
        {
            // The iPad often makes the room new once more before anyone took a step. That is still the same new scan.
            if (Phase != GamePhase.Scanning || walked.Steps.Count > 0 || why == CueKind.ScanRestarted || !isScanRestarted)
            {
                scanBegan = now;
                isScanRestarted = why == CueKind.ScanRestarted;
            }
            if (Phase == GamePhase.Hunting || Phase == GamePhase.Paused)
            {
                foundBefore = Found;
                stillToFind = Round.Creatures.Where(creature => !creature.IsFound).Select(creature => creature.Species).ToList();
            }
            else if (Phase == GamePhase.Start || Phase == GamePhase.Party)
            {
                ForgetHunt();
            }
            room = null;
            Proposed = null;
            checking = null;
            Round = null;
            CurrentHints = default;
            IsFloorInDoubt = false;
            recent.Clear();
            expectsNewRoom = true;
            isBlind = !Look.Tracking;
            walked = new SafeArea();
            seen = new List<RoomSurface>();
            foundPlaces = false;
            progress = new ScanProgress();
            ScanFill = 0;
            Checked = null;
            readySince = double.NaN;
            isScanGood = false;
            poorSeconds = doubtSeconds = 0;
            nextScanMoreAt = SecondsUntilScanMore;
            nextDoubtAt = SecondsUntilDoubtIsTold;
            moreRoomUntil = double.NegativeInfinity;
            lostToldAt = double.NegativeInfinity;
            nextStepAt = now + SecondsBetweenSteps;
            if (Look.Tracking)
                walked.AddStep(Look.Position, isWatched: true);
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
            IsAreaReady = false;
            heldSeconds = 0;
            isHeld = false;
            isSumRight = false;
            NewSum();
            Phase = GamePhase.Approving;
            cues.Enqueue(new Cue(CueKind.ApprovalAsked));
        }

        /// <summary>
        /// Call with true when the grown-up's button goes down and with false when it is let go. Once the sum is solved, two
        /// seconds without a break approve the area, for every round until the next scan. The other choice is StartScan.
        /// </summary>
        public void HoldApprove(bool held)
        {
            held &= IsSumRight;
            if (held == isHeld)
                return;
            isHeld = held;
            heldSeconds = 0;
        }

        /// <summary>A wrong answer gives a new sum, and a wait that gets longer each time.</summary>
        public void AnswerSum(int answer)
        {
            if (!CanAnswerSum)
                return;
            if (answer == sum.Product)
            {
                isSumRight = true;
                wrongAnswers = 0;
                return;
            }
            nextAnswerAt = now + Math.Min(LongestWaitForAnswer, SecondsAfterWrongAnswer * Math.Pow(2, wrongAnswers));
            wrongAnswers++;
            NewSum();
        }

        void NewSum()
        {
            string before = sum?.Question;
            do
                sum = new GrownUpSum(sums);
            while (sum.Question == before);
        }

        /// <summary>
        /// Starts another round in the same room. If no round fits there any more, the room is scanned again. While the iPad does
        /// not know its place, the round starts by itself as soon as it does.
        /// </summary>
        public void PlayAgain()
        {
            if (!CanPlayAgain)
                return;
            waitsToPlay = !Look.Tracking;
            if (Look.Tracking && !StartRound(room))
                StartScan();
        }

        public void GoToStart()
        {
            if (Phase == GamePhase.Start)
                return;
            Phase = GamePhase.Start;
            waitsToPlay = false;
            Round = null;
            CurrentHints = default;
            ForgetHunt();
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
            guard.Forget();
            LosePlaces(CueKind.ScanRestarted);
        }

        // No place from before may be shown, tapped or played in again.
        void LosePlaces(CueKind why)
        {
            if (Phase != GamePhase.Start && Phase != GamePhase.Party)
            {
                StartScan(why);
                return;
            }
            room = null;
            foundBefore = Found;
            Round = null;
        }

        void ForgetHunt()
        {
            stillToFind = null;
            foundBefore = 0;
            foundSpecies.Clear();
        }

        // True when the iPad may measure from somewhere else than before.
        bool HasLostPlaces(int newRoomNumber)
        {
            bool isNewRoom = newRoomNumber != roomNumber;
            roomNumber = newRoomNumber;
            if (isNewRoom)
                guard.Forget();
            bool isJump = guard.Tick(now, Look.Position, Look.Tracking);
            if (!isNewRoom || !expectsNewRoom || Phase != GamePhase.Scanning || walked.Steps.Count > 0)
                return isNewRoom || isJump;
            expectsNewRoom = false;
            walked = new SafeArea();
            return false;
        }

        /// <param name="roomNumber">Another number than in the frame before means that old places are worth nothing.</param>
        public void Tick(double now, SeekerLook look, IReadOnlyList<RoomSurface> surfaces, int roomNumber = 0)
        {
            double passed = Math.Min(LongestFrame, Math.Max(0, now - this.now));
            this.now = now;
            Look = look.Tracking && IsKnown(look.Position) ? look : new SeekerLook(seeker, look.Forward, false);
            CurrentHints = default;
            cuedThisTick.Clear();
            if (Look.Tracking)
                seeker = Look.Position;
            if (HasLostPlaces(roomNumber))
            {
                // Before anyone stood still for a moment there was no scan to speak of, so nobody needs to hear about it.
                bool isJustStarting = Phase == GamePhase.Scanning && walked.Steps.Count == 0;
                LosePlaces(isJustStarting ? CueKind.ScanStarted : CueKind.ScanRestarted);
                Notice = ChooseNotice(false);
                return;
            }

            bool isLost = IsLostNow();
            if (Phase == GamePhase.Hunting && isLost)
                Phase = GamePhase.Paused;
            else if (Phase == GamePhase.Paused && Look.Tracking)
                Phase = GamePhase.Hunting;
            if (waitsToPlay && !CanPlayAgain)
                StartScan();
            else if (waitsToPlay && Look.Tracking)
                PlayAgain();
            if (Phase == GamePhase.Scanning)
                Scan(surfaces);
            else if (Phase == GamePhase.Party && !IsDancing && now - PhaseSince >= SecondsUntilDance - Rounding)
            {
                IsDancing = true;
                cues.Enqueue(new Cue(CueKind.PartyDance));
            }
            else if (Phase == GamePhase.Approving)
                WaitForApproval(passed);
            else if (Phase == GamePhase.Hunting)
            {
                FindByLooking();
                Help(passed);
            }
            if (Phase == GamePhase.Scanning && Look.Tracking)
                TellAboutPoorRoom(passed);
            Notice = ChooseNotice(isLost);
            TellNotice();
        }

        // A loss of less than a second heals so often by itself that nobody needs to hear about it.
        bool IsLostNow()
        {
            bool isLost = tracking.Tick(now, Look.Tracking) != GuardState.Fine;
            return isLost && (Phase != GamePhase.Scanning || !isBlind || now - scanBegan >= SecondsUntilLostInNewScan);
        }

        Notice ChooseNotice(bool isLost)
        {
            if (IsCameraBlocked)
                return Notice.CameraOff;
            if (Phase == GamePhase.Scanning && isScanRestarted && now - scanBegan < SecondsOfNotice)
                return Notice.ScanAgain;
            bool needsPlace = Phase != GamePhase.Start && Phase != GamePhase.Party || waitsToPlay;
            if (isLost && needsPlace)
                return Notice.LookAround;
            if (Phase != GamePhase.Scanning)
                return Notice.None;
            if (doubtSeconds >= SecondsUntilDoubtIsTold)
                return Notice.FloorInDoubt;
            return now < moreRoomUntil ? Notice.MoreRoom : Notice.None;
        }

        void TellNotice()
        {
            if (Notice != Notice.LookAround)
                lostToldAt = double.NegativeInfinity;
            else if (now - lostToldAt >= SecondsBetweenReminders)
            {
                lostToldAt = now;
                cues.Enqueue(new Cue(CueKind.Lost));
            }
            if (Notice != Notice.CameraOff)
                cameraToldAt = double.NegativeInfinity;
            else if (now - cameraToldAt >= SecondsBetweenCameraOff)
            {
                cameraToldAt = now;
                cues.Enqueue(new Cue(CueKind.CameraOff));
            }
        }

        void TellAboutPoorRoom(double passed)
        {
            doubtSeconds = IsFloorInDoubt && !foundPlaces ? doubtSeconds + passed : 0;
            if (doubtSeconds == 0)
                nextDoubtAt = SecondsUntilDoubtIsTold;
            else if (doubtSeconds >= nextDoubtAt - Rounding)
            {
                nextDoubtAt += SecondsBetweenDoubts;
                cues.Enqueue(new Cue(CueKind.FloorInDoubt));
            }
            if (foundPlaces)
            {
                poorSeconds = 0;
                nextScanMoreAt = SecondsUntilScanMore;
                moreRoomUntil = double.NegativeInfinity;
                return;
            }
            poorSeconds += passed;
            if (poorSeconds < nextScanMoreAt - Rounding)
                return;
            nextScanMoreAt += SecondsBetweenScanMore;
            // More of the room does not help the game to tell which surface is the floor.
            if (doubtSeconds > 0)
                return;
            moreRoomUntil = now + SecondsOfNotice;
            cues.Enqueue(new Cue(CueKind.ScanMore));
        }

        void Help(double passed)
        {
            if (Phase != GamePhase.Hunting || !Look.Tracking)
            {
                goesOn = false;
                return;
            }
            played += passed;
            if (!goesOn)
                lookUp.GoOnFrom(Look.Position);
            goesOn = true;
            if (lookUp.Tick(played, Look.Position, foundAt))
                cues.Enqueue(new Cue(CueKind.LookUp));

            CurrentHints = hints.Tick(played, Level, Look, Round, room, IsInView);
            // Each is told once for each find, and only when it is really there.
            if (CurrentHints.ShowArrow && !isArrowTold)
            {
                isArrowTold = true;
                cues.Enqueue(new Cue(CueKind.ArrowShown));
            }
            if (CurrentHints.ShowRing && !isRingTold)
            {
                isRingTold = true;
                cues.Enqueue(new Cue(CueKind.RingShown));
            }
            // Measured from the last beat, so that it quickens at once when the child gets closer.
            if (CurrentHints.BeatSeconds > 0 && played - beatAt >= CurrentHints.BeatSeconds - Rounding)
            {
                beatAt = played;
                cues.Enqueue(new Cue(CueKind.Beat));
            }
        }

        public void Tap(int creatureId)
        {
            if (!ShowsCreatures)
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
            else if (room.Ways.IsStraightSafe(Look.Position, creature.Pose.Position))
                AddCreatureCue(CueKind.TooFar, creatureId);
            else
            {
                AddCreatureCue(CueKind.NotStraight, creatureId);
                bool isShownAlready = CurrentHints.ShowArrow && CurrentHints.TargetId == creatureId;
                if (hints.LeadTo(creatureId, Look.Position) && !isShownAlready)
                    isArrowTold = false;
            }
        }

        public bool TryTakeCue(out Cue cue) => cues.TryDequeue(out cue);

        void Scan(IReadOnlyList<RoomSurface> surfaces)
        {
            if (isBlind && Look.Tracking)
            {
                isBlind = false;
                // What was seen before now may lie somewhere else in the real room.
                if (surfaces.Count > 0)
                {
                    StartScan(CueKind.ScanStarted);
                    return;
                }
            }
            seen = surfaces;
            if (Look.Tracking && now >= nextStepAt)
            {
                nextStepAt = now + SecondsBetweenSteps;
                walked.AddStep(Look.Position, isWatched: true);
            }
            if (checking == null && now >= nextCheckAt)
            {
                nextCheckAt = now + SecondsBetweenChecks;
                checking = new RoomModel(seen, walked);
            }
            if (checking != null && checking.Ways.Continue(CheckPartsPerTick))
            {
                IsFloorInDoubt = checking.IsFloorInDoubt;
                foundPlaces = HuntMaker.CanPlay(checking, Level, seeker, CountToHide);
                ScanFill = progress.Fill(checking, checking.Ways.HidingPlaces.Count, foundPlaces);
                Checked = checking;
                checking = null;
                if (!foundPlaces)
                    readySince = double.NaN;
                else if (double.IsNaN(readySince))
                    readySince = now;
            }
            if (!isScanGood && CanFinishScan && (ScanFill >= 1 || now - readySince >= SecondsUntilGoodEnough))
            {
                isScanGood = true;
                cues.Enqueue(new Cue(CueKind.ScanGood));
            }
        }

        void WaitForApproval(double passed)
        {
            IsAreaReady = Proposed.Ways.Continue(WayPartsPerTick) && Proposed.Ways.ContinueFloor(FloorPartsPerTick);
            // Without its place the iPad draws the area somewhere else, so nobody can judge it.
            heldSeconds = isHeld && Look.Tracking && IsAreaReady ? heldSeconds + passed : 0;
            if (heldSeconds < SecondsToApprove - Rounding)
                return;
            RoomModel approved = Proposed;
            Proposed = null;
            isHeld = false;
            if (!StartRound(approved))
                StartScan();
        }

        bool StartRound(RoomModel where)
        {
            HuntPlan plan = Plan(where);
            if (!plan.CanPlay)
                return false;
            rounds++;
            if (stillToFind == null)
                ForgetHunt();
            stillToFind = null;
            room = where;
            Round = new HuntRound(plan.Creatures);
            hints.Prepare(Round, room);
            isArrowTold = isRingTold = false;
            goesOn = false;
            recent.Enqueue(plan.Creatures.Select(creature => creature.Pose.Position).ToList());
            while (recent.Count > RoundsRemembered)
                recent.Dequeue();
            lookTimer = new LookTimer();
            trickEndsAt.Clear();
            Phase = GamePhase.Hunting;
            cues.Enqueue(new Cue(CueKind.HuntStarted));
            return true;
        }

        int CountToHide => stillToFind?.Count ?? RoundSizes.Count(Size);

        HuntPlan Plan(RoomModel where) => HuntMaker.Make(where, Level, CountToHide, seeker, stillToFind ?? species,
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

        static bool IsKnown(Vec3 p) => !float.IsNaN(p.X + p.Y + p.Z) && !float.IsInfinity(p.X + p.Y + p.Z);

        // Along the floor, so that how high the iPad is held does not matter.
        float MetersTo(HiddenCreature creature) => Flat.Distance(Look.Position, creature.Pose.Position);

        void Catch(int creatureId)
        {
            Round.TryCatch(Player, creatureId, now);
            while (Round.TryTakeEvent(out HuntEvent found))
            {
                foundAt = played;
                isArrowTold = isRingTold = false;
                foundSpecies.Add(Round.Creatures.First(creature => creature.Id == found.CreatureId).Species);
                AddCreatureCue(CueKind.Found, found.CreatureId);
            }
            if (!Round.IsOver || Phase != GamePhase.Hunting)
                return;
            Phase = GamePhase.Party;
            CurrentHints = default;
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
