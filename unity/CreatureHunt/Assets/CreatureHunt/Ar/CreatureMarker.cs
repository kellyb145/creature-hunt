using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Ar
{
    /// <summary>A plain ball standing where the creature is. The bare test only needs to see that both iPads agree on the spot.</summary>
    public sealed class CreatureMarker : MonoBehaviour
    {
        const float Diameter = 0.15f;

        [SerializeField, Tooltip("The space the poses are in: the XR Origin's trackables parent. This object's parent when empty.")]
        Transform space;

        GameObject ball;

        // Never used. CreatePrimitive(Sphere) needs SphereCollider, and Unity leaves out engine classes no script names.
#pragma warning disable CS0169
        SphereCollider keepSphereCollider;
#pragma warning restore CS0169

        /// <summary>Poses are in the AR session's space, which is the XR Origin's trackables parent.</summary>
        public void SetSpace(Transform sessionSpace) => space = sessionSpace;

        public void Show(PoseData pose)
        {
            if (!PeerMessages.IsFinite(pose))
                return;
            EnsureBall();
            Transform parent = space != null ? space : transform.parent;
            ball.transform.SetParent(parent, false);
            ball.transform.localPosition = new Vector3(pose.Position.X, pose.Position.Y, pose.Position.Z);
            ball.transform.localRotation = ToRotation(pose);
            ball.SetActive(true);
        }

        public void Hide()
        {
            if (ball != null)
                ball.SetActive(false);
        }

        static Quaternion ToRotation(PoseData pose)
        {
            var rotation = new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw);
            float length = Mathf.Sqrt(Quaternion.Dot(rotation, rotation));
            return length < 1e-6f ? Quaternion.identity : new Quaternion(rotation.x / length, rotation.y / length, rotation.z / length, rotation.w / length);
        }

        void EnsureBall()
        {
            if (ball != null)
                return;
            ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Creature";
            ball.transform.localScale = Vector3.one * Diameter;
            Destroy(ball.GetComponent<Collider>());
            ball.GetComponent<Renderer>().material.color = new Color(1f, 0.55f, 0.1f);
            ball.SetActive(false);
        }
    }
}
