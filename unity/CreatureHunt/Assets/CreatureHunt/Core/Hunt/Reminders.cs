namespace CreatureHunt.Core
{
    /// <summary>Says now and then that it is time for "Look up!", but only to a child who walks.</summary>
    public sealed class LookUpReminder
    {
        const double Seconds = 45;
        const float Meters = 3;
        const double SecondsAfterFind = 5;

        // Shaking hands are not walking.
        const float StepLength = 0.25f;

        double since = double.NaN;
        float walked;
        Vec3 lastStep;

        /// <summary>Call when the hunt goes on after a pause: how the child got here in the meantime does not count.</summary>
        public void GoOnFrom(Vec3 position) => lastStep = position;

        /// <summary>True in the one frame in which the reminder is due.</summary>
        /// <param name="lastFindAt">Negative infinity when nothing was found yet.</param>
        public bool Tick(double now, Vec3 position, double lastFindAt)
        {
            if (double.IsNaN(since))
            {
                since = now;
                lastStep = position;
            }
            float step = Flat.Distance(lastStep, position);
            if (step >= StepLength)
            {
                walked += step;
                lastStep = position;
            }
            if (now - since < Seconds || walked < Meters || now - lastFindAt < SecondsAfterFind)
                return false;
            since = now;
            walked = 0;
            return true;
        }
    }
}
