using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class RemindersTests
    {
        const double Never = double.NegativeInfinity;

        // Walks back and forth along 2 m and gives the second at which the reminder came, or null.
        static double? FirstReminder(LookUpReminder reminder, double from, double until, double speed, double lastFindAt = Never)
        {
            for (int frame = (int)(from * 30); frame <= until * 30; frame++)
            {
                double now = frame / 30.0, along = now * speed % 4;
                if (reminder.Tick(now, new Vec3((float)(along < 2 ? along : 4 - along), 1.4f, 0), lastFindAt))
                    return now;
            }
            return null;
        }

        [Test]
        public void Standing_still_never_brings_the_look_up_reminder()
        {
            var reminder = new LookUpReminder();
            for (int frame = 0; frame < 30 * 600; frame++)
            {
                // Nobody holds an iPad quite still.
                float shake = frame % 2 * 0.05f;
                Assert.IsFalse(reminder.Tick(frame / 30.0, new Vec3(shake, 1.4f + frame % 3 * 0.3f, -shake), Never));
            }
        }

        [Test]
        public void Walking_brings_it_after_45_seconds_and_again_after_45_more()
        {
            var reminder = new LookUpReminder();
            Assert.AreEqual(45, FirstReminder(reminder, 0, 60, 0.5).Value, 0.05);
            Assert.AreEqual(90, FirstReminder(reminder, 45.1, 120, 0.5).Value, 0.1);
        }

        [Test]
        public void A_slow_walk_brings_it_only_after_3_meters()
        {
            // 0.05 m a second makes 3 m in 60 s.
            Assert.AreEqual(60, FirstReminder(new LookUpReminder(), 0, 100, 0.05).Value, 6);
        }

        [Test]
        public void Walking_does_not_bring_it_right_after_a_find()
        {
            Assert.AreEqual(49, FirstReminder(new LookUpReminder(), 0, 60, 0.5, lastFindAt: 44).Value, 0.05);
        }
    }
}
