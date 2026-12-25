using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// One finished creature: a single mesh, and the parts of it that move by themselves. CreatureImporter makes it from a
    /// .creature file while the app is built. It faces +Z, stands on its origin and is 0.30 m tall.
    /// </summary>
    public sealed class CreatureModel : ScriptableObject
    {
        /// <summary>The mesh's bone with the same number moves this part.</summary>
        [Serializable]
        public struct Part
        {
            public string name;

            /// <summary>The number of the part it hangs on. The first part is the body, which hangs on nothing.</summary>
            public int parent;

            /// <summary>The point it turns about, measured from the creature's origin.</summary>
            public Vector3 pivot;
        }

        /// <summary>The last part: a soft dark spot on the floor, which does not hop along.</summary>
        public const string Shadow = "shadow";

        [SerializeField] string species;
        [SerializeField] Mesh mesh;
        [SerializeField] Part[] parts;
        [SerializeField] Bounds bounds;

        public string Species => species;
        public Mesh Mesh => mesh;
        public IReadOnlyList<Part> Parts => parts;

        /// <summary>The size of the creature at rest, without its shadow.</summary>
        public Bounds Bounds => bounds;

        public static CreatureModel Make(string species, Mesh mesh, Part[] parts, Bounds bounds)
        {
            CreatureModel model = CreateInstance<CreatureModel>();
            model.name = model.species = species;
            model.mesh = mesh;
            model.parts = parts;
            model.bounds = bounds;
            return model;
        }
    }
}
