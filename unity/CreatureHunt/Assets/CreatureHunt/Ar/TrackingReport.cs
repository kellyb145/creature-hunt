using UnityEngine.XR.ARSubsystems;

namespace CreatureHunt.Ar
{
    /// <summary>What ARKit's tracking reports mean for recognizing a room.</summary>
    public static class TrackingReport
    {
        /// <summary>
        /// True when ARKit is starting over with a room. After a map is applied it reports Initializing, Relocalizing or
        /// both, until it has found the room. Other reasons are moments of poor tracking that say nothing about the map.
        /// </summary>
        public static bool IsStartingOver(NotTrackingReason reason)
        {
            return reason == NotTrackingReason.Relocalizing || reason == NotTrackingReason.Initializing;
        }
    }
}
