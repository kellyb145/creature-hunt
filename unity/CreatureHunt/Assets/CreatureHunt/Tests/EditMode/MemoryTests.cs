using System;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    /// <summary>
    /// New memory has to be cleared away again sometime, and the picture stands still for that moment. So a hunt makes none while
    /// nothing happens, and only a little while the child walks.
    /// </summary>
    public class MemoryTests
    {
        readonly UnityEngine.Profiling.Recorder made = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
        DirectorInARoom hunt;
        Action update;

        [SetUp]
        public void Begin()
        {
            hunt = new DirectorInARoom();
            update = (Action)Delegate.CreateDelegate(typeof(Action), hunt.Director, "Update");
        }

        [TearDown]
        public void End()
        {
            made.CollectFromAllThreads();
            hunt.Dispose();
        }

        // How often something new was made in this time.
        int Made(Action what)
        {
            made.enabled = false;
            made.FilterToCurrentThread();
            made.enabled = true;
            what();
            made.enabled = false;
            return made.sampleBlockCount;
        }

        void Frame()
        {
            hunt.Tick();
            update();
            // Unity does this by itself in the app.
            for (int i = 0; i < hunt.Director.Views.Count; i++)
                hunt.Director.Views[i].Tick(0.05f);
        }

        void HuntOn(Level level)
        {
            hunt.Game.SetLevel(level);
            hunt.Game.SetSize(RoundSize.Long);
            hunt.Hunt();
        }

        [Test]
        public void The_measure_itself_works()
        {
            Assert.AreEqual(0, Made(() => { }));
            Assert.AreEqual(3, Made(() =>
            {
                for (int i = 0; i < 3; i++)
                    GC.KeepAlive(new object());
            }));
        }

        [Test]
        public void A_hunt_in_which_nothing_happens_makes_no_new_memory([Values] bool isClose)
        {
            // On Easy it would find what it looks at.
            HuntOn(Level.Medium);
            if (isClose)
                hunt.LookAt(hunt.Game.Round.Creatures.First(creature => creature.Id == hunt.Game.CurrentHints.TargetId));
            for (int i = 0; i < 70 * 20; i++)
                Frame();
            Assert.AreEqual((!isClose, isClose), (hunt.Director.Arrow.IsVisible, hunt.Director.Ring.IsVisible));
            Assert.Greater(hunt.Director.Footprints.Visible, 0);

            int quiet = 0;
            const int frames = 400;
            for (int i = 0; i < frames; i++)
                quiet += Made(Frame) == 0 ? 1 : 0;
            Debug.Log($"{quiet} of {frames} frames made nothing new");
            // Also those with a beat to hear.
            Assert.AreEqual(frames, quiet);
        }

        [Test]
        public void From_the_start_of_a_hunt_to_the_party_no_picture_or_shape_is_made()
        {
            HuntOn(Level.Medium);
            Frame();
            string Things() => $"{Resources.FindObjectsOfTypeAll<Texture2D>().Length} pictures, {Resources.FindObjectsOfTypeAll<Mesh>().Length} shapes, "
                + $"{Resources.FindObjectsOfTypeAll<Material>().Length} materials";
            string before = Things();
            for (int i = 0; i < 65 * 20; i++)
                Frame();
            while (hunt.Game.Phase == GamePhase.Hunting)
            {
                HiddenCreature next = hunt.Game.Round.Creatures.First(creature => !creature.IsFound);
                hunt.LookAt(next);
                hunt.Game.Tap(next.Id);
                Frame();
                Assert.AreEqual(before, Things(), $"after {hunt.Game.Found} finds");
            }
            for (int i = 0; i < 60; i++)
                Frame();
            Assert.IsTrue(hunt.Game.IsDancing);
            Assert.AreEqual(before, Things(), "at the party");
        }

        [Test]
        public void Walking_makes_only_a_little()
        {
            HuntOn(Level.Medium);
            for (int i = 0; i < 70 * 20; i++)
                Frame();
            Transform eye = hunt.Room.Eye.transform;
            Vector3 from = eye.position;
            const int frames = 400;
            int all = 0;
            for (int i = 1; i <= frames; i++)
            {
                // Back and forth, half a meter each second.
                eye.position = from + Vector3.right * (0.4f * Mathf.Sin(i * 0.0625f));
                all += Made(Frame);
            }
            Assert.AreEqual(GamePhase.Hunting, hunt.Game.Phase);
            Debug.Log($"{all / (float)frames:0.0} new things in a frame while walking");
            Assert.LessOrEqual(all / (float)frames, 4);
        }
    }
}
