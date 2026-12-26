using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>A robot plays whole rounds with no picture and a made-up clock.</summary>
    public class WholeRoundTests
    {
        const double Frame = 0.1;
        const double LongestRound = 600;

        static HuntGame PlayOut(PracticeRoom room, Level level, RoundSize size, bool taps)
        {
            var game = new HuntGame(Species.All, 5);
            game.SetLevel(level);
            game.SetSize(size);
            var robot = new RobotPlayer(game, room, taps);
            for (double now = 0; now < LongestRound && game.Phase != GamePhase.Party; now += Frame)
            {
                robot.Tick(now);
                game.Tick(now, robot.Look, room.Surfaces);
                while (game.TryTakeCue(out Cue cue))
                    Assert.AreNotEqual(CueKind.Lost, cue.Kind, room.Name + ": nothing was wrong");
            }
            return game;
        }

        static IEnumerable<PracticeRoom> PlayableRooms() => PracticeRooms.All().Where(room => room.Name != "AlmostNothing");

        [Test]
        public void A_robot_finishes_a_round_in_every_playable_room_at_every_level(
            [Values] Level level, [Values] RoundSize size)
        {
            foreach (PracticeRoom room in PlayableRooms())
            {
                HuntGame game = PlayOut(room, level, size, taps: true);

                Assert.AreEqual(GamePhase.Party, game.Phase, room.Name);
                Assert.That(game.Round.Creatures.Count, Is.InRange(2, RoundSizes.Count(size)), room.Name);
                Assert.IsTrue(game.Round.Creatures.All(creature => creature.IsFound), room.Name);
            }
        }

        [Test]
        public void A_robot_that_never_taps_finishes_on_Easy()
        {
            foreach (PracticeRoom room in PlayableRooms())
                Assert.AreEqual(GamePhase.Party, PlayOut(room, Level.Easy, RoundSize.Normal, taps: false).Phase, room.Name);
        }

        [Test]
        public void A_robot_that_never_taps_does_not_finish_on_Medium()
        {
            Assert.AreEqual(GamePhase.Hunting, PlayOut(PracticeRooms.LivingRoom(), Level.Medium, RoundSize.Short, taps: false).Phase);
        }

        [Test]
        public void A_robot_never_gets_past_the_scan_with_almost_nothing_to_stand_on()
        {
            Assert.AreEqual(GamePhase.Scanning, PlayOut(PracticeRooms.AlmostNothing(), Level.Easy, RoundSize.Short, taps: true).Phase);
        }
    }
}
