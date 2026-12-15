namespace CreatureHunt.Core
{
    /// <summary>
    /// The link to the other iPad. While it is connected, messages arrive whole and in order. Send does nothing when nobody
    /// is connected, and throws IOException for every failure. A message can still be lost without an error when the link
    /// drops, and PeerCount may miss a drop that lasted less than one look at it.
    /// </summary>
    public interface IPeerLink
    {
        int PeerCount { get; }
        void Start();
        void Stop();
        void Send(byte[] data);
        bool TryReceive(out byte[] data);
    }

    /// <summary>The iPad's own picture of the room.</summary>
    public interface IRoomTracker
    {
        string OsVersion { get; }

        /// <summary>True only while this iPad knows where it is in the room it holds now.</summary>
        bool IsRecognized { get; }

        /// <summary>
        /// Changes every time positions start to mean something else: a map applied, a fresh scan, a reopened room or a reset.
        /// </summary>
        int RoomNumber { get; }

        /// <summary>
        /// Switches to this map. IsRecognized is false when it returns and turns true once the room is recognized.
        /// Gives false, and changes nothing, when iPadOS cannot use the map. Never throws.
        /// </summary>
        bool TryApplyMap(byte[] map);
    }
}
