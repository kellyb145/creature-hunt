using System;

namespace CreatureHunt.Core
{
    /// <summary>Everything the game says out loud. Children who play it cannot read yet.</summary>
    public enum VoiceLine
    {
        Welcome, ScanFloor, ScanSafe, ScanMore, ScanDone, CheckArea, HuntStart, Found, FollowArrow, ComeCloser,
        LookUp, LostLook, Easy, Medium, Hard, Short, Normal, Long, Party, CameraOff, FloorInDoubt, TouchIt,
        CallGrownUp, GetGrownUp, ScanLost, HoldUp, CallAfterLoss, CallAfterBreak, HoldArea,
    }

    public static class VoiceLines
    {
        /// <param name="species">Needed for Found only.</param>
        public static string Text(VoiceLine line, string species = "") => line switch
        {
            VoiceLine.Welcome => "Hello! Welcome to the creature hunt!",
            VoiceLine.ScanFloor => "Grown-up, please walk slowly and show me the floor.",
            VoiceLine.ScanSafe => "Grown-up, please leave out stairs, pools and roads.",
            VoiceLine.ScanMore => "Grown-up, please show me a little more of the room.",
            VoiceLine.ScanDone => "Grown-up, I have seen enough. Please press the green button.",
            VoiceLine.CheckArea => "Grown-up, keep me up, facing the floor. Creatures hide on green. Children may be led over yellow. Block off stairs, gates and anything hot. If all is safe, solve the sum.",
            VoiceLine.HoldArea => "Grown-up, look at all the green and yellow floor once more. If all is safe, hold the green button.",
            VoiceLine.HuntStart => "The creatures are hiding. Go find them!",
            VoiceLine.Found => $"You found the {Species.SpokenName(species)}!",
            VoiceLine.FollowArrow => "Follow the arrow!",
            VoiceLine.ComeCloser => "You see it! Go a little closer.",
            VoiceLine.TouchIt => "It's right here! Touch it!",
            VoiceLine.LookUp => "Look up! Watch where you walk.",
            VoiceLine.LostLook => "Stand still. Look around slowly.",
            VoiceLine.ScanLost => "Grown-up, I have lost my place. Please stand still and point me around slowly.",
            // Before every scan. Whoever holds the iPad may be a child, who must not walk about to look for somebody, and must not
            // hear which button to hold.
            VoiceLine.CallGrownUp => "Please stand still and call a grown-up! Grown-up, please solve the sum on the screen.",
            VoiceLine.CallAfterLoss => "Please stand still and call a grown-up! Grown-up, I lost my place, so the room must be scanned again. Please solve the sum on the screen.",
            VoiceLine.CallAfterBreak => "Please stand still and call a grown-up! Grown-up, the game was interrupted, so the room must be scanned again. Please solve the sum on the screen.",
            VoiceLine.GetGrownUp => "Stop! Please stand still and call a grown-up.",
            VoiceLine.HoldUp => "Stand still. Hold me up a little!",
            VoiceLine.Easy => "Easy.",
            VoiceLine.Medium => "Medium.",
            VoiceLine.Hard => "Hard.",
            VoiceLine.Short => "A little hunt.",
            VoiceLine.Normal => "A medium hunt.",
            VoiceLine.Long => "A big hunt.",
            VoiceLine.Party => "You found them all! Hooray!",
            VoiceLine.CameraOff => "I can't see. Please stand still and call a grown-up.",
            VoiceLine.FloorInDoubt => "Grown-up, I can't tell which is the floor. Please scan again, away from stairs, beds and tables.",
            _ => throw new ArgumentOutOfRangeException(nameof(line), line, null),
        };

        /// <summary>Lines about safety are always said to the end.</summary>
        public static bool IsSafety(VoiceLine line) => line == VoiceLine.LookUp || line == VoiceLine.LostLook
            || IsWarning(line);

        /// <summary>Lines that somebody has to hear now, each time: nothing else keeps a child from walking on.</summary>
        public static bool IsWarning(VoiceLine line) => line == VoiceLine.CameraOff || line == VoiceLine.CallGrownUp
            || line == VoiceLine.CallAfterLoss || line == VoiceLine.CallAfterBreak || line == VoiceLine.GetGrownUp;

        /// <summary>Lines that make a child walk. They are wrong as soon as there is nothing to walk to.</summary>
        public static bool IsInvitation(VoiceLine line) => line == VoiceLine.HuntStart || line == VoiceLine.FollowArrow || line == VoiceLine.ComeCloser
            || line == VoiceLine.TouchIt;
    }
}
