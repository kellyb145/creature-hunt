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
    /// closes. The last round is played only through the mouse, as a person would. Exit code 1 means a round did not end.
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
            Application.runInBackground = true;
            // Each frame counts as 1/30 s however long it takes, so every run is the same.
            Time.captureFramerate = FramesPerSecond;
        }

        IEnumerator Start()
        {
            if (folder == null)
                yield break;
            for (int i = 0; i < PracticeRooms.All().Count; i++)
                yield return PlayRoom(i);
            yield return PlayWithMouse();
            yield return TryControls();
            Debug.Log(failed ? "SHOTS FAILED" : "SHOTS DONE");
            Application.Quit(failed ? 1 : 0);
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
            yield return Save(name + "-2-hunt");
            fromAbove = true;
            yield return Save(name + "-3-from-above");
            fromAbove = false;
            yield return Until(() => robot.StandsBy != 0, name + ": the robot reached no creature");
            yield return Save(name + "-4-near");
            yield return Until(() => Game.Round != null && Game.Round.Left < Game.Round.Creatures.Count, name + ": nothing was found");
            yield return new WaitForSeconds(0.25f);
            yield return Save(name + "-5-found");
            yield return Until(() => Game.Phase == GamePhase.Party, name + ": the round did not end");
            yield return Save(name + "-6-party");
            robot = null;
        }

        // Medium, where looking finds nothing, so every find must come from a click that went the whole way through.
        IEnumerator PlayWithMouse()
        {
            const string name = "7-mouse";
            // A mouse of our own, that also works while another window is in front.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mouse = InputSystem.AddDevice<Mouse>("Robot mouse");
            // The PC's own mouse would pull the pointer away from a button if somebody moved it during the run.
            foreach (InputDevice other in InputSystem.devices.Where(device => device is Mouse && device != mouse).ToList())
                InputSystem.DisableDevice(other);
            PracticeRoom practice = PracticeRooms.LivingRoom();
            room.Open(practice);
            director.NewGame(7);
            robot = new RobotPlayer(Game, practice, taps: false, pressesButtons: false);
            yield return null;

            yield return Click(director.LevelButton.TransformPoint(director.LevelButton.rect.center));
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
            yield return Answer(Game.Sum.Product);
            Check(Game.IsSumRight, name + ": the right answer did nothing");
            yield return Save(name + "-0c-right-answer");
            yield return Hold(director.ApproveButton.TransformPoint(director.ApproveButton.rect.center), 1.5f);
            Check(Game.Phase == GamePhase.Approving && Game.Round == null, name + ": 1.5 seconds were enough to approve");
            yield return Hold(director.ApproveButton.TransformPoint(director.ApproveButton.rect.center), 2.2f);
            Check(Game.Phase == GamePhase.Hunting, name + ": holding the approve button did nothing");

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

        IEnumerator Answer(int answer) => Click(director.AnswerButton(answer).TransformPoint(director.AnswerButton(answer).rect.center));

        IEnumerator PressMain() => Click(director.MainButton.TransformPoint(director.MainButton.rect.center));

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

        IEnumerator Until(Func<bool> done, string otherwise)
        {
            for (double end = Time.timeAsDouble + LongestWait; !done();)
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

        IEnumerator Save(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Destroy(picture);
        }
    }
}
