using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>Picks a round's hiding places from the spots a room has. Every spot it is given is already safe.</summary>
    public static class SpotPicker
    {
        const int Shuffles = 20;
        const float FromSeeker = 1.0f;
        const float FromRecent = 0.5f;
        const float WideApart = 1.0f;
        const float CloseApart = 0.7f;
        const float Rounding = 0.0005f;

        /// <summary>Gives up to count spots: fewer when the room has too few.</summary>
        public static IReadOnlyList<Spot> Pick(IReadOnlyList<Spot> spots, Level level, int count, Vec3 seeker, int seed, IReadOnlyList<Vec3> recent)
        {
            LevelRules rules = LevelRules.For(level);
            IReadOnlyList<Band> bands = rules.Bands;
            Band hardest = bands[bands.Count - 1];
            List<Spot> allowed = spots.Where(spot => bands.Contains(spot.Band)).ToList();
            List<Spot> awayFromRecent = allowed.Where(spot => recent.All(place => Flat.Distance(place, spot.Pose.Position) > FromRecent)).ToList();
            List<Spot> awayFromBoth = awayFromRecent.Where(spot => Flat.Distance(seeker, spot.Pose.Position) >= FromSeeker).ToList();
            List<Spot> farFromSeeker = awayFromBoth.Where(spot => Flat.Distance(seeker, spot.Pose.Position) >= rules.FromSeekerMeters).ToList();

            var random = new Random(seed);
            var best = new List<Spot>();
            // From what we want most to what we settle for. The next is tried only when the one before gave too few.
            foreach ((List<Spot> from, float apart) in new[]
                { (farFromSeeker, WideApart), (awayFromBoth, WideApart), (awayFromRecent, WideApart), (allowed, WideApart), (allowed, CloseApart) })
            {
                int bestScore = Score(best);
                for (int i = 0; i < Shuffles; i++)
                {
                    List<Spot> picked = PickOnce(Shuffled(from, random), apart);
                    if (Score(picked) <= bestScore)
                        continue;
                    best = picked;
                    bestScore = Score(picked);
                }
                if (best.Count >= count)
                    break;
            }
            // In a tiny room everything above can end with one creature in the middle, though two fit on either side of it.
            if (best.Count < Math.Min(2, count) && Pair(allowed) is List<Spot> pair)
                return pair;
            return best;

            int WantedHard() => (count + 1) / 2;

            // Most creatures first, then enough hard ones.
            int Score(List<Spot> picked) => picked.Count * 1000 + Math.Min(WantedHard(), picked.Count(spot => spot.Band == hardest));

            List<Spot> PickOnce(List<Spot> shuffled, float apart)
            {
                var picked = new List<Spot>();
                foreach (Spot spot in shuffled.Where(spot => spot.Band == hardest))
                    if (picked.Count < WantedHard() && Fits(picked, spot, apart))
                        picked.Add(spot);
                foreach (Spot spot in shuffled)
                    if (picked.Count < count && Fits(picked, spot, apart))
                        picked.Add(spot);
                return picked;
            }
        }

        /// <summary>Quick: true just when Pick would find enough spots for a round, which is two, or one when no more are asked for.</summary>
        public static bool HasEnough(IReadOnlyList<Spot> spots, Level level, int count)
        {
            IReadOnlyList<Band> bands = LevelRules.For(level).Bands;
            List<Spot> allowed = spots.Where(spot => bands.Contains(spot.Band)).ToList();
            return count == 1 ? allowed.Count > 0 : Pair(allowed) != null;
        }

        // Any two spots that are far enough apart, or null. In all but the tiniest rooms the first spot already has one.
        static List<Spot> Pair(List<Spot> allowed)
        {
            foreach (Spot spot in allowed)
                foreach (Spot other in allowed)
                    if (Fits(new List<Spot> { spot }, other, CloseApart))
                        return new List<Spot> { spot, other };
            return null;
        }

        static bool Fits(List<Spot> picked, Spot spot, float apart)
        {
            foreach (Spot other in picked)
                if (Flat.Distance(other.Pose.Position, spot.Pose.Position) < apart - Rounding)
                    return false;
            return true;
        }

        internal static List<T> Shuffled<T>(IEnumerable<T> items, Random random)
        {
            List<T> list = items.ToList();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
