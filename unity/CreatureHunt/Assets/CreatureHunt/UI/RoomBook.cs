using System;
using CreatureHunt.Core;

namespace CreatureHunt.UI
{
    /// <summary>Remembers which saved room this iPad is looking at, so saving again adds to it instead of making another.</summary>
    public sealed class RoomBook
    {
        string id;
        int saveCount;

        public void StartedFresh()
        {
            id = null;
            saveCount = 0;
        }

        public void Reopened(RoomInfo info)
        {
            id = info.Id;
            saveCount = info.SaveCount;
        }

        /// <summary>What the next save should hold. Nothing counts until Commit, so a failed save does not use up a number.</summary>
        public RoomInfo Next(string osVersion, DateTimeOffset nowUtc, int planeCount, PoseData? creature)
        {
            return new RoomInfo
            {
                Id = id ?? Guid.NewGuid().ToString("D"),
                OsVersion = osVersion,
                SavedUtc = nowUtc,
                SaveCount = saveCount + 1,
                PlaneCount = planeCount,
                Creature = creature,
            };
        }

        public void Commit(RoomInfo saved)
        {
            id = saved.Id;
            saveCount = saved.SaveCount;
        }
    }
}
