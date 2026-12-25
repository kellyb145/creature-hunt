using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HuntGameTests
    {
        const double Frame = 0.1;

        // A game whose clock and iPad are moved by the test.
        sealed class Play
        {
            public readonly HuntGame Game = new HuntGame(Species.All, 1);
            readonly PracticeRoom room;
            public double Now;
            SeekerLook look;

            public Play(PracticeRoom room) => this.room = room;

            public void Tick(SeekerLook next)
            {
                look = next;
                Now += Frame;
                Game.Tick(Now, look, room.Surfaces);
            }

            public void Wait(double seconds)
            {
                for (double end = Now + seconds; Now < end;)
                    Tick(look);
            }

            public void Scan()
            {
                Game.ScanNow();
                foreach (Vec3 step in room.Walk)
                {
                    WalkTo(step);
                    for (int i = 0; i < 3; i++)
                        Tick(new SeekerLook(step, new Vec3(0, 0, 1), true));
                }
                Wait(1);
            }

            // At 2 m/s and looking up, so that nothing is found on the way. Anything faster is a jump, which ends the hunt.
            public void WalkTo(Vec3 to)
            {
                Vec3 from = Now == 0 ? to : look.Position;
                int frames = (int)Math.Ceiling(Vec3.Distance(from, to) / (2 * Frame));
                for (int i = 1; i <= frames; i++)
                {
                    float part = (float)i / frames;
                    Tick(new SeekerLook(new Vec3(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part, from.Z + (to.Z - from.Z) * part),
                        new Vec3(0, 1, 0), true));
                }
            }

            public void Hunt()
            {
                Scan();
                Game.FinishScan();
                Approve();
                Assert.AreEqual(GamePhase.Hunting, Game.Phase);
            }

            public void Approve()
            {
                Assert.AreEqual(GamePhase.Approving, Game.Phase);
                for (int i = 0; i < 100 && !Game.IsAreaReady; i++)
                    Wait(Frame);
                Game.Solve();
                Game.HoldApprove(true);
                Wait(2.1);
                Game.HoldApprove(false);
            }

            // Stands to the side of a creature, looking at it or away from it.
            public void StandBy(HiddenCreature creature, float meters, bool looking = false, bool tracking = true)
            {
                Vec3 p = creature.Pose.Position;
                var there = new Vec3(p.X - meters, p.Y + 0.7f, p.Z);
                WalkTo(there);
                Tick(new SeekerLook(there, looking ? new Vec3(meters, -0.6f, 0) : new Vec3(-1, 0, 0), tracking));
            }

            public List<Cue> Cues()
            {
                var cues = new List<Cue>();
                while (Game.TryTakeCue(out Cue cue))
                    cues.Add(cue);
                return cues;
            }

            public void FindAll()
            {
                foreach (HiddenCreature creature in Game.Round.Creatures)
                {
                    StandBy(creature, 1);
                    Game.Tap(creature.Id);
                }
            }
        }

        static Play Hunting(Level level = Level.Easy)
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Game.SetLevel(level);
            play.Hunt();
            play.Cues();
            return play;
        }

        [Test]
        public void Scan_cannot_finish_before_there_are_places_to_hide()
        {
            var poor = new Play(PracticeRooms.AlmostNothing());
            poor.Scan();

            Assert.IsFalse(poor.Game.CanFinishScan);
            poor.Game.FinishScan();
            Assert.AreEqual(GamePhase.Scanning, poor.Game.Phase);
        }

        [Test]
        public void Scan_can_finish_once_the_room_is_walked()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            Assert.IsFalse(play.Game.CanFinishScan);
            play.Scan();

            Assert.IsTrue(play.Game.CanFinishScan);
            play.Game.FinishScan();
            play.Approve();
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.AreEqual(4, play.Game.Round.Creatures.Count);
            CollectionAssert.AreEqual(new[] { CueKind.ScanStarted, CueKind.ScanGood, CueKind.ApprovalAsked, CueKind.HuntStarted }, play.Cues().Select(cue => cue.Kind));
        }

        [Test]
        public void Changing_the_level_mid_round_moves_no_creature()
        {
            Play play = Hunting();
            List<PoseData> before = play.Game.Round.Creatures.Select(creature => creature.Pose).ToList();
            play.Game.SetLevel(Level.Hard);
            play.Wait(1);

            Assert.AreEqual(Level.Hard, play.Game.Level);
            CollectionAssert.AreEqual(before, play.Game.Round.Creatures.Select(creature => creature.Pose));
        }

        [Test]
        public void The_next_round_hides_at_the_new_level()
        {
            Play play = Hunting();
            Assert.IsTrue(play.Game.Round.Creatures.All(creature => creature.Band == Band.Open));
            play.Game.SetLevel(Level.Hard);
            play.FindAll();
            Assert.AreEqual(GamePhase.Party, play.Game.Phase);
            play.Game.PlayAgain();

            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.AreEqual(4, play.Game.Round.Left);
            Assert.IsTrue(play.Game.Round.Creatures.Any(creature => creature.Band != Band.Open));
        }

        [Test]
        public void Rounds_in_one_sitting_use_other_places()
        {
            Play play = Hunting();
            List<Vec3> first = play.Game.Round.Creatures.Select(creature => creature.Pose.Position).ToList();
            play.FindAll();
            play.Game.PlayAgain();

            foreach (HiddenCreature creature in play.Game.Round.Creatures)
                Assert.IsTrue(first.All(place => Flat.Distance(place, creature.Pose.Position) > 0.5f));
        }

        [Test]
        public void After_Hard_becomes_Easy_looking_finds_a_boxed_creature()
        {
            // Hard rounds are repeated until one has a creature in a box, as each round is different.
            Play play = Hunting(Level.Hard);
            for (int i = 0; i < 20 && !play.Game.Round.Creatures.Any(c => c.InsideProp); i++)
            {
                play.FindAll();
                play.Game.PlayAgain();
            }
            HiddenCreature boxed = play.Game.Round.Creatures.First(creature => creature.InsideProp);

            for (int i = 0; i < 20; i++)
                play.StandBy(boxed, 1, looking: true);
            Assert.IsFalse(boxed.IsFound);

            play.Game.SetLevel(Level.Easy);
            for (int i = 0; i < 12; i++)
                play.StandBy(boxed, 1, looking: true);
            Assert.IsTrue(boxed.IsFound);
        }

        [Test]
        public void Looking_the_other_way_finds_nothing()
        {
            Play play = Hunting();
            for (int i = 0; i < 30; i++)
                play.StandBy(play.Game.Round.Creatures[0], 1, looking: false);

            Assert.IsFalse(play.Game.Round.Creatures[0].IsFound);
        }

        [Test]
        public void A_tap_from_too_far_gives_TooFar_and_no_find()
        {
            Play play = Hunting();
            var told = new List<CueKind>();
            foreach (Vec3 step in PracticeRooms.LivingRoom().Walk)
            {
                play.WalkTo(step);
                foreach (HiddenCreature creature in play.Game.Round.Creatures.Where(creature => Flat.Distance(step, creature.Pose.Position) > 2.05f))
                {
                    play.Tick(new SeekerLook(step, new Vec3(0, 1, 0), true));
                    play.Cues();
                    play.Game.Tap(creature.Id);
                    Cue cue = play.Cues().Single();
                    Assert.AreEqual(creature.Id, cue.CreatureId);
                    told.Add(cue.Kind);
                }
            }

            Assert.AreEqual(4, play.Game.Round.Left);
            // The second when something stands in between.
            CollectionAssert.AreEquivalent(new[] { CueKind.TooFar, CueKind.NotStraight }, told.Distinct());
        }

        [Test]
        public void How_near_is_measured_along_the_floor()
        {
            // A grown-up's iPad is 1.5 m above the floor, so a creature 1.6 m away along the floor is 2.2 m from it.
            Play play = Hunting();
            Vec3 p = play.Game.Round.Creatures[0].Pose.Position;
            play.WalkTo(new Vec3(p.X - 1.6f, p.Y + 1.5f, p.Z));
            play.Game.Tap(play.Game.Round.Creatures[0].Id);

            Assert.AreEqual(3, play.Game.Round.Left);
        }

        [Test]
        public void Tapping_a_found_creature_shows_its_trick_again()
        {
            Play play = Hunting();
            HiddenCreature creature = play.Game.Round.Creatures[0];
            play.StandBy(creature, 1);
            play.Game.Tap(creature.Id);
            play.StandBy(creature, 1);
            play.Wait(1.5);
            play.Game.Tap(creature.Id);

            CollectionAssert.AreEqual(new[] { CueKind.Found, CueKind.TrickAgain }, play.Cues().Select(cue => cue.Kind));
            Assert.AreEqual(3, play.Game.Round.Left);
        }

        [Test]
        public void Fifty_taps_in_one_frame_find_each_creature_at_most_once()
        {
            Play play = Hunting();
            HiddenCreature creature = play.Game.Round.Creatures[0];
            play.StandBy(creature, 1);
            for (int i = 0; i < 50; i++)
                play.Game.Tap(creature.Id);

            Assert.AreEqual(3, play.Game.Round.Left);
            Assert.AreEqual(CueKind.Found, play.Cues().Single().Kind, "a second tap in the same frame must not cut the find short");
        }

        [Test]
        public void A_tap_without_tracking_or_on_nothing_does_nothing()
        {
            Play play = Hunting();
            play.StandBy(play.Game.Round.Creatures[0], 1, tracking: false);
            play.Game.Tap(play.Game.Round.Creatures[0].Id);
            play.StandBy(play.Game.Round.Creatures[0], 1);
            play.Game.Tap(99);

            Assert.AreEqual(4, play.Game.Round.Left);
            Assert.IsEmpty(play.Cues());
        }

        [Test]
        public void The_last_find_starts_the_party()
        {
            Play play = Hunting();
            play.FindAll();

            Assert.AreEqual(GamePhase.Party, play.Game.Phase);
            CollectionAssert.AreEqual(new[] { CueKind.Found, CueKind.Found, CueKind.Found, CueKind.Found, CueKind.Party },
                play.Cues().Select(cue => cue.Kind));
        }

        [Test]
        public void Surfaces_seen_after_the_scan_change_nothing()
        {
            var seen = new List<RoomSurface>(PracticeRooms.LivingRoom().Surfaces);
            var play = new Play(new PracticeRoom("changing", seen, PracticeRooms.LivingRoom().Walk));
            play.Hunt();
            seen.Clear();
            play.FindAll();
            play.Game.PlayAgain();

            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.AreEqual(4, play.Game.Round.Creatures.Count);
        }

        [Test]
        public void Buttons_at_the_wrong_moment_do_nothing()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Game.FinishScan();
            play.Game.PlayAgain();
            play.Game.Tap(1);

            Assert.AreEqual(GamePhase.Start, play.Game.Phase);
            Assert.IsNull(play.Game.Round);
        }

        [Test]
        public void From_the_start_screen_the_scanned_room_can_be_played_again()
        {
            Play play = Hunting();
            play.Game.GoToStart();
            Assert.AreEqual(GamePhase.Start, play.Game.Phase);
            Assert.IsNull(play.Game.Round);

            play.Game.PlayAgain();
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
        }

        [Test]
        public void No_creature_exists_until_a_grown_up_has_held_the_button_for_two_seconds()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Game.FinishScan();
            play.Wait(10);

            Assert.AreEqual(GamePhase.Approving, play.Game.Phase);
            Assert.IsNull(play.Game.Round);
            Assert.IsNotEmpty(play.Game.Proposed.Ground.Places, "the area to show");
            Assert.AreEqual(0f, play.Game.Proposed.FloorY!.Value, 0.01f);

            play.Game.Solve();
            play.Game.HoldApprove(true);
            play.Wait(1.85);
            Assert.IsNull(play.Game.Round);
            Assert.That(play.Game.Approved, Is.InRange(0.9f, 0.99f));
            play.Wait(0.15);
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.IsNull(play.Game.Proposed);
        }

        [Test]
        public void Letting_go_or_losing_tracking_starts_the_two_seconds_again([Values] bool letsGo)
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Game.FinishScan();
            play.Game.Solve();
            play.Game.HoldApprove(true);
            play.Wait(1.5);
            if (letsGo)
            {
                play.Game.HoldApprove(false);
                play.Wait(0.2);
                play.Game.Solve();
                play.Game.HoldApprove(true);
            }
            else
            {
                play.Tick(new SeekerLook(play.Game.Look.Position, play.Game.Look.Forward, false));
                play.Tick(new SeekerLook(play.Game.Look.Position, play.Game.Look.Forward, true));
            }
            play.Wait(1.5);

            Assert.AreEqual(GamePhase.Approving, play.Game.Phase);
        }

        [Test]
        public void One_very_long_frame_is_not_two_seconds_of_holding()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Game.FinishScan();
            play.Game.Solve();
            play.Game.HoldApprove(true);
            play.Now += 2.1;
            play.Tick(play.Game.Look);

            Assert.AreEqual(GamePhase.Approving, play.Game.Phase);
        }

        [Test]
        public void Scan_again_is_the_other_choice()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Game.FinishScan();
            play.Game.ScanNow();
            play.Game.Solve();
            play.Game.HoldApprove(true);
            play.Wait(3);

            Assert.AreEqual(GamePhase.Scanning, play.Game.Phase);
            Assert.IsNull(play.Game.Proposed);
        }

        [Test]
        public void Creatures_are_only_put_in_the_approved_area([Values] Level level)
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Game.SetLevel(level);
            play.Scan();
            play.Game.FinishScan();
            List<Vec3> area = play.Game.Proposed.Ground.Places.ToList();
            play.Approve();

            for (int round = 0; round < 5; round++)
            {
                Assert.IsTrue(play.Game.Round.Creatures.All(creature => area.Any(p => Vec3.Distance(p, creature.Pose.Position) < 0.001f)));
                play.FindAll();
                play.Game.PlayAgain();
            }
        }

        [Test]
        public void The_scan_cannot_finish_while_tracking_is_lost()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Tick(new SeekerLook(play.Game.Look.Position, play.Game.Look.Forward, false));
            Assert.IsFalse(play.Game.CanFinishScan);
            play.Game.FinishScan();

            Assert.AreEqual(GamePhase.Scanning, play.Game.Phase);
        }

        [Test]
        public void A_jump_that_lasts_ends_the_scan()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Cues();
            var there = new SeekerLook(new Vec3(play.Game.Look.Position.X + 1.5f, 1.4f, play.Game.Look.Position.Z), new Vec3(0, 0, 1), true);
            for (int i = 0; i < 12; i++)
                play.Tick(there);

            Assert.AreEqual(GamePhase.AskingGrownUp, play.Game.Phase);
            CollectionAssert.AreEqual(new[] { CueKind.GrownUpAsked }, play.Cues().Select(cue => cue.Kind));
            play.Wait(3);
            Assert.IsEmpty(play.Cues(), "it ends once");
        }

        [Test]
        public void After_the_app_was_away_no_old_place_is_used_again(
            [Values(GamePhase.Start, GamePhase.Scanning, GamePhase.Approving, GamePhase.Hunting, GamePhase.Party)] GamePhase at)
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            if (at != GamePhase.Scanning)
                play.Game.FinishScan();
            if (at != GamePhase.Scanning && at != GamePhase.Approving)
                play.Approve();
            if (at == GamePhase.Start)
                play.Game.GoToStart();
            if (at == GamePhase.Party)
                play.FindAll();
            Assert.AreEqual(at, play.Game.Phase);
            play.Game.WasAway();

            Assert.IsFalse(play.Game.CanPlayAgain);
            Assert.IsFalse(play.Game.CanFinishScan);
            Assert.IsNull(play.Game.Proposed);
            Assert.AreEqual(at == GamePhase.Start || at == GamePhase.Party ? at : GamePhase.AskingGrownUp, play.Game.Phase);
        }

        [Test]
        public void The_big_button_never_ends_a_hunt_and_starts_only_one_round()
        {
            Play play = Hunting();
            HuntRound round = play.Game.Round;
            play.Wait(1);
            MainButton.Press(play.Game);
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.AreSame(round, play.Game.Round);

            play.Game.GoToStart();
            MainButton.Press(play.Game);
            Assert.AreEqual(GamePhase.Start, play.Game.Phase, "that press was not for this button");
            play.Wait(0.5);
            MainButton.Press(play.Game);
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
        }

        [Test]
        public void Done_pressed_twice_still_asks_the_grown_up()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            MainButton.Press(play.Game);
            MainButton.Press(play.Game);

            Assert.AreEqual(GamePhase.Approving, play.Game.Phase);
            Assert.IsTrue(play.Cues().Any(cue => cue.Kind == CueKind.ApprovalAsked));
        }

        [Test]
        public void Going_to_the_start_twice_is_the_same_as_once()
        {
            Play play = Hunting();
            play.Game.GoToStart();
            play.Game.GoToStart();

            CollectionAssert.AreEqual(new[] { CueKind.WentToStart }, play.Cues().Select(cue => cue.Kind));
        }

        [Test]
        public void Tapping_a_found_creature_all_the_time_lets_each_trick_end()
        {
            Play play = Hunting();
            HiddenCreature creature = play.Game.Round.Creatures[0];
            for (int i = 0; i < 31; i++)
            {
                play.StandBy(creature, 1);
                play.Game.Tap(creature.Id);
            }

            // 3 seconds: found at once, then a trick at 1.5 and 3.0 seconds.
            CollectionAssert.AreEqual(new[] { CueKind.Found, CueKind.TrickAgain, CueKind.TrickAgain }, play.Cues().Select(cue => cue.Kind));
        }

        [Test]
        public void The_grown_up_is_told_in_few_words_what_the_colors_mean_and_what_only_a_person_can_see()
        {
            string words = ApprovalWords.Text;
            foreach (string word in new[] { "GROWN-UP", "hide on green", "led over yellow", "Block off stairs, stoves, fireplaces and gates", "can't see heat",
                "miss stairs and glass", "Green or yellow on a bed or table? Scan again.", "Green or yellow by a drop or something hot? Block it off, or scan again and stay 2 big steps away", "Solve the sum, then hold the button" })
                StringAssert.Contains(word, words);
            string[] all = words.Split(new[] { ' ', '\n', '\u2022' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.LessOrEqual(all.Length, 70, "it is read by somebody with a child beside them");
            foreach (string sentence in words.Split('.', '?', ':', '\n'))
                Assert.LessOrEqual(sentence.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length, 16, sentence);
        }

        [Test]
        public void Nothing_is_approved_before_the_area_is_drawn()
        {
            var play = new Play(PracticeRooms.LivingRoom());
            play.Scan();
            play.Game.FinishScan();
            play.Game.Solve();
            play.Game.HoldApprove(true);
            int frames = 0;
            for (; !play.Game.IsAreaReady; frames++)
            {
                Assert.AreEqual(0, play.Game.Approved, "held while there was nothing to look at");
                play.Wait(0.01);
            }
            Assert.Greater(frames, 1, "it is there at once, so this shows nothing");
            Assert.Less(play.Game.Approved, 0.1f);
        }

        [Test]
        public void A_jump_right_after_a_scan_started_starts_it_again()
        {
            // The surfaces may have been seen from the old place already. Nobody walked yet, so nothing is said about a lost place.
            var game = new HuntGame(Species.All, 1);
            var none = new List<RoomSurface>();
            void Stand(double from, double to, float x)
            {
                for (double now = from; now < to; now += 0.1)
                    game.Tick(now, new SeekerLook(new Vec3(x, 1.4f, 0), new Vec3(0, 0, 1), true), none);
            }
            Stand(0, 0.25, 0);
            game.ScanNow();
            game.TryTakeCue(out _);
            Stand(0.3, 2, 3);

            Assert.IsTrue(game.TryTakeCue(out Cue cue));
            Assert.AreEqual(CueKind.ScanStarted, cue.Kind);
            Stand(2, 6, 3);
            Assert.IsFalse(game.TryTakeCue(out _), "once is enough");
        }
    }
}
