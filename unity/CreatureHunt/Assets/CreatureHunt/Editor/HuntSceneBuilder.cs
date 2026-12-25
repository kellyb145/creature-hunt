using System.IO;
using CreatureHunt.Ar;
using CreatureHunt.Game;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;

namespace CreatureHunt.Editor
{
    /// <summary>Makes the game's scene for the iPad from code. It is the same game as in the pretend room, in a real one.</summary>
    public static class HuntSceneBuilder
    {
        public const string ScenePath = "Assets/CreatureHunt/Scenes/" + AppScreens.GameScene + ".unity";

        public static void Build(string buildSha)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ARSession session = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager)).GetComponent<ARSession>();
            // The game holds a steady 30 pictures a second. Otherwise the package follows the camera's 60.
            session.matchFrameRateRequested = false;
            XROrigin origin = BareSceneBuilder.AddArOrigin(planePrefab: null);
            // The usual 1.1 m would be added when the camera starts, and the iPad would seem to jump by that much.
            origin.CameraYOffset = 0;

            Canvas canvas = BareSceneBuilder.AddCanvas();
            ArRoomSource room = new GameObject("Room", typeof(ArRoomSource)).GetComponent<ArRoomSource>();
            HuntDirector director = new GameObject("Hunt", typeof(HuntDirector)).GetComponent<HuntDirector>();
            BareSceneBuilder.Wire(room, ("session", session), ("origin", origin), ("planes", origin.GetComponent<ARPlaneManager>()),
                ("cameraManager", origin.Camera.GetComponent<ARCameraManager>()));
            BareSceneBuilder.Wire(director, ("roomSource", room), ("canvas", canvas), ("creatureMaterial", PretendSceneBuilder.SoftMaterial()));
            BareSceneBuilder.WireList(director, "creatureModels", CreatureImporter.LoadAll());
            AddTestScreenDoor(canvas, director, buildSha);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Unity could not save {ScenePath}.");
        }

        internal static TestScreenDoor AddTestScreenDoor(Canvas canvas, HuntDirector director, string buildSha)
        {
            TestScreenDoor door = new GameObject("Test screen door", typeof(TestScreenDoor)).GetComponent<TestScreenDoor>();
            BareSceneBuilder.Wire(door, ("canvas", canvas), ("director", director));
            var serialized = new SerializedObject(door);
            serialized.FindProperty("buildSha").stringValue = buildSha;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }
    }
}
