using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Editor;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class HintViewTests
    {
        readonly List<Object> made = new List<Object>();
        Material material;

        [SetUp]
        public void Begin() => material = AssetDatabase.LoadAssetAtPath<Material>("Assets/CreatureHunt/Generated/SoftMaterial.mat")
            ?? Keep(new Material(Shader.Find("CreatureHunt/Soft")));

        [TearDown]
        public void End()
        {
            foreach (Object thing in made)
                Object.DestroyImmediate(thing);
            made.Clear();
        }

        T Keep<T>(T thing) where T : Object
        {
            made.Add(thing);
            return thing;
        }

        Camera Room() => Keep(new GameObject("Room camera")).AddComponent<Camera>();

        [Test]
        public void The_arrow_is_not_in_the_room_and_turns_to_where_it_should_point()
        {
            Camera room = Room();
            Stage stage = Stage.Make(room);
            Keep(stage.gameObject);
            using var arrow = new ArrowView(stage, material);
            Assert.AreEqual(0, room.cullingMask & 1 << Stage.Layer);
            Assert.IsTrue(stage.GetComponentsInChildren<Renderer>(true).All(part => part.gameObject.layer == Stage.Layer));

            arrow.Tick(false, 0, 0.1f);
            Assert.IsFalse(arrow.IsVisible);
            arrow.Tick(true, 170, 0.1f);
            Assert.AreEqual(170, arrow.Degrees, 1, "right from the start");
            for (int i = 0; i < 60; i++)
                arrow.Tick(true, -170, 1 / 30f);
            Assert.AreEqual(-170, arrow.Degrees, 1);
            for (int i = 0; i < 30; i++)
                arrow.Tick(false, 0, 1 / 30f);
            Assert.IsFalse(arrow.IsVisible);
        }

        [Test]
        public void The_ring_lies_on_the_floor_round_the_creature()
        {
            GameObject room = Keep(new GameObject("Room"));
            using var ring = new TargetRing(room.transform, material);
            ring.Tick(null, 0.1f);
            Assert.IsFalse(ring.IsVisible);
            for (int i = 0; i < 30; i++)
                ring.Tick(new Vector3(1, 0, 2), 1 / 30f);
            Assert.IsTrue(ring.IsVisible);
            Bounds bounds = room.GetComponentInChildren<Renderer>().bounds;
            Assert.AreEqual(1, bounds.center.x, 0.01f);
            Assert.AreEqual(2, bounds.center.z, 0.01f);
            Assert.That(bounds.size.x, Is.InRange(0.8f, 1), "round the creature and its prop");
            Assert.Greater(bounds.max.y, 0.03f);

            ring.Tick(null, 1 / 30f);
            Assert.IsTrue(ring.IsVisible, "it fades while the hunt goes on");
            ring.HideAtOnce();
            ring.Tick(null, 1 / 30f);
            Assert.IsFalse(ring.IsVisible);
            Assert.IsFalse(room.GetComponentInChildren<Renderer>(true).gameObject.activeInHierarchy);
        }

        [Test]
        public void Footprints_come_one_after_another_and_none_is_made_anew()
        {
            GameObject room = Keep(new GameObject("Room"));
            using var trail = new FootprintTrail(room.transform, material);
            Transform[] before = room.GetComponentsInChildren<Transform>(true);
            var hints = new Hints(1, new[] { new Vec3(0, 0, 1), new Vec3(0, 0, 2), new Vec3(1, 0, 2) }, false, false, 0, false, 0);
            trail.Tick(hints, new Vec3(0, 1, 0), 0);
            Assert.AreEqual(0, trail.Visible);
            trail.Tick(hints, new Vec3(0, 1, 0), 0.1f);
            Assert.AreEqual(1, trail.Visible);
            for (int i = 0; i < 30; i++)
                trail.Tick(hints, new Vec3(0, 1, 0), 1 / 30f);
            Assert.AreEqual(3, trail.Visible);
            Transform last = room.transform.Find("Footprints").GetChild(2);
            Assert.AreEqual(90, Quaternion.Angle(Quaternion.identity, last.localRotation), 11, "it walks to the right there");
            Assert.That(last.position.y, Is.InRange(0.001f, 0.01f));

            trail.Tick(default, new Vec3(0, 1, 0), 0.1f);
            Assert.AreEqual(0, trail.Visible);
            CollectionAssert.AreEqual(before, room.GetComponentsInChildren<Transform>(true));
        }

        [Test]
        public void A_found_creature_ends_its_spin_facing_the_child([Values(0, 100, 179, -179, -90)] float childAt, [Values(0, 60, -200)] float childWalks,
            [Values] bool trick)
        {
            using var factory = new CreatureFactory(CreatureImporter.LoadAll(), material);
            CreatureView view = CreatureView.Make(Keep(new GameObject("Room")).transform, factory);
            view.enabled = false;
            // Hidden facing any way, and scaled as on Hard.
            view.Show(new HiddenCreature(3, "bat", new PoseData(new Vec3(1, 0, 2), 0, 0.38268343f, 0, 0.92387953f), Band.Open, PropKind.None, false, 0.7f));
            Vector3 Child(float part) => new Vector3(1, 1, 2) + Quaternion.Euler(0, childAt + childWalks * part, 0) * Vector3.forward * 1.2f;

            view.TellChildAt(Child(0));
            view.PlayFound();
            float turnedMost = 0;
            Quaternion last = view.BodyRoot.transform.GetChild(0).rotation;
            for (int frame = 1; frame <= 60; frame++)
            {
                view.TellChildAt(Child(Mathf.Min(1, frame / 37f)));
                view.Tick(1 / 30f);
                Quaternion now = view.BodyRoot.transform.GetChild(0).rotation;
                turnedMost = Mathf.Max(turnedMost, Quaternion.Angle(last, now));
                last = now;
            }
            if (trick)
            {
                view.PlayTrick();
                for (int frame = 0; frame < 60; frame++)
                    view.Tick(1 / 30f);
            }
            Vector3 face = view.BodyRoot.transform.GetChild(0).forward, toChild = Child(1) - new Vector3(1, 1, 2);
            Assert.Less(Vector2.Angle(new Vector2(face.x, face.z), new Vector2(toChild.x, toChild.z)), 8);
            Assert.Less(turnedMost, 100, "it does not snap round");
        }
    }
}
