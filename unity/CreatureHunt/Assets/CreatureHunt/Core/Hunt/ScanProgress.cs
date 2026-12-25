using System;

namespace CreatureHunt.Core
{
    /// <summary>How full the picture of the scan is. Make a new one for each scan.</summary>
    public sealed class ScanProgress
    {
        const float FullArea = 4f;
        const int FullSpots = 12;

        // This much floor is within reach before anyone has taken a step.
        const float AreaOfOneStep = (float)Math.PI * SafeArea.Reach * SafeArea.Reach;

        float fill;

        /// <summary>From 0 to 1, half for walking and half for spots. It never goes down.</summary>
        public float Fill(RoomModel room, int spots)
        {
            float walked = Part((room.Safe.WalkedArea - AreaOfOneStep) / (FullArea - AreaOfOneStep));
            fill = Math.Max(fill, (walked + Part((float)spots / FullSpots)) / 2);
            return fill;
        }

        static float Part(float value) => Math.Max(0, Math.Min(1, value));
    }
}
