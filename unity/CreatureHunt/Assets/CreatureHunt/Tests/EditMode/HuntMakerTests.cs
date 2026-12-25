using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Pretend;
using NUnit.Framework;

namespace CreatureHunt.Tests
{
    public class HuntMakerTests
    {
        static readonly Vec3[] NoRecent = new Vec3[0];
        static readonly string[] ThreeSpecies = { "cow", "fox", "deer" };

        static HuntPlan Make(PracticeRoom room, Level level, int count, int seed = 1) => HuntMaker.Make(RoomModelTests.ModelOf(room),
            level, count, room.Walk[room.Walk.Count - 1], ThreeSpecies, seed, NoRecent);

        [Test]
        public void Almost_nothing_to_stand_on_cannot_be_played()
        {
            foreach (Level level in Enum.GetValues(typeof(Level)))
                Assert.IsFalse(Make(PracticeRooms.AlmostNothing(), level, 4).CanPlay);
        }

        [Test]
        public void The_other_five_rooms_can_be_played_at_every_level()
        {
            foreach (PracticeRoom room in PracticeRooms.All().Where(room => room.Name != "AlmostNothing"))
                foreach (Level level in Enum.GetValues(typeof(Level)))
                    Assert.IsTrue(Make(room, level, 4).CanPlay, $"{room.Name} {level}");
        }

        [Test]
        public void No_species_repeats_until_all_were_used()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                IReadOnlyList<HiddenCreature> creatures = Make(PracticeRooms.LivingRoom(), Level.Easy, 6, seed).Creatures;

                Assert.AreEqual(6, creatures.Count);
                CollectionAssert.AreEquivalent(ThreeSpecies, creatures.Take(3).Select(creature => creature.Species));
                CollectionAssert.AreEquivalent(ThreeSpecies, creatures.Skip(3).Select(creature => creature.Species));
            }
        }

        [Test]
        public void One_left_to_hide_needs_only_one_spot()
        {
            // Only the middle is far enough from the edges.
            var room = new PracticeRoom("one place", new[] { RoomModelTests.Flat("floor", SurfaceKind.Floor, 0, 0, 0, 1.2f, 1.2f) },
                new[] { new Vec3(0, 1.4f, 0), new Vec3(0, 1.4f, 0), new Vec3(0, 1.4f, 0) });
            HuntPlan plan = Make(room, Level.Easy, 1);

            Assert.AreEqual(1, plan.Creatures.Count);
            Assert.IsTrue(plan.CanPlay);
        }

        [Test]
        public void Every_creature_has_its_own_number_and_the_levels_size()
        {
            HuntPlan plan = Make(PracticeRooms.LivingRoom(), Level.Hard, 6);

            Assert.AreEqual(6, plan.Asked);
            Assert.AreEqual(6, plan.Creatures.Select(creature => creature.Id).Distinct().Count());
            Assert.IsTrue(plan.Creatures.All(creature => creature.Scale == 0.7f && !creature.IsFound));
        }

        [Test]
        public void No_seed_breaks_a_safety_rule_in_any_room()
        {
            foreach (PracticeRoom room in PracticeRooms.All())
            {
                RoomModel model = RoomModelTests.ModelOf(room);
                foreach (Level level in Enum.GetValues(typeof(Level)))
                    for (int seed = 0; seed < 200; seed++)
                    {
                        IReadOnlyList<HiddenCreature> creatures = HuntMaker.Make(model, level, 8, room.Walk[seed % room.Walk.Count],
                            ThreeSpecies, seed, NoRecent).Creatures;
                        for (int i = 0; i < creatures.Count; i++)
                        {
                            Vec3 p = creatures[i].Pose.Position;
                            Assert.That(p.Y, Is.InRange(-0.001f, 0.901f), room.Name);
                            Assert.IsTrue(room.Walk.Any(step => Math.Sqrt(Math.Pow(step.X - p.X, 2) + Math.Pow(step.Z - p.Z, 2)) <= 1.001), room.Name);
                            for (int j = 0; j < i; j++)
                            {
                                Vec3 q = creatures[j].Pose.Position;
                                Assert.GreaterOrEqual(Math.Sqrt(Math.Pow(q.X - p.X, 2) + Math.Pow(q.Z - p.Z, 2)), 0.699, room.Name);
                            }
                        }
                    }
            }
        }
    }
}
