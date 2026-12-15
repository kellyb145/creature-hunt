using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class ReopenTimerTests
    {
        [Test]
        public void Recognized_at_12_seconds_gives_Recognized_with_12_seconds()
        {
            var timer = new ReopenTimer();
            timer.Start(100);

            Assert.AreEqual(ReopenState.Waiting, timer.Tick(105, false));
            Assert.AreEqual(ReopenState.Recognized, timer.Tick(112, true));
            Assert.AreEqual(12, timer.Seconds, 1e-9);
        }

        [Test]
        public void Not_recognized_at_30_point_1_seconds_gives_TimedOut()
        {
            var timer = new ReopenTimer();
            timer.Start(0);

            Assert.AreEqual(ReopenState.Waiting, timer.Tick(30, false));
            Assert.AreEqual(ReopenState.TimedOut, timer.Tick(30.1, false));
            Assert.AreEqual(30.1, timer.Seconds, 1e-9);
        }

        [Test]
        public void Recognized_at_40_seconds_after_a_timeout_stays_TimedOut()
        {
            var timer = new ReopenTimer();
            timer.Start(0);
            timer.Tick(31, false);

            Assert.AreEqual(ReopenState.TimedOut, timer.Tick(40, true));
            Assert.AreEqual(31, timer.Seconds, 1e-9);
        }

        [Test]
        public void Recognized_for_the_first_time_after_30_seconds_is_too_late()
        {
            var timer = new ReopenTimer();
            timer.Start(0);

            Assert.AreEqual(ReopenState.TimedOut, timer.Tick(40, true));
        }

        [Test]
        public void Recognized_at_exactly_30_seconds_counts()
        {
            var timer = new ReopenTimer();
            timer.Start(10);

            Assert.AreEqual(ReopenState.Recognized, timer.Tick(40, true));
            Assert.AreEqual(30, timer.Seconds, 1e-9);
        }

        [Test]
        public void An_answer_is_final_and_Seconds_stops_counting()
        {
            var timer = new ReopenTimer();
            timer.Start(0);
            timer.Tick(5, true);

            Assert.AreEqual(ReopenState.Recognized, timer.Tick(50, false));
            Assert.AreEqual(5, timer.Seconds, 1e-9);
        }

        [Test]
        public void Idle_until_started_and_Start_begins_again()
        {
            var timer = new ReopenTimer();

            Assert.AreEqual(ReopenState.Idle, timer.Tick(3, true));
            Assert.AreEqual(0, timer.Seconds);
            timer.Start(0);
            timer.Tick(31, false);
            timer.Start(100);
            Assert.AreEqual(ReopenState.Waiting, timer.Tick(101, false));
            Assert.AreEqual(1, timer.Seconds, 1e-9);
        }

        [Test]
        public void A_clock_that_goes_backwards_or_is_not_a_number_never_gives_a_good_answer()
        {
            var timer = new ReopenTimer();
            timer.Start(10);

            Assert.AreEqual(ReopenState.Waiting, timer.Tick(5, false));
            Assert.AreEqual(0, timer.Seconds);
            Assert.AreEqual(ReopenState.TimedOut, timer.Tick(double.NaN, true));
        }
    }
}
