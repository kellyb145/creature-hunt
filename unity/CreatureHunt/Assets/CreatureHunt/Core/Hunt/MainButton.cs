namespace CreatureHunt.Core
{
    /// <summary>
    /// The one button that means something else in each phase. A second press right after a change was meant for the button
    /// as it was before, such as Stop pressed twice, so it does nothing.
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
                        game.StartScan();
                    break;
                case GamePhase.Scanning:
                    game.FinishScan();
                    break;
                default:
                    game.GoToStart();
                    break;
            }
        }
    }
}
