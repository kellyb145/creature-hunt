using System;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// How full the picture of the scan is. Make a new one for each scan. It is full once most of the floor in sight was walked,
    /// so that creatures hide all over the room and not only round the first few steps.
    /// </summary>
    public sealed class ScanProgress
    {
        /// <summary>It never gets past this while a round cannot be played yet, however far somebody walked.</summary>
        public const float MostBeforeReady = 0.85f;

        // A walk through the practice rooms ends at 7 to 18 square meters and 42 to 144 places.
        const float FullArea = 12f;
        const float PartOfFloor = 0.9f;
        const int FullSpots = 40;

        // This much floor is within reach before anyone has taken a step.
        const float AreaOfOneStep = (float)Math.PI * SafeArea.Reach * SafeArea.Reach;

        float fill;

        /// <summary>From 0 to 1, half for walking and half for places to hide. It never goes down.</summary>
        /// <param name="isReady">True once a round can be played here.</param>
        public float Fill(RoomModel room, int spots, bool isReady)
        {
            float floor = Math.Min(FullArea, PartOfFloor * room.Floors.Sum(surface => surface.Area));
            // Without any floor in sight there is nothing to be full of.
            float walked = floor <= AreaOfOneStep ? 0 : Part((room.Safe.WalkedArea - AreaOfOneStep) / (floor - AreaOfOneStep));
            float now = (walked + Part((float)spots / FullSpots)) / 2;
            fill = Math.Max(fill, isReady ? now : now * MostBeforeReady);
            return fill;
        }

        static float Part(float value) => Math.Max(0, Math.Min(1, value));
    }
}
