using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using CreatureHunt.Pretend;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreatureHunt.Tests
{
    /// <summary>A room of which a test says everything. The iPad in it stands where the camera is.</summary>
    sealed class FakeRoom : MonoBehaviour, IRoomSource
    {
        public Camera Eye;
        public PracticeRoom Room = PracticeRooms.LivingRoom();
        public IReadOnlyList<Vec3> Watched;

        public bool IsTracking { get; set; } = true;
        public Camera Camera => Eye;
        public Transform Space => transform;
        public IReadOnlyList<RoomSurface> Surfaces => Room.Surfaces;
        public int RoomNumber { get; set; }
        public bool IsCameraBlocked { get; set; }
        public bool IsCameraAllowed { get; set; } = true;
        public IReadOnlyList<Vec3> WatchedPlaces { get; set; }

        public void Watch(IReadOnlyList<Vec3> places) => Watched = WatchedPlaces = places;
        public void StartFreshScan() => RoomNumber++;
        public void SetScanning(bool on) { }
    }

    /// <summary>Remembers what was said, and speaks about as long as a voice does.</summary>
    sealed class Recorder : IVoice
    {
        public readonly List<string> Said = new List<string>();
        double endsAt;

        public bool IsSpeaking => HuntDirector.Clock() < endsAt;
        public void Stop() => endsAt = 0;

        public void Say(string text)
        {
            Said.Add(text);
            endsAt = HuntDirector.Clock() + text.Length * 0.06;
        }
    }

    /// <summary>The whole game as it is on the iPad, one frame at a time, in a room made by a test.</summary>
    sealed class DirectorInARoom : IDisposable
    {
        const double Seconds = 0.05;

        readonly GameObject canvas = new GameObject("Canvas", typeof(Canvas)), hunt = new GameObject("Hunt"), room = new GameObject("Room"),
            eye = new GameObject("Eye", typeof(Camera));
        readonly Material material = new Material(Shader.Find("CreatureHunt/Soft"));
        readonly Func<double> clock = HuntDirector.Clock;
        readonly Func<float> step = HuntDirector.Step;
        readonly Func<Canvas, IVoice> makeVoice = HuntDirector.MakeVoice;
        readonly Func<double> frameTook = HuntDirector.FrameTook;
        readonly string logPath = HuntDirector.LogPath, speedPath = HuntDirector.SpeedPath;
        double now;

        public readonly HuntDirector Director;
        public readonly Recorder Voice = new Recorder();
        public readonly string Log = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "creature-hunt-test-guards.txt");
        public readonly string Speeds = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "creature-hunt-test-speeds.txt");

        /// <summary>How long this iPad needs for a frame.</summary>
        public double FrameTakes = 0.033;

        /// <summary>The area that was approved last.</summary>
        public RoomModel Area;
        public FakeRoom Room => room.GetComponent<FakeRoom>();

        /// <summary>The practice room as it is on the PC, in place of a room of which the test says everything, or null.</summary>
        public PretendRoom Pretend => room.GetComponent<PretendRoom>();
        public HuntGame Game => Director.Game;
        PracticeRoom Practice => Pretend != null ? Pretend.Room : Room.Room;

        public DirectorInARoom(bool isPretend = false)
        {
            HuntDirector.Clock = () => now;
            HuntDirector.Step = () => (float)Seconds;
            HuntDirector.MakeVoice = _ => Voice;
            System.IO.File.Delete(Log);
            HuntDirector.LogPath = Log;
            System.IO.File.Delete(Speeds);
            HuntDirector.SpeedPath = Speeds;
            HuntDirector.FrameTook = () => FrameTakes;
            if (isPretend)
            {
                var pretend = new SerializedObject(room.AddComponent<PretendRoom>());
                pretend.FindProperty("roomCamera").objectReferenceValue = eye.GetComponent<Camera>();
                pretend.FindProperty("material").objectReferenceValue = material;
                pretend.ApplyModifiedPropertiesWithoutUndo();
                Call(Pretend, "Awake");
            }
            else
            {
                room.AddComponent<FakeRoom>().Eye = eye.GetComponent<Camera>();
            }
            Director = hunt.AddComponent<HuntDirector>();
            var fields = new SerializedObject(Director);
            fields.FindProperty("roomSource").objectReferenceValue = isPretend ? Pretend : (MonoBehaviour)Room;
            fields.FindProperty("canvas").objectReferenceValue = canvas.GetComponent<Canvas>();
            fields.FindProperty("creatureMaterial").objectReferenceValue = material;
            CreatureModel[] models = CreatureImporter.LoadAll();
            SerializedProperty list = fields.FindProperty("creatureModels");
            list.arraySize = models.Length;
            for (int i = 0; i < models.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
            fields.ApplyModifiedPropertiesWithoutUndo();
            Call(Director, "Awake");
            Call(hunt.GetComponent<GameSounds>(), "Awake");
            Director.NewGame(4);
            Game.SetLevel(Level.Easy);
            Game.SetSize(RoundSize.Short);
            StandAt(Practice.Walk[0]);
        }

        /// <summary>Unity calls none of these outside play mode.</summary>
        public static void Call(object thing, string name, params object[] with) =>
            thing.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(thing, with);

        /// <summary>Only the clock goes on.</summary>
        public void Tick() => now += Seconds;

        public void Frame()
        {
            Tick();
            if (Pretend != null)
                Call(Pretend, "Update");
            Call(Director, "Update");
        }

        public void Wait(double seconds)
        {
            for (double end = now + seconds; now < end;)
                Frame();
        }

        public void Lift(float toHeight)
        {
            while (Mathf.Abs(eye.transform.position.y - toHeight) > 0.001f)
            {
                Vector3 at = eye.transform.position;
                eye.transform.position = new Vector3(at.x, Mathf.MoveTowards(at.y, toHeight, 0.05f), at.z);
                Frame();
            }
        }

        public void StandAt(Vec3 place) => eye.transform.position = RoomSpace.ToUnity(place);

        public void WalkTo(Vec3 to)
        {
            Vector3 there = RoomSpace.ToUnity(new Vec3(to.X, 1.4f, to.Z));
            while (eye.transform.position != there)
            {
                eye.transform.position = Vector3.MoveTowards(eye.transform.position, there, (float)Seconds);
                Frame();
            }
        }

        public void Scan()
        {
            eye.transform.rotation = Quaternion.Euler(-60, 0, 0);
            Frame();
            Game.ScanNow();
            Wait(1);
            foreach (Vec3 step in Practice.Walk)
                WalkTo(step);
            Wait(1);
        }

        public void Hunt()
        {
            Scan();
            Game.FinishScan();
            Assert.AreEqual(GamePhase.Approving, Game.Phase);
            for (int i = 0; i < 100 && !Game.IsAreaReady; i++)
                Frame();
            Area = Game.Proposed;
            Game.Solve();
            Game.HoldApprove(true);
            Wait(2.2);
            Assert.AreEqual(GamePhase.Hunting, Game.Phase);
            Frame();
        }

        /// <summary>Stands by a creature that is not found yet, looks at it, and gives where it is on the screen.</summary>
        public Vector2 LookAt(HiddenCreature creature)
        {
            Vec3 p = creature.Pose.Position;
            // From the first side from which nothing is in between.
            foreach ((float x, float z) in new[] { (-0.8f, 0f), (0.8f, 0f), (0f, -0.8f), (0f, 0.8f) })
            {
                WalkTo(new Vec3(p.X + x, 0, p.Z + z));
                Frame();
                if (Game.CurrentHints.IsHere)
                    break;
            }
            Bounds body = Director.Views.First(view => view.CreatureId == creature.Id).Bounds;
            eye.transform.LookAt(body.center);
            return Room.Eye.WorldToScreenPoint(body.center);
        }

        public void Dispose()
        {
            Call(Director, "OnDestroy");
            HuntDirector.Clock = clock;
            HuntDirector.Step = step;
            HuntDirector.MakeVoice = makeVoice;
            HuntDirector.FrameTook = frameTook;
            HuntDirector.LogPath = logPath;
            HuntDirector.SpeedPath = speedPath;
            System.IO.File.Delete(Log);
            System.IO.File.Delete(Speeds);
            foreach (GameObject thing in new[] { canvas, hunt, room, eye })
                UnityEngine.Object.DestroyImmediate(thing);
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    /// <summary>What joins the rules to the screen and to the iPad. A rule helps nobody when it is not told what happens.</summary>
    public class DirectorTests
    {
        DirectorInARoom hunt;

        [SetUp]
        public void Begin() => hunt = new DirectorInARoom();

        [TearDown]
        public void End()
        {
            hunt.Dispose();
            AppScreens.Load = AppScreens.LoadScene;
        }

        bool AllShown => hunt.Director.Views.Count > 0 && hunt.Director.Views.All(view => view.gameObject.activeSelf);
        bool AnyShown => hunt.Director.Views.Any(view => view.gameObject.activeSelf);

        [Test]
        public void Leaving_the_app_ends_the_hunt()
        {
            hunt.Hunt();
            Assert.IsTrue(AllShown);
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", true);
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", false);
            hunt.Frame();
            Assert.AreEqual(GamePhase.AskingGrownUp, hunt.Game.Phase);
            Assert.IsEmpty(hunt.Director.Views);
        }

        [Test]
        public void Everything_in_the_room_goes_in_the_frame_in_which_the_place_is_lost_and_comes_back([Values] bool byHeight)
        {
            // On Easy looking at it would already find it.
            hunt.Game.SetLevel(Level.Medium);
            hunt.Hunt();
            hunt.LookAt(hunt.Game.Round.Creatures.First(creature => creature.Id == hunt.Game.CurrentHints.TargetId));
            for (int i = 0; i < 3000 && !hunt.Director.Ring.IsVisible; i++)
                hunt.Frame();
            Assert.IsTrue(hunt.Director.Ring.IsVisible, "no ring");
            // Until it has its full size, so that it cannot be gone by chance.
            hunt.Wait(1);
            Assert.IsTrue(AllShown, "no creatures");

            Vector3 usual = hunt.Room.Eye.transform.position;
            if (byHeight)
            {
                for (int i = 0; i < 5; i++)
                {
                    hunt.Room.Eye.transform.position += Vector3.up * 0.1f;
                    hunt.Frame();
                }
                Assert.IsTrue(AllShown, "1.9 m");
                hunt.Room.Eye.transform.position += Vector3.up * 0.12f;
            }
            else
            {
                hunt.Room.IsTracking = false;
            }
            hunt.Frame();
            Assert.IsFalse(AnyShown);
            Assert.IsFalse(hunt.Director.Ring.IsVisible);
            Assert.AreEqual(0, hunt.Director.Footprints.Visible);

            hunt.Room.IsTracking = true;
            for (int i = 0; i < 20; i++)
            {
                hunt.Room.Eye.transform.position = Vector3.MoveTowards(hunt.Room.Eye.transform.position, usual, 0.1f);
                hunt.Frame();
            }
            Assert.IsTrue(AllShown);
        }

        bool Heard(VoiceLine line) => hunt.Voice.Said.Contains(VoiceLines.Text(line));

        [Test]
        public void A_creature_that_cannot_be_reached_straight_is_answered_without_an_invitation()
        {
            hunt.Game.SetSize(RoundSize.Long);
            hunt.Hunt();
            // Nothing but the touch may speak: the arrow and the ring have lines of their own.
            bool TouchFrom(bool isStraight)
            {
                foreach (Vec3 step in hunt.Room.Room.Walk)
                {
                    hunt.WalkTo(step);
                    HiddenCreature creature = hunt.Game.Round.Creatures.FirstOrDefault(c => !c.IsFound
                        && Flat.Distance(step, c.Pose.Position) > CatchRules.TapMeters + 0.1f && hunt.Area.Ways.IsStraightSafe(step, c.Pose.Position) == isStraight);
                    if (creature == null)
                        continue;
                    hunt.Wait(10);
                    hunt.Voice.Said.Clear();
                    hunt.Game.Tap(creature.Id);
                    hunt.Frame();
                    Assert.IsFalse(creature.IsFound);
                    return true;
                }
                return false;
            }
            Assert.IsTrue(TouchFrom(isStraight: true), "no such place");
            Assert.IsTrue(Heard(VoiceLine.ComeCloser));
            Assert.IsTrue(TouchFrom(isStraight: false), "no such place");
            hunt.Wait(1);
            foreach (string said in hunt.Voice.Said)
                StringAssert.DoesNotContain("closer", said);
        }

        [Test]
        public void A_grown_up_is_called_aloud_before_every_scan()
        {
            hunt.Frame();
            hunt.Game.AskToScan();
            hunt.Frame();
            Assert.AreEqual(VoiceLines.Text(VoiceLine.CallGrownUp), hunt.Voice.Said.Last());
            // Also when a hunt ends soon after, and in place of what was being said.
            hunt.Hunt();
            hunt.Voice.Said.Clear();
            hunt.Room.RoomNumber++;
            hunt.Frame();
            hunt.Frame();
            Assert.AreEqual(VoiceLines.Text(VoiceLine.CallAfterLoss), hunt.Voice.Said.Last());
        }

        [Test]
        public void Off_the_floor_the_warning_is_heard_each_time_and_to_its_end()
        {
            hunt.Hunt();
            string warning = VoiceLines.Text(VoiceLine.GetGrownUp);
            for (int time = 1; time <= 2; time++)
            {
                hunt.Lift(2.3f);
                hunt.Wait(1.1);
                Assert.AreEqual(warning, hunt.Voice.Said.Last());
                hunt.Lift(1.4f);
                Assert.AreEqual(GamePhase.Hunting, hunt.Game.Phase);
                Assert.IsTrue(hunt.Voice.IsSpeaking);
                Assert.AreEqual(warning, hunt.Voice.Said.Last(), "cut short");
                hunt.Wait(3);
            }
            Assert.AreEqual(2, hunt.Voice.Said.Count(said => said == warning));
        }

        [Test]
        public void Held_low_the_child_hears_what_to_do_and_no_invitation()
        {
            hunt.Hunt();
            Assert.AreEqual(VoiceLines.Text(VoiceLine.HuntStart), hunt.Voice.Said.Last());
            Assert.IsTrue(hunt.Voice.IsSpeaking);
            hunt.Lift(0.2f);
            Assert.IsFalse(hunt.Voice.IsSpeaking, "go find them, while there is nothing to find");
            hunt.Voice.Said.Clear();
            hunt.Wait(5);
            CollectionAssert.AreEqual(new[] { VoiceLines.Text(VoiceLine.HoldUp) }, hunt.Voice.Said);
            hunt.Lift(-0.3f);
            Assert.AreEqual(VoiceLines.Text(VoiceLine.GetGrownUp), hunt.Voice.Said.Last());
        }

        [Test]
        public void The_area_is_drawn_green_and_yellow_when_it_is_ready_and_only_where_it_belongs()
        {
            hunt.Scan();
            hunt.Game.FinishScan();
            int frames = 0;
            for (hunt.Frame(); !hunt.Game.IsAreaReady; hunt.Frame(), frames++)
                Assert.IsNull(hunt.Director.Area, "only a part of it is known");
            Assert.Greater(frames, 0);
            Assert.IsTrue(hunt.Director.Area.gameObject.activeSelf);
            Color32[] colors = hunt.Director.Area.GetComponent<MeshFilter>().sharedMesh.colors32;
            foreach (Color32 color in new[] { AreaView.Green, AreaView.Yellow })
                Assert.IsTrue(colors.Any(c => c.r == color.r && c.g == color.g && c.b == color.b), color.ToString());

            hunt.Room.IsTracking = false;
            hunt.Frame();
            Assert.IsFalse(hunt.Director.Area.gameObject.activeSelf, "it would lie somewhere else in the real room");
            hunt.Room.IsTracking = true;
            hunt.Frame();
            Assert.IsTrue(hunt.Director.Area.gameObject.activeSelf);
        }

        [Test]
        public void What_ended_a_hunt_is_in_the_log_and_on_the_iPad()
        {
            hunt.Hunt();
            UnityEngine.TestTools.LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"^GUARD Ended in Hunting: anchor moved by 0\.30 m"));
            hunt.Room.WatchedPlaces = hunt.Room.Watched.Select(p => new Vec3(p.X + 0.3f, p.Y, p.Z)).ToList();
            hunt.Frame();
            StringAssert.Contains("Ended in Hunting: anchor moved by 0.30 m", new GuardLog(hunt.Log).Read());
        }

        // With which the last hunt was written down, or nothing.
        string LastSpeed => new GuardLog(hunt.Speeds).Read().Split('\n')[0];

        [Test]
        public void How_smooth_a_hunt_was_is_written_down_when_it_ends_and_shown_to_the_grown_up()
        {
            // On Easy it would find what it looks at, and end by itself.
            hunt.Game.SetLevel(Level.Medium);
            hunt.FrameTakes = 0.4;
            hunt.Hunt();
            hunt.FrameTakes = 0.033;
            hunt.Wait(40);
            Assert.AreEqual("", LastSpeed, "it goes on");
            hunt.Game.GoToStart();
            hunt.Frame();
            StringAssert.EndsWith(" Speed: 100% smooth, slowest 33 ms, passed", LastSpeed);
            StringAssert.EndsWith("\nSpeed: 100% smooth, slowest 33 ms, passed", hunt.Director.Screens.LastSpeed);
            hunt.Wait(1);
            Assert.AreEqual(1, new GuardLog(hunt.Speeds).Read().Split('\n').Length, "one line for each hunt");
        }

        [Test]
        public void A_frame_so_long_that_it_ends_the_hunt_counts_too()
        {
            hunt.Game.SetLevel(Level.Medium);
            hunt.Hunt();
            hunt.Wait(40);
            hunt.FrameTakes = 0.9;
            hunt.Room.RoomNumber++;
            hunt.Frame();
            StringAssert.EndsWith("slowest 900 ms, not passed", LastSpeed);
        }

        [Test]
        public void Time_away_is_no_slow_frame_and_the_hunt_before_it_is_written_down()
        {
            hunt.Game.SetLevel(Level.Medium);
            hunt.Hunt();
            hunt.Wait(40);
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", true);
            StringAssert.EndsWith("slowest 33 ms, passed", LastSpeed, "the app may never come back");
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", false);
            hunt.FrameTakes = 60;
            hunt.Frame();
            Assert.AreEqual(1, new GuardLog(hunt.Speeds).Read().Split('\n').Length);
        }

        [Test]
        public void A_hunt_too_short_to_tell_does_not_look_as_if_it_passed()
        {
            hunt.Hunt();
            hunt.Wait(2);
            hunt.Game.GoToStart();
            hunt.Frame();
            StringAssert.EndsWith(" Speed: not measured", LastSpeed);
            StringAssert.DoesNotContain("passed", hunt.Director.Screens.LastSpeed);
        }

        [Test]
        public void The_last_speed_is_still_there_after_the_app_was_closed()
        {
            new GuardLog(hunt.Speeds).Add("Speed: 91% smooth, slowest 90 ms, not passed", new DateTime(2027, 1, 2, 3, 4, 5));
            DirectorInARoom.Call(hunt.Director, "ReadLastSpeed");
            Assert.AreEqual("The last hunt, 01-02 03:04:05\nSpeed: 91% smooth, slowest 90 ms, not passed", hunt.Director.Screens.LastSpeed);
        }

        [Test]
        public void The_child_is_greeted_once_and_only_after_the_question_about_the_camera()
        {
            // While iPadOS asks, the game stands still and is silent.
            hunt.Room.IsCameraAllowed = false;
            hunt.Voice.Said.Clear();
            hunt.Frame();
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", true);
            DirectorInARoom.Call(hunt.Director, "OnApplicationPause", false);
            Assert.IsEmpty(hunt.Voice.Said, "it would be cut off");
            hunt.Room.IsCameraAllowed = true;
            hunt.Wait(20);
            CollectionAssert.AreEqual(new[] { VoiceLines.Text(VoiceLine.Welcome) }, hunt.Voice.Said);
        }

        [Test]
        public void Nobody_is_greeted_in_the_middle_of_something_else()
        {
            hunt.Room.IsCameraAllowed = false;
            hunt.Voice.Said.Clear();
            hunt.Frame();
            hunt.Game.ScanNow();
            // Until the first words about the scan are over.
            hunt.Wait(6);
            hunt.Room.IsCameraAllowed = true;
            hunt.Wait(10);
            Assert.IsFalse(Heard(VoiceLine.Welcome));
        }

        [Test]
        public void The_grown_up_hears_why_the_room_has_to_be_scanned_again([Values] bool isAway)
        {
            hunt.Hunt();
            hunt.Voice.Said.Clear();
            if (isAway)
            {
                DirectorInARoom.Call(hunt.Director, "OnApplicationPause", true);
                DirectorInARoom.Call(hunt.Director, "OnApplicationPause", false);
            }
            else
            {
                hunt.Room.RoomNumber++;
            }
            hunt.Wait(1);
            string expected = VoiceLines.Text(isAway ? VoiceLine.CallAfterBreak : VoiceLine.CallAfterLoss);
            CollectionAssert.AreEqual(new[] { expected }, hunt.Voice.Said);
            hunt.Wait(16);
            CollectionAssert.AreEqual(new[] { expected, expected }, hunt.Voice.Said, "whoever comes later hears it too");
        }

        [Test]
        public void Once_the_sum_is_right_the_voice_asks_for_the_button_and_not_for_the_sum()
        {
            hunt.Scan();
            hunt.Game.FinishScan();
            hunt.Wait(1);
            Assert.AreEqual(GamePhase.Approving, hunt.Game.Phase);
            Assert.AreEqual(VoiceLines.Text(VoiceLine.CheckArea), hunt.Voice.Said.Last());
            hunt.Game.Solve();
            hunt.Voice.Said.Clear();
            hunt.Wait(40);
            string expected = VoiceLines.Text(VoiceLine.HoldArea);
            CollectionAssert.IsNotEmpty(hunt.Voice.Said);
            Assert.IsTrue(hunt.Voice.Said.All(said => said == expected), string.Join(" | ", hunt.Voice.Said));
        }

        [Test]
        public void The_game_hears_that_the_camera_is_off()
        {
            hunt.Room.IsCameraBlocked = true;
            hunt.Frame();
            Assert.AreEqual(Notice.CameraOff, hunt.Game.Notice);
            hunt.Room.IsCameraBlocked = false;
            hunt.Frame();
            Assert.AreEqual(Notice.None, hunt.Game.Notice);
        }

        [Test]
        public void The_approved_area_is_watched_and_the_hunt_ends_when_it_moves()
        {
            Assert.IsNull(hunt.Room.Watched);
            hunt.Hunt();
            Assert.AreEqual(4, hunt.Room.Watched.Count);
            hunt.Room.WatchedPlaces = hunt.Room.Watched.Select(p => new Vec3(p.X + 0.15f, p.Y, p.Z)).ToList();
            hunt.Wait(1);
            Assert.IsTrue(AllShown);
            hunt.Room.WatchedPlaces = hunt.Room.Watched.Select(p => new Vec3(p.X + 0.25f, p.Y, p.Z)).ToList();
            hunt.Frame();
            Assert.IsFalse(AnyShown);
            Assert.AreEqual(GamePhase.AskingGrownUp, hunt.Game.Phase);
            hunt.Frame();
            Assert.IsNull(hunt.Room.Watched);
        }

        // Every place on the screen counts as a button.
        sealed class ButtonEverywhere : BaseRaycaster
        {
            public override Camera eventCamera => null;

            public override void Raycast(PointerEventData finger, List<RaycastResult> results) =>
                results.Add(new RaycastResult { gameObject = gameObject, module = this });
        }

        [Test]
        public void A_finger_on_a_button_does_not_touch_the_creature_behind_it()
        {
            hunt.Hunt();
            HiddenCreature creature = hunt.Game.Round.Creatures[0];
            Vector2 finger = hunt.LookAt(creature);
            EventSystem events = new GameObject("Events").AddComponent<EventSystem>();
            ButtonEverywhere button = new GameObject("Button").AddComponent<ButtonEverywhere>();
            DirectorInARoom.Call(events, "OnEnable");
            try
            {
                DirectorInARoom.Call(button, "OnEnable");
                hunt.Director.Touch(finger);
                Assert.IsFalse(creature.IsFound);
                DirectorInARoom.Call(button, "OnDisable");
                hunt.Director.Touch(finger);
                Assert.IsTrue(creature.IsFound, "without a button there it is touched");
            }
            finally
            {
                DirectorInARoom.Call(events, "OnDisable");
                UnityEngine.Object.DestroyImmediate(events.gameObject);
                UnityEngine.Object.DestroyImmediate(button.gameObject);
            }
        }

        [Test]
        public void The_test_screen_opens_only_after_the_sum()
        {
            var loaded = new List<string>();
            AppScreens.Load = loaded.Add;
            void Press(Piece piece) => DirectorInARoom.Call(hunt.Director, "Press", piece);
            Press(Piece.TestScreen);
            Press(Piece.Gear);
            Press(Piece.TestScreen);
            Press(Piece.NewRoom);
            Assert.IsEmpty(loaded);
            Assert.IsTrue(hunt.Game.IsInSettings);

            foreach (char digit in hunt.Game.Sum.Answer.ToString())
                Press(digit == '0' ? Piece.Key0 : Piece.Key1 + (digit - '1'));
            Press(Piece.Delete);
            Press(Piece.Enter);
            Assert.IsFalse(hunt.Game.IsSumRight);
            int last = hunt.Game.Sum.Answer % 10;
            Press(last == 0 ? Piece.Key0 : Piece.Key1 + (last - 1));
            Press(Piece.Enter);
            Press(Piece.TestScreen);
            CollectionAssert.AreEqual(new[] { AppScreens.TestScene }, loaded);
            Press(Piece.TestScreen);
            Assert.AreEqual(1, loaded.Count, "each time a new sum");
        }
    }
}
