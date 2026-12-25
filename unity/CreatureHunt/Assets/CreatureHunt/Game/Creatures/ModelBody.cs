using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>One of the finished creatures. All its parts are one mesh, so it is drawn in one go however many of them move.</summary>
    public sealed class ModelBody : ICreatureBody
    {
        enum Role { Still, Eye, Pupils, Arm, Wing, WingCase, Ear, Stalk, Tail, Top, Shadow }

        // So that Unity never leaves out a creature in the middle of a hop.
        static readonly Bounds Everywhere = new Bounds(new Vector3(0, 0.1f, 0), new Vector3(0.8f, 1.2f, 0.8f));

        readonly Transform body;
        readonly Transform[] bones;
        readonly Role[] roles;
        readonly float[] sides;
        readonly Vector3 pupilsAt;

        public GameObject Root { get; }
        public Bounds Bounds { get; }
        public bool HasShadow { private get; set; } = true;

        public ModelBody(CreatureModel model, Material material)
        {
            Bounds = model.Bounds;
            Root = new GameObject(model.Species);
            body = new GameObject("body", typeof(SkinnedMeshRenderer)).transform;
            body.SetParent(Root.transform, false);
            IReadOnlyList<CreatureModel.Part> parts = model.Parts;
            bones = new Transform[parts.Count];
            roles = new Role[parts.Count];
            sides = new float[parts.Count];
            bones[0] = body;
            for (int i = 1; i < parts.Count; i++)
            {
                CreatureModel.Part part = parts[i];
                roles[i] = RoleOf(part.name, model.Species);
                // The creature's own left. Turns about Y and Z go the other way than in the file, as X was flipped.
                sides[i] = part.name.EndsWith("L") ? -1 : part.name.EndsWith("R") ? 1 : 0;
                bones[i] = new GameObject(part.name).transform;
                bones[i].SetParent(part.parent < 0 ? Root.transform : bones[part.parent], false);
                bones[i].localPosition = part.parent < 0 ? part.pivot : part.pivot - parts[part.parent].pivot;
                if (roles[i] == Role.Pupils)
                    pupilsAt = bones[i].localPosition;
            }
            SoftRenderer.SetUp(body.GetComponent<SkinnedMeshRenderer>(), model.Mesh, bones, material, Everywhere);
        }

        static Role RoleOf(string part, string species)
        {
            if (part == CreatureModel.Shadow) return Role.Shadow;
            if (part == "pupils") return Role.Pupils;
            if (part == "tail") return Role.Tail;
            if (part == "top") return Role.Top;
            if (part.StartsWith("eye")) return Role.Eye;
            if (part.StartsWith("arm")) return Role.Arm;
            if (part.StartsWith("ear")) return Role.Ear;
            if (part.StartsWith("stalk")) return Role.Stalk;
            if (part.StartsWith("wing")) return species == "ladybug" ? Role.WingCase : Role.Wing;
            return Role.Still;
        }

        public void Show(CreatureMotion motion)
        {
            float t = motion.Time, joy = motion.Joy, wide = 1 / Mathf.Sqrt(motion.Stretch);
            body.localPosition = new Vector3(0, motion.Up, 0);
            body.localRotation = Quaternion.Euler(0, motion.Turn, 0) * Quaternion.Euler(0, 0, motion.Lean);
            body.localScale = new Vector3(wide, motion.Stretch, wide);

            // A blink of a tenth of a second about every three seconds.
            float blink = t * 0.31f % 1;
            float lid = blink > 0.965f && joy < 0.1f ? Mathf.Max(0.08f, Mathf.Abs((blink - 0.9825f) / 0.0175f)) : 1;
            for (int i = 1; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                float side = sides[i];
                switch (roles[i])
                {
                    case Role.Eye:
                        bone.localScale = new Vector3(1, lid, 1);
                        break;
                    case Role.Pupils:
                        bone.localScale = new Vector3(1, lid, 1);
                        bone.localPosition = pupilsAt + new Vector3(0.0022f * Mathf.Sin(t * 0.9f) * Mathf.Sin(t * 0.37f), 0.0012f * Mathf.Sin(t * 0.53f), 0);
                        break;
                    case Role.Arm:
                        bone.localRotation = Turned(z: side * (0.02f + 0.05f * Mathf.Sin(t * 2.4f + 1) + joy * 2.1f))
                            * Turned(x: -side * 0.14f * Mathf.Sin(t * 1.2f));
                        break;
                    case Role.Wing:
                        bone.localRotation = Turned(y: side * (-0.05f + 0.28f * Mathf.Sin(t * (joy > 0.05f ? 26 : 3.4f))));
                        break;
                    case Role.WingCase:
                        bone.localRotation = Turned(z: side * joy * 0.75f) * Turned(y: -side * joy * (0.35f + 0.12f * Mathf.Sin(t * 40)));
                        break;
                    case Role.Ear:
                        bone.localRotation = Turned(z: side * (0.07f * Mathf.Sin(t * 2.4f - 0.6f) + (joy + motion.Peek) * 0.5f));
                        break;
                    case Role.Stalk:
                        bone.localRotation = Turned(z: -0.09f * Mathf.Sin(t * 2.1f - side * 1.3f)) * Turned(x: 0.07f * Mathf.Sin(t * 1.7f - side));
                        break;
                    case Role.Tail:
                        bone.localRotation = Turned(y: -0.2f * Mathf.Sin(t * 2.1f)) * Turned(x: 0.04f * Mathf.Sin(t * 1.6f));
                        break;
                    case Role.Top:
                        bone.localRotation = Turned(z: 0.2f * joy * Mathf.Sin(t * 20) - 0.1f * Mathf.Sin(t * 2.4f - 0.8f)) * Turned(x: 0.06f * Mathf.Sin(t * 1.7f));
                        break;
                    case Role.Shadow:
                        bone.localScale = HasShadow ? Vector3.one / (1 + 2 * motion.Up) : Vector3.zero;
                        break;
                }
            }
        }

        static Quaternion Turned(float x = 0, float y = 0, float z = 0) => Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
    }

    static class SoftRenderer
    {
        public static void SetUp(SkinnedMeshRenderer renderer, Mesh mesh, Transform[] bones, Material material, Bounds bounds)
        {
            renderer.sharedMesh = mesh;
            renderer.bones = bones;
            renderer.sharedMaterial = material;
            renderer.quality = SkinQuality.Bone1;
            renderer.localBounds = bounds;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
