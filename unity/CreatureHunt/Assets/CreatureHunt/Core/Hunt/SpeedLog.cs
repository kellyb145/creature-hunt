using System;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Tells whether a round ran smoothly, for a try-out on the older iPad. It passes when at least 95% of the frames took 40 ms
    /// or less and none took over 250 ms. The first five seconds do not count, as everything is still being made then. A round
    /// that was too short to tell never passes.
    /// </summary>
    public sealed class SpeedLog
    {
        const double SecondsLeftOut = 5, SecondsNeeded = 10;
        const double SmoothFrame = 0.040, LongestFrame = 0.250;
        const int SmoothPercent = 95;
        const double Rounding = 1e-6;

        double seconds, slowest;
        int frames, smoothFrames;
        bool isClockWrong;

        bool IsLongEnough => seconds - SecondsLeftOut >= SecondsNeeded - Rounding;

        public bool Passes => !isClockWrong && IsLongEnough && smoothFrames * 100L >= frames * (long)SmoothPercent && slowest <= LongestFrame + Rounding;

        /// <summary>Call once for each frame of the hunt, with how long it took.</summary>
        public void Add(double frameSeconds)
        {
            if (!(frameSeconds >= 0) || double.IsInfinity(frameSeconds))
            {
                isClockWrong = true;
                return;
            }
            bool counts = seconds >= SecondsLeftOut - Rounding;
            seconds += frameSeconds;
            if (!counts)
                return;
            frames++;
            if (frameSeconds <= SmoothFrame + Rounding)
                smoothFrames++;
            slowest = Math.Max(slowest, frameSeconds);
        }

        /// <summary>One line for a grown-up. Both numbers are rounded to the worse side, so that they never look better than they are.</summary>
        public string ToText()
        {
            if (isClockWrong)
                return "Speed: not measured, the clock was wrong";
            if (frames == 0)
                return "Speed: not measured";
            string slowestText = FormattableString.Invariant($"slowest {Math.Ceiling(slowest * 1000 - 0.001):0} ms");
            if (!IsLongEnough)
                return FormattableString.Invariant($"Speed: not measured for long enough ({Math.Floor(seconds - SecondsLeftOut):0} s), {slowestText}");
            return $"Speed: {smoothFrames * 100L / frames}% smooth, {slowestText}, {(Passes ? "passed" : "not passed")}";
        }
    }
}
