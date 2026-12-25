using System.Linq;
using CreatureHunt.Core;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HuntRoundTests
    {
        static HuntRound Round(int count) => new HuntRound(Enumerable.Range(1, count).Select(id => new HiddenCreature(
            id, "cow", new PoseData(new Vec3(id, 0, 0), 0, 0, 0, 1), Band.Open, PropKind.None, false, 1f)).ToList());

        [Test]
        public void A_catch_is_counted_once()
        {
            HuntRound round = Round(4);

            Assert.AreEqual(CatchResult.Found, round.TryCatch(0, 2, 5));
            Assert.AreEqual(CatchResult.AlreadyFound, round.TryCatch(0, 2, 6));

            Assert.AreEqual(3, round.Left);
            Assert.IsTrue(round.TryTakeEvent(out HuntEvent found));
            Assert.AreEqual(2, found.CreatureId);
            Assert.IsFalse(round.TryTakeEvent(out _));
        }

        [Test]
        public void An_unknown_creature_changes_nothing()
        {
            HuntRound round = Round(4);

            Assert.AreEqual(CatchResult.Unknown, round.TryCatch(0, 99, 5));

            Assert.AreEqual(4, round.Left);
            Assert.IsFalse(round.TryTakeEvent(out _));
        }

        [Test]
        public void The_round_is_over_when_all_are_found()
        {
            HuntRound round = Round(2);
            round.TryCatch(0, 1, 5);
            Assert.IsFalse(round.IsOver);

            round.TryCatch(0, 2, 6);
            Assert.IsTrue(round.IsOver);
        }

        [Test]
        public void A_find_remembers_who_and_when()
        {
            HuntRound round = Round(2);
            round.TryCatch(1, 2, 12.5);
            round.TryCatch(0, 2, 13);

            HiddenCreature creature = round.Creatures.Single(c => c.Id == 2);
            Assert.IsTrue(creature.IsFound);
            Assert.AreEqual(1, creature.FoundBy);
            Assert.IsTrue(round.TryTakeEvent(out HuntEvent found));
            Assert.AreEqual(1, found.Player);
            Assert.AreEqual(12.5, found.At);
        }
    }
}
