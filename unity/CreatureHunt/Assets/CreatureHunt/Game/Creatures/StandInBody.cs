using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>A stand-in animal, which hops and turns as one piece.</summary>
    public sealed class StandInBody : ICreatureBody
    {
        readonly Transform body;

        public GameObject Root { get; }
        public Bounds Bounds { get; }
        public bool HasShadow { set { } }

        public StandInBody(string species, Mesh mesh, Material material)
        {
            Root = new GameObject(species);
            Bounds = mesh.bounds;
            var piece = new GameObject("body", typeof(MeshFilter), typeof(MeshRenderer));
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            body = piece.transform;
            body.SetParent(Root.transform, false);
        }

        public void Show(CreatureMotion motion)
        {
            float wide = 1 / Mathf.Sqrt(motion.Stretch);
            body.localPosition = new Vector3(0, motion.Up, 0);
            body.localRotation = Quaternion.Euler(0, motion.Turn, 0) * Quaternion.Euler(0, 0, motion.Lean);
            body.localScale = new Vector3(wide, motion.Stretch, wide);
        }
    }
}
