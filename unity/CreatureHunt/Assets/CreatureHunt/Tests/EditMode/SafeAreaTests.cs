using System;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class SafeAreaTests
    {
        static Vec3 At(float x, float z) => new Vec3(x, 1.4f, z);

        // A place counts once three readings in a row agree on it.
        static SafeArea Standing(float x, float z)
        {
            var safe = new SafeArea();
            for (int i = 0; i < 3; i++)
                safe.AddStep(At(x, z));
            return safe;
        }

        static Vec3 Ground(float x, float z) => new Vec3(x, 0, z);

        [Test]
        public void Safe_is_within_one_metre_of_the_walk()
        {
            SafeArea safe = Standing(0, 0);

            Assert.IsTrue(safe.Contains(Ground(0.99f, 0)));
            Assert.IsFalse(safe.Contains(Ground(1.01f, 0)));
        }

        [Test]
        public void The_middle_of_a_wide_loop_is_not_safe()
        {
            var safe = new SafeArea();
            for (int degrees = 0; degrees <= 360; degrees += 5)
                safe.AddStep(At(2.5f * (float)Math.Cos(degrees * Math.PI / 180), 2.5f * (float)Math.Sin(degrees * Math.PI / 180)));

            Assert.IsTrue(safe.Contains(Ground(0, 2.5f)));
            Assert.IsFalse(safe.Contains(Ground(0, 0)));
        }

        [Test]
        public void A_wall_blocks_the_other_side()
        {
            SafeArea safe = Standing(0, 0);
            RoomSurface wall = Wall(0.3f);

            Assert.IsTrue(safe.Contains(Ground(0.6f, 0)));
            Assert.IsFalse(safe.CanReach(Ground(0.6f, 0), new[] { wall }));
            Assert.IsTrue(safe.CanReach(Ground(0.2f, 0), new[] { wall }));
        }

        [Test]
        public void A_place_behind_a_wall_can_be_reached_from_a_step_on_its_side()
        {
            SafeArea safe = Standing(0, 0);
            safe.AddStep(At(0.35f, 0));
            safe.AddStep(At(0.7f, 0));

            Assert.IsTrue(safe.CanReach(Ground(0.6f, 0), new[] { Wall(0.3f) }));
        }

        [Test]
        public void One_wild_reading_does_not_join_the_safe_area()
        {
            SafeArea safe = Standing(0, 0);
            safe.AddStep(At(6, 0));
            safe.AddStep(At(0.1f, 0));
            safe.AddStep(At(6, 0));
            safe.AddStep(At(0.1f, 0));
            safe.AddStep(At(6, 0));

            Assert.IsFalse(safe.Contains(Ground(6, 0)));
        }

        [Test]
        public void Three_readings_in_different_far_places_do_not_join()
        {
            SafeArea safe = Standing(0, 0);
            safe.AddStep(At(6, 0));
            safe.AddStep(At(6, 4));
            safe.AddStep(At(6, 8));

            Assert.AreEqual(1, safe.Steps.Count);
        }

        [Test]
        public void Three_steady_readings_after_a_jump_do()
        {
            SafeArea safe = Standing(0, 0);
            safe.AddStep(At(6, 0));
            safe.AddStep(At(6.1f, 0));
            Assert.IsFalse(safe.Contains(Ground(6, 0)));
            Assert.IsTrue(safe.Contains(Ground(0, 0)));

            Assert.IsTrue(safe.AddStep(At(6.1f, 0.1f)), "it says that the places from before are worth nothing now");
            Assert.IsTrue(safe.Contains(Ground(6, 0)));
        }

        [Test]
        public void A_jump_before_the_first_place_was_sure_counts_as_a_jump_too()
        {
            // Surfaces may have been seen from the first place already.
            var safe = new SafeArea();
            Assert.IsFalse(safe.AddStep(At(6, 0)));
            Assert.IsFalse(safe.AddStep(At(0, 0)));
            Assert.IsFalse(safe.AddStep(At(0.1f, 0)));
            Assert.IsTrue(safe.AddStep(At(0.2f, 0)));
            Assert.IsFalse(safe.AddStep(At(0.3f, 0)));
        }

        [Test]
        public void A_jump_while_walking_back_the_other_way_is_still_a_jump()
        {
            // The third reading is near the old place and near the jumped one, so it does not show which is right.
            SafeArea safe = Standing(0, 0);
            Assert.IsFalse(safe.AddStep(At(0.85f, 0)));
            Assert.IsFalse(safe.AddStep(At(0.45f, 0)));
            Assert.IsTrue(safe.AddStep(At(0.4f, 0)));
        }

        [Test]
        public void A_reading_that_is_not_a_number_is_dropped()
        {
            var safe = new SafeArea();
            safe.AddStep(new Vec3(float.NaN, 1.4f, 0));
            for (int i = 0; i < 3; i++)
                safe.AddStep(At(0, 0));

            Assert.AreEqual(1, safe.Steps.Count);
            Assert.IsTrue(safe.Contains(Ground(0, 0)));
        }

        [Test]
        public void Steps_are_kept_a_quarter_metre_apart()
        {
            var safe = new SafeArea();
            for (int i = 0; i <= 100; i++)
                safe.AddStep(At(i * 0.01f, 0));

            Assert.That(safe.Steps.Count, Is.InRange(4, 5));
        }

        [Test]
        public void Walked_area_is_the_floor_within_reach_counted_once()
        {
            var safe = new SafeArea();
            Assert.AreEqual(0f, safe.WalkedArea);
            safe = Standing(0, 0);
            Assert.AreEqual(3.14f, safe.WalkedArea, 0.15f);

            for (int i = 1; i <= 10; i++)
                safe.AddStep(At(i * 0.3f, 0));
            for (int i = 10; i >= 0; i--)
                safe.AddStep(At(i * 0.3f, 0));
            Assert.AreEqual(9.14f, safe.WalkedArea, 0.4f);
        }

        // A 2 m wide wall across the way along X, standing at the given X.
        static RoomSurface Wall(float x) => new RoomSurface("wall", SurfaceKind.Wall, new Vec3(x, 1.2f, 0), new Vec3(-1, 0, 0), new[]
            { new Vec3(x, 0, -1), new Vec3(x, 0, 1), new Vec3(x, 2.4f, 1), new Vec3(x, 2.4f, -1) });
    }
}
