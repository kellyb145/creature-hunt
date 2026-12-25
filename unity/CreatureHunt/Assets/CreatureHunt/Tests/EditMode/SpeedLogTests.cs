using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class SpeedLogTests
    {
        // The first five seconds of a round do not count.
        static SpeedLog Started()
        {
            var log = new SpeedLog();
            Add(log, 250, 0.020);
            return log;
        }

        static void Add(SpeedLog log, int frames, double seconds)
        {
            for (int i = 0; i < frames; i++)
                log.Add(seconds);
        }

        [Test]
        public void A_thousand_frames_of_33_ms_pass()
        {
            SpeedLog log = Started();
            Add(log, 1000, 0.033);
            Assert.IsTrue(log.Passes);
            Assert.AreEqual("Speed: 100% smooth, slowest 33 ms, passed", log.ToText());
        }

        [Test]
        public void It_reads_like_this()
        {
            SpeedLog log = Started();
            Add(log, 970, 0.033);
            Add(log, 29, 0.050);
            Add(log, 1, 0.0605);
            Assert.AreEqual("Speed: 97% smooth, slowest 61 ms, passed", log.ToText());
        }

        [Test]
        public void Six_percent_of_slow_frames_fail()
        {
            SpeedLog log = Started();
            Add(log, 940, 0.033);
            Add(log, 60, 0.050);
            Assert.IsFalse(log.Passes);
            Assert.AreEqual("Speed: 94% smooth, slowest 50 ms, not passed", log.ToText());
        }

        [Test]
        public void One_frame_of_300_ms_fails()
        {
            SpeedLog log = Started();
            Add(log, 1000, 0.033);
            log.Add(0.300);
            Assert.IsFalse(log.Passes);
            Assert.AreEqual("Speed: 99% smooth, slowest 300 ms, not passed", log.ToText());
        }

        [Test]
        public void What_just_does_not_pass_does_not_look_as_if_it_did()
        {
            SpeedLog log = Started();
            Add(log, 9499, 0.033);
            Add(log, 501, 0.0401);
            Assert.AreEqual("Speed: 94% smooth, slowest 41 ms, not passed", log.ToText());

            log = Started();
            Add(log, 1000, 0.033);
            log.Add(0.2502);
            Assert.AreEqual("Speed: 99% smooth, slowest 251 ms, not passed", log.ToText());
        }

        [Test]
        public void Exactly_at_the_limits_it_passes()
        {
            SpeedLog log = Started();
            Add(log, 949, 0.040);
            Add(log, 1, 0.250);
            Add(log, 49, 0.041);
            log.Add(0.040);
            Assert.IsTrue(log.Passes);
        }

        [Test]
        public void Nothing_measured_is_not_a_pass()
        {
            var log = new SpeedLog();
            Assert.IsFalse(log.Passes);
            Assert.AreEqual("Speed: not measured", log.ToText());
        }

        [Test]
        public void The_first_five_seconds_do_not_count()
        {
            var log = new SpeedLog();
            Add(log, 8, 0.5);
            log.Add(0.9);
            Assert.AreEqual("Speed: not measured", log.ToText());
            // This one began before the five seconds were over.
            log.Add(0.8);
            Add(log, 400, 0.033);
            Assert.IsTrue(log.Passes, log.ToText());
        }

        [Test]
        public void A_few_good_seconds_are_not_a_pass()
        {
            SpeedLog log = Started();
            Add(log, 250, 0.033);
            Assert.IsFalse(log.Passes);
            Assert.AreEqual("Speed: not measured for long enough (8 s), slowest 33 ms", log.ToText());
        }

        [Test]
        public void A_time_that_is_no_number_or_goes_backward_is_never_smooth([Values(double.NaN, double.PositiveInfinity, -0.01)] double odd)
        {
            SpeedLog log = Started();
            Add(log, 1000, 0.033);
            log.Add(odd);
            Assert.IsFalse(log.Passes);
            Assert.AreEqual("Speed: not measured, the clock was wrong", log.ToText());
        }
    }
}
