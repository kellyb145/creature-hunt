using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace CreatureHunt.Tests
{
    /// <summary>The creatures and props as they are drawn: their size, their moves, and how much a prop hides.</summary>
    public class CreatureLookTests
    {
        const float Frame = 1f / 30;

        // The same numbers as in RoomForBodiesTests, which keeps this much room free round every place.
        const float BodyRoom = 0.25f, PropRoom = 0.40f;

        static readonly IReadOnlyList<string> Hunted = Species.InHunt;
        static readonly PropKind[] Props = { PropKind.Bush, PropKind.Log, PropKind.Box };

        GameObject space;
        Material material;
        CreatureFactory factory;

        [SetUp]
        public void Begin()
        {
            space = new GameObject("Space");
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/CreatureHunt/Generated/SoftMaterial.mat");
            factory = new CreatureFactory(CreatureImporter.LoadAll(), material);
        }

        [TearDown]
        public void Clean()
        {
            foreach (CreatureView view in space.GetComponentsInChildren<CreatureView>())
                view.Remove();
            Object.DestroyImmediate(space);
            factory.Dispose();
        }

        CreatureView Show(string species, PropKind prop = PropKind.None, int id = 1, float scale = 1)
        {
            CreatureView view = CreatureView.Make(space.transform, factory);
            view.Show(new HiddenCreature(id, species, new PoseData(new Vec3(0, 0, 0), 0, 0, 0, 1), Band.Open, prop, prop == PropKind.Box, scale));
            return view;
        }

        static CreatureModel Model(string species) => AssetDatabase.LoadAssetAtPath<CreatureModel>($"{CreatureImporter.Folder}/{species}.creature");

        static int BoneOf(CreatureModel model, string part) => model.Parts.ToList().FindIndex(p => p.name == part);

        static IEnumerable<Vector3> PointsOf(CreatureModel model, string part)
        {
            BoneWeight[] weights = model.Mesh.boneWeights;
            int bone = BoneOf(model, part);
            return model.Mesh.vertices.Where((_, i) => weights[i].boneIndex0 == bone);
        }

        /// <summary>Three corners for each triangle as it is drawn now, in the room. Soft shadows are left out.</summary>
        static List<Vector3> Drawn(GameObject root)
        {
            var corners = new List<Vector3>();
            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = renderer.sharedMesh;
                Matrix4x4[] rest = mesh.bindposes;
                Matrix4x4[] bones = renderer.bones.Select((bone, i) => bone.localToWorldMatrix * rest[i]).ToArray();
                Vector3[] vertices = mesh.vertices;
                BoneWeight[] weights = mesh.boneWeights;
                Color32[] colors = mesh.colors32;
                int[] triangles = mesh.triangles;
                Vector3[] moved = vertices.Select((vertex, i) => bones[weights[i].boneIndex0].MultiplyPoint3x4(vertex)).ToArray();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = moved[triangles[i]], b = moved[triangles[i + 1]], c = moved[triangles[i + 2]];
                    // What was made as small as a point is not drawn.
                    if (colors[triangles[i]].a > 0 && a != b)
                        corners.AddRange(new[] { a, b, c });
                }
            }
            return corners;
        }

        static float Reach(IEnumerable<Vector3> points) => points.Max(point => new Vector2(point.x, point.z).magnitude);

        // How much of the creature a prop hides from someone who looks from this place, by painting both into small pictures.
        static float Hidden(CreatureView view, Vector3 eye)
        {
            const int size = 200;
            const float width = 0.6f;
            var creature = new float[size * size];
            var prop = new float[size * size];
            Vector3 target = new Vector3(0, 0.17f, 0.05f), ahead = (target - eye).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized, up = Vector3.Cross(ahead, right);
            float distance = (target - eye).magnitude;
            Vector3 OnPicture(Vector3 point)
            {
                Vector3 from = point - eye;
                float deep = Vector3.Dot(from, ahead), scale = distance / deep / width * size;
                return new Vector3(size / 2 + Vector3.Dot(from, right) * scale, size / 2 + Vector3.Dot(from, up) * scale, 1 / deep);
            }
            void Paint(List<Vector3> corners, float[] picture)
            {
                for (int i = 0; i < corners.Count; i += 3)
                {
                    Vector3 a = OnPicture(corners[i]), b = OnPicture(corners[i + 1]), c = OnPicture(corners[i + 2]);
                    float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (Mathf.Abs(area) < 1e-6f)
                        continue;
                    int fromX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), toX = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                    int fromY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), toY = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                    for (int y = fromY; y <= toY; y++)
                        for (int x = fromX; x <= toX; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float u = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area;
                            float v = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area;
                            float w = 1 - u - v;
                            if (u >= 0 && v >= 0 && w >= 0)
                                picture[y * size + x] = Mathf.Max(picture[y * size + x], u * a.z + v * b.z + w * c.z);
                        }
                }
            }
            Paint(Drawn(view.BodyRoot), creature);
            Paint(Drawn(view.Prop.Root), prop);
            int seen = 0, hidden = 0;
            for (int i = 0; i < creature.Length; i++)
            {
                if (creature[i] == 0)
                    continue;
                seen++;
                hidden += prop[i] > creature[i] ? 1 : 0;
            }
            Assert.Greater(seen, 1000);
            return (float)hidden / seen;
        }

        [Serializable]
        sealed class FileTotals
        {
            public int triangles;
        }

        [TestCaseSource(nameof(Hunted))]
        public void Is_one_mesh_that_stands_on_its_origin_30_cm_tall(string species)
        {
            CreatureModel model = Model(species);
            Color32[] colors = model.Mesh.colors32;
            int[] triangles = model.Mesh.triangles;
            int shadow = Enumerable.Range(0, triangles.Length / 3).Count(i => colors[triangles[3 * i]].a == 0);
            string file = File.ReadAllText($"{CreatureImporter.Folder}/{species}.creature");

            Assert.AreEqual(0f, model.Bounds.min.y, 0.001f);
            Assert.AreEqual(0.30f, model.Bounds.max.y, 0.02f);
            Assert.AreEqual(1, model.Mesh.subMeshCount);
            Assert.LessOrEqual(triangles.Length / 3 - shadow, 3000);
            Assert.AreEqual(JsonUtility.FromJson<FileTotals>(file).triangles, triangles.Length / 3 - shadow, "some of it was lost");
            Assert.AreEqual(36, shadow);
            Assert.AreEqual(UnityEngine.Rendering.IndexFormat.UInt16, model.Mesh.indexFormat);
            Assert.AreEqual(model.Parts.Count, model.Mesh.bindposes.Length);
        }

        [TestCaseSource(nameof(Hunted))]
        public void Faces_forward_with_its_left_arm_on_its_left(string species)
        {
            CreatureModel model = Model(species);
            string eyes = species == "jelly" ? "eyeM" : "eyes", left = species == "jelly" ? "stalkL" : "armL";

            Assert.Greater(PointsOf(model, eyes).Average(point => point.z), 0.02f);
            // Seen from behind, looking the way it looks, its left is at the lower X.
            Assert.Less(PointsOf(model, left).Average(point => point.x), -0.03f);
        }

        [TestCaseSource(nameof(Hunted))]
        public void Is_not_inside_out(string species)
        {
            Mesh mesh = Model(species).Mesh;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            int[] t = mesh.triangles;
            int wrong = 0;
            float volume = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], face = Vector3.Cross(b - a, c - a);
                volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6;
                if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0 && face.magnitude > 2e-8f)
                    wrong++;
            }

            Assert.AreEqual(0, wrong);
            Assert.Greater(volume, 0.001f);
        }

        [Test]
        public void How_shiny_each_part_is_goes_along_in_the_color()
        {
            float GlossOf(string species, string part)
            {
                CreatureModel model = Model(species);
                BoneWeight[] weights = model.Mesh.boneWeights;
                int bone = BoneOf(model, part);
                return model.Mesh.colors32.Where((_, i) => weights[i].boneIndex0 == bone).Average(color => color.a / 255f);
            }

            Assert.AreEqual(0.28f, GlossOf("sprout", "body"), 0.01f);
            Assert.AreEqual(1f, GlossOf("sprout", "eyes"), 0.01f);
            Assert.AreEqual(0.9f, GlossOf("jelly", "body"), 0.01f);
            // The unicorn's horn never moves, so it is part of the body, but it is still shinier.
            CollectionAssert.Contains(Model("unicorn").Mesh.colors32.Select(color => color.a).ToArray(), (byte)153);
            Assert.AreEqual(-1, BoneOf(Model("unicorn"), "horn"));
        }

        [Test]
        public void No_two_creatures_have_the_same_colors_and_shape()
        {
            var seen = new HashSet<string>();
            foreach (string species in Hunted)
            {
                Mesh mesh = Model(species).Mesh;
                Vector3 color = Vector3.zero;
                foreach (Color32 c in mesh.colors32)
                    color += new Vector3(c.r, c.g, c.b) / mesh.vertexCount;
                Assert.IsTrue(seen.Add($"{color / 16:F0} {mesh.bounds.size:F2}"), species);
            }
        }

        // The widest thing a creature does decides how much room its place needs.
        [Test]
        public void No_move_takes_any_part_of_a_creature_out_of_its_place([ValueSource(nameof(Hunted))] string species,
            [Values(Move.Idle, Move.Peek, Move.Found, Move.Trick, Move.TooFar, Move.Dance)] Move move)
        {
            float widest = 0, lowest = 0, highest = 0;
            // Four creatures with their own beginnings, as each breathes and sways at its own time.
            for (int number = 1; number <= 4; number++)
            {
                var body = new ModelBody(Model(species), material);
                try
                {
                    var motion = new CreatureMotion(number);
                    motion.Tick(number * 0.77f);
                    motion.Play(move);
                    Transform moving = body.Root.GetComponentInChildren<SkinnedMeshRenderer>().transform;
                    for (float t = 0; t < 2; t += 0.04f)
                    {
                        motion.Tick(0.04f);
                        body.Show(motion);
                        Assert.AreEqual(new Vector3(0, moving.localPosition.y, 0), moving.localPosition, "it only goes up and down");
                        Assert.AreEqual(Vector3.zero, body.Root.transform.localPosition);
                        List<Vector3> points = Drawn(body.Root);
                        widest = Mathf.Max(widest, Reach(points));
                        lowest = Mathf.Min(lowest, points.Min(point => point.y));
                        highest = Mathf.Max(highest, points.Max(point => point.y));
                    }
                }
                finally
                {
                    Object.DestroyImmediate(body.Root);
                }
            }
            TestContext.Out.WriteLine($"{species} {move}: widest {widest:F3}, lowest {lowest:F3}, highest {highest:F3}");

            Assert.LessOrEqual(widest, BodyRoom);
            Assert.GreaterOrEqual(lowest, -0.025f);
            if (move == Move.Found)
                Assert.Greater(highest, 0.55f, "a find should look like a reward");
        }

        [TestCaseSource(nameof(Props))]
        public void A_prop_is_light_and_stays_in_its_place_while_it_goes_down(PropKind prop)
        {
            CreatureView view = Show("bat", prop);
            Assert.LessOrEqual(view.Prop.Root.GetComponent<SkinnedMeshRenderer>().sharedMesh.triangles.Length / 3, 500);
            view.Tick(0.1f);
            float before = Drawn(view.Prop.Root).Max(point => point.y);

            void Check()
            {
                List<Vector3> points = Drawn(view.Prop.Root);
                Assert.LessOrEqual(Reach(points), PropRoom);
                Assert.GreaterOrEqual(points.Min(point => point.y), -0.02f);
            }
            for (float t = 0; t < 11; t += 0.1f)
            {
                view.Tick(0.1f);
                Check();
            }
            view.PlayTooFar();
            for (float t = 0; t < 1; t += Frame)
            {
                view.Tick(Frame);
                Check();
            }
            view.PlayFound();
            for (float t = 0; t < 2; t += 0.02f)
            {
                view.Tick(0.02f);
                Check();
            }
            Assert.Less(Drawn(view.Prop.Root).Max(point => point.y), before * 0.3f, "it went down");
        }

        [Test]
        public void A_bush_or_log_hides_about_half_of_every_creature([ValueSource(nameof(Hunted))] string species, [Values(PropKind.Bush, PropKind.Log)] PropKind prop)
        {
            CreatureView view = Show(species, prop);
            view.Tick(0.1f);
            foreach (float away in new[] { 1.5f, 2, 3 })
            {
                float hidden = Hidden(view, new Vector3(0, 1, away));
                TestContext.Out.WriteLine($"{species} behind a {prop} from {away} m: {hidden:P0} hidden");
                // From 2 m a child can tap it. From higher up, near by, one sees more over the prop, and from afar less.
                Assert.That(hidden, away == 2 ? Is.InRange(0.40f, 0.75f) : Is.InRange(0.35f, 0.85f), $"from {away} m");
            }
            view.PlayFound();
            for (float t = 0; t < 2; t += Frame)
                view.Tick(Frame);
            Assert.Less(Hidden(view, new Vector3(0, 1, 2)), 0.05f, "it is in full view after it was found");
        }

        [Test]
        public void A_closed_box_hides_all_of_every_creature_however_it_moves([ValueSource(nameof(Hunted))] string species)
        {
            CreatureView view = Show(species, PropKind.Box);
            for (float t = 0; t < 5.5f; t += 0.25f)
            {
                view.Tick(0.25f);
                foreach (Vector3 eye in new[] { new Vector3(0, 1, 2), new Vector3(1.6f, 1.4f, 1), new Vector3(0, 0.6f, -2) })
                    Assert.AreEqual(0f, 1 - Hidden(view, eye), 0.0005f, $"after {t} s from {eye}");
            }
            // Touched from too far away, it wiggles inside.
            CreatureView touched = Show(species, PropKind.Box);
            view.gameObject.SetActive(false);
            touched.PlayTooFar();
            for (float t = 0; t < 1; t += 0.05f)
            {
                touched.Tick(0.05f);
                foreach (Vector3 eye in new[] { new Vector3(0, 1, 2), new Vector3(1.6f, 1.4f, 1), new Vector3(0, 0.6f, -2) })
                    Assert.AreEqual(0f, 1 - Hidden(touched, eye), 0.0005f, $"wiggling, after {t} s from {eye}");
            }
            touched.gameObject.SetActive(false);
            view.gameObject.SetActive(true);
            // Now and then it lifts the lid a little.
            float most = 0;
            for (float t = 0; t < 6; t += 0.1f)
            {
                view.Tick(0.1f);
                if (view.Move == Move.Peek)
                    most = Mathf.Max(most, 1 - Hidden(view, new Vector3(0, 0.8f, 2)));
            }
            Assert.That(most, Is.InRange(0.01f, 0.5f));
            view.PlayFound();
            for (float t = 0; t < 2; t += Frame)
                view.Tick(Frame);
            Assert.Less(Hidden(view, new Vector3(0, 1, 2)), 0.05f);
        }

        // As in the pictures the creatures were designed by: up and to the left of whoever looks, wherever they stand.
        [Test]
        public void The_light_comes_from_the_upper_left_from_every_side([Values(0, 90, 180, 270)] int turn, [Values(0, 45, 88)] int lookingDown)
        {
            var shape = new SoftMesh();
            shape.AddBall(Vector3.zero, Vector3.one * 0.5f, Color.gray, Color.gray);
            Mesh mesh = shape.ToMesh("ball");
            var ball = new GameObject("ball", typeof(MeshFilter), typeof(MeshRenderer));
            ball.transform.SetParent(space.transform, false);
            ball.GetComponent<MeshFilter>().sharedMesh = mesh;
            ball.GetComponent<MeshRenderer>().sharedMaterial = material;
            Camera camera = new GameObject("camera", typeof(Camera)).WithParent(space).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.transform.rotation = Quaternion.Euler(lookingDown, turn, 0);
            camera.transform.position = -2 * camera.transform.forward;
            var target = new RenderTexture(64, 64, 24);
            var picture = new Texture2D(64, 64, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                float[] light = picture.GetPixels().Select(pixel => pixel.grayscale).ToArray();
                float Of(Func<int, bool> isIn) => light.Where((_, i) => isIn(i)).Sum();

                Assert.Greater(light.Max(), 0.3f, "nothing was drawn");
                Assert.Greater(Of(i => i % 64 < 32), 1.05f * Of(i => i % 64 >= 32), "the left is lighter");
                Assert.Greater(Of(i => i / 64 >= 32), Of(i => i / 64 < 32) * (lookingDown > 45 ? 0.5f : 1.05f), "the top is lighter");
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(picture);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Everything_shares_one_material()
        {
            foreach (string species in Species.All)
                Show(species, Props[species.Length % 3]);
            Renderer[] renderers = space.GetComponentsInChildren<Renderer>(true);

            Assert.GreaterOrEqual(renderers.Length, Species.All.Count * 3);
            Assert.IsTrue(renderers.All(renderer => renderer.sharedMaterials.Single() == material));
        }

        [Test]
        public void A_stand_in_still_has_a_body_of_its_own()
        {
            foreach (string species in Species.All.Except(Hunted))
            {
                ICreatureBody body = factory.Make(species);
                body.Root.transform.SetParent(space.transform, false);
                Assert.AreEqual(0.30f, body.Bounds.max.y, 0.02f, species);
                Assert.IsNotNull(body.Root.GetComponentInChildren<MeshFilter>().sharedMesh, species);
            }
            Assert.Throws<ArgumentException>(() => factory.Make("nobody"));
        }

        [Test]
        public void The_heaviest_round_stays_within_its_limits()
        {
            foreach (string species in Hunted.OrderByDescending(species => Model(species).Mesh.triangles.Length).Take(8))
                Show(species, PropKind.Bush);
            var heaviest = Props.Max(prop => TrianglesOf(factory.MakeProp(prop).Root.WithParent(space)));
            int creatures = space.GetComponentsInChildren<CreatureView>().Sum(view => TrianglesOf(view.BodyRoot));
            int all = creatures + 8 * heaviest + 8 * Sparkles.Count * 4;
            int renderers = space.GetComponentsInChildren<CreatureView>().Sum(view => view.GetComponentsInChildren<Renderer>().Count(renderer => renderer.enabled));
            TestContext.Out.WriteLine($"creatures {creatures}, heaviest prop {heaviest}, with props and all sparkles {all} triangles; {renderers} renderers");

            Assert.LessOrEqual(all, 30000);
            Assert.AreEqual(16, renderers, "one for each creature and one for each prop");
        }

        static int TrianglesOf(GameObject root) => root.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(renderer => renderer.sharedMesh.triangles.Length / 3);

        [Test]
        public void A_find_opens_the_prop_then_hops_and_sparkles_within_a_second_and_a_half([Values(PropKind.None, PropKind.Bush, PropKind.Box)] PropKind prop)
        {
            CreatureView view = Show("pear", prop);
            view.Tick(1);
            view.PlayFound();
            view.PlayFound();
            view.PlayTooFar();
            float started = -1, ended = -1;
            bool sparkled = false;
            for (int frame = 1; frame <= 90; frame++)
            {
                view.Tick(Frame);
                if (started < 0 && view.Move == Move.Found)
                    started = frame * Frame;
                if (started >= 0 && ended < 0 && view.Move == Move.Idle)
                    ended = frame * Frame;
                sparkled |= view.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled);
            }

            Assert.AreEqual(prop == PropKind.None ? Frame : 0.25f, started, 0.05f);
            // HuntGame lets a trick begin 1.5 s after the find.
            Assert.LessOrEqual(ended, 1.5f + 2 * Frame);
            Assert.IsTrue(sparkled);
            Assert.IsFalse(view.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled), "the sparkles are over");
        }

        [Test]
        public void Behind_a_prop_it_peeks_every_6_to_10_seconds_until_it_is_found()
        {
            for (int id = 1; id <= 8; id++)
            {
                CreatureView view = Show("bat", PropKind.Bush, id);
                var began = new List<float> { 0 };
                Move before = Move.Idle;
                for (float t = Frame; t < 60; t += Frame)
                {
                    view.Tick(Frame);
                    if (view.Move == Move.Peek && before != Move.Peek)
                        began.Add(t);
                    before = view.Move;
                }
                Assert.GreaterOrEqual(began.Count, 6);
                for (int i = 1; i < began.Count; i++)
                    Assert.That(began[i] - began[i - 1], Is.InRange(6 - 0.05f, 10 + 0.05f));
                view.PlayFound();
                view.Tick(CreatureView.OpenSeconds + Frame);
                for (float t = 0; t < 15; t += Frame)
                {
                    view.Tick(Frame);
                    Assert.AreNotEqual(Move.Peek, view.Move);
                }
            }
        }

        [Test]
        public void In_the_open_it_never_peeks()
        {
            CreatureView view = Show("bat");
            for (float t = 0; t < 30; t += Frame)
            {
                view.Tick(Frame);
                Assert.AreEqual(Move.Idle, view.Move);
            }
        }

        [Test]
        public void At_the_party_it_ends_its_hop_and_then_dances_and_dances_on_after_a_trick()
        {
            CreatureView view = Show("bat", PropKind.Log);
            view.PlayFound();
            view.PlayDance();
            for (float t = 0; t < 0.4f; t += Frame)
                view.Tick(Frame);
            Assert.AreEqual(Move.Found, view.Move);
            for (float t = 0; t < 1.5f; t += Frame)
                view.Tick(Frame);
            Assert.AreEqual(Move.Dance, view.Move);
            view.PlayTrick();
            view.Tick(Frame);
            Assert.AreEqual(Move.Trick, view.Move);
            for (float t = 0; t < 1.5f; t += Frame)
                view.Tick(Frame);
            Assert.AreEqual(Move.Dance, view.Move);
        }

        [Test]
        public void Nothing_is_made_or_thrown_away_while_it_moves()
        {
            CreatureView view = Show("jelly", PropKind.Box);
            view.Tick(Frame);
            int things = Things();
            void Second()
            {
                for (int i = 0; i < 30; i++)
                    view.Tick(Frame);
            }
            // The first time, C# itself still gets things ready.
            Second();
            view.PlayTooFar();
            Second();
            view.PlayFound();
            Second();

            Assert.That(() =>
            {
                Second();
                view.PlayTrick();
                Second();
                view.PlayDance();
                Second();
            }, Is.Not.AllocatingGCMemory());
            CreatureView other = Show("bat", PropKind.Bush);
            things += Things() - things;
            Assert.That(() =>
            {
                other.PlayTooFar();
                other.PlayFound();
                for (int i = 0; i < 60; i++)
                    other.Tick(Frame);
            }, Is.Not.AllocatingGCMemory());
            Assert.AreEqual(things, Things());
        }

        static int Things() => Resources.FindObjectsOfTypeAll<Mesh>().Length + Resources.FindObjectsOfTypeAll<Transform>().Length
            + Resources.FindObjectsOfTypeAll<Material>().Length;

        [Test]
        public void A_finger_can_touch_the_prop_until_it_has_gone_down()
        {
            CreatureView view = Show("sprout", PropKind.Bush, scale: 0.7f);
            Assert.Greater(view.Bounds.max.z, 0.7f * 0.25f);
            Assert.AreEqual(0.3f * 0.7f, view.Bounds.max.y, 0.02f);
            view.PlayFound();
            Assert.Less(view.Bounds.max.z, 0.7f * 0.1f);
        }
    }

    static class TestObjects
    {
        public static GameObject WithParent(this GameObject thing, GameObject parent)
        {
            thing.transform.SetParent(parent.transform, false);
            return thing;
        }
    }
}
