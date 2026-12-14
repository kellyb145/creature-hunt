namespace CreatureHunt.Core
{
    /// <summary>The link to the other iPad. Messages arrive whole and in order; Send does nothing when nobody is connected.</summary>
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
        bool IsRecognized { get; }
        void ApplyMap(byte[] map);
    }
}
