using System;
using System.Linq;
using CreatureHunt.Game;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class SoundTests
    {
        [Test]
        public void Every_sound_is_short_clean_and_can_be_heard([Values] Sound sound)
        {
            float[] samples = GameSounds.Samples(sound);

            Assert.IsTrue(samples.All(sample => sample >= -1 && sample <= 1), "in range");
            Assert.AreEqual(0, samples[0], 0.0001f, "a jump at the start clicks");
            Assert.AreEqual(0, samples[samples.Length - 1], 0.0001f, "a jump at the end clicks");
            Assert.Less(samples.Length / (float)GameSounds.SampleRate, sound == Sound.Party ? 4f : 2f);
            Assert.Greater(samples.Max(Math.Abs), 0.1f);
        }

        [Test]
        public void No_sound_has_a_click_in_the_middle([Values] Sound sound)
        {
            float[] samples = GameSounds.Samples(sound);
            for (int i = 1; i < samples.Length; i++)
                Assert.Less(Math.Abs(samples[i] - samples[i - 1]), 0.25f, "sample " + i);
        }

        [Test]
        public void The_beat_is_over_before_the_next_one()
        {
            Assert.Less(GameSounds.Samples(Sound.Beat).Length / (float)GameSounds.SampleRate, 0.25f, "the quickest beat");
        }
    }
}
