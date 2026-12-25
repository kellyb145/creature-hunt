namespace CreatureHunt.Core
{
    /// <summary>Tells once when a button was held long enough without a break.</summary>
    public sealed class HoldTimer
    {
        readonly float seconds;
        float held;
        bool isDone;

        public HoldTimer(float seconds) => this.seconds = seconds;

        public bool Tick(bool isHeld, float passed)
        {
            held = isHeld ? held + passed : 0;
            if (held < seconds)
            {
                isDone = false;
                return false;
            }
            bool isNew = !isDone;
            isDone = true;
            return isNew;
        }
    }
}
