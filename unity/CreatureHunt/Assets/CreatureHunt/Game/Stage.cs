using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// A small world of its own, drawn on top of the camera's picture: the arrow during a hunt, and the whole picture behind the
    /// buttons at the start and at the party. Nothing in it is in the room, so no child can walk up to it.
    /// </summary>
    public sealed class Stage : MonoBehaviour
    {
        /// <summary>The camera that shows the room leaves this layer out.</summary>
        public const int Layer = 30;

        const float FieldOfView = 40;

        // Far below any room, for cameras that show every layer.
        static readonly Vector3 Away = new Vector3(0, -500, 0);

        public Camera Camera { get; private set; }

        public static Stage Make(Camera room)
        {
            var holder = new GameObject("Stage");
            holder.transform.position = Away;
            Stage stage = holder.AddComponent<Stage>();
            stage.Camera = new GameObject("Stage camera").AddComponent<Camera>();
            stage.Camera.transform.SetParent(holder.transform, false);
            stage.Camera.cullingMask = 1 << Layer;
            stage.Camera.depth = room.depth + 1;
            stage.Camera.fieldOfView = FieldOfView;
            stage.Camera.nearClipPlane = 0.1f;
            stage.Camera.farClipPlane = 30;
            stage.Camera.allowHDR = false;
            stage.Camera.enabled = false;
            room.cullingMask &= ~(1 << Layer);
            return stage;
        }

        /// <summary>Puts a thing and all its parts on the stage.</summary>
        public void Add(GameObject thing)
        {
            thing.transform.SetParent(transform, false);
            foreach (Transform part in thing.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = Layer;
        }

        /// <param name="hidesRoom">True when the stage fills the screen, and false to leave the room to be seen behind it.</param>
        public void Show(bool isShown, bool hidesRoom)
        {
            Camera.clearFlags = hidesRoom ? CameraClearFlags.Color : CameraClearFlags.Depth;
            Camera.enabled = isShown;
        }

        /// <summary>Half of what the camera sees across and up, at a distance from it.</summary>
        public Vector2 HalfView(float distance)
        {
            float up = distance * Mathf.Tan(FieldOfView / 2 * Mathf.Deg2Rad);
            return new Vector2(up * Camera.aspect, up);
        }

        internal static GameObject MakeThing(string name, Mesh mesh, Material material)
        {
            var thing = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = thing.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return thing;
        }
    }
}
