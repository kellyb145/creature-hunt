using CreatureHunt.Core;

namespace CreatureHunt.Pretend
{
    /// <summary>What a grown-up does, for the robot and for tests.</summary>
    public static class GrownUp
    {
        /// <summary>Asks for a scan, solves the sum and holds the button at once.</summary>
        public static void ScanNow(this HuntGame game)
        {
            game.AskToScan();
            game.AgreeToScan();
        }

        /// <summary>Solves the sum and holds the button, when the game asks for a grown-up.</summary>
        public static void AgreeToScan(this HuntGame game)
        {
            game.Solve();
            game.StartScan();
        }

        /// <summary>Types the right answer, if somebody is asked for one.</summary>
        public static void Solve(this HuntGame game) => game.TypeAnswer(game.Sum?.Answer ?? 0);

        public static void TypeAnswer(this HuntGame game, int answer)
        {
            foreach (char digit in answer.ToString("00"))
                game.TypeDigit(digit - '0');
            game.EnterAnswer();
        }
    }
}
