namespace CreatureHunt.Core
{
    public enum GuardState { Fine, Lost, LostLong, MustRescan }

    /// <summary>
    /// What to tell the player while the iPad does not know its place. A short loss heals by itself. After any time away, or
    /// when the iPad has begun a new map, only a new scan helps, as everything may lie somewhere else. When places are really
    /// given up is decided by HuntGame and PlaceGuard, and that is sooner than LostLong.
    /// </summary>
    public sealed class TrackingGuard
    {
        const double SecondsUntilLost = 1;
        const double SecondsUntilLostLong = 20;

        double trackedAt = double.NaN;
        int roomNumber;
        bool expectsNewRoom;
        bool mustRescan;

        /// <summary>How long the iPad has not known its place.</summary>
        public double LostSeconds { get; private set; }

        public GuardState Tick(double now, bool tracking, int roomNumber = 0)
        {
            if (roomNumber != this.roomNumber)
            {
                this.roomNumber = roomNumber;
                mustRescan |= !expectsNewRoom;
                expectsNewRoom = false;
            }
            if (tracking || double.IsNaN(trackedAt))
                trackedAt = now;
            double lost = LostSeconds = now - trackedAt;
            if (mustRescan)
                return GuardState.MustRescan;
            return lost >= SecondsUntilLostLong ? GuardState.LostLong : lost >= SecondsUntilLost ? GuardState.Lost : GuardState.Fine;
        }

        public void WentAway(double now) => mustRescan = true;

        public void CameBack(double now, int roomNumber)
        {
            mustRescan = true;
            this.roomNumber = roomNumber;
            trackedAt = now;
        }

        /// <summary>The new scan has begun. It makes the room new once by itself.</summary>
        public void ScanStarted()
        {
            mustRescan = false;
            expectsNewRoom = true;
        }
    }
}
