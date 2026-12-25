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
                Game.StartScan();
                foreach (Vec3 step in room.Walk)
                    for (int i = 0; i < 3; i++)
                        Tick(new SeekerLook(step, new Vec3(0, 0, 1), true));
                Wait(1);
            }

            public void Hunt()
            {
                Scan();
                Game.FinishScan();
                Assert.AreEqual(GamePhase.Hunting, Game.Phase);
            }

            // Stands to the side of a creature, at the creature's height, looking at it or away from it.
            public void StandBy(HiddenCreature creature, float meters, bool looking = false, bool tracking = true)
            {
                Vec3 p = creature.Pose.Position;
                Tick(new SeekerLook(new Vec3(p.X - meters, p.Y + 0.1f, p.Z), new Vec3(looking ? 1 : -1, 0, 0), tracking));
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
            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.AreEqual(4, play.Game.Round.Creatures.Count);
            CollectionAssert.AreEqual(new[] { CueKind.ScanStarted, CueKind.HuntStarted }, play.Cues().Select(cue => cue.Kind));
        }

        [Test]
        public void A_short_tracking_jump_during_the_scan_does_not_join_the_safe_area()
        {
            // Two floors: the one that is walked, and one 6 m away that is only seen.
            var room = new PracticeRoom("two floors", new[]
            {
                RoomModelTests.Flat("near", SurfaceKind.Floor, 0, 0, 0, 4, 4), RoomModelTests.Flat("far", SurfaceKind.Floor, 7, 0, 0, 3, 3),
            }, new[] { new Vec3(0, 1.4f, 0), new Vec3(0.5f, 1.4f, 0) });
            var play = new Play(room);
            play.Game.SetSize(RoundSize.Long);
            play.Game.StartScan();
            var here = new SeekerLook(new Vec3(0, 1.4f, 0), new Vec3(0, 0, 1), true);
            play.Tick(here);
            for (int i = 0; i < 6; i++)
                play.Tick(new SeekerLook(new Vec3(7, 1.4f, 0), new Vec3(0, 0, 1), true));
            play.Tick(new SeekerLook(new Vec3(7, 1.4f, 0), new Vec3(0, 0, 1), false));
            play.Tick(here);
            play.Wait(2);
            play.Game.FinishScan();

            Assert.AreEqual(GamePhase.Hunting, play.Game.Phase);
            Assert.IsTrue(play.Game.Round.Creatures.All(creature => creature.Pose.Position.X < 3));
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
            HiddenCreature creature = play.Game.Round.Creatures[0];
            play.StandBy(creature, 2.1f);
            play.Game.Tap(creature.Id);

            Assert.AreEqual(4, play.Game.Round.Left);
            Cue cue = play.Cues().Single();
            Assert.AreEqual(CueKind.TooFar, cue.Kind);
            Assert.AreEqual(creature.Id, cue.CreatureId);
        }

        [Test]
        public void How_near_is_measured_along_the_floor()
        {
            // A grown-up's iPad is 1.5 m above the floor, so a creature 1.6 m away along the floor is 2.2 m from it.
            Play play = Hunting();
            Vec3 p = play.Game.Round.Creatures[0].Pose.Position;
            play.Tick(new SeekerLook(new Vec3(p.X - 1.6f, p.Y + 1.5f, p.Z), new Vec3(-1, 0, 0), true));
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
    }
}
