using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    /// <summary>A small child can hold a button for two seconds, so a sum comes first.</summary>
    public class GrownUpSumTests
    {
        const double Frame = 0.05;
        double now;

        HuntGame Approving(int seed = 1)
        {
            now = 0;
            var game = new HuntGame(Species.All, seed);
            var robot = new RobotPlayer(game, PracticeRooms.LivingRoom(), pressesButtons: false);
            game.StartScan();
            while (!robot.HasSeenRoom || !game.CanFinishScan)
            {
                robot.Tick(now += Frame);
                game.Tick(now, robot.Look, PracticeRooms.LivingRoom().Surfaces);
            }
            game.FinishScan();
            Assert.AreEqual(GamePhase.Approving, game.Phase);
            return game;
        }

        void Wait(HuntGame game, double seconds, bool tracking = true)
        {
            for (double end = now + seconds; now < end;)
                game.Tick(now += Frame, new SeekerLook(game.Look.Position, game.Look.Forward, tracking), PracticeRooms.LivingRoom().Surfaces);
        }

        static int Wrong(HuntGame game) => game.Sum.Answers.First(answer => answer != game.Sum.Product);

        [Test]
        public void Every_sum_is_too_hard_for_a_small_child_and_has_one_right_answer()
        {
            var places = new HashSet<int>();
            var sums = new HashSet<string>();
            for (int seed = 0; seed < 500; seed++)
            {
                var sum = new GrownUpSum(new Random(seed));
                Assert.That(sum.A, Is.InRange(6, 9));
                Assert.That(sum.B, Is.InRange(6, 9));
                Assert.AreEqual(sum.A * sum.B, sum.Product);
                Assert.AreEqual(GrownUpSum.AnswerCount, sum.Answers.Count);
                CollectionAssert.AllItemsAreUnique(sum.Answers);
                Assert.AreEqual(1, sum.Answers.Count(answer => answer == sum.Product));
                Assert.IsTrue(sum.Answers.All(answer => answer >= 20 && answer <= 99), "no answer stands out by its length");
                places.Add(sum.Answers.ToList().IndexOf(sum.Product));
                sums.Add(sum.Question);
            }

            Assert.AreEqual(GrownUpSum.AnswerCount, places.Count, "the right answer can be on every button");
            Assert.Greater(sums.Count, 10);
        }

        [Test]
        public void Holding_without_the_sum_approves_nothing()
        {
            HuntGame game = Approving();
            game.HoldApprove(true);
            Wait(game, 10);

            Assert.AreEqual(GamePhase.Approving, game.Phase);
            Assert.AreEqual(0, game.Approved);
            Assert.IsFalse(game.IsSumRight);

            game.AnswerSum(game.Sum.Product);
            Wait(game, 10);
            Assert.AreEqual(GamePhase.Approving, game.Phase, "the finger was down before the answer");
        }

        [Test]
        public void The_right_answer_and_then_the_hold_start_the_hunt()
        {
            HuntGame game = Approving();
            game.AnswerSum(game.Sum.Product);
            Assert.IsTrue(game.IsSumRight);
            Assert.IsNull(game.Round);
            Wait(game, 3);
            game.HoldApprove(true);
            Wait(game, 1.8);
            Assert.AreEqual(GamePhase.Approving, game.Phase);
            Wait(game, 0.4);

            Assert.AreEqual(GamePhase.Hunting, game.Phase);
            Assert.IsNull(game.Sum);
        }

        [Test]
        public void A_wrong_answer_gives_a_new_sum_and_a_wait()
        {
            HuntGame game = Approving();
            GrownUpSum first = game.Sum;
            game.AnswerSum(Wrong(game));
            Assert.AreNotEqual(first.Question, game.Sum.Question);
            Assert.IsFalse(game.IsSumRight);
            Assert.IsFalse(game.CanAnswerSum);

            GrownUpSum second = game.Sum;
            game.AnswerSum(second.Product);
            Assert.IsFalse(game.IsSumRight, "hitting every button quickly gets nobody through");
            Assert.AreSame(second, game.Sum);
            Wait(game, HuntGame.SecondsAfterWrongAnswer + 0.1);
            Assert.IsTrue(game.CanAnswerSum);
            game.AnswerSum(second.Product);
            Assert.IsTrue(game.IsSumRight);
        }

        [Test]
        public void Each_wrong_answer_doubles_the_wait_up_to_a_minute()
        {
            HuntGame game = Approving();
            foreach (double seconds in new double[] { 3, 6, 12, 24, 48, 60, 60 })
            {
                game.AnswerSum(Wrong(game));
                Wait(game, seconds - 0.2);
                Assert.IsFalse(game.CanAnswerSum, $"{seconds} s");
                Wait(game, 0.4);
                Assert.IsTrue(game.CanAnswerSum, $"{seconds} s");
            }
        }

        [Test]
        public void Nothing_counts_as_an_answer_while_tracking_is_lost()
        {
            HuntGame game = Approving();
            Wait(game, 0.5, tracking: false);
            Assert.IsFalse(game.CanAnswerSum);
            game.AnswerSum(game.Sum.Product);

            Assert.IsFalse(game.IsSumRight);
        }

        [Test]
        public void Every_new_area_needs_its_own_sum([Values] bool wasAway)
        {
            HuntGame game = Approving();
            game.AnswerSum(game.Sum.Product);
            if (wasAway)
                game.WasAway();
            else
                game.StartScan();
            Assert.IsNull(game.Sum);
            Assert.IsFalse(game.IsSumRight);
            var robot = new RobotPlayer(game, PracticeRooms.LivingRoom(), pressesButtons: false);
            while (!robot.HasSeenRoom || !game.CanFinishScan)
            {
                robot.Tick(now += Frame);
                game.Tick(now, robot.Look, PracticeRooms.LivingRoom().Surfaces);
            }
            game.FinishScan();
            Assert.AreEqual(GamePhase.Approving, game.Phase);
            Assert.IsFalse(game.IsSumRight);
            game.HoldApprove(true);
            Wait(game, 3);

            Assert.AreEqual(GamePhase.Approving, game.Phase);
        }

        [Test]
        public void The_sum_exists_only_while_a_grown_up_is_asked()
        {
            var game = new HuntGame(Species.All, 1);
            Assert.IsNull(game.Sum);
            game.AnswerSum(42);
            Assert.IsFalse(game.CanAnswerSum);
            Assert.IsNotNull(Approving().Sum);
        }
    }
}
