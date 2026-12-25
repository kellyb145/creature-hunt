using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class CatchRulesTests
    {
        [Test]
        public void Tapping_works_up_to_two_metres()
        {
            Assert.IsTrue(CatchRules.CanTap(2.0f));
            Assert.IsFalse(CatchRules.CanTap(2.01f));
            Assert.IsFalse(CatchRules.CanTap(float.NaN));
        }

        [Test]
        public void A_near_miss_picks_the_closest_target()
        {
            var at90 = new ScreenTarget(1, 590, 500, 1f);
            var at95 = new ScreenTarget(2, 500, 595, 1f);
            var at110 = new ScreenTarget(3, 390, 500, 1f);

            Assert.AreEqual(1, TapPicker.Pick(500, 500, new[] { at95, at90, at110 }, 100));
            Assert.IsNull(TapPicker.Pick(500, 500, new[] { at110 }, 100));
        }

        [Test]
        public void A_near_miss_picks_one_not_found_yet_before_a_nearer_found_one()
        {
            var found = new ScreenTarget(1, 510, 500, 1f, isFound: true);
            var hidden = new ScreenTarget(2, 580, 500, 1f);

            Assert.AreEqual(2, TapPicker.Pick(500, 500, new[] { found, hidden }, 100));
            Assert.AreEqual(1, TapPicker.Pick(500, 500, new[] { found }, 100));
        }

        [Test]
        public void Looking_for_a_second_finds_on_Easy()
        {
            var timer = new LookTimer();
            for (int i = 0; i < 10; i++)
                Assert.IsNull(timer.Tick(i * 0.1, Level.Easy, 7, 1.5f));

            Assert.AreEqual(7, timer.Tick(1.0, Level.Easy, 7, 1.5f));
        }

        [Test]
        public void Looking_reports_each_find_once()
        {
            var timer = new LookTimer();
            int finds = 0;
            for (int i = 0; i <= 50; i++)
                if (timer.Tick(i * 0.1, Level.Easy, 7, 1f) != null)
                    finds++;

            Assert.AreEqual(1, finds);
        }

        [Test]
        public void Looking_never_finds_on_Medium_or_Hard()
        {
            foreach (Level level in new[] { Level.Medium, Level.Hard })
            {
                var timer = new LookTimer();
                for (int i = 0; i <= 50; i++)
                    Assert.IsNull(timer.Tick(i * 0.1, level, 7, 1f));
            }
        }

        [Test]
        public void A_short_wobble_does_not_restart_the_second()
        {
            Assert.AreEqual(7, AfterLookingAway(0.2), "0.2 s off target is forgiven");
            Assert.IsNull(AfterLookingAway(0.4), "0.4 s off target starts over");
        }

        // Looks for 0.5 s, looks away for a while, then looks again until 1.05 s after the start.
        static int? AfterLookingAway(double seconds)
        {
            var timer = new LookTimer();
            int? found = null;
            for (int i = 0; i <= 21; i++)
            {
                double now = i * 0.05;
                bool away = now > 0.501 && now < 0.499 + seconds;
                found ??= timer.Tick(now, Level.Easy, away ? (int?)null : 7, 1f);
            }
            return found;
        }

        [Test]
        public void Looking_from_one_creature_to_the_next_starts_a_new_second()
        {
            var timer = new LookTimer();
            for (int i = 0; i < 10; i++)
                timer.Tick(i * 0.1, Level.Easy, 7, 1f);

            Assert.IsNull(timer.Tick(1.0, Level.Easy, 8, 1f));
            Assert.IsNull(timer.Tick(1.5, Level.Easy, 8, 1f));
        }

        [Test]
        public void Looking_from_too_far_does_not_count()
        {
            var timer = new LookTimer();
            for (int i = 0; i <= 50; i++)
                Assert.IsNull(timer.Tick(i * 0.1, Level.Easy, 7, 1.6f));
        }
    }
}
