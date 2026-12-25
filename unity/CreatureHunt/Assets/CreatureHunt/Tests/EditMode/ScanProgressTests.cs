using System.Collections.Generic;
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

        [Test]
        public void An_empty_scan_shows_nothing_and_one_step_is_no_more()
        {
            Assert.AreEqual(0, new ScanProgress().Fill(new RoomModel(new List<RoomSurface>(), new SafeArea()), 0));
            // One place already has 3.1 square meters within reach.
            var one = new SafeArea();
            for (int i = 0; i < 3; i++)
                one.AddStep(new Vec3(0, 1.4f, 0));
            Assert.AreEqual(1, one.Steps.Count);
            Assert.AreEqual(0, new ScanProgress().Fill(new RoomModel(new List<RoomSurface>(), one), 0), 0.02f);
        }

        [Test]
        public void It_is_full_at_4_square_meters_and_12_spots_and_not_before()
        {
            RoomModel walked = After(PracticeRooms.LivingRoom(), PracticeRooms.LivingRoom().Walk.Count);
            Assert.Greater(walked.Safe.WalkedArea, 4);
            Assert.AreEqual(1, new ScanProgress().Fill(walked, 12));
            Assert.AreEqual(1, new ScanProgress().Fill(walked, 50));
            Assert.Less(new ScanProgress().Fill(walked, 11), 1);

            var one = new SafeArea();
            for (int i = 0; i < 3; i++)
                one.AddStep(new Vec3(0, 1.4f, 0));
            Assert.Less(new ScanProgress().Fill(new RoomModel(new List<RoomSurface>(), one), 50), 1);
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
                float fill = progress.Fill(model, spots);
                Assert.That(fill, Is.InRange(last, 1f));
                last = fill;
            }
            Assert.AreEqual(1, last);
        }
    }
}
