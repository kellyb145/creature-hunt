using System;
using System.Collections;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// Started with "-shots FOLDER": a robot plays one round in each room, a picture is saved at each phase, and the program
    /// closes. One round is played only through the mouse, as a person would, and three only by the hints. Exit code 1 means a
    /// round did not end. "-only PART" does one part: rooms, hints, mouse, controls, screens or gallery. One more part is done only
    /// when it is asked for: memory, which says how much new memory a hunt makes in each frame. It needs a development build.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PretendShots : MonoBehaviour
    {
        const int FramesPerSecond = 30;
        const double LongestWait = 120;

        // The levels are spread over the rooms so that every kind of spot is seen.
        static readonly Level[] Levels = { Level.Hard, Level.Easy, Level.Medium, Level.Easy, Level.Easy, Level.Hard };

        [SerializeField] PretendRoom room;
        [SerializeField] HuntDirector director;
        [SerializeField] PretendWalker walker;

        string folder;
        RobotPlayer robot;
        Mouse mouse;
        Touchscreen finger;
        int touches;
        bool fromAbove;
        Vector3? swayFrom;
        bool failed;

        HuntGame Game => director.Game;

        void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-shots");
            if (at < 0 || at + 1 >= args.Length)
            {
                enabled = false;
                return;
            }
            folder = args[at + 1];
            Directory.CreateDirectory(folder);
            walker.enabled = false;
            // What was chosen last on this PC is not for the robot.
            Choices.Forget();
            // Nobody at this PC asked to hear a robot play.
            AudioListener.volume = 0;
            Application.runInBackground = true;
            // Each frame counts as 1/30 s however long it takes, so every run is the same.
            Time.captureFramerate = FramesPerSecond;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        IEnumerator Start()
        {
            if (folder == null)
                yield break;
            // Made first, as the parts can be done one at a time.
            MakeMouse();
            if (IsAsked("rooms"))
                for (int i = 0; i < PracticeRooms.All().Count; i++)
                    yield return PlayRoom(i);
            if (IsAsked("hints"))
            {
                yield return PlayByHints(Level.Easy, PracticeRooms.LivingRoom());
                yield return PlayByHints(Level.Medium, PracticeRooms.StairsDown());
                yield return PlayByHints(Level.Hard, PracticeRooms.NoLabels());
            }
            if (IsAsked("mouse"))
                yield return PlayWithMouse();
            if (IsAsked("controls"))
                yield return TryControls();
            if (IsAsked("screens"))
            {
                // Half the size of the 11-inch iPad's screen, and last the usual one, half that of the 10.2-inch.
                yield return ShowScreens(1180, 820);
                yield return ShowScreens(1080, 810);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "memory") >= 0)
                yield return MeasureMemory();
            if (IsAsked("gallery"))
                yield return new PretendGallery(director.Factory, SavePicture, Check).Run();
            Debug.Log(failed ? "SHOTS FAILED" : "SHOTS DONE");
            Application.Quit(failed ? 1 : 0);
        }

        static bool IsAsked(string part)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-only");
            return at < 0 || at + 1 >= args.Length || args[at + 1] == part;
        }

        // New memory has to be cleared away again, and the picture stands still for that moment.
        IEnumerator MeasureMemory()
        {
            using var made = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            Check(made.Valid, "memory: only a development build can tell");
            PracticeRoom practice = PracticeRooms.LivingRoom();
            room.Open(practice);
            director.NewGame(41);
            Game.SetLevel(Level.Medium);
            Game.SetSize(RoundSize.Long);
            robot = new RobotPlayer(Game, practice, taps: false);
            yield return Until(() => Game.Phase == GamePhase.Scanning, "memory: no scan");
            yield return Measure(made, "scanning", 300);
            yield return Until(() => Game.Phase == GamePhase.Hunting, "memory: no hunt");
            robot = null;
            yield return Until(() => director.Arrow.IsVisible, "memory: no arrow came", 200);
            yield return new WaitForSeconds(15);
            yield return Measure(made, "hunting, standing still", 600);
            swayFrom = room.Camera.transform.position;
            yield return Measure(made, "hunting, walking", 600);
            swayFrom = null;
            robot = new RobotPlayer(Game, practice, followsHints: true);
            yield return Measure(made, "hunting, led by the hints", 1200);
            robot = null;
        }

        IEnumerator Measure(ProfilerRecorder made, string what, int frames)
        {
            yield return null;
            yield return null;
            long all = 0, most = 0;
            int quiet = 0;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                all += made.LastValue;
                most = Math.Max(most, made.LastValue);
                quiet += made.LastValue == 0 ? 1 : 0;
            }
            Debug.Log($"SHOTS: memory, {what}: {all / frames} bytes in a frame, at most {most}, and none in {quiet} of {frames} frames ({Game.Phase})");
        }

        // A mouse of our own, that also works while another window is in front.
        void MakeMouse()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mouse = InputSystem.AddDevice<Mouse>("Robot mouse");
            // The PC's own mouse would pull the pointer away from a button if somebody moved it during the run.
            foreach (InputDevice other in InputSystem.devices.Where(device => device is Mouse && device != mouse).ToList())
                InputSystem.DisableDevice(other);
        }

        // The robot does not know where the creatures are. It goes only by the arrow, and taps what it then sees.
        IEnumerator PlayByHints(Level level, PracticeRoom practice)
        {
            string name = "6-hints-" + level;
            room.Open(practice);
            director.NewGame(20 + (int)level);
            Game.SetLevel(level);
            robot = new RobotPlayer(Game, practice, followsHints: true);
            yield return Until(() => Game.Phase == GamePhase.Hunting, name + ": the hunt did not start");
            yield return Until(() => director.Arrow.IsVisible, name + ": no arrow came", 200);
            yield return new WaitForSeconds(0.5f);
            yield return Save(name + "-1-arrow");
            // On Hard they show only within 1 m, and the robot taps from further away.
            if (level != Level.Hard)
            {
                yield return Until(() => director.Footprints.Visible >= 3, name + ": no footprints came", 200);
                yield return new WaitForSeconds(0.3f);
                yield return Save(name + "-2-footprints");
                fromAbove = true;
                yield return Save(name + "-3-from-above");
                fromAbove = false;
            }
            yield return Until(() => director.Ring.IsVisible, name + ": the arrow never became a ring", 200);
            yield return new WaitForSeconds(0.4f);
            yield return Save(name + "-4-here");
            yield return Until(() => Game.Phase == GamePhase.Party, name + ": the robot could not finish by the hints", 1500);
            robot = null;
        }

        // Every screen there is, in the shape of each iPad.
        IEnumerator ShowScreens(int width, int height)
        {
            string name = $"5-screens-{width}-";
            UnityEngine.Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return new WaitForSeconds(0.5f);
            PracticeRoom practice = PracticeRooms.LivingRoom();
            room.Open(practice);
            director.NewGame(31);
            Game.SetSize(RoundSize.Long);
            yield return WaitForScreen(HuntScreen.Start);
            Check(UnityEngine.Screen.width == width && UnityEngine.Screen.height == height, name + ": the window has another size");
            yield return Save(name + "1-start");
            Game.SetLevel(Level.Medium);
            yield return Hold(Middle(Piece.Gear), 3.2f);
            yield return WaitForScreen(HuntScreen.GrownUps);
            yield return Save(name + "2-grown-ups-sum");
            Game.Solve();
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "2b-grown-ups");
            yield return Press(Piece.Back);
            yield return WaitForScreen(HuntScreen.Start);
            yield return Save(name + "1b-start-medium");

            robot = new RobotPlayer(Game, practice, taps: true);
            yield return Until(() => Game.Phase == GamePhase.AskingGrownUp, name + ": no grown-up was asked for");
            robot.PressesButtons = false;
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "2c-call-a-grown-up");
            Game.TypeAnswer(11);
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "2d-call-wrong-answer");
            yield return Until(() => Game.CanAnswerSum, name + ": no second try");
            Game.Solve();
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "2e-call-right-answer");
            robot.PressesButtons = true;
            yield return Until(() => Game.Phase == GamePhase.Scanning && !Game.CanFinishScan, name + ": no scan");
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "3-scan-begins");
            yield return Until(() => Game.CanFinishScan, name + ": the scan was never enough");
            yield return new WaitForSeconds(0.5f);
            Check(Game.ScanFill < 1, name + ": it looks full as soon as it could be finished");
            yield return Save(name + "4-scan-enough");
            yield return Until(() => Game.IsScanGood, name + ": the scan was never good");
            yield return new WaitForSeconds(0.5f);
            yield return Save(name + "5-scan-good");
            robot.PressesButtons = false;
            Game.FinishScan();
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "6-approve");
            Game.TypeDigit(4);
            yield return new WaitForSeconds(0.2f);
            yield return Save(name + "6b-approve-typing");
            Game.TypeDigit(4);
            Game.EnterAnswer();
            yield return new WaitForSeconds(1.2f);
            yield return Save(name + "6c-approve-wrong");
            yield return Until(() => Game.CanAnswerSum, name + ": no second try");
            Game.Solve();
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "6d-approve-right");
            robot.PressesButtons = true;
            yield return Until(() => Game.Approved > 0.4f, name + ": nobody approved");
            yield return Save(name + "7-approve-held");
            yield return Until(() => Game.Phase == GamePhase.Hunting, name + ": no hunt");
            yield return Until(() => Game.Found >= 3, name + ": nothing was found");
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "8-hunt");
            yield return Press(Piece.Level);
            yield return new WaitForSeconds(0.3f);
            Check(director.Screens.Screen == HuntScreen.Levels, name + ": the level pictures did not open");
            yield return Save(name + "9-levels");
            yield return OnPlain(Color.white, name + "9b-levels-on-white");
            yield return OnPlain(Color.black, name + "9c-levels-on-black");
            yield return GoUpstairs(name + "8a-");
            yield return HoldLow(name + "8c-");
            yield return LoseTrackingForLong(name + "8b-", practice);
            yield return Until(() => Game.Phase == GamePhase.Party, name + ": the round did not end", 600);
            yield return WaitForScreen(HuntScreen.Party);
            yield return new WaitForSeconds(2.5f);
            yield return Save(name + "a-party");
            Check(director.Views.All(view => !view.gameObject.activeSelf), name + ": a creature is left in the room at the party");
            robot = null;
            yield return ShowPoorRooms(name + "b-");
        }

        // With the iPad 1.5 m higher and back again.
        IEnumerator GoUpstairs(string name)
        {
            RobotPlayer before = robot;
            robot = null;
            Transform eye = room.Camera.transform;
            Vector3 usual = eye.position;
            CreatureView[] creatures = director.Views.ToArray();
            for (int i = 0; i < 30; i++)
            {
                eye.position += Vector3.up * 0.05f;
                yield return null;
            }
            yield return new WaitForSeconds(1.2f);
            Check(director.Views.All(view => !view.gameObject.activeSelf), name + ": creatures show upstairs");
            Check(Game.Notice == Notice.GetGrownUp, name + ": nobody is told to call a grown-up");
            yield return Save(name + "1-upstairs");
            for (int i = 0; i < 30; i++)
            {
                eye.position -= Vector3.up * 0.05f;
                yield return null;
            }
            eye.position = usual;
            yield return new WaitForSeconds(0.5f);
            Check(Game.Phase == GamePhase.Hunting && creatures.SequenceEqual(director.Views), name + ": it does not go on by itself");
            robot = before;
        }

        // Down to the floor and up again.
        IEnumerator HoldLow(string name)
        {
            RobotPlayer before = robot;
            robot = null;
            Transform eye = room.Camera.transform;
            Vector3 usual = eye.position;
            CreatureView[] creatures = director.Views.ToArray();
            while (eye.position.y > 0.15f)
            {
                eye.position += Vector3.down * 0.05f;
                yield return null;
            }
            yield return new WaitForSeconds(1.2f);
            Check(director.Views.All(view => !view.gameObject.activeSelf), name + ": creatures show for an iPad that is held low");
            Check(Game.Notice == Notice.HoldUp, name + ": nobody is told to lift it");
            yield return Save(name + "1-held-low");
            yield return new WaitForSeconds(0.8f);
            yield return Save(name + "1b-held-low-later");
            yield return OnPlain(Color.white, name + "1c-held-low-on-white");
            while (eye.position.y < usual.y)
            {
                eye.position += Vector3.up * 0.05f;
                yield return null;
            }
            eye.position = usual;
            yield return new WaitForSeconds(0.5f);
            Check(Game.Phase == GamePhase.Hunting && creatures.SequenceEqual(director.Views), name + ": it does not go on by itself");
            robot = before;
        }

        // First 3 seconds, which end the hunt, and then a new scan while the iPad is still lost.
        IEnumerator LoseTrackingForLong(string name, PracticeRoom practice)
        {
            int found = Game.Found;
            room.TrackingLost = true;
            yield return new WaitForSeconds(1.5f);
            Check(Game.Phase == GamePhase.Paused, name + ": no pause");
            yield return Save(name + "1-paused");
            yield return OnPlain(Color.white, name + "1b-paused-on-white");
            yield return OnPlain(Color.black, name + "1c-paused-on-black");
            yield return new WaitForSeconds(1.5f);
            Check(Game.Phase == GamePhase.AskingGrownUp, name + ": no grown-up is asked for after 3 seconds");
            yield return Save(name + "2-call-a-grown-up");
            yield return new WaitForSeconds(0.5f);
            robot = null;
            // Without its place too, as the scan is what finds it again.
            yield return Answer(Game.Sum.Answer);
            yield return Hold(Middle(Piece.BeginScan), 2.2f);
            Check(Game.Phase == GamePhase.Scanning, name + ": holding the green button did nothing");
            yield return new WaitForSeconds(6);
            Check(Game.Notice == Notice.LookAround, name + ": nobody is told to look around");
            yield return Save(name + "3-still-lost");
            room.TrackingLost = false;
            yield return new WaitForSeconds(1);
            Check(Game.Notice == Notice.None && Game.Found == found, name + ": it does not go on");
            // It has to walk through the room again.
            robot = new RobotPlayer(Game, practice, taps: true);
            yield return Until(() => Game.Phase == GamePhase.Approving, name + ": nobody was asked to approve again");
            yield return new WaitForSeconds(0.2f);
            room.TrackingLost = true;
            yield return new WaitForSeconds(1.5f);
            yield return Save(name + "4-lost-while-approving");
            room.TrackingLost = false;
        }

        IEnumerator ShowPoorRooms(string name)
        {
            PracticeRoom poor = PracticeRooms.AlmostNothing();
            room.Open(poor);
            director.NewGame(32);
            yield return WaitForScreen(HuntScreen.Start);
            room.TrackingLost = room.IsCameraBlocked = true;
            yield return new WaitForSeconds(1.5f);
            yield return Save(name + "1-camera-off");
            room.TrackingLost = room.IsCameraBlocked = false;
            robot = new RobotPlayer(Game, poor);
            yield return Until(() => Game.Notice == Notice.MoreRoom, name + ": nobody is asked to show more of the room");
            yield return new WaitForSeconds(0.3f);
            yield return Save(name + "2-more-room");
            robot = null;

            Game.WasAway(1);
            yield return WaitForScreen(HuntScreen.CallGrownUp);
            yield return new WaitForSeconds(0.6f);
            Check(Game.WhyScanAgain == ScanAgainReason.Interrupted, name + ": nobody is told why");
            yield return Save(name + "2b-call-after-a-break");
            Game.Solve();
            yield return new WaitForSeconds(0.6f);
            yield return Save(name + "2c-call-after-a-break-solved");

            // A bed in the middle of the room, and only a little of the real floor beside it.
            RoomSurface Level(string id, float y, float z, float depth) => new RoomSurface(id, SurfaceKind.Floor, new Vec3(0, y, z), new Vec3(0, 1, 0), new[]
                { new Vec3(-1.5f, y, z - depth / 2), new Vec3(-1.5f, y, z + depth / 2), new Vec3(1.5f, y, z + depth / 2), new Vec3(1.5f, y, z - depth / 2) });
            var doubt = new PracticeRoom("doubt", new[] { Level("seat", 0.45f, 0, 3), Level("floor", 0, 2, 1) },
                new[] { new Vec3(0, 1.85f, 0), new Vec3(0, 1.85f, 1.3f) });
            room.Open(doubt);
            director.NewGame(33);
            // A game that never ran does not know the time yet.
            yield return WaitForScreen(HuntScreen.Start);
            Game.ScanNow();
            robot = new RobotPlayer(Game, doubt, pressesButtons: false);
            yield return Until(() => Game.Notice == Notice.FloorInDoubt, name + ": the game is sure of the floor");
            yield return new WaitForSeconds(0.3f);
            yield return Save(name + "3-floor-in-doubt");
            robot = null;
            yield return Press(Piece.Restart);
            Check(Game.Phase == GamePhase.AskingGrownUp && Game.Notice != Notice.FloorInDoubt, name + ": scan again did nothing");
        }

        // As if the camera saw nothing but bright light, or the dark.
        IEnumerator OnPlain(Color color, string name)
        {
            Camera camera = room.Camera;
            (int mask, Color background) before = (camera.cullingMask, camera.backgroundColor);
            (camera.cullingMask, camera.backgroundColor) = (0, color);
            yield return Save(name);
            (camera.cullingMask, camera.backgroundColor) = before;
        }

        void Update()
        {
            // Back and forth, as fast as somebody walks slowly.
            if (swayFrom != null)
                room.Camera.transform.position = swayFrom.Value + Vector3.right * (0.4f * Mathf.Sin(Time.time * 1.25f));
            if (robot == null)
                return;
            robot.Tick(Time.timeAsDouble);
            room.Camera.transform.SetPositionAndRotation(RoomSpace.ToUnity(robot.Look.Position),
                Quaternion.LookRotation(RoomSpace.ToUnity(robot.Look.Forward)));
        }

        // After the game has used the camera's place for this frame, so the game never notices.
        void LateUpdate()
        {
            if (fromAbove)
                room.Camera.transform.SetPositionAndRotation(new Vector3(0, 8.5f, 0), Quaternion.LookRotation(Vector3.down, Vector3.forward));
        }

        IEnumerator PlayRoom(int index)
        {
            PracticeRoom practice = PracticeRooms.All()[index];
            string name = $"{index + 1}-{practice.Name}";
            room.Open(practice);
            director.NewGame(index + 1);
            Game.SetLevel(Levels[index]);
            robot = new RobotPlayer(Game, practice);

            yield return new WaitForSeconds(4);
            yield return Save(name + "-1-scan");
            if (practice.Name == "AlmostNothing")
            {
                yield return new WaitForSeconds(20);
                Check(Game.Phase == GamePhase.Scanning, name + ": a hunt started with nowhere to hide");
                yield return Save(name + "-2-still-scanning");
                robot = null;
                yield break;
            }

            yield return Until(() => Game.IsAreaReady && Game.Phase == GamePhase.Approving, name + ": nobody was asked to approve the area");
            yield return Save(name + "-1b-approve");
            fromAbove = true;
            yield return Save(name + "-1c-approve-from-above");
            fromAbove = false;
            Check(Game.Round == null, name + ": creatures were there before the area was approved");
            yield return Until(() => Game.Phase == GamePhase.Hunting, name + ": the hunt did not start");
            Check(Game.Round.Creatures.All(creature => Species.InHunt.Contains(creature.Species)), name + ": a stand-in is hidden");
            yield return Save(name + "-2-hunt");
            fromAbove = true;
            yield return Save(name + "-3-from-above");
            fromAbove = false;
            yield return Until(() => robot.StandsBy != 0, name + ": the robot reached no creature");
            yield return Save(name + "-4-near");
            yield return Until(() => Game.Round != null && Game.Round.Left < Game.Round.Creatures.Count, name + ": nothing was found");
            yield return new WaitForSeconds(0.25f);
            Check(FindFirstObjectByType<CaptionVoice>()?.Shown.StartsWith("You found the ") == true, name + ": the find was not said");
            yield return Save(name + "-5-found");
            yield return Until(() => Game.Phase == GamePhase.Party, name + ": the round did not end");
            yield return Save(name + "-6-party");
            robot = null;
        }

        // Medium, where looking finds nothing, so every find must come from a click that went the whole way through.
        IEnumerator PlayWithMouse()
        {
            const string name = "7-mouse";
            PracticeRoom practice = PracticeRooms.LivingRoom();
            room.Open(practice);
            director.NewGame(7);
            robot = new RobotPlayer(Game, practice, taps: false, pressesButtons: false);
            yield return WaitForScreen(HuntScreen.Start);
            yield return Save(name + "-start");
            yield return TryGear(name);

            yield return Click(Middle(Piece.Medium));
            Check(Game.Level == Level.Medium, name + ": the level button did nothing");
            yield return Press(Piece.Play);
            Check(Game.Phase == GamePhase.AskingGrownUp, name + ": the play button did nothing");
            yield return WaitForScreen(HuntScreen.CallGrownUp);
            Check(!director.Screens.IsShown(Piece.BeginScan), name + ": the button to hold is there before the sum is solved");
            yield return Answer(Game.Sum.Answer);
            Check(Game.IsSumRight, name + ": the right answer did nothing before the scan");
            yield return Hold(Middle(Piece.BeginScan), 1.5f);
            Check(Game.Phase == GamePhase.AskingGrownUp, name + ": 1.5 seconds were enough to begin a scan");
            yield return Hold(Middle(Piece.BeginScan), 2.2f);
            Check(Game.Phase == GamePhase.Scanning, name + ": holding the green button did nothing");
            yield return Until(() => robot.HasSeenRoom && Game.CanFinishScan, name + ": the scan was never enough");
            yield return Press(Piece.Check);
            Check(Game.Phase == GamePhase.Approving, name + ": the done button did nothing");
            yield return WaitForScreen(HuntScreen.Approve);
            yield return Save(name + "-0-approve");
            yield return Answer(44);
            Check(!Game.IsSumRight && !Game.CanAnswerSum, name + ": a wrong answer was taken");
            yield return Save(name + "-0b-wrong-answer");
            yield return Until(() => Game.CanAnswerSum, name + ": no second try after a wrong answer");
            // From here a finger, as on the iPad.
            finger = InputSystem.AddDevice<Touchscreen>("Robot finger");
            yield return new WaitForSeconds(0.2f);
            foreach (char digit in Game.Sum.Answer.ToString())
                yield return Touch(Middle(KeyOf(digit)), 0);
            yield return Touch(Middle(Piece.Enter), 0);
            Check(Game.IsSumRight, name + ": the right answer did nothing");
            yield return new WaitForSeconds(0.1f);
            yield return Save(name + "-0c-right-answer");
            yield return Hold(Middle(Piece.Approve), 1.5f);
            Check(Game.Phase == GamePhase.Approving && Game.Round == null, name + ": 1.5 seconds were enough to approve");
            yield return Touch(Middle(Piece.Approve), 1.5f);
            Check(Game.Phase == GamePhase.Approving && Game.Round == null, name + ": 1.5 seconds of a finger were enough to approve");
            yield return Touch(Middle(Piece.Approve), 2.2f);
            Check(Game.Phase == GamePhase.Hunting, name + ": holding the approve button did nothing");

            yield return PressInFrontOfACreature(name);
            yield return LoseTrackingForAMoment(name);
            for (int tries = 0; Game.Phase == GamePhase.Hunting && tries < 20; tries++)
            {
                yield return Until(() => robot.StandsBy != 0, name + ": the robot reached no creature");
                yield return new WaitForSeconds(0.5f);
                HiddenCreature creature = Game.Round.Creatures.FirstOrDefault(c => c.Id == robot.StandsBy);
                if (creature == null)
                    break;
                int left = Game.Round.Left;
                Vector3 middle = RoomSpace.ToUnity(creature.Pose.Position) + Vector3.up * (0.15f * creature.Scale);
                yield return Click(room.Camera.WorldToScreenPoint(middle));
                Check(Game.Round.Left == left - 1, name + ": a click on a creature did not find it");
            }
            Check(Game.Phase == GamePhase.Party, name + ": the round did not end");
            yield return Save(name + "-1-party");
            yield return WaitForScreen(HuntScreen.Party);
            yield return Press(Piece.Play);
            Check(Game.Phase == GamePhase.Hunting, name + ": play again did nothing");
            yield return Save(name + "-2-played-again");
            robot = null;
        }

        // A creature that is seen behind a button is not touched by pressing the button.
        IEnumerator PressInFrontOfACreature(string name)
        {
            RobotPlayer before = robot;
            yield return Until(() => robot.StandsBy != 0, name + ": the robot reached no creature");
            HiddenCreature creature = Game.Round.Creatures.First(c => c.Id == robot.StandsBy);
            robot = null;
            Transform eye = room.Camera.transform;
            Vector3 middle = RoomSpace.ToUnity(creature.Pose.Position) + Vector3.up * (0.15f * creature.Scale);
            Vector3 button = eye.InverseTransformDirection(room.Camera.ScreenPointToRay(Middle(Piece.Level)).direction);
            eye.rotation = Quaternion.LookRotation(middle - eye.position) * Quaternion.Inverse(Quaternion.LookRotation(button));
            yield return null;
            Vector2 seen = room.Camera.WorldToScreenPoint(middle);
            Check((seen - Middle(Piece.Level)).magnitude < 20, name + ": the creature is not behind the button");
            int left = Game.Round.Left;
            yield return Press(Piece.Level);
            Check(director.Screens.Screen == HuntScreen.Levels, name + ": the level button did nothing");
            Check(Game.Round.Left == left, name + ": a creature behind the button was found");
            yield return Save(name + "-0d-behind-a-button");
            yield return new WaitForSeconds(0.5f);
            yield return Press(Piece.Medium);
            Check(director.Screens.Screen == HuntScreen.Hunt, name + ": choosing a level did not close the pictures");
            robot = before;
        }

        // The creatures disappear while the iPad does not know its place, and the very same ones come back.
        IEnumerator LoseTrackingForAMoment(string name)
        {
            CreatureView[] before = director.Views.ToArray();
            Check(before.Length > 0 && before.All(view => view.isActiveAndEnabled), name + ": no creatures to be seen");
            room.TrackingLost = true;
            yield return new WaitForSeconds(0.5f);
            Check(director.Views.All(view => !view.gameObject.activeSelf), name + ": creatures are shown while tracking is lost");
            room.TrackingLost = false;
            yield return new WaitForSeconds(0.2f);
            Check(Game.Phase == GamePhase.Hunting && before.SequenceEqual(director.Views) && before.All(view => view.isActiveAndEnabled),
                name + ": the creatures were made again, or did not come back");
        }

        // There is no test screen on the PC, so all that can be seen is that it was asked for.
        IEnumerator TryGear(string name)
        {
            string opened = null;
            Action<string> before = AppScreens.Load;
            AppScreens.Load = scene => opened = scene;
            yield return Hold(Middle(Piece.Gear), 2.5f);
            Check(director.Screens.Screen == HuntScreen.Start, name + ": 2.5 seconds on the gear were enough");
            yield return Hold(Middle(Piece.Gear), 3.2f);
            Check(director.Screens.Screen == HuntScreen.GrownUps, name + ": holding the gear did nothing");
            yield return WaitForScreen(HuntScreen.GrownUps);
            yield return Save(name + "-start-grown-ups");
            Check(!director.Screens.IsShown(Piece.TestScreen), name + ": the test screen can be opened without the sum");
            yield return Answer(Game.Sum.Answer);
            yield return new WaitForSeconds(0.6f);
            yield return Press(Piece.TestScreen);
            Check(opened == AppScreens.TestScene, name + ": the test screen was not asked for");
            AppScreens.Load = before;
            yield return WaitForScreen(HuntScreen.Start);
        }

        // The keys and the right mouse button, as a person uses them.
        IEnumerator TryControls()
        {
            const string name = "8-controls";
            Keyboard keys = InputSystem.AddDevice<Keyboard>("Robot keyboard");
            Transform eye = room.Camera.transform;
            room.Open(PracticeRooms.LivingRoom());
            director.NewGame(8);
            walker.enabled = true;
            yield return null;

            Vector3 from = eye.position;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.T));
            yield return null;
            yield return null;
            Vector3 walked = eye.position - from;
            Check(walked.magnitude > 1 && Mathf.Abs(walked.y) < 0.01f && Vector3.Dot(walked, eye.forward) > 0, name + ": W does not walk forward");
            Check(!room.IsTracking, name + ": T does not lose tracking");
            yield return Save(name + "-1-lost");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            yield return null;
            Check(room.IsTracking, name + ": tracking does not come back");

            float facing = eye.eulerAngles.y;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(500, 400), delta = new Vector2(100, 0) }.WithButton(MouseButton.Right));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(600, 400) });
            yield return null;
            yield return null;
            Check(Mathf.DeltaAngle(facing, eye.eulerAngles.y) > 5, name + ": the right mouse button does not turn to the right");

            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Digit2));
            yield return null;
            yield return null;
            Check(room.Room.Name == "SmallRoom", name + ": 2 does not change the room");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            walker.enabled = false;
        }

        IEnumerator Answer(int answer)
        {
            foreach (char digit in answer.ToString())
                yield return Press(KeyOf(digit));
            yield return Press(Piece.Enter);
        }

        static Piece KeyOf(char digit) => digit == '0' ? Piece.Key0 : Piece.Key1 + (digit - '1');

        IEnumerator Press(Piece piece) => Click(Middle(piece));

        // Buttons do nothing for a moment after the screen changed.
        IEnumerator WaitForScreen(HuntScreen screen)
        {
            yield return Until(() => director.Screens.Screen == screen, "the screen " + screen + " did not come");
            yield return new WaitForSeconds(0.6f);
        }

        Vector2 Middle(Piece piece)
        {
            RectTransform button = director.Screens.Find(piece);
            Check(button.gameObject.activeInHierarchy, piece + " is not on the screen");
            return button.TransformPoint(button.rect.center);
        }

        IEnumerator Click(Vector2 at) => Hold(at, 0);

        IEnumerator Hold(Vector2 at, float seconds)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            if (seconds > 0)
                yield return new WaitForSeconds(seconds);
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
        }

        IEnumerator Touch(Vector2 at, float seconds)
        {
            InputSystem.QueueStateEvent(finger, new TouchState { touchId = ++touches, phase = UnityEngine.InputSystem.TouchPhase.Began, position = at });
            yield return null;
            yield return null;
            if (seconds > 0)
                yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(finger, new TouchState { touchId = touches, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = at });
            yield return null;
            yield return null;
        }

        IEnumerator Until(Func<bool> done, string otherwise, double longest = LongestWait)
        {
            for (double end = Time.timeAsDouble + longest; !done();)
            {
                if (Time.timeAsDouble > end)
                {
                    Check(false, otherwise);
                    yield break;
                }
                yield return null;
            }
        }

        void Check(bool isRight, string otherwise)
        {
            if (isRight)
                return;
            failed = true;
            Debug.LogError("SHOTS: " + otherwise);
        }

        void SavePicture(Texture2D picture, string name)
        {
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Destroy(picture);
        }

        IEnumerator Save(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            SavePicture(ScreenCapture.CaptureScreenshotAsTexture(), name);
        }
    }
}
