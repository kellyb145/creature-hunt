using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Watches a few places of the approved area. The iPad keeps each of them on the same spot of the real room, so when its map
    /// is corrected they get other numbers. The creatures keep theirs, and are then somewhere else in the real room.
    /// </summary>
    public static class AreaWatch
    {
        const int Places = 4;

        /// <summary>How far a place may move away from where it was put.</summary>
        public const float MostMoved = 0.2f;

        /// <summary>A few places as far from each other as can be, as one part of the map can be corrected without the rest.</summary>
        public static IReadOnlyList<Vec3> Choose(IReadOnlyList<Vec3> area)
        {
            var chosen = new List<Vec3>();
            while (chosen.Count < Places && chosen.Count < area.Count)
                chosen.Add(chosen.Count == 0 ? area[0] : area.OrderByDescending(p => chosen.Min(other => Flat.Distance(p, other))).First());
            return chosen;
        }

        /// <param name="now">Where each of them is now, or no numbers for one the iPad cannot tell.</param>
        public static bool HasMoved(IReadOnlyList<Vec3> put, IReadOnlyList<Vec3> now) => Moved(put, now) > MostMoved;

        /// <summary>How far the one that moved most is from where it was put.</summary>
        public static float Moved(IReadOnlyList<Vec3> put, IReadOnlyList<Vec3> now)
        {
            float most = 0;
            if (put == null || now == null || put.Count != now.Count)
                return most;
            for (int i = 0; i < put.Count; i++)
            {
                float moved = Vec3.Distance(put[i], now[i]);
                // Without a number the comparison is false.
                if (moved > most)
                    most = moved;
            }
            return most;
        }
    }
}
