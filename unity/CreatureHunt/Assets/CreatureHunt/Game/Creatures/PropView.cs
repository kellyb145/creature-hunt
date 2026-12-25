using System;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// A bush or log in front of a creature, or a box around it. When the creature is found it goes down on the spot, and
    /// nothing of it falls outward. It is measured from the creature's place, as is everything here.
    /// </summary>
    public sealed class PropView
    {
        // The parts that move: the shadow stays, the prop goes down, and a box has a lid.
        const int Still = 0, Whole = 1, Lid = 2;
        const float InFront = 0.18f;
        const float FlatHeight = 0.1f;
        const float BoxWidth = 0.46f, BoxDepth = 0.4f, BoxHeight = 0.335f;
        static readonly Vector3 LidHinge = new Vector3(0, BoxHeight, -BoxDepth / 2);
        static readonly Vector3[] Pivots = { Vector3.zero, new Vector3(0, 0, InFront), LidHinge };
        static readonly Vector3[] BoxPivots = { Vector3.zero, Vector3.zero, LidHinge };
        static readonly Bounds Everywhere = new Bounds(new Vector3(0, 0.3f, 0), new Vector3(1, 0.9f, 1));

        readonly bool isBox;
        readonly Transform whole;
        readonly Transform lid;

        public GameObject Root { get; }
        public Bounds Bounds { get; }

        public PropView(PropKind kind, Mesh mesh, Material material)
        {
            isBox = kind == PropKind.Box;
            Vector3[] pivots = PivotsOf(kind);
            Root = new GameObject(kind.ToString(), typeof(SkinnedMeshRenderer));
            whole = Bone("whole", pivots[Whole]);
            lid = Bone("lid", pivots[Lid]);
            Bounds = mesh.bounds;
            SoftRenderer.SetUp(Root.GetComponent<SkinnedMeshRenderer>(), mesh, new[] { Root.transform, whole, lid }, material, Everywhere);
        }

        Transform Bone(string name, Vector3 at)
        {
            Transform bone = new GameObject(name).transform;
            bone.SetParent(Root.transform, false);
            bone.localPosition = at;
            return bone;
        }

        static Vector3[] PivotsOf(PropKind kind) => kind == PropKind.Box ? BoxPivots : Pivots;

        /// <summary>Shows it from standing (0) to down on the floor (1), moving along with its creature.</summary>
        public void Show(float open, CreatureMotion motion)
        {
            // Its creature stretches and leans much more; this only gives it away a little.
            float wiggle = motion.Move == Move.TooFar ? motion.Lean : motion.Peek * 2 * Mathf.Sin(motion.Time * 14);
            float down = Mathf.SmoothStep(0, 1, isBox ? open * 1.5f - 0.5f : open);
            whole.localRotation = Quaternion.Euler(0, 0, wiggle * (1 - down) * 0.5f);
            whole.localScale = new Vector3(1, Mathf.Lerp(1, FlatHeight, down), 1);
            if (!isBox)
                return;
            float away = Mathf.Clamp01(open * 2);
            lid.localRotation = whole.localRotation * Quaternion.Euler(-28 * motion.Peek, 0, 0);
            lid.localPosition = LidHinge + new Vector3(0, 0.15f * away, BoxDepth / 2 * away);
            lid.localScale = Vector3.one * (1 - away);
        }

        public static Mesh MakeMesh(PropKind kind)
        {
            var shape = new SoftMesh();
            switch (kind)
            {
                case PropKind.Bush:
                    shape.AddShadow(new Vector3(0, 0, 0.1f), 0.24f, 0.24f);
                    AddBush(shape);
                    break;
                case PropKind.Log:
                    shape.AddShadow(new Vector3(0, 0, 0.1f), 0.24f, 0.24f);
                    AddLog(shape);
                    break;
                case PropKind.Box:
                    shape.AddShadow(Vector3.zero, 0.31f, 0.28f);
                    AddBox(shape);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
            return shape.ToMovingMesh(kind.ToString(), PivotsOf(kind));
        }

        static void AddBush(SoftMesh shape)
        {
            var low = new Color32(38, 110, 52, 255);
            var high = new Color32(120, 200, 80, 255);
            shape.Bone = Whole;
            shape.Gloss = 0.2f;
            shape.AddBall(new Vector3(-0.115f, 0.08f, InFront), new Vector3(0.09f, 0.09f, 0.065f), low, high, 0.08f);
            shape.AddBall(new Vector3(0.115f, 0.085f, InFront - 0.005f), new Vector3(0.09f, 0.095f, 0.065f), low, high, 0.08f);
            shape.AddBall(new Vector3(0, 0.1f, InFront + 0.015f), new Vector3(0.105f, 0.105f, 0.075f), low, high, 0.08f);
            shape.AddBall(new Vector3(0.015f, 0.17f, InFront - 0.01f), new Vector3(0.105f, 0.073f, 0.06f), low, high, 0.08f);
            var berry = new Color32(235, 60, 80, 255);
            shape.Gloss = 0.7f;
            foreach ((float x, float y, float z) in new[] { (-0.13f, 0.11f, 0.058f), (-0.035f, 0.09f, 0.088f), (0.05f, 0.14f, 0.078f), (0.13f, 0.095f, 0.057f), (0.0f, 0.2f, 0.044f) })
                shape.AddBall(new Vector3(x, y, InFront + z), Vector3.one * 0.013f, berry, berry, isSimple: true);
        }

        static void AddLog(SoftMesh shape)
        {
            const float radius = 0.108f;
            var low = new Color32(92, 58, 36, 255);
            var high = new Color32(176, 122, 78, 255);
            var wood = new Color32(238, 205, 150, 255);
            var ring = new Color32(196, 146, 92, 255);
            shape.Bone = Whole;
            shape.Gloss = 0.15f;
            // It lies a little askew, so that the rings at one end can be seen.
            Vector3 AtEnd(float x) => new Vector3(x, radius, InFront - x * 0.15f);
            shape.AddBar(AtEnd(-0.2f), AtEnd(0.2f), radius, 14, low, high, wood);
            foreach (float side in new[] { -1f, 1f })
            {
                shape.AddBar(AtEnd(side * 0.17f), AtEnd(side * 0.202f), radius * 0.62f, 10, ring, ring, ring);
                shape.AddBar(AtEnd(side * 0.17f), AtEnd(side * 0.204f), radius * 0.42f, 10, wood, wood, wood);
            }
            // Lines in the bark on the side that is seen first.
            foreach ((float x, float length, float angle) in new[] { (-0.1f, 0.13f, 8f), (0.09f, 0.16f, 2f), (-0.02f, 0.18f, -22f), (0.12f, 0.1f, -38f), (0.05f, 0.14f, 28f) })
            {
                Vector3 way = Quaternion.Euler(-angle, 0, 0) * Vector3.forward;
                shape.AddBox(AtEnd(x) + way * radius * 0.985f, new Vector3(length, 0.007f, 0.006f), 0, low, Quaternion.Euler(-angle, 8.5f, 0));
            }
            // A stump of a branch, moss and two mushrooms.
            shape.AddBar(new Vector3(-0.07f, radius, InFront), new Vector3(-0.095f, radius + 0.11f, InFront + 0.085f), 0.026f, 8, low, high, wood);
            var moss = new Color32(110, 170, 70, 255);
            shape.AddBall(new Vector3(0.08f, 0.2f, InFront), new Vector3(0.075f, 0.022f, 0.045f), moss, new Color32(150, 205, 95, 255), 0.05f);
            var stem = new Color32(250, 240, 220, 255);
            var cap = new Color32(230, 70, 60, 255);
            shape.Gloss = 0.4f;
            foreach ((float x, float size) in new[] { (0.06f, 1f), (0.11f, 0.7f) })
            {
                shape.AddBar(new Vector3(x, 0.205f, InFront + 0.01f), new Vector3(x, 0.205f + 0.035f * size, InFront + 0.01f), 0.008f * size, 6, stem, stem, stem);
                shape.AddBall(new Vector3(x, 0.21f + 0.035f * size, InFront + 0.01f), new Vector3(0.024f, 0.016f, 0.024f) * size, cap, cap, isSimple: true);
            }
        }

        // A present, big enough for the widest creature to flap its wings in.
        static void AddBox(SoftMesh shape)
        {
            const float thick = 0.012f, ribbon = 0.05f, lidHeight = 0.045f, over = 0.012f;
            var paper = new Color32(70, 150, 225, 255);
            var inside = new Color32(50, 115, 180, 255);
            var band = new Color32(255, 205, 60, 255);
            float x = BoxWidth / 2, z = BoxDepth / 2, middle = BoxHeight / 2;
            shape.Bone = Whole;
            shape.Gloss = 0.35f;
            shape.AddBox(new Vector3(0, 0.006f, 0), new Vector3(BoxWidth - 0.01f, 0.008f, BoxDepth - 0.01f), 0, inside);
            foreach (float side in new[] { -1f, 1f })
            {
                shape.AddBox(new Vector3(side * (x - thick / 2), middle, 0), new Vector3(thick, BoxHeight, BoxDepth), 0.004f, paper);
                shape.AddBox(new Vector3(0, middle, side * (z - thick / 2)), new Vector3(BoxWidth, BoxHeight, thick), 0.004f, paper);
                shape.AddBox(new Vector3(side * x, middle, 0), new Vector3(0.006f, BoxHeight, ribbon), 0, band);
                shape.AddBox(new Vector3(0, middle, side * z), new Vector3(ribbon, BoxHeight, 0.006f), 0, band);
            }
            shape.Bone = Lid;
            float lidMiddle = BoxHeight + lidHeight / 2 - 0.03f, top = lidMiddle + lidHeight / 2;
            shape.AddBox(new Vector3(0, lidMiddle, 0), new Vector3(BoxWidth + 2 * over, lidHeight, BoxDepth + 2 * over), 0.008f, paper);
            shape.AddBox(new Vector3(0, lidMiddle + 0.002f, 0), new Vector3(ribbon, lidHeight + 0.002f, BoxDepth + 2 * over + 0.006f), 0, band);
            shape.AddBox(new Vector3(0, lidMiddle + 0.002f, 0), new Vector3(BoxWidth + 2 * over + 0.006f, lidHeight + 0.002f, ribbon), 0, band);
            foreach (float side in new[] { -1f, 1f })
                shape.AddBox(new Vector3(side * 0.04f, top + 0.022f, 0), new Vector3(0.075f, 0.035f, 0.045f), 0.014f, band, Quaternion.Euler(0, 0, side * 28));
            shape.AddBall(new Vector3(0, top + 0.012f, 0), new Vector3(0.022f, 0.02f, 0.026f), band, band, isSimple: true);
        }
    }
}
