using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class SpotPickerTests
    {
        static readonly Vec3[] NoRecent = new Vec3[0];

        static Vec3 SeekerIn(PracticeRoom room) => room.Walk[room.Walk.Count - 1];

        static IReadOnlyList<Spot> SpotsIn(PracticeRoom room) => SpotFinder.Find(RoomModelTests.ModelOf(room), SeekerIn(room));

        static double Apart(Vec3 a, Vec3 b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));

        static double Closest(IReadOnlyList<Spot> picked)
        {
            double closest = double.PositiveInfinity;
            for (int i = 0; i < picked.Count; i++)
                for (int j = 0; j < i; j++)
                    closest = Math.Min(closest, Apart(picked[i].Pose.Position, picked[j].Pose.Position));
            return closest;
        }

        static Spot OpenSpot(float x, float z) =>
            new Spot(new PoseData(new Vec3(x, 0, z), 0, 0, 0, 1), Band.Open, SurfaceKind.Floor, PropKind.None, false);

        [Test]
        public void Spots_are_a_metre_apart_in_a_big_room()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            foreach (Level level in Enum.GetValues(typeof(Level)))
                for (int seed = 0; seed < 200; seed++)
                {
                    IReadOnlyList<Spot> picked = SpotPicker.Pick(spots, level, 4, SeekerIn(room), seed, NoRecent);
                    Assert.AreEqual(4, picked.Count);
                    Assert.GreaterOrEqual(Closest(picked), 0.999);
                }
        }

        [Test]
        public void A_small_room_gets_closer_spots_then_fewer()
        {
            PracticeRoom room = PracticeRooms.SmallRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 50; seed++)
            {
                IReadOnlyList<Spot> picked = SpotPicker.Pick(spots, Level.Easy, 8, SeekerIn(room), seed, NoRecent);
                Assert.That(picked.Count, Is.InRange(2, 7));
                Assert.GreaterOrEqual(Closest(picked), 0.699);
            }
        }

        [Test]
        public void Closer_spots_are_used_only_when_needed()
        {
            // Three spots 0.8 m apart in a row: two fit a metre apart, three need the closer spacing.
            var spots = new[] { OpenSpot(0, 0), OpenSpot(0.8f, 0), OpenSpot(1.6f, 0) };
            var far = new Vec3(20, 1.4f, 0);

            Assert.GreaterOrEqual(Closest(SpotPicker.Pick(spots, Level.Easy, 2, far, 1, NoRecent)), 0.999);
            Assert.AreEqual(3, SpotPicker.Pick(spots, Level.Easy, 3, far, 1, NoRecent).Count);
        }

        [Test]
        public void Easy_uses_only_open_spots()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 200; seed++)
                Assert.IsTrue(SpotPicker.Pick(spots, Level.Easy, 8, SeekerIn(room), seed, NoRecent).All(spot => spot.Band == Band.Open));
        }

        [Test]
        public void Medium_uses_no_tricky_spots()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 50; seed++)
                Assert.IsFalse(SpotPicker.Pick(spots, Level.Medium, 6, SeekerIn(room), seed, NoRecent).Any(spot => spot.Band == Band.Tricky));
        }

        [Test]
        public void Hard_uses_its_hardest_spots_for_half()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 50; seed++)
            {
                IReadOnlyList<Spot> picked = SpotPicker.Pick(spots, Level.Hard, 6, SeekerIn(room), seed, NoRecent);
                Assert.AreEqual(6, picked.Count);
                Assert.GreaterOrEqual(picked.Count(spot => spot.Band == Band.Tricky), 3);
            }
        }

        [Test]
        public void The_same_seed_gives_the_same_spots()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            IEnumerable<Vec3> Places(int seed) =>
                SpotPicker.Pick(spots, Level.Hard, 6, SeekerIn(room), seed, NoRecent).Select(spot => spot.Pose.Position);

            CollectionAssert.AreEqual(Places(7), Places(7));
            CollectionAssert.AreNotEqual(Places(7), Places(8));
        }

        [Test]
        public void Nothing_pops_up_at_the_childs_feet_when_there_is_room()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 200; seed++)
                foreach (Spot spot in SpotPicker.Pick(spots, Level.Easy, 4, SeekerIn(room), seed, NoRecent))
                    Assert.GreaterOrEqual(Apart(spot.Pose.Position, SeekerIn(room)), 0.999);
        }

        [Test]
        public void Recent_spots_are_avoided_when_there_is_room()
        {
            PracticeRoom room = PracticeRooms.LivingRoom();
            IReadOnlyList<Spot> spots = SpotsIn(room);
            for (int seed = 0; seed < 50; seed++)
            {
                List<Vec3> recent = SpotPicker.Pick(spots, Level.Easy, 4, SeekerIn(room), seed, NoRecent)
                    .Select(spot => spot.Pose.Position).Take(2).ToList();
                foreach (Spot spot in SpotPicker.Pick(spots, Level.Easy, 4, SeekerIn(room), seed + 1000, recent))
                    Assert.IsTrue(recent.All(place => Apart(place, spot.Pose.Position) > 0.5));
            }
        }

        [Test]
        public void When_only_recent_spots_are_left_they_are_used()
        {
            var spots = new[] { OpenSpot(0, 0), OpenSpot(2, 0) };
            Vec3[] recent = { new Vec3(0, 0, 0), new Vec3(2, 0, 0) };

            Assert.AreEqual(2, SpotPicker.Pick(spots, Level.Easy, 2, new Vec3(20, 1.4f, 0), 1, recent).Count);
        }

        [Test]
        public void The_check_button_and_the_press_agree_in_the_tiniest_rooms()
        {
            int offered = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var random = new Random(seed);
                var spots = new List<Spot>();
                for (int x = 0; x < 3; x++)
                    for (int z = 0; z < 3; z++)
                        if (random.Next(3) > 0)
                            foreach (Band band in new[] { Band.Open, Band.Tucked, Band.Tricky }.Where(_ => random.Next(3) == 0))
                                spots.Add(new Spot(new PoseData(new Vec3(x * 0.25f + 0.1f, 0, z * 0.25f), 0, 0, 0, 1), band, SurfaceKind.Floor, PropKind.None, false));
                foreach (Level level in new[] { Level.Easy, Level.Medium, Level.Hard })
                    foreach (int count in new[] { 1, 2, 4, 8 })
                    {
                        bool isOffered = SpotPicker.HasEnough(spots, level, count);
                        offered += isOffered ? 1 : 0;
                        Assert.AreEqual(isOffered, SpotPicker.Pick(spots, level, count, new Vec3(0, 1.4f, 0), seed, NoRecent).Count >= Math.Min(2, count),
                            $"seed {seed}, {level}, {count}");
                    }
            }
            Assert.Greater(offered, 500);
        }
    }
}
