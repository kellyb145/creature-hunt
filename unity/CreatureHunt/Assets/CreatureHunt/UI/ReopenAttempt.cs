using System;
using CreatureHunt.Core;

namespace CreatureHunt.UI
{
    /// <summary>One try at reopening a saved room. When the timer gives its final answer the try goes in the test log, once.</summary>
    public sealed class ReopenAttempt
    {
        readonly TestLog log;
        readonly string device;
        readonly double roomAgeHours;
        readonly ReopenTimer timer = new ReopenTimer();
        bool logged;

        public ReopenAttempt(TestLog log, string device, double roomAgeHours)
        {
            this.log = log ?? throw new ArgumentNullException(nameof(log));
            this.device = device;
            this.roomAgeHours = roomAgeHours;
        }

        public ReopenState State { get; private set; } = ReopenState.Idle;

        public double Seconds => timer.Seconds;

        public void Begin(double now)
        {
            logged = false;
            timer.Start(now);
            State = ReopenState.Waiting;
        }

        public ReopenState Tick(double now, bool recognized)
        {
            State = timer.Tick(now, recognized);
            if (!logged && (State == ReopenState.Recognized || State == ReopenState.TimedOut))
            {
                logged = true;
                log.AddReopen(device, roomAgeHours, timer.Seconds, State == ReopenState.Recognized);
            }
            return State;
        }
    }
}
