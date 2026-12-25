using System.Collections.Generic;

namespace CreatureHunt.Core
{
    public static class CatchRules
    {
        public const float TapMeters = 2.0f;
        public const float LookMeters = 1.5f;

        public static bool CanTap(float meters) => meters <= TapMeters;
    }

    /// <summary>Where a creature is on the screen, in pixels, and how far away it is in the room.</summary>
    public readonly struct ScreenTarget
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Y;
        public readonly float Meters;
        public readonly bool IsFound;

        public ScreenTarget(int id, float x, float y, float meters, bool isFound = false)
        {
            Id = id;
            X = x;
            Y = y;
            Meters = meters;
            IsFound = isFound;
        }
    }

    public static class TapPicker
    {
        /// <summary>
        /// The target nearest to the finger, if any is within the radius. Small fingers miss. One not found yet goes before one
        /// that was, however near that is.
        /// </summary>
        public static int? Pick(float x, float y, IReadOnlyList<ScreenTarget> targets, float radius) =>
            Pick(x, y, targets, radius, found: false) ?? Pick(x, y, targets, radius, found: true);

        static int? Pick(float x, float y, IReadOnlyList<ScreenTarget> targets, float radius, bool found)
        {
            int? best = null;
            double bestSquared = (double)radius * radius;
            foreach (ScreenTarget target in targets)
            {
                if (target.IsFound != found)
                    continue;
                double dx = (double)target.X - x, dy = (double)target.Y - y;
                double squared = dx * dx + dy * dy;
                if (squared > bestSquared || best != null && squared == bestSquared)
                    continue;
                best = target.Id;
                bestSquared = squared;
            }
            return best;
        }
    }

    /// <summary>On Easy, looking at a creature up close for a second finds it. Make a new one for each round.</summary>
    public sealed class LookTimer
    {
        const double SecondsToFind = 1.0;
        const double ForgivenSeconds = 0.3;
        const double Rounding = 1e-6;

        readonly HashSet<int> reported = new HashSet<int>();
        int? target;
        double since;
        double lastSeen;

        /// <summary>Returns the creature found by looking, once.</summary>
        public int? Tick(double now, Level level, int? lookingAt, float meters)
        {
            if (!LevelRules.For(level).FindsByLooking)
            {
                target = null;
                return null;
            }

            int? seen = lookingAt != null && meters <= CatchRules.LookMeters && !reported.Contains(lookingAt.Value) ? lookingAt : null;
            if (target != null && now - lastSeen > ForgivenSeconds + Rounding)
                target = null;
            if (target == null)
            {
                target = seen;
                since = now;
            }
            if (seen == null || seen != target)
                return null;

            lastSeen = now;
            if (now - since < SecondsToFind - Rounding)
                return null;
            reported.Add(seen.Value);
            target = null;
            return seen;
        }
    }
}
