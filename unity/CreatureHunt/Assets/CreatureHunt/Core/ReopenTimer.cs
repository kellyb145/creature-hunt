using System;

namespace CreatureHunt.Core
{
    public enum ReopenState { Idle, Waiting, Recognized, TimedOut }

    /// <summary>Times how long a reopened room takes to be recognized. Recognized within 30 seconds counts; later does not.</summary>
    public sealed class ReopenTimer
    {
        public const double LimitSeconds = 30;

        double startedAt;
        ReopenState state = ReopenState.Idle;

        /// <summary>Seconds since Start at the last Tick. It stops counting once the answer is final.</summary>
        public double Seconds { get; private set; }

        public void Start(double now)
        {
            startedAt = now;
            Seconds = 0;
            state = ReopenState.Waiting;
        }

        /// <summary>Recognized and TimedOut are final until the next Start. Recognition after the limit is too late.</summary>
        public ReopenState Tick(double now, bool recognized)
        {
            if (state != ReopenState.Waiting)
                return state;
            if (double.IsNaN(now))
            {
                state = ReopenState.TimedOut;
                return state;
            }

            double elapsed = Math.Max(0, now - startedAt);
            Seconds = elapsed;
            if (elapsed > LimitSeconds)
                state = ReopenState.TimedOut;
            else if (recognized)
                state = ReopenState.Recognized;
            return state;
        }
    }
}
