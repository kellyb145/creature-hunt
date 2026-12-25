using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class ScanProgressTests
    {
        static RoomModel After(PracticeRoom room, int steps)
        {
            var safe = new SafeArea();
            for (int i = 0; i < steps; i++)
                safe.AddStep(room.Walk[i], isWatched: i > 2);
            return new RoomModel(room.Surfaces, safe);
        }

        static SafeArea OneStep()
        {
            var one = new SafeArea();
            for (int i = 0; i < 3; i++)
                one.AddStep(new Vec3(0, 1.4f, 0));
            Assert.AreEqual(1, one.Steps.Count);
            return one;
        }

        [Test]
        public void An_empty_scan_shows_nothing_and_one_step_is_no_more()
        {
            Assert.AreEqual(0, new ScanProgress().Fill(new RoomModel(new List<RoomSurface>(), new SafeArea()), 0, false));
            // One place already has 3.1 square meters within reach.
            Assert.AreEqual(0, new ScanProgress().Fill(new RoomModel(PracticeRooms.LivingRoom().Surfaces, OneStep()), 0, false), 0.02f);
            Assert.LessOrEqual(new ScanProgress().Fill(new RoomModel(new List<RoomSurface>(), OneStep()), 50, true), 0.5f, "no floor in sight");
        }

        [Test]
        public void It_looks_full_only_when_a_round_can_be_played()
        {
            RoomModel walked = After(PracticeRooms.LivingRoom(), PracticeRooms.LivingRoom().Walk.Count);
            Assert.AreEqual(ScanProgress.MostBeforeReady, new ScanProgress().Fill(walked, 1000, false), 0.001f);
            Assert.AreEqual(1, new ScanProgress().Fill(walked, 1000, true));
            Assert.Less(new ScanProgress().Fill(walked, 39, true), 1);
        }

        [Test]
        public void In_each_playable_room_the_first_steps_do_not_fill_it_and_the_whole_walk_does()
        {
            foreach (PracticeRoom room in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
            {
                var progress = new ScanProgress();
                bool wasReady = false;
                float fill = 0;
                for (int steps = 1; steps <= room.Walk.Count; steps++)
                {
                    RoomModel model = After(room, steps);
                    bool isReady = HuntMaker.CanPlay(model, Level.Easy, room.Walk[steps - 1], 4);
                    fill = progress.Fill(model, model.Ways.HidingPlaces.Count, isReady);
                    if (isReady && !wasReady)
                        Assert.Less(fill, 0.95f, room.Name + ": full as soon as it can be played");
                    if (!isReady && !wasReady)
                        Assert.LessOrEqual(fill, ScanProgress.MostBeforeReady, room.Name);
                    wasReady |= isReady;
                }
                Assert.AreEqual(1, fill, room.Name);
            }
        }

        [Test]
        public void Scan_fill_never_goes_down_while_walking()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            var progress = new ScanProgress();
            float last = 0;
            for (int steps = 1; steps <= room.Walk.Count; steps++)
            {
                RoomModel model = After(room, steps);
                // The number of spots does go down when the iPad sees one more thing in the way.
                int spots = steps % 7 == 0 ? 0 : model.Ground.Places.Count;
                float fill = progress.Fill(model, spots, steps % 5 != 0);
                Assert.That(fill, Is.InRange(last, 1f));
                last = fill;
            }
            Assert.AreEqual(1, last);
        }
    }
}
