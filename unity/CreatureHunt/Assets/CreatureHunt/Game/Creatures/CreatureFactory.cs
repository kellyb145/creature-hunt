using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Makes bodies and props. Every one of a kind shares one mesh, and all share one material. A species without a finished
    /// model gets its stand-in.
    /// </summary>
    public sealed class CreatureFactory : IDisposable
    {
        readonly Dictionary<string, CreatureModel> models;
        readonly Dictionary<PropKind, Mesh> props = new Dictionary<PropKind, Mesh>();
        readonly Dictionary<string, Mesh> standIns = new Dictionary<string, Mesh>();

        public Material Material { get; }

        public CreatureFactory(IEnumerable<CreatureModel> models, Material material)
        {
            this.models = models.ToDictionary(model => model.Species);
            Material = material;
            foreach (PropKind kind in new[] { PropKind.Bush, PropKind.Log, PropKind.Box })
                props[kind] = PropView.MakeMesh(kind);
        }

        public ICreatureBody Make(string species)
        {
            if (models.TryGetValue(species, out CreatureModel model))
                return new ModelBody(model, Material);
            if (!standIns.TryGetValue(species, out Mesh mesh))
                standIns[species] = mesh = PlaceholderCreature.MakeMesh(species);
            return new StandInBody(species, mesh, Material);
        }

        /// <summary>The prop of this kind, or null for none.</summary>
        public PropView MakeProp(PropKind kind) => kind == PropKind.None ? null : new PropView(kind, props[kind], Material);

        public void Dispose()
        {
            foreach (Mesh mesh in props.Values.Concat(standIns.Values))
                Clear.Away(mesh);
            props.Clear();
            standIns.Clear();
        }
    }
}
