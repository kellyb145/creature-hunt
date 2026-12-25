namespace CreatureHunt.Core
{
    /// <summary>
    /// The one big button: play, done scanning, or play again. A second press right after a change was meant for the button as
    /// it was before, so it does nothing. It never ends a hunt.
    /// </summary>
    public static class MainButton
    {
        const double SecondsToSettle = 0.5;

        public static void Press(HuntGame game)
        {
            if (game.Now - game.PhaseSince < SecondsToSettle)
                return;
            switch (game.Phase)
            {
                case GamePhase.Start:
                case GamePhase.Party:
                    if (game.CanPlayAgain)
                        game.PlayAgain();
                    else
                        game.AskToScan();
                    break;
                case GamePhase.Scanning:
                    game.FinishScan();
                    break;
            }
        }
    }
}
