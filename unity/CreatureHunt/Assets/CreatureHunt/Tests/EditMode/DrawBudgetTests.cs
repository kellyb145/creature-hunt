using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    /// <summary>What an iPad has to draw, on top of the camera's picture, from the scan of a long round to its party.</summary>
    public class DrawBudgetTests
    {
        const int MostTriangles = 30000, MostMaterials = 5;

        DirectorInARoom hunt;
        readonly HashSet<Material> materials = new HashSet<Material>();
        readonly Dictionary<Mesh, int> trianglesOf = new Dictionary<Mesh, int>();
        readonly Dictionary<string, int> biggest = new Dictionary<string, int>();
        readonly HashSet<string> seen = new HashSet<string>();
        HashSet<Renderer> before;
        int most;
        string mostWhat = "";

        [SetUp]
        public void Begin()
        {
            before = new HashSet<Renderer>(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            hunt = new DirectorInARoom();
        }

        [TearDown]
        public void End() => hunt.Dispose();

        [Test]
        public void A_long_round_draws_at_most_30000_triangles_with_5_materials([Values] Level level)
        {
            hunt.Game.SetLevel(level);
            hunt.Game.SetSize(RoundSize.Long);
            hunt.Hunt();
            Assert.AreEqual(RoundSizes.Count(RoundSize.Long), hunt.Game.Round.Creatures.Count);
            Count();
            while (hunt.Game.Phase == GamePhase.Hunting)
            {
                HiddenCreature next = hunt.Game.Round.Creatures.FirstOrDefault(creature => creature.Id == hunt.Game.CurrentHints.TargetId)
                    ?? hunt.Game.Round.Creatures.First(creature => !creature.IsFound);
                // Far away until the arrow and the footprints are there, and then close by until the ring is.
                CountFor(level == Level.Hard ? 125 : 65);
                hunt.LookAt(next);
                CountFor(3);
                int found = hunt.Game.Found;
                if (hunt.Game.Phase == GamePhase.Hunting && !next.IsFound)
                {
                    hunt.Game.Tap(next.Id);
                    // The sparkles.
                    CountFor(1);
                    Assert.Greater(hunt.Game.Found, found, "not found from where it can be seen");
                }
            }
            CountFor(4);
            Assert.IsTrue(hunt.Game.IsDancing);

            Debug.Log($"{level}: at most {most} triangles in one frame ({mostWhat}), {materials.Count} materials");
            foreach (string thing in new[] { "Pointer", "Footprint", "Ring", "Sparkles" })
                CollectionAssert.Contains(seen, thing, "it was never drawn, so it was not counted");
            Assert.LessOrEqual(most, MostTriangles);
            Assert.LessOrEqual(materials.Count, MostMaterials);

            // Another round can hide other creatures, and one of those with the most triangles behind the biggest prop each time.
            int count = RoundSizes.Count(RoundSize.Long);
            int creatures = CreatureImporter.LoadAll().Where(model => Species.InHunt.Contains(model.Species)).Select(model => Triangles(model.Mesh))
                .OrderByDescending(triangles => triangles).Take(count).Sum();
            int props = count * biggest.Where(thing => thing.Key is "Bush" or "Log" or "Box").Select(thing => thing.Value).DefaultIfEmpty(0).Max();
            int worst = creatures + props + biggest["Pointer"] + 5 * biggest["Footprint"] + biggest["Ring"] + biggest["Sparkles"];
            Debug.Log($"{level}: at the very worst {worst} triangles");
            Assert.LessOrEqual(worst, MostTriangles, "with the eight biggest creatures");
        }

        static int Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(part => (int)mesh.GetIndexCount(part) / 3);

        void CountFor(double seconds)
        {
            for (int frame = 1; frame <= seconds * 20; frame++)
            {
                hunt.Frame();
                // Unity does this by itself in the app.
                foreach (CreatureView view in hunt.Director.Views)
                    view.Tick(0.05f);
                if (frame % 5 == 0)
                    Count();
            }
        }

        void Count()
        {
            int triangles = 0;
            Renderer[] drawn = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(renderer => renderer.enabled && !before.Contains(renderer)).ToArray();
            foreach (Renderer renderer in drawn)
            {
                seen.Add(renderer.name);
                materials.UnionWith(renderer.sharedMaterials);
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null)
                    continue;
                if (!trianglesOf.TryGetValue(mesh, out int count))
                    trianglesOf[mesh] = count = Triangles(mesh);
                biggest[renderer.name] = Mathf.Max(count, biggest.TryGetValue(renderer.name, out int largest) ? largest : 0);
                triangles += count;
            }
            if (triangles <= most)
                return;
            most = triangles;
            mostWhat = string.Join(", ", drawn.GroupBy(renderer => renderer.name).Select(group => $"{group.Count()} {group.Key}"));
        }
    }
}
