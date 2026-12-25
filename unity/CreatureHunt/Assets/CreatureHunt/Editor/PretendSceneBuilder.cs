using System.IO;
using CreatureHunt.Game;
using CreatureHunt.Pretend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreatureHunt.Editor
{
    /// <summary>Makes the pretend room's scene from code, as BareSceneBuilder does for the iPad's test screen.</summary>
    public static class PretendSceneBuilder
    {
        public const string ScenePath = "Assets/CreatureHunt/Scenes/Pretend.unity";
        const string MaterialPath = BareSceneBuilder.GeneratedFolder + "/SoftMaterial.mat";

        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = new Color(0.12f, 0.14f, 0.2f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 30f;
            camera.fieldOfView = 50f;

            Canvas canvas = BareSceneBuilder.AddCanvas();
            Material material = SoftMaterial();
            PretendRoom room = new GameObject("Room", typeof(PretendRoom)).GetComponent<PretendRoom>();
            HuntDirector director = new GameObject("Hunt", typeof(HuntDirector)).GetComponent<HuntDirector>();
            GameObject player = new GameObject("Player", typeof(PretendWalker), typeof(PretendShots));
            PretendWalker walker = player.GetComponent<PretendWalker>();

            BareSceneBuilder.Wire(room, ("roomCamera", camera), ("material", material));
            BareSceneBuilder.Wire(director, ("roomSource", room), ("canvas", canvas), ("creatureMaterial", material));
            BareSceneBuilder.WireList(director, "creatureModels", CreatureImporter.LoadAll());
            TestScreenDoor door = HuntSceneBuilder.AddTestScreenDoor(canvas, director, "");
            BareSceneBuilder.Wire(walker, ("room", room), ("director", director));
            BareSceneBuilder.Wire(player.GetComponent<PretendShots>(), ("room", room), ("director", director), ("walker", walker),
                ("door", door));

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Unity could not save {ScenePath}.");
        }

        /// <summary>The one material of all creatures. The scene refers to it, so the build cannot leave its shader out.</summary>
        internal static Material SoftMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
                return material;
            Shader shader = Shader.Find("CreatureHunt/Soft") ?? throw new IOException("Soft.shader is missing or has an error.");
            material = new Material(shader) { name = "SoftMaterial" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }
    }
}
