using System.IO;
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
        public const string ScenePath = "Assets/CreatureHunt/Scenes/BareTest.unity";

        public static void Build(string buildSha)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
            AddArOrigin();
            AddLight();
            AddScreen(buildSha);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Unity could not save {ScenePath}.");
        }

        static void AddArOrigin()
        {
            var originObject = new GameObject("XR Origin", typeof(XROrigin));
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originObject.transform, false);

            XROrigin origin = originObject.GetComponent<XROrigin>();
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = AddCamera(offset.transform);

            ARPlaneManager planes = originObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            originObject.AddComponent<ARAnchorManager>();
            originObject.AddComponent<ARRaycastManager>();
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

        static void AddLight()
        {
            var lightObject = new GameObject("Light", typeof(Light));
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        static void AddScreen(string buildSha)
        {
            new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasObject = new GameObject("Screen", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1180f, 820f);
            scaler.matchWidthOrHeight = 0.5f;

            var labelObject = new GameObject("Build Label", typeof(Text), typeof(Outline));
            labelObject.transform.SetParent(canvasObject.transform, false);
            Text label = labelObject.GetComponent<Text>();
            label.text = $"Build {buildSha}";
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 26;
            label.alignment = TextAnchor.LowerLeft;
            label.color = Color.white;
            label.raycastTarget = false;
            labelObject.GetComponent<Outline>().effectColor = Color.black;

            RectTransform corner = label.rectTransform;
            corner.anchorMin = corner.anchorMax = corner.pivot = Vector2.zero;
            corner.anchoredPosition = new Vector2(24f, 24f);
            corner.sizeDelta = new Vector2(400f, 40f);
        }
    }
}
