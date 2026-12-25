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
        public IReadOnlyList<Vec3> WatchedPlaces { get; set; }

        public void Watch(IReadOnlyList<Vec3> places) => Watched = WatchedPlaces = places;
        public void StartFreshScan() => RoomNumber++;
        public void SetScanning(bool on) { }
    }

    /// <summary>The whole game as it is on the iPad, one frame at a time, in a room made by a test.</summary>
    sealed class DirectorInARoom : IDisposable
    {
        const double Seconds = 0.05;

        readonly GameObject canvas = new GameObject("Canvas", typeof(Canvas)), hunt = new GameObject("Hunt"), room = new GameObject("Room", typeof(FakeRoom)),
            eye = new GameObject("Eye", typeof(Camera));
        readonly Material material = new Material(Shader.Find("CreatureHunt/Soft"));
        readonly Func<double> clock = HuntDirector.Clock;
        readonly Func<float> step = HuntDirector.Step;
        double now;

        public readonly HuntDirector Director;
        public FakeRoom Room => room.GetComponent<FakeRoom>();
        public HuntGame Game => Director.Game;

        public DirectorInARoom()
        {
            HuntDirector.Clock = () => now;
            HuntDirector.Step = () => (float)Seconds;
            Room.Eye = eye.GetComponent<Camera>();
            Director = hunt.AddComponent<HuntDirector>();
            var fields = new SerializedObject(Director);
            fields.FindProperty("roomSource").objectReferenceValue = Room;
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
            Call(Director, "Start");
            Director.NewGame(4);
            Game.SetLevel(Level.Easy);
            Game.SetSize(RoundSize.Short);
            StandAt(Room.Room.Walk[0]);
        }

        /// <summary>Unity calls none of these outside play mode.</summary>
        public static void Call(object thing, string name, params object[] with) =>
            thing.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(thing, with);

        public void Frame()
        {
            now += Seconds;
            Call(Director, "Update");
        }

        public void Wait(double seconds)
        {
            for (double end = now + seconds; now < end;)
                Frame();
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
            foreach (Vec3 step in Room.Room.Walk)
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

        [Test]
        public void The_words_about_the_area_are_there_as_soon_as_it_is_asked_about()
        {
            hunt.Hunt();
            hunt.Director.Screens.ApprovalWords = "of another room";
            hunt.Scan();
            hunt.Game.FinishScan();
            hunt.Frame();
            Assert.IsFalse(hunt.Game.IsAreaReady, "the green and the yellow take a moment");
            Assert.AreEqual(ApprovalWords.For(hunt.Game.Proposed, hunt.Game.Look.Position), hunt.Director.Screens.ApprovalWords);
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
