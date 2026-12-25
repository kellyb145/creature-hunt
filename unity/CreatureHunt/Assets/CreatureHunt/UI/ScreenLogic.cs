using CreatureHunt.Core;

namespace CreatureHunt.UI
{
    public enum UiRole { None, Host, Guest }

    public enum ScreenButton { Scan, SaveRoom, ReopenRoom, Host, Join, PlaceCreature, Measure, Results }

    /// <summary>Everything the screen knows right now that decides which buttons work and what message shows.</summary>
    public struct ScreenFacts
    {
        public bool CameraUnavailable;
        public UiRole Role;
        public SharedState State;
        public string PeerOsVersion;
        public ReopenState Reopen;
        public bool IsRecognized;
        public bool IsTracking;
        public bool CanSave;
        public bool EverTogether;
        public bool AimingAtSurface;
        public bool HasCreature;
        public bool SavedRoomExists;
        public bool Busy;
    }

    public struct ButtonState
    {
        public bool Enabled;
        public string Reason;
    }

    /// <summary>Which buttons can work right now. A button that cannot is greyed out, never hidden, and says why.</summary>
    public static class ButtonRules
    {
        const string BusyReason = "Working on it. Wait a moment.";
        const string CameraReason = "The camera is off. See the message at the top.";
        const string AimReason = "Aim the dot at a surface the iPad has found.";

        public static ButtonState For(ScreenButton button, ScreenFacts f)
        {
            if (button == ScreenButton.Results)
                return Yes();
            if (f.Busy)
                return No(BusyReason);

            switch (button)
            {
                case ScreenButton.Scan:
                case ScreenButton.Join:
                    return f.CameraUnavailable ? No(CameraReason) : Yes();

                case ScreenButton.ReopenRoom:
                    if (!f.SavedRoomExists) return No("No saved room yet. Scan one and tap Save room first.");
                    // A second tap would throw away the try that is running and start its clock again.
                    if (f.Reopen == ReopenState.Waiting) return No("Wait for this try to finish (up to 30 seconds).");
                    // Straight after launch ARKit is still starting, and that start could be taken for finding the room.
                    if (f.Reopen == ReopenState.Idle && !f.IsTracking) return No("Wait until the status line says ARKit: tracking.");
                    return Yes();

                case ScreenButton.SaveRoom:
                    if (f.Role == UiRole.Guest) return No("Only the first iPad saves rooms.");
                    if (!f.CanSave) return No(ScreenMessages.For(Problem.NotSeenEnough));
                    if (!f.IsRecognized) return No("Wait until the iPad is tracking the room.");
                    return Yes();

                case ScreenButton.Host:
                    if (f.CameraUnavailable) return No(CameraReason);
                    if (!f.CanSave) return No("The iPad has not seen enough of the room to share it yet.");
                    if (!f.IsRecognized) return No("Wait until the iPad is tracking the room.");
                    return Yes();

                case ScreenButton.PlaceCreature:
                    if (f.Role == UiRole.Guest) return No("Only the first iPad places the creature.");
                    if (!f.IsRecognized) return No("Scan or reopen a room first.");
                    if (!f.AimingAtSurface) return No(AimReason);
                    return Yes();

                case ScreenButton.Measure:
                    if (!f.EverTogether) return No("Measure works once both iPads have been Together.");
                    if (!f.IsRecognized) return No("This iPad has lost the room. Look around until it finds it again.");
                    if (!f.HasCreature) return No("Place the creature first.");
                    if (!f.AimingAtSurface) return No(AimReason);
                    return Yes();

                default:
                    return No("Not available.");
            }
        }

        /// <summary>One line naming each greyed button and why. Empty when everything works.</summary>
        public static string WhyGreyed(ScreenFacts facts)
        {
            var text = new System.Text.StringBuilder();
            foreach (ScreenButton button in System.Enum.GetValues(typeof(ScreenButton)))
            {
                ButtonState state = For(button, facts);
                if (state.Enabled)
                    continue;
                if (text.Length > 0)
                    text.Append("   ");
                text.Append(Name(button)).Append(": ").Append(state.Reason);
            }
            return text.ToString();
        }

        public static string Name(ScreenButton button)
        {
            switch (button)
            {
                case ScreenButton.SaveRoom: return "Save room";
                case ScreenButton.ReopenRoom: return "Reopen room";
                case ScreenButton.PlaceCreature: return "Place creature";
                default: return button.ToString();
            }
        }

        static ButtonState Yes() => new ButtonState { Enabled = true, Reason = string.Empty };

        static ButtonState No(string reason) => new ButtonState { Enabled = false, Reason = reason };
    }

    /// <summary>What Results shows, so that a try-out needs no computer to read the app's own log.</summary>
    public static class ResultsPage
    {
        public static string For(string log, string guards, string speeds) => log
            + "\n\nHow smooth each hunt was, the newest first:\n" + (speeds == "" ? new SpeedLog().ToText() : speeds)
            + "\n\nWhat paused or ended a hunt, the newest first:\n" + (guards == "" ? "Nothing yet" : guards);
    }

    /// <summary>Decides which problem message shows, if any.</summary>
    public sealed class ProblemWatcher
    {
        public const double LocalNetworkSilentSeconds = 20;

        double? connectingSince;
        string peerVersion = string.Empty;

        public Problem? Current { get; private set; }

        public string Text => Current.HasValue ? ScreenMessages.For(Current.Value, peerVersion) : string.Empty;

        public void Update(double now, ScreenFacts facts)
        {
            // iOS does not say when the local network is refused, so a pairing that stays in Connecting is taken to mean it.
            if (facts.State == SharedState.Connecting)
                connectingSince ??= now;
            else
                connectingSince = null;
            peerVersion = facts.PeerOsVersion ?? string.Empty;

            if (facts.CameraUnavailable)
                Current = Problem.CameraDenied;
            else if (facts.State == SharedState.SameRole)
                Current = facts.Role == UiRole.Guest ? Problem.SameRoleJoin : Problem.SameRoleHost;
            else if (facts.State == SharedState.VersionMismatch)
                Current = Problem.VersionMismatch;
            else if (facts.State == SharedState.MapRefused)
                Current = Problem.MapRefused;
            else if (connectingSince.HasValue && now - connectingSince.Value >= LocalNetworkSilentSeconds)
                Current = Problem.LocalNetworkSilent;
            else if (facts.Reopen == ReopenState.TimedOut && !facts.IsRecognized)
                Current = Problem.RoomNotRecognized;
            else
                Current = null;
        }
    }

    /// <summary>The small line for the bare test: what ARKit and the pairing report right now, for the tester's screenshots.</summary>
    public static class StatusLine
    {
        public static string Format(bool tracking, string notTrackingReason, SharedState? state, int roomNumber, int peers)
        {
            string arKit = tracking ? "tracking" : $"not tracking ({notTrackingReason})";
            string shared = state.HasValue ? state.Value.ToString() : "none";
            return $"ARKit: {arKit} | Shared: {shared} | Room {roomNumber} | Peers {peers}";
        }
    }
}
