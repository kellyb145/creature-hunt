using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>The creatures hidden for one round, and whether there are enough to play.</summary>
    public sealed class HuntPlan
    {
        const int Fewest = 2;

        public IReadOnlyList<HiddenCreature> Creatures { get; }
        public int Asked { get; }
        public bool CanPlay => Asked > 0 && Creatures.Count >= Math.Min(Fewest, Asked);

        public HuntPlan(IReadOnlyList<HiddenCreature> creatures, int asked)
        {
            Creatures = creatures;
            Asked = asked;
        }
    }

    public static class HuntMaker
    {
        /// <summary>Quick: true when a round of any size could be hidden in this room at this level.</summary>
        public static bool CanPlay(RoomModel room, Level level, Vec3 seeker) => SpotPicker.HasRoomForTwo(SpotFinder.Find(room, seeker), level);

        public static HuntPlan Make(RoomModel room, Level level, int count, Vec3 seeker, IReadOnlyList<string> species, int seed, IReadOnlyList<Vec3> recent)
        {
            if (species.Count == 0)
                throw new ArgumentException("There must be at least one species.", nameof(species));

            IReadOnlyList<Spot> spots = SpotPicker.Pick(SpotFinder.Find(room, seeker), level, count, seeker, seed, recent);
            float scale = LevelRules.For(level).CreatureScale;
            var random = new Random(seed);
            var left = new List<string>();
            var creatures = new List<HiddenCreature>();
            foreach (Spot spot in spots)
            {
                if (left.Count == 0)
                    left = SpotPicker.Shuffled(species, random);
                creatures.Add(new HiddenCreature(creatures.Count + 1, left[0], spot.Pose, spot.Band, spot.Prop, spot.InsideProp, scale));
                left.RemoveAt(0);
            }
            return new HuntPlan(creatures, count);
        }
    }
}
