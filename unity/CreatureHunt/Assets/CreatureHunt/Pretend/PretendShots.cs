using System;
using System.Collections;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// Started with "-shots FOLDER": a robot plays one round in each room, a picture is saved at each phase, and the program
    /// closes. One round is played only through the mouse, as a person would, and three only by the hints. Exit code 1 means a
    /// round did not end. "-only PART" does one part: rooms, hints, mouse, controls or gallery.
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
        [SerializeField] TestScreenDoor door;

        string folder;
        RobotPlayer robot;
        Mouse mouse;
        Touchscreen finger;
        int touches;
        bool fromAbove;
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

        void Update()
        {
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

            yield return Until(() => Game.Phase == GamePhase.Approving, name + ": nobody was asked to approve the area");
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
            yield return null;
            yield return null;
            yield return Save(name + "-start");
            yield return TryGear(name);

            yield return Click(Middle(director.LevelButton));
            Check(Game.Level == Level.Medium, name + ": the level button did nothing");
            yield return PressMain();
            Check(Game.Phase == GamePhase.Scanning, name + ": the scan button did nothing");
            yield return Until(() => robot.HasSeenRoom && Game.CanFinishScan, name + ": the scan was never enough");
            yield return PressMain();
            Check(Game.Phase == GamePhase.Approving, name + ": the done button did nothing");
            yield return Save(name + "-0-approve");
            yield return Answer(Game.Sum.Answers.First(answer => answer != Game.Sum.Product));
            Check(!Game.IsSumRight && !Game.CanAnswerSum, name + ": a wrong answer was taken");
            yield return Save(name + "-0b-wrong-answer");
            yield return Until(() => Game.CanAnswerSum, name + ": no second try after a wrong answer");
            // From here a finger, as on the iPad.
            finger = InputSystem.AddDevice<Touchscreen>("Robot finger");
            yield return new WaitForSeconds(0.2f);
            yield return Touch(Middle(director.AnswerButton(Game.Sum.Product)), 0);
            Check(Game.IsSumRight, name + ": the right answer did nothing");
            yield return Save(name + "-0c-right-answer");
            yield return Hold(Middle(director.ApproveButton), 1.5f);
            Check(Game.Phase == GamePhase.Approving && Game.Round == null, name + ": 1.5 seconds were enough to approve");
            yield return Touch(Middle(director.ApproveButton), 1.5f);
            Check(Game.Phase == GamePhase.Approving && Game.Round == null, name + ": 1.5 seconds of a finger were enough to approve");
            yield return Touch(Middle(director.ApproveButton), 2.2f);
            Check(Game.Phase == GamePhase.Hunting, name + ": holding the approve button did nothing");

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
            // The button does nothing for half a second after the last find, in case the child was still tapping.
            yield return new WaitForSeconds(1);
            yield return PressMain();
            Check(Game.Phase == GamePhase.Hunting, name + ": play again did nothing");
            yield return Save(name + "-2-played-again");
            robot = null;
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
            AppScreens.TestScreenWasLast = false;
            yield return Hold(Middle(door.Gear), 2.5f);
            Check(!AppScreens.TestScreenWasLast, name + ": 2.5 seconds on the gear were enough");
            yield return Hold(Middle(door.Gear), 3.2f);
            Check(AppScreens.TestScreenWasLast, name + ": holding the gear did nothing");
            AppScreens.TestScreenWasLast = false;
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

        IEnumerator Answer(int answer) => Click(Middle(director.AnswerButton(answer)));

        IEnumerator PressMain() => Click(Middle(director.MainButton));

        static Vector2 Middle(RectTransform button) => button.TransformPoint(button.rect.center);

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
