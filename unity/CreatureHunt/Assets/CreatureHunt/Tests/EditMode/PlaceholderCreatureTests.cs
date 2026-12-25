using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class PlaceholderCreatureTests
    {
        // The nine that are hunted have real models: see CreatureLookTests.
        static readonly IReadOnlyList<string> AllSpecies = Species.All.Except(Species.InHunt).ToArray();

        readonly List<GameObject> made = new List<GameObject>();

        Mesh MeshOf(string species)
        {
            GameObject creature = PlaceholderCreature.Build(species);
            made.Add(creature);
            return creature.GetComponent<MeshFilter>().sharedMesh;
        }

        [TearDown]
        public void Clean()
        {
            foreach (GameObject creature in made)
            {
                Object.DestroyImmediate(creature.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(creature);
            }
            made.Clear();
        }

        [TestCaseSource(nameof(AllSpecies))]
        public void Stands_on_its_origin_30_cm_tall_and_light_to_draw(string species)
        {
            Mesh mesh = MeshOf(species);

            Assert.AreEqual(0f, mesh.bounds.min.y, 0.001f);
            Assert.AreEqual(0.30f, mesh.bounds.max.y, 0.001f);
            Assert.AreEqual(0f, mesh.bounds.center.x, 0.01f);
            Assert.Less(mesh.triangles.Length / 3, 1500);
            Assert.AreEqual(mesh.vertexCount, mesh.colors32.Length);
        }

        [TestCaseSource(nameof(AllSpecies))]
        public void Every_side_faces_outward(string species)
        {
            // Seen from inside out a creature would be invisible. A closed shape with its sides the right way has a volume over 0.
            Mesh mesh = MeshOf(species);
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            float volume = 0;
            for (int i = 0; i < t.Length; i += 3)
                volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6;

            Assert.Greater(volume, 0.0005f);
        }

        [Test]
        public void The_face_is_at_the_front()
        {
            // The eyes are the only black part, and must be on the +Z side.
            foreach (string species in AllSpecies)
            {
                Mesh mesh = MeshOf(species);
                Color32[] colors = mesh.colors32;
                List<Vector3> eyes = mesh.vertices.Where((_, i) => colors[i].r + colors[i].g + colors[i].b < 60).ToList();

                Assert.IsNotEmpty(eyes, species);
                Assert.Greater(eyes.Average(point => point.z), 0.05f, species);
            }
        }

        [Test]
        public void No_two_species_look_the_same()
        {
            var seen = new HashSet<string>();
            foreach (string species in AllSpecies)
            {
                Mesh mesh = MeshOf(species);
                string look = string.Join(",", mesh.colors32.Select(c => $"{c.r}-{c.g}-{c.b}").Distinct().OrderBy(c => c))
                    + mesh.vertexCount + mesh.bounds.size.ToString("F3");
                Assert.IsTrue(seen.Add(look), species);
            }
        }

        [Test]
        public void An_unknown_species_is_an_error()
        {
            Assert.Throws<System.ArgumentException>(() => PlaceholderCreature.Build("dragon"));
        }
    }
}
