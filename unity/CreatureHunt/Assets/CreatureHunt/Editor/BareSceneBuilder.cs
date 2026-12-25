using System.IO;
using CreatureHunt.Ar;
using CreatureHunt.Game;
using CreatureHunt.UI;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.Editor
{
    /// <summary>Makes the bare test scene from code, so there is no hand-edited scene file to keep in step.</summary>
    public static class BareSceneBuilder
    {
        public const string ScenePath = "Assets/CreatureHunt/Scenes/" + AppScreens.TestScene + ".unity";
        internal const string GeneratedFolder = "Assets/CreatureHunt/Generated";

        public static void Build(string buildSha)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sessionObject = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
            XROrigin origin = AddArOrigin(MakePlanePrefab());
            AddLight();
            Canvas canvas = AddCanvas();
            AddBareTest(sessionObject.GetComponent<ARSession>(), origin, canvas, buildSha);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Unity could not save {ScenePath}.");
        }

        /// <param name="planePrefab">How a found surface looks, or null to show none.</param>
        internal static XROrigin AddArOrigin(GameObject planePrefab)
        {
            var originObject = new GameObject("XR Origin", typeof(XROrigin));
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originObject.transform, false);

            XROrigin origin = originObject.GetComponent<XROrigin>();
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = AddCamera(offset.transform);

            ARPlaneManager planes = originObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            planes.planePrefab = planePrefab;
            originObject.AddComponent<ARAnchorManager>();
            originObject.AddComponent<ARRaycastManager>();
            return origin;
        }

        // A plane that is colored by what iPadOS says it is, with its label written on it.
        static GameObject MakePlanePrefab()
        {
            Directory.CreateDirectory(GeneratedFolder);
            string materialPath = GeneratedFolder + "/PlaneMaterial.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default")) { name = "PlaneMaterial" };
                AssetDatabase.CreateAsset(material, materialPath);
            }

            var plane = new GameObject("AR Plane", typeof(ARPlane), typeof(ARPlaneMeshVisualizer), typeof(MeshFilter),
                typeof(MeshRenderer), typeof(PlaneVisualizer));
            plane.GetComponent<MeshRenderer>().sharedMaterial = material;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(plane, GeneratedFolder + "/ARPlane.prefab");
            Object.DestroyImmediate(plane);
            return prefab;
        }

        // Same values as Unity's own "XR Origin (Mobile AR)" menu item, which cannot be called from code.
        static Camera AddCamera(Transform parent)
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener),
                typeof(ARCameraManager), typeof(ARCameraBackground), typeof(TrackedPoseDriver));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(parent, false);

            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;

            var position = new InputAction("Position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            position.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotation = new InputAction("Rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rotation.AddBinding("<HandheldARInputDevice>/deviceRotation");
            TrackedPoseDriver driver = cameraObject.GetComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(position);
            driver.rotationInput = new InputActionProperty(rotation);
            return camera;
        }

        internal static void AddLight()
        {
            var lightObject = new GameObject("Light", typeof(Light));
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        internal static Canvas AddCanvas()
        {
            new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // One canvas unit is one screen pixel: the layout is worked out in pixels from the iPad's safe area.
            var canvasObject = new GameObject("Screen", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            return canvas;
        }

        static void AddBareTest(ARSession session, XROrigin origin, Canvas canvas, string buildSha)
        {
            var room = new GameObject("Bare Test", typeof(ArRoomTracker), typeof(PlaneLabels), typeof(CreatureMarker), typeof(BareTestScreen));
            ARPlaneManager planes = origin.GetComponent<ARPlaneManager>();
            Wire(room.GetComponent<ArRoomTracker>(), ("session", session), ("planes", planes),
                ("cameraManager", origin.Camera.GetComponent<ARCameraManager>()));
            Wire(room.GetComponent<PlaneLabels>(), ("planes", planes));

            var screen = room.GetComponent<BareTestScreen>();
            Wire(screen, ("canvas", canvas), ("tracker", room.GetComponent<ArRoomTracker>()),
                ("planeLabels", room.GetComponent<PlaneLabels>()), ("marker", room.GetComponent<CreatureMarker>()),
                ("raycasts", origin.GetComponent<ARRaycastManager>()), ("origin", origin));
            var serialized = new SerializedObject(screen);
            serialized.FindProperty("buildSha").stringValue = buildSha;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The screen's parts are private serialized fields, so they are set the way the Inspector would set them.
        internal static void Wire(Object target, params (string field, Object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in fields)
            {
                SerializedProperty property = serialized.FindProperty(field)
                    ?? throw new System.InvalidOperationException($"{target.GetType().Name} has no field '{field}'.");
                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void WireList(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new System.InvalidOperationException($"{target.GetType().Name} has no field '{field}'.");
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
