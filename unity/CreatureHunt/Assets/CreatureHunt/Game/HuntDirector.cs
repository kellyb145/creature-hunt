using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Joins HuntGame to the screen: passes in where the iPad is and what was touched, and shows what HuntGame holds.
    /// It decides nothing about the hunt.
    /// </summary>
    public sealed class HuntDirector : MonoBehaviour
    {
        // A finger may miss by a tenth of the screen's height.
        const float FingerMiss = 0.1f;

        // By then the line before it has been said, and the grown-up is walking.
        const double SecondsUntilScanSafe = 7;

        [SerializeField] MonoBehaviour roomSource;
        [SerializeField] Canvas canvas;
        [SerializeField] Material creatureMaterial;
        [SerializeField] CreatureModel[] creatureModels;
        [SerializeField] string buildSha = "";

        readonly List<CreatureView> views = new List<CreatureView>();
        readonly List<RaycastResult> overButtons = new List<RaycastResult>();
        IRoomSource source;
        VoiceQueue voice;
        GameSounds sounds;
        double scanSafeAt = double.PositiveInfinity;
        CreatureFactory factory;
        Stage stage;
        ArrowView arrow;
        FootprintTrail footprints;
        TargetRing ring;
        HuntRound shown;
        RoomModel areaShown;
        IReadOnlyList<Vec3> watched;
        AreaView area;
        ScanDots dots;
        StageShow show;
        Icons icons;
        bool isAway;
        DateTime awaySince;

        /// <summary>The seconds the game goes by, and those since the frame before. Tests put something else here.</summary>
        internal static Func<double> Clock = () => Time.timeAsDouble;
        internal static Func<float> Step = () => Time.deltaTime;

        /// <summary>Who says the lines. Tests put something else here.</summary>
#if UNITY_IOS && !UNITY_EDITOR
        internal static Func<Canvas, IVoice> MakeVoice = _ => new IosVoice();
#else
        internal static Func<Canvas, IVoice> MakeVoice = CaptionVoice.Make;
#endif

        /// <summary>Another place for the log of the guards, for tests, or null.</summary>
        internal static string LogPath;

        static double Now => Clock();

        public HuntGame Game { get; private set; }
        internal CreatureFactory Factory => factory;
        internal IReadOnlyList<CreatureView> Views => views;
        internal ArrowView Arrow => arrow;
        internal FootprintTrail Footprints => footprints;
        internal TargetRing Ring => ring;
        internal AreaView Area => area;

        internal StageShow Show => show;
        public HuntScreens Screens { get; private set; }

        /// <summary>Starts from nothing, for a room that is not the one before.</summary>
        public void NewGame(int seed)
        {
            Game = new HuntGame(Species.InHunt, seed);
            Choices.ApplyTo(Game);
            Game.IsInView = IsOnScreen;
            Game.Report = WriteLog;
            voice?.Silence();
            if (Screens != null)
                Screens.CloseExtras();
        }

        void Awake()
        {
            source = roomSource as IRoomSource
                ?? throw new InvalidOperationException("The hunt's room source is missing or is not an IRoomSource.");
            factory = new CreatureFactory(creatureModels, creatureMaterial);
            NewGame(Environment.TickCount);
            voice = new VoiceQueue(MakeVoice(canvas));
            sounds = gameObject.AddComponent<GameSounds>();
            stage = Stage.Make(source.Camera);
            arrow = new ArrowView(stage, creatureMaterial);
            footprints = new FootprintTrail(source.Space, creatureMaterial);
            ring = new TargetRing(source.Space, creatureMaterial);

            dots = new ScanDots(source.Space, creatureMaterial);
            show = new StageShow(stage, factory, Environment.TickCount);
            icons = new Icons(factory);
            Screens = HuntScreens.Make(canvas, icons, buildSha);
            Screens.Pressed += Press;
            Screens.ApproveHeld += held => Game.HoldApprove(held);
        }

        /// <summary>What the guards did, as the test screen shows it under its results.</summary>
        public static GuardLog OpenLog() => new GuardLog(LogPath ?? Path.Combine(Application.persistentDataPath, "guard-log.txt"));

        static void WriteLog(string line)
        {
            Debug.Log("GUARD " + line);
            try
            {
                OpenLog().Add(line, DateTime.Now);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                // The line is in the app's own log all the same, and a full disk must not end a hunt.
                Debug.LogWarning("The log of the guards could not be saved: " + failure.Message);
            }
        }

        void Press(Piece piece)
        {
            switch (piece)
            {
                case Piece.Play:
                case Piece.Check:
                    MainButton.Press(Game);
                    break;
                case Piece.Easy:
                case Piece.Medium:
                case Piece.Hard:
                    Game.SetLevel((Level)(piece - Piece.Easy));
                    Choices.Save(Game);
                    Answer(Game.Level switch { Level.Easy => VoiceLine.Easy, Level.Medium => VoiceLine.Medium, _ => VoiceLine.Hard });
                    break;
                case Piece.Short:
                case Piece.Normal:
                case Piece.Long:
                    Game.SetSize((RoundSize)(piece - Piece.Short));
                    Choices.Save(Game);
                    Answer(Game.Size switch { RoundSize.Short => VoiceLine.Short, RoundSize.Normal => VoiceLine.Normal, _ => VoiceLine.Long });
                    break;
                case Piece.House:
                    Game.GoToStart();
                    break;
                case Piece.BeginScan:
                    Game.StartScan();
                    break;
                case Piece.ScanAgain:
                case Piece.Restart:
                    Game.AskToScan();
                    break;
                case Piece.NewRoom:
                    if (Game.IsSumRight)
                        Game.AskToScan();
                    break;
                case Piece.TestScreen:
                    if (!Game.IsSumRight)
                        break;
                    Game.CloseSettings();
                    AppScreens.OpenTest();
                    break;
                case Piece.Level:
                    sounds.Play(Sound.Tap);
                    break;
                case Piece.Gear:
                    Game.OpenSettings();
                    sounds.Play(Sound.Tap);
                    break;
                case Piece.Back:
                    Game.CloseSettings();
                    sounds.Play(Sound.Tap);
                    break;
                case Piece.Delete:
                    Game.DeleteDigit();
                    sounds.Play(Sound.Tap);
                    break;
                case Piece.Enter:
                    Game.EnterAnswer();
                    sounds.Play(Sound.Tap);
                    break;
                default:
                    if (HuntLayout.DigitOf(piece) is int digit)
                    {
                        Game.TypeDigit(digit);
                        sounds.Play(Sound.Tap);
                    }
                    break;
            }
        }

        void Answer(VoiceLine line)
        {
            sounds.Play(Sound.Tap);
            voice.Answer(line, Now);
        }

        void Start() => voice.Add(VoiceLine.Welcome, "", Now);

        // The iPad's voice would go on in the next scene.
        void OnDisable() => voice?.Silence();

        void OnDestroy()
        {
            arrow?.Dispose();
            footprints?.Dispose();
            ring?.Dispose();
            dots?.Dispose();
            show?.Dispose();
            icons?.Dispose();
            factory?.Dispose();
        }

        void Tell(VoiceLine line, Sound sound, string species = "")
        {
            sounds.Play(sound);
            voice.Add(line, species, Now);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                voice?.Silence();
                awaySince = DateTime.UtcNow;
            }
            if (!paused && isAway)
                Game.WasAway((DateTime.UtcNow - awaySince).TotalSeconds);
            isAway = paused;
        }

        void Update()
        {
            // Before the tick too, so that a new scan never starts with the old room's surfaces.
            PlayCues();
            Game.IsCameraBlocked = source.IsCameraBlocked;
            if (watched != Game.PlacesToWatch)
            {
                watched = Game.PlacesToWatch;
                source.Watch(watched);
            }
            Game.WatchedPlaces = source.WatchedPlaces;
            Game.Tick(Now, RoomSpace.LookFrom(source.Camera.transform, source.Space, source.IsTracking), source.Surfaces,
                source.RoomNumber);
            ShowRound();
            ShowHints();
            ShowArea();
            foreach (Vector2 finger in NewTouches())
                Touch(finger);
            PlayCues();
            TalkAboutScan();
            if (Game.Round != null && !Game.ShowsCreatures)
                voice.EndInvitations(Now);
            voice.Tick(Now);
            Screens.Tick(Game, Step());
            show.Tick(Game, Step());
            stage.Show(show.IsShown || arrow.IsVisible, hidesRoom: show.IsShown);
        }

        internal void Touch(Vector2 finger)
        {
            if (IsOverButton(finger))
                return;
            if (show.IsShown)
            {
                if (show.Tap(finger))
                    sounds.Play(Sound.Giggle);
            }
            else if (CreatureAt(finger) is int id)
            {
                Game.Tap(id);
            }
        }

        void TalkAboutScan()
        {
            if (Game.Phase != GamePhase.Scanning)
                return;
            if (Now >= scanSafeAt)
            {
                scanSafeAt = double.PositiveInfinity;
                voice.Add(VoiceLine.ScanSafe, "", Now);
            }
        }

        void BeginScan()
        {
            source.StartFreshScan();
            source.SetScanning(true);
            scanSafeAt = Now + SecondsUntilScanSafe;
        }

        void PlayCues()
        {
            while (Game.TryTakeCue(out Cue cue))
            {
                CreatureView view = views.FirstOrDefault(v => v.CreatureId == cue.CreatureId);
                string species = Game.Round?.Creatures.FirstOrDefault(c => c.Id == cue.CreatureId)?.Species;
                switch (cue.Kind)
                {
                    case CueKind.ScanStarted:
                        BeginScan();
                        Tell(VoiceLine.ScanFloor, Sound.Tap);
                        break;
                    case CueKind.GrownUpAsked:
                        source.SetScanning(false);
                        Tell(VoiceLine.CallGrownUp, Sound.Tap);
                        break;
                    case CueKind.WrongHeight:
                        Tell(VoiceLine.GetGrownUp, Sound.Tap);
                        break;
                    case CueKind.HeldLow:
                        Answer(VoiceLine.HoldUp);
                        break;
                    case CueKind.ApprovalAsked:
                        source.SetScanning(false);
                        voice.EndTalk(Now);
                        Tell(VoiceLine.CheckArea, Sound.Tap);
                        break;
                    case CueKind.WentToStart:
                        source.SetScanning(false);
                        voice.EndTalk(Now);
                        Tell(VoiceLine.Welcome, Sound.Tap);
                        break;
                    case CueKind.HuntStarted:
                        source.SetScanning(false);
                        voice.EndTalk(Now);
                        Tell(VoiceLine.HuntStart, Sound.Giggle);
                        break;
                    case CueKind.Found:
                        if (view != null)
                            view.PlayFound();
                        Tell(VoiceLine.Found, Sound.Found, species);
                        break;
                    case CueKind.TrickAgain:
                        if (view != null)
                            view.PlayTrick();
                        sounds.Play(Sound.Giggle);
                        break;
                    case CueKind.TooFar:
                        if (view != null)
                            view.PlayTooFar();
                        Tell(VoiceLine.ComeCloser, Sound.Tap);
                        break;
                    case CueKind.NotStraight:
                        // Not a word: the child would walk straight at it. The arrow shows the way round, if there is one.
                        if (view != null)
                            view.PlayTooFar();
                        sounds.Play(Sound.Tap);
                        break;
                    case CueKind.RingShown:
                        voice.Add(VoiceLine.TouchIt, "", Now);
                        break;
                    case CueKind.ArrowShown:
                        voice.Add(VoiceLine.FollowArrow, "", Now);
                        break;
                    case CueKind.Beat:
                        sounds.Play(Sound.Beat);
                        break;
                    case CueKind.LookUp:
                        voice.Add(VoiceLine.LookUp, "", Now);
                        break;
                    case CueKind.ScanGood:
                        Tell(VoiceLine.ScanDone, Sound.Found);
                        break;
                    case CueKind.Lost:
                        // Before the approval it is a grown-up who holds the iPad.
                        bool isGrownUp = Game.Phase == GamePhase.Scanning || Game.Phase == GamePhase.Approving;
                        voice.Add(isGrownUp ? VoiceLine.ScanLost : VoiceLine.LostLook, "", Now);
                        break;
                    case CueKind.ScanMore:
                        voice.Add(VoiceLine.ScanMore, "", Now);
                        break;
                    case CueKind.FloorInDoubt:
                        voice.Add(VoiceLine.FloorInDoubt, "", Now);
                        break;
                    case CueKind.CameraOff:
                        voice.Add(VoiceLine.CameraOff, "", Now);
                        break;
                    case CueKind.PartyDance:
                        Tell(VoiceLine.Party, Sound.Party);
                        break;
                }
            }
        }

        // While the iPad does not know its place, nothing is drawn: it would stand somewhere else in the real room. The
        // creatures of a round are made once, when it starts, and only hidden meanwhile.
        void ShowRound()
        {
            if (shown != Game.Round)
                MakeViews();
            foreach (CreatureView view in views)
                if (view.gameObject.activeSelf != Game.ShowsCreatures)
                    view.gameObject.SetActive(Game.ShowsCreatures);
        }

        void ShowHints()
        {
            foreach (CreatureView view in views)
                view.TellChildAt(source.Camera.transform.position);
            Hints hints = Game.CurrentHints;
            CreatureView target = hints.ShowRing ? views.FirstOrDefault(view => view.CreatureId == hints.TargetId) : null;
            if (hints.TargetId == null)
            {
                ring.HideAtOnce();
                arrow.HideAtOnce();
            }
            ring.Tick(target == null ? (Vector3?)null : target.transform.localPosition, Step());
            arrow.Tick(hints.ShowArrow, hints.ArrowDegrees, Step());
            footprints.Tick(hints, Game.Look.Position, Step());
            dots.Tick(Game);
        }

        bool IsOnScreen(HiddenCreature creature)
        {
            const float edge = 0.08f;
            CreatureView view = views.FirstOrDefault(v => v.CreatureId == creature.Id);
            if (view == null)
                return false;
            Vector3 seen = source.Camera.WorldToViewportPoint(view.Bounds.center);
            return seen.z > 0 && seen.x > edge && seen.x < 1 - edge && seen.y > edge && seen.y < 1 - edge;
        }

        void MakeViews()
        {
            shown = Game.Round;
            foreach (CreatureView view in views)
                Clear.Away(view.gameObject);
            views.Clear();
            if (shown == null)
                return;
            foreach (HiddenCreature creature in shown.Creatures)
            {
                CreatureView view = CreatureView.Make(source.Space, factory);
                view.Show(creature);
                views.Add(view);
            }
            show.Prepare(Game.FoundSpecies.Concat(shown.Creatures.Where(creature => !creature.IsFound).Select(creature => creature.Species)).ToList());
        }

        void ShowArea()
        {
            if (area != null)
                area.gameObject.SetActive(Game.Look.Tracking);
            RoomModel proposed = Game.IsAreaReady ? Game.Proposed : null;
            if (areaShown == proposed)
                return;
            areaShown = proposed;
            if (area != null)
                Clear.Away(area.gameObject);
            area = areaShown == null ? null : AreaView.Make(source.Space, creatureMaterial, areaShown);
        }

        static IEnumerable<Vector2> NewTouches()
        {
            if (Touchscreen.current != null)
                foreach (TouchControl touch in Touchscreen.current.touches)
                    if (touch.press.wasPressedThisFrame)
                        yield return touch.position.ReadValue();
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                yield return Mouse.current.position.ReadValue();
        }

        bool IsOverButton(Vector2 finger)
        {
            overButtons.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = finger }, overButtons);
            return overButtons.Count > 0;
        }

        // The creature under the finger, or else the nearest one if the finger only just missed. One that is still to be found
        // goes before one that was found.
        int? CreatureAt(Vector2 finger)
        {
            Camera view = source.Camera;
            Ray ray = view.ScreenPointToRay(finger);
            int? touched = null;
            bool touchedIsFound = true;
            float nearest = float.PositiveInfinity;
            var targets = new List<ScreenTarget>();
            foreach (CreatureView creature in views)
            {
                bool isFound = shown.Creatures.First(c => c.Id == creature.CreatureId).IsFound;
                if (creature.Bounds.IntersectRay(ray, out float distance)
                    && (isFound == touchedIsFound ? distance < nearest : touchedIsFound))
                {
                    touchedIsFound = isFound;
                    touched = creature.CreatureId;
                    nearest = distance;
                }
                Vector3 onScreen = view.WorldToScreenPoint(creature.Bounds.center);
                if (onScreen.z > 0)
                    targets.Add(new ScreenTarget(creature.CreatureId, onScreen.x, onScreen.y, onScreen.z, isFound));
            }
            return touched ?? TapPicker.Pick(finger.x, finger.y, targets, FingerMiss * view.pixelHeight);
        }
    }
}
