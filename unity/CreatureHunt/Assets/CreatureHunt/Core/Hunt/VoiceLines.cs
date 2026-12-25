using System;

namespace CreatureHunt.Core
{
    /// <summary>Everything the game says out loud. Children who play it cannot read yet.</summary>
    public enum VoiceLine
    {
        Welcome, ScanFloor, ScanSafe, ScanMore, ScanDone, CheckArea, HuntStart, Found, FollowArrow, ComeCloser,
        LookUp, LostLook, Rescan, Easy, Medium, Hard, Short, Normal, Long, Party, CameraOff, FloorInDoubt, TouchIt,
    }

    public static class VoiceLines
    {
        /// <param name="species">Needed for Found only.</param>
        public static string Text(VoiceLine line, string species = "") => line switch
        {
            VoiceLine.Welcome => "Let's go on a creature hunt!",
            VoiceLine.ScanFloor => "Grown-ups first. Walk slowly and show me the floor.",
            VoiceLine.ScanSafe => "Leave out stairs, pools and roads.",
            VoiceLine.ScanMore => "Show me a little more of the room.",
            VoiceLine.ScanDone => "All ready!",
            VoiceLine.CheckArea => "Grown-up, please look at the green and the yellow floor. Children will be led there. If all is safe, do the sum and hold the button.",
            VoiceLine.HuntStart => "The creatures are hiding. Go find them!",
            VoiceLine.Found => $"You found the {Species.SpokenName(species)}!",
            VoiceLine.FollowArrow => "Follow the arrow!",
            VoiceLine.ComeCloser => "You see it! Go a little closer.",
            VoiceLine.TouchIt => "It's right here! Touch it!",
            VoiceLine.LookUp => "Look up! Watch where you walk.",
            VoiceLine.LostLook => "Hold on. Look around slowly.",
            VoiceLine.Rescan => "Let's look at the room again.",
            VoiceLine.Easy => "Easy.",
            VoiceLine.Medium => "Medium.",
            VoiceLine.Hard => "Hard.",
            VoiceLine.Short => "A little hunt.",
            VoiceLine.Normal => "A medium hunt.",
            VoiceLine.Long => "A big hunt.",
            VoiceLine.Party => "You found them all! Hooray!",
            VoiceLine.CameraOff => "I can't see. Please get a grown-up.",
            VoiceLine.FloorInDoubt => "I can't tell which is the floor. Please scan again, away from stairs, beds and tables.",
            _ => throw new ArgumentOutOfRangeException(nameof(line), line, null),
        };

        /// <summary>Lines about safety are always said to the end.</summary>
        public static bool IsSafety(VoiceLine line) => line == VoiceLine.CameraOff || line == VoiceLine.LookUp || line == VoiceLine.LostLook || line == VoiceLine.Rescan;
    }
}
