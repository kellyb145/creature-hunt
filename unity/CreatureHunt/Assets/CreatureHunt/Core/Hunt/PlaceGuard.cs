using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Watches in every frame whether the iPad still measures from the same place. If it moves faster than a person, or was
    /// lost for long, every place from before may lie somewhere else in the real room. The same is true when many small
    /// corrections of the iPad's map, each too small to matter, have led away from the place it first measured from.
    /// </summary>
    public sealed class PlaceGuard
    {
        /// <summary>A loss up to this long may go on as if nothing happened.</summary>
        public const double LongestLoss = 2.25;

        /// <summary>How far all corrections together may lead away. Creatures keep 0.5 m from a drop, and a way 0.2 m from furniture.</summary>
        public const float MostCorrected = 0.2f;

        // Faster than anyone walks with an iPad in their hands, for the time when nobody could watch the way.
        const double WalkingSpeed = 1.5;

        // While it can be watched, a running child and a swinging arm are fine.
        const double RunningSpeed = 3.0;
        const double Margin = 0.25;

        // A shift can be spread over some frames, so each place is compared with all those of the last half second.
        const double Watched = 0.5;

        // A correction comes from one frame to the next. An arm needs some frames to become fast, at most 30 m/s in a second.
        const double SmallestKick = 0.05, StrongestArm = 30;

        // In a longer frame even a child that turns round looks sudden, unless it is also faster than anyone runs.
        const double ShortFrame = 0.04, Shaking = 0.02;

        // The iPad sometimes gives the same place twice and then catches up. Who moves faster than this did not stop dead.
        const double Moving = 0.3, SamePlace = 0.001;

        // The velocity is the one with which the iPad came to that place.
        readonly List<(double at, Vec3 place, Vec3 velocity)> recent = new List<(double, Vec3, Vec3)>();
        bool wasLost;
        Vec3 corrected;

        /// <summary>For the log: which rule gave the last true, and its number.</summary>
        public string Why { get; private set; } = "";

        /// <summary>Takes the next place as the first one.</summary>
        public void Forget()
        {
            recent.Clear();
            wasLost = false;
            corrected = default;
        }

        /// <summary>Gives true when places from before must not be used any more. It then starts anew from here.</summary>
        public bool Tick(double now, Vec3 place, bool tracking)
        {
            Vec3 velocity = default;
            bool isJump = recent.Count > 0 && (IsJump(now, place, tracking) || tracking && IsTooFarCorrected(now, place, out velocity));
            if (isJump)
                Forget();
            if (!tracking)
            {
                wasLost |= recent.Count > 0;
                return isJump;
            }
            if (wasLost)
                recent.Clear();
            wasLost = false;
            // They came one after the other, so the old ones are in front.
            int old = 0;
            while (old < recent.Count && now - recent[old].at > Watched)
                old++;
            recent.RemoveRange(0, old);
            recent.Add((now, place, isJump ? default : velocity));
            return isJump;
        }

        bool IsJump(double now, Vec3 place, bool tracking)
        {
            (double at, Vec3 place, Vec3) last = recent[recent.Count - 1];
            double gap = now - last.at;
            if (gap > LongestLoss)
            {
                Why = FormattableString.Invariant($"tracking lost for {gap:0.00} s, most {LongestLoss:0.00} s");
                return true;
            }
            if (!tracking)
                return false;
            if (wasLost || gap > Watched)
                return !IsWithin(last.place, place, WalkingSpeed * gap) && IsJumpFrom(last.place, gap);
            foreach ((double at, Vec3 before, _) in recent)
                if (now - at <= Watched && !IsWithin(before, place, RunningSpeed * (now - at)))
                    return IsJumpFrom(before, now - at);
            return false;

            bool IsJumpFrom(Vec3 before, double seconds)
            {
                Why = FormattableString.Invariant($"place jump of {Vec3.Distance(before, place):0.00} m in {seconds:0.00} s{(wasLost ? ", while tracking was lost" : "")}");
                return true;
            }
        }

        // Adds up what cannot have been a movement of the iPad. A correction that is taken back later is gone again.
        bool IsTooFarCorrected(double now, Vec3 place, out Vec3 velocity)
        {
            (double at, Vec3 place, Vec3 velocity) last = LastMovement(now, place);
            velocity = last.velocity;
            double gap = now - last.at;
            if (gap <= 0)
                return false;
            Vec3 step = Minus(place, last.place);
            if (wasLost || gap > Watched)
            {
                // Nobody saw the way, so only what is further than a person walks is surely a correction.
                double length = Length(step), tooFar = length - WalkingSpeed * gap;
                if (tooFar > 0)
                    corrected = Plus(corrected, step, tooFar / length);
                velocity = default;
            }
            else if (IsKick(step, Kick(now, place, last), gap))
            {
                corrected = Plus(corrected, Kick(now, place, last), 1);
            }
            else
            {
                velocity = Plus(default, step, 1 / gap);
            }
            if (!(Length(corrected) > MostCorrected))
                return false;
            Why = FormattableString.Invariant($"summed corrections of {Length(corrected):0.00} m, most {MostCorrected:0.00} m");
            return true;
        }

        // The last reading. When that one gave the place before it again, the one of the two from which this movement is smoother.
        (double at, Vec3 place, Vec3 velocity) LastMovement(double now, Vec3 place)
        {
            (double at, Vec3 place, Vec3 velocity) last = recent[recent.Count - 1];
            if (wasLost || recent.Count < 2)
                return last;
            (double at, Vec3 place, Vec3 velocity) before = recent[recent.Count - 2];
            bool isTwice = Vec3.Distance(before.place, last.place) < SamePlace && Length(before.velocity) > Moving;
            return isTwice && Length(Kick(now, place, before)) < Length(Kick(now, place, last)) ? before : last;
        }

        // How far the iPad is from where it would be if it had moved on as before.
        static Vec3 Kick(double now, Vec3 place, (double at, Vec3 place, Vec3 velocity) before) =>
            Plus(Minus(place, before.place), before.velocity, before.at - now);

        static bool IsKick(Vec3 step, Vec3 kick, double gap) =>
            Length(kick) > SmallestKick + StrongestArm * gap * gap
            && (gap < ShortFrame || Length(step) > RunningSpeed * gap + Shaking);

        static bool IsWithin(Vec3 a, Vec3 b, double distance) => Vec3.Distance(a, b) <= distance + Margin;
        static double Length(Vec3 v) => Vec3.Distance(default, v);
        static Vec3 Minus(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static Vec3 Plus(Vec3 a, Vec3 b, double times) => new Vec3((float)(a.X + b.X * times), (float)(a.Y + b.Y * times), (float)(a.Z + b.Z * times));
    }
}
