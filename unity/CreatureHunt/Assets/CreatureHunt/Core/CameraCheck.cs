namespace CreatureHunt.Core
{
    public static class CameraCheck
    {
        /// <summary>How long iPadOS's question about the camera may take before a missing permission counts as refused.</summary>
        public const double SecondsToAnswer = 3;

        /// <summary>
        /// True when the camera may not be used. ARKit never reports this as a tracking reason, so it comes from the
        /// permission itself. Until the question has been answered the permission is missing too, so wait a moment.
        /// </summary>
        public static bool IsBlocked(bool permissionGranted, double secondsRunning)
        {
            return !permissionGranted && secondsRunning >= SecondsToAnswer;
        }
    }
}
