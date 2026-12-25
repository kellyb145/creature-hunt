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
            ScanAndAsk(game);
            return game;
        }

        void ScanAndAsk(HuntGame game)
        {
            var robot = new RobotPlayer(game, PracticeRooms.LivingRoom(), pressesButtons: false);
            game.ScanNow();
            while (!robot.HasSeenRoom || !game.CanFinishScan)
            {
                robot.Tick(now += Frame);
                game.Tick(now, robot.Look, PracticeRooms.LivingRoom().Surfaces);
            }
            game.FinishScan();
            Assert.AreEqual(GamePhase.Approving, game.Phase);
        }

        void Wait(HuntGame game, double seconds, bool tracking = true)
        {
            for (double end = now + seconds; now < end;)
                game.Tick(now += Frame, new SeekerLook(game.Look.Position, game.Look.Forward, tracking), PracticeRooms.LivingRoom().Surfaces);
        }

        static void TypeWrong(HuntGame game) => game.TypeAnswer(game.Sum.Answer == 11 ? 12 : 11);

        [Test]
        public void Every_sum_is_too_hard_for_a_small_child()
        {
            var sums = new HashSet<string>();
            for (int seed = 0; seed < 500; seed++)
            {
                var sum = new GrownUpSum(new Random(seed));
                Assert.That(sum.Answer, Is.InRange(36, 81));
                Assert.AreNotEqual(sum.Answer / 10, sum.Answer % 10, "one key hit twice is never right");
                int[] parts = sum.Question.Split('x').Select(part => int.Parse(part)).ToArray();
                Assert.AreEqual(sum.Answer, parts[0] * parts[1]);
                sums.Add(sum.Question);
            }
            Assert.AreEqual(16, sums.Count);
        }

        [Test]
        public void The_answer_is_typed_and_can_be_mended()
        {
            var sum = new GrownUpSum(new Random(1));
            sum.Delete();
            sum.Enter();
            Assert.AreEqual(0, sum.Wait, "nothing was typed yet");
            sum.Type(0);
            sum.Enter();
            Assert.AreEqual("0", sum.Typed, "one digit is no answer yet");
            sum.Delete();
            sum.Type(sum.Answer / 10);
            sum.Type(5);
            sum.Type(7);
            Assert.AreEqual(2, sum.Typed.Length, "a third digit is ignored");
            sum.Delete();
            sum.Type(sum.Answer % 10);
            Assert.IsFalse(sum.IsRight, "not before it is entered");
            sum.Enter();
            Assert.IsTrue(sum.IsRight);
        }

        [Test]
        public void Tapping_the_pad_at_random_hardly_ever_gets_through_in_two_minutes([Values(1.0, 3.0, 6.0)] double tapsInSecond)
        {
            const int children = 20000;
            int through = 0;
            var random = new Random(5);
            for (int child = 0; child < children; child++)
            {
                var sum = new GrownUpSum(new Random(child));
                for (double now = 0; now < 120 && !sum.IsRight; now += 1 / tapsInSecond)
                {
                    sum.Tick(now);
                    int key = random.Next(12);
                    if (key < 10)
                        sum.Type(key);
                    else if (key == 10)
                        sum.Delete();
                    else
                        sum.Enter();
                }
                through += sum.IsRight ? 1 : 0;
            }
            Console.WriteLine($"{100.0 * through / children:0.0}% of {children} children got past the sum in 2 minutes, with {tapsInSecond} taps in a second");
            Assert.Less(through, children * 0.05);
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

            game.Solve();
            Wait(game, 10);
            Assert.AreEqual(GamePhase.Approving, game.Phase, "the finger was down before the answer");
        }

        [Test]
        public void The_right_answer_and_then_the_hold_start_the_hunt()
        {
            HuntGame game = Approving();
            game.Solve();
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
            string first = game.Sum.Question;
            TypeWrong(game);
            Assert.AreNotEqual(first, game.Sum.Question);
            Assert.AreEqual("", game.Sum.Typed);
            Assert.IsFalse(game.IsSumRight);
            Assert.IsFalse(game.CanAnswerSum);

            string second = game.Sum.Question;
            game.Solve();
            Assert.IsFalse(game.IsSumRight, "hitting every key quickly gets nobody through");
            Assert.AreEqual("", game.Sum.Typed);
            Assert.AreEqual(second, game.Sum.Question);
            game.Sum.Type(1);
            Assert.AreEqual("", game.Sum.Typed);
            Wait(game, 9.8);
            Assert.IsFalse(game.CanAnswerSum);
            Wait(game, 0.4);
            Assert.IsTrue(game.CanAnswerSum);
            game.Solve();
            Assert.IsTrue(game.IsSumRight);
        }

        [Test]
        public void Each_wrong_answer_doubles_the_wait()
        {
            HuntGame game = Approving();
            foreach (double seconds in new double[] { 10, 20, 40, 80, 160, 160 })
            {
                TypeWrong(game);
                Wait(game, seconds - 0.2);
                Assert.IsFalse(game.CanAnswerSum, $"{seconds} s");
                Wait(game, 0.4);
                Assert.IsTrue(game.CanAnswerSum, $"{seconds} s");
            }
        }

        [Test]
        public void Leaving_and_coming_back_does_not_shorten_the_wait([Values] bool toSettings)
        {
            HuntGame game = Approving();
            TypeWrong(game);
            Wait(game, 1);
            for (int i = 0; i < 4; i++)
            {
                game.GoToStart();
                Assert.IsNull(game.Sum);
                if (toSettings)
                    game.OpenSettings();
                else
                    game.AskToScan();
                Assert.IsFalse(game.IsSumRight);
                Assert.AreEqual(9 - 2 * i, game.Sum.Wait, 0.2);
                Assert.IsFalse(game.CanAnswerSum);
                Wait(game, 1);
                // Straight from one to the other too.
                game.AskToScan();
                Assert.IsFalse(game.CanAnswerSum);
                Wait(game, 1);
            }
            Wait(game, 2);
            Assert.IsTrue(game.CanAnswerSum);
            TypeWrong(game);
            Assert.AreEqual(20, game.Sum.Wait, 0.1, "the second wrong one");
        }

        [Test]
        public void No_scan_begins_without_the_sum_and_the_approval_asks_a_new_one()
        {
            now = 0;
            var game = new HuntGame(Species.All, 1);
            game.AskToScan();
            Assert.IsTrue(game.CanAnswerSum, "also before the iPad knows its place");
            game.StartScan();
            TypeWrong(game);
            game.StartScan();
            Assert.AreEqual(GamePhase.AskingGrownUp, game.Phase);
            Wait(game, 10.1, tracking: false);
            game.Solve();
            Assert.IsTrue(game.IsSumRight);
            Assert.AreEqual(GamePhase.AskingGrownUp, game.Phase, "the hold comes after it");
            game.StartScan();
            Assert.AreEqual(GamePhase.Scanning, game.Phase);
            Assert.IsNull(game.Sum);

            game = Approving();
            Assert.IsFalse(game.IsSumRight, "it may be a child who scans and then holds the iPad");
        }

        [Test]
        public void A_sum_that_was_solved_and_not_used_does_not_wait_for_a_child()
        {
            now = 0;
            var game = new HuntGame(Species.All, 1);
            game.AskToScan();
            game.Solve();
            Wait(game, 14);
            Assert.IsTrue(game.IsSumRight);
            Wait(game, 1.5);
            Assert.IsFalse(game.IsSumRight);
            game.StartScan();
            Assert.AreEqual(GamePhase.AskingGrownUp, game.Phase);

            game.Solve();
            game.WasAway();
            Assert.IsFalse(game.IsSumRight, "somebody else may have the iPad now");
        }

        [Test]
        public void A_scan_from_the_settings_asks_for_a_new_sum()
        {
            var game = new HuntGame(Species.All, 1);
            game.OpenSettings();
            game.Solve();
            game.AskToScan();
            Assert.IsFalse(game.IsSumRight);
            game.StartScan();
            Assert.AreEqual(GamePhase.AskingGrownUp, game.Phase);
        }

        [Test]
        public void The_settings_are_behind_a_sum_each_time()
        {
            var game = new HuntGame(Species.All, 1);
            game.OpenSettings();
            Assert.IsTrue(game.IsInSettings);
            Assert.IsFalse(game.IsSumRight);
            game.Solve();
            Assert.IsTrue(game.IsSumRight);
            game.HoldApprove(true);
            Assert.AreEqual(0, game.Approved, "this sum is not for an area");
            game.CloseSettings();
            Assert.IsNull(game.Sum);
            game.OpenSettings();
            Assert.IsFalse(game.IsSumRight);
            game.AskToScan();
            Assert.IsFalse(game.IsInSettings);
        }

        [Test]
        public void The_approval_is_asked_for_again_while_nobody_does_anything()
        {
            HuntGame game = Approving();
            int Asked()
            {
                int count = 0;
                while (game.TryTakeCue(out Cue cue))
                    count += cue.Kind == CueKind.ApprovalAsked ? 1 : 0;
                return count;
            }
            Assert.AreEqual(1, Asked());
            Wait(game, 47);
            Assert.AreEqual(3, Asked());
            for (int i = 0; i < 10; i++)
            {
                Wait(game, 5);
                game.TypeDigit(1);
            }
            Assert.AreEqual(0, Asked(), "not while somebody types");
            Wait(game, 16);
            Assert.AreEqual(1, Asked());
        }

        [Test]
        public void Nothing_counts_as_an_answer_while_tracking_is_lost()
        {
            HuntGame game = Approving();
            Wait(game, 0.5, tracking: false);
            Assert.IsFalse(game.CanAnswerSum);
            game.Solve();

            Assert.IsFalse(game.IsSumRight);
        }

        [Test]
        public void Every_new_area_needs_its_own_sum([Values] bool wasAway)
        {
            HuntGame game = Approving();
            game.Solve();
            if (wasAway)
                game.WasAway();
            else
                game.AskToScan();
            Assert.IsFalse(game.IsSumRight);
            ScanAndAsk(game);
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
            game.TypeDigit(4);
            game.EnterAnswer();
            Assert.IsFalse(game.CanAnswerSum);
            Assert.IsNotNull(Approving().Sum);
        }
    }
}
