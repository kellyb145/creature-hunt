using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using CreatureHunt.Pretend;
using NUnit.Framework;
using UnityEngine;

namespace CreatureHunt.Tests
{
    public class SpeciesTests
    {
        static readonly string[] Nine = { "sprout", "spike", "bat", "furball", "jelly", "pear", "unicorn", "ladybug", "longneck" };

        [Test]
        public void Only_the_nine_finished_creatures_are_hunted()
        {
            CollectionAssert.AreEquivalent(Nine, Species.InHunt);
            Assert.AreEqual(21, Species.All.Count);
            CollectionAssert.IsSubsetOf(Species.InHunt, Species.All);
        }

        [Test]
        public void No_two_creatures_in_a_hunt_have_the_same_spoken_name() =>
            CollectionAssert.AllItemsAreUnique(Species.InHunt.Select(Species.SpokenName));

        // Through the game's own screen code, so that it cannot hand the game another list.
        [Test]
        public void A_big_hunt_has_eight_different_creatures_of_the_nine()
        {
            var holder = new GameObject("Hunt");
            try
            {
                HuntDirector director = holder.AddComponent<HuntDirector>();
                var seen = new HashSet<string>();
                for (int seed = 1; seed <= 5; seed++)
                {
                    director.NewGame(seed);
                    HuntGame game = director.Game;
                    game.SetSize(RoundSize.Long);
                    PracticeRoom room = PracticeRooms.LivingRoom();
                    var robot = new RobotPlayer(game, room);
                    for (double now = 0; now < 300 && game.Round == null; now += 0.1)
                    {
                        robot.Tick(now);
                        game.Tick(now, robot.Look, room.Surfaces);
                    }
                    string[] species = game.Round.Creatures.Select(creature => creature.Species).ToArray();
                    Assert.AreEqual(8, species.Length);
                    CollectionAssert.AllItemsAreUnique(species);
                    CollectionAssert.IsSubsetOf(species, Nine);
                    seen.UnionWith(species);
                }
                CollectionAssert.AreEquivalent(Nine, seen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
