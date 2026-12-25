namespace CreatureHunt.Core
{
    public enum Problem
    {
        CameraDenied,
        LocalNetworkSilent,
        VersionMismatch,
        RoomNotRecognized,
        NotSeenEnough,
        SameRoleHost,
        SameRoleJoin,
        MapRefused,
    }

    /// <summary>The words for everything that can go wrong. Written for a grown-up testing the game.</summary>
    public static class ScreenMessages
    {
        public static string For(Problem problem, string detail = "")
        {
            switch (problem)
            {
                case Problem.CameraDenied:
                    return "Creature Hunt can't see. Open Settings, Apps, Creature Hunt, and turn on Camera.";
                case Problem.LocalNetworkSilent:
                    return "Can't find the other iPad. On both, open Settings, Apps, Creature Hunt, and check that Local Network is on.";
                case Problem.VersionMismatch:
                    return $"These iPads have different iPadOS versions (other iPad: {detail}). Update both, then try again.";
                case Problem.RoomNotRecognized:
                    return "This room doesn't look familiar. Try again where you started, or scan it fresh.";
                case Problem.NotSeenEnough:
                    return "Look around a bit more before saving.";
                case Problem.SameRoleHost:
                    return "Both iPads chose Host. On one of them, tap Join instead.";
                case Problem.SameRoleJoin:
                    return "Both iPads chose Join. On one of them, tap Host instead.";
                case Problem.MapRefused:
                    return "The other iPad couldn't use this room. On the first iPad, scan the room again, then tap Host.";
                default:
                    return string.Empty;
            }
        }
    }
}
