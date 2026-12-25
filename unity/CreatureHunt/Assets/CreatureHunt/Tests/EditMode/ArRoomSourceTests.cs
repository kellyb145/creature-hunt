using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreatureHunt.Ar;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using CreatureHunt.Pretend;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.Tests
{
    public class ArRoomSourceTests
    {
        static readonly Vector3[] Square = { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };

        [TestCase(PlaneClassifications.Floor, SurfaceKind.Floor)]
        [TestCase(PlaneClassifications.Table, SurfaceKind.Table)]
        [TestCase(PlaneClassifications.Seat, SurfaceKind.Seat)]
        [TestCase(PlaneClassifications.WallFace, SurfaceKind.Wall)]
        [TestCase(PlaneClassifications.DoorFrame, SurfaceKind.Wall)]
        [TestCase(PlaneClassifications.Ceiling, SurfaceKind.Other)]
        [TestCase(PlaneClassifications.None, SurfaceKind.Other)]
        public void Each_label_gives_a_kind(PlaneClassifications label, SurfaceKind kind) => Assert.AreEqual(kind, ArRoomSource.KindOf(label));

        [Test]
        public void A_surface_keeps_its_place_and_its_outline()
        {
            RoomSurface surface = ArRoomSource.ToSurface("a", SurfaceKind.Table, new Vector3(0, -0.7f, 0), Vector3.up,
                Square.Select(p => p + Vector3.down * 0.7f).ToList(), ipadY: 0);

            Assert.AreEqual(SurfaceKind.Table, surface.Kind);
            Assert.AreEqual(-0.7f, surface.Center.Y, 0.001f);
            Assert.AreEqual(4f, surface.Area, 0.001f);
            Assert.IsTrue(surface.IsUp && surface.HasOutline);
        }

        [Test]
        public void A_surface_without_an_outline_is_handed_over_too()
        {
            RoomSurface surface = ArRoomSource.ToSurface("a", SurfaceKind.Other, Vector3.zero, Vector3.up, new Vector3[0], ipadY: 1);

            Assert.IsFalse(surface.HasOutline);
            Assert.IsTrue(surface.Covers(new Vec3(0.9f, 0, 0)), "it counts as a circle of 1 m");
        }

        static int PlacesWith(RoomSurface surface)
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            var safe = new SafeArea();
            foreach (Vec3 step in room.Walk)
                for (int i = 0; i < 3; i++)
                    safe.AddStep(step, isWatched: true);
            return new RoomModel(room.Surfaces.Append(surface).ToList(), safe).Ground.Places.Count;
        }

        static List<Vector3> WideAt(float height) => Square.Select(p => p * 3 + Vector3.up * height).ToList();

        [Test]
        public void A_ceiling_does_not_spoil_the_whole_room([Values(PlaneClassifications.Ceiling, PlaneClassifications.None)] PlaneClassifications label)
        {
            // If ARKit gives a ceiling an upward direction, it is taken for a thing that stands over every place on the floor.
            Assert.Greater(PlacesWith(ArRoomSource.ToSurface("ceiling", ArRoomSource.KindOf(label), Vector3.up * 2.4f, Vector3.up, WideAt(2.4f), ipadY: 1.4f)), 0);
        }

        [Test]
        public void Something_level_at_head_height_still_keeps_creatures_away()
        {
            Assert.AreEqual(0, PlacesWith(ArRoomSource.ToSurface("shelf", SurfaceKind.Other, Vector3.up * 1.7f, Vector3.up, WideAt(1.7f), ipadY: 1.4f)));
        }

        [Test]
        public void The_iPads_scene_has_everything_the_hunt_needs()
        {
            HuntSceneBuilder.Build("abc1234");
            EditorSceneManager.OpenScene(HuntSceneBuilder.ScenePath, OpenSceneMode.Single);
            try
            {
                HuntDirector director = Object.FindFirstObjectByType<HuntDirector>();
                AssertAllSet(director, "roomSource", "canvas", "creatureMaterial");
                var source = (ArRoomSource)new SerializedObject(director).FindProperty("roomSource").objectReferenceValue;
                AssertAllSet(source, "session", "origin", "planes", "cameraManager");
                TestScreenDoor door = Object.FindFirstObjectByType<TestScreenDoor>();
                AssertAllSet(door, "canvas", "director");
                Assert.AreEqual("abc1234", new SerializedObject(door).FindProperty("buildSha").stringValue);

                Assert.IsFalse(Object.FindFirstObjectByType<ARSession>().matchFrameRateRequested, "the game sets its own speed");
                ARPlaneManager planes = Object.FindFirstObjectByType<ARPlaneManager>();
                Assert.AreEqual(PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical, planes.requestedDetectionMode);
                Assert.IsNull(planes.planePrefab, "the test screen's colors and words are not for children");
                Assert.AreEqual(0f, Object.FindFirstObjectByType<XROrigin>().CameraYOffset, "the iPad must not seem to jump when the camera starts");
                // Without these no finger reaches the sum or the button to hold.
                Assert.IsNotNull(Object.FindFirstObjectByType<EventSystem>().GetComponent<BaseInputModule>());
                Assert.IsNotNull(Object.FindFirstObjectByType<Canvas>().GetComponent<GraphicRaycaster>());
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static void AssertAllSet(Object thing, params string[] fields)
        {
            Assert.IsNotNull(thing);
            var serialized = new SerializedObject(thing);
            foreach (string field in fields)
                Assert.IsTrue(serialized.FindProperty(field)?.objectReferenceValue != null, thing.GetType().Name + "." + field);
        }

        [Test]
        public void The_app_holds_the_hunt_first_and_then_the_test_screen()
        {
            CollectionAssert.AreEqual(new[] { AppScreens.GameScene, AppScreens.TestScene }, BuildIos.ScenesInBuild.Select(Path.GetFileNameWithoutExtension));
        }
    }
}
