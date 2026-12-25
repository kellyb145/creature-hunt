namespace CreatureHunt.Core
{
    /// <summary>
    /// What a grown-up reads before the first creature is hidden. The code cannot see a stairway that was never scanned, tell
    /// a stove from a table, or know what is hot, so only the grown-up can keep children from those.
    /// </summary>
    public static class ApprovalWords
    {
        public const string Text = "GROWN-UP: IS IT SAFE?\n"
            + "\u2022 Creatures hide on green. Children may be led over yellow.\n"
            + "\u2022 Block off stairs, stoves, fireplaces and gates. I can't see heat, and can miss stairs and glass.\n"
            + "\u2022 Green or yellow on a bed or table? Scan again.\n"
            + "\u2022 Green or yellow by a drop or something hot? Block it off, or scan again and stay 2 big steps away.\n"
            + "\u2022 Safe? Solve the sum, then hold the button.";
    }
}
