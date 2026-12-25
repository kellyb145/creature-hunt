using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Watches in every frame whether the iPad still measures from the same place. If it moves faster than a person, or was
    /// lost for long, every place from before may lie somewhere else in the real room.
    /// </summary>
    public sealed class PlaceGuard
    {
        /// <summary>A loss up to this long may go on as if nothing happened.</summary>
        public const double LongestLoss = 2.25;

        // Faster than anyone walks with an iPad in their hands, for the time when nobody could watch the way.
        const double WalkingSpeed = 1.5;

        // While it can be watched, a running child and a swinging arm are fine.
        const double RunningSpeed = 3.0;
        const double Margin = 0.25;

        // A shift can be spread over some frames, so each place is compared with all those of the last half second.
        const double Watched = 0.5;

        readonly List<(double at, Vec3 place)> recent = new List<(double, Vec3)>();
        bool wasLost;

        /// <summary>Takes the next place as the first one.</summary>
        public void Forget()
        {
            recent.Clear();
            wasLost = false;
        }

        /// <summary>Gives true when places from before must not be used any more. It then starts anew from here.</summary>
        public bool Tick(double now, Vec3 place, bool tracking)
        {
            bool isJump = recent.Count > 0 && IsJump(now, place, tracking);
            if (isJump)
                Forget();
            if (!tracking)
            {
                wasLost |= recent.Count > 0;
                return isJump;
            }
            if (wasLost)
                Forget();
            recent.RemoveAll(reading => now - reading.at > Watched);
            recent.Add((now, place));
            return isJump;
        }

        bool IsJump(double now, Vec3 place, bool tracking)
        {
            (double at, Vec3 place) last = recent[recent.Count - 1];
            double gap = now - last.at;
            if (gap > LongestLoss)
                return true;
            if (!tracking)
                return false;
            if (wasLost || gap > Watched)
                return !IsWithin(last.place, place, WalkingSpeed * gap);
            foreach ((double at, Vec3 before) in recent)
                if (now - at <= Watched && !IsWithin(before, place, RunningSpeed * (now - at)))
                    return true;
            return false;
        }

        static bool IsWithin(Vec3 a, Vec3 b, double distance) => Vec3.Distance(a, b) <= distance + Margin;
    }
}
