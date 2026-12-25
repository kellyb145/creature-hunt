using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HuntRulesTests
    {
        [TestCase(Level.Easy, 3f, 20)]
        [TestCase(Level.Medium, 2f, 60)]
        [TestCase(Level.Hard, 1f, 120)]
        public void Each_level_has_the_designs_numbers(Level level, float footprints, double arrow)
        {
            LevelRules rules = LevelRules.For(level);

            Assert.AreEqual(footprints, rules.FootprintMeters);
            Assert.AreEqual(arrow, rules.ArrowAfterSeconds);
        }

        [Test]
        public void Each_level_adds_a_harder_kind_of_spot()
        {
            CollectionAssert.AreEqual(new[] { Band.Open }, LevelRules.For(Level.Easy).Bands);
            CollectionAssert.AreEqual(new[] { Band.Open, Band.Tucked }, LevelRules.For(Level.Medium).Bands);
            CollectionAssert.AreEqual(new[] { Band.Open, Band.Tucked, Band.Tricky }, LevelRules.For(Level.Hard).Bands);
        }

        [Test]
        public void Only_Hard_makes_creatures_smaller()
        {
            Assert.AreEqual(1f, LevelRules.For(Level.Easy).CreatureScale);
            Assert.AreEqual(1f, LevelRules.For(Level.Medium).CreatureScale);
            Assert.AreEqual(0.7f, LevelRules.For(Level.Hard).CreatureScale);
        }

        [TestCase(RoundSize.Short, 4)]
        [TestCase(RoundSize.Normal, 6)]
        [TestCase(RoundSize.Long, 8)]
        public void One_player_hunts_this_many(RoundSize size, int count)
        {
            Assert.AreEqual(count, RoundSizes.Count(size));
        }
    }
}
