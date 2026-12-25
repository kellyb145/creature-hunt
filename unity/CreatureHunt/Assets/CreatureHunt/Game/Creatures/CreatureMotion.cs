using UnityEngine;

namespace CreatureHunt.Game
{
    public enum Move { Idle, Peek, Found, Trick, TooFar, Dance }

    /// <summary>
    /// How one creature moves, as plain numbers that a body then shows. It never leaves its place: it only goes up, turns,
    /// leans and stretches.
    /// </summary>
    public sealed class CreatureMotion
    {
        public const float FoundSeconds = 1.25f;
        public const float PeekSeconds = 1.6f;
        const float TooFarSeconds = 0.9f;
        const float FoundMeters = 0.3f;
        const float TrickMeters = 0.085f;
        const float PeekMeters = 0.06f;
        const float DanceBeatsPerSecond = 2.2f;

        // Two creatures side by side should not breathe and blink together.
        readonly float ahead;
        float since;

        // Degrees it is turned away from how it was hidden, to face the child. And of the turn being made: where it began, and
        // how far it goes.
        float facing, turnsFrom, turnsBy;

        public CreatureMotion(int number) => ahead = number * 1.7f;

        public Move Move { get; private set; }

        /// <summary>What it does when a move has ended: Idle, or Dance at the party.</summary>
        public Move Rest { get; private set; }

        /// <summary>Its own clock, in seconds.</summary>
        public float Time { get; private set; }

        /// <summary>Meters off the floor.</summary>
        public float Up { get; private set; }

        /// <summary>Degrees about the upright axis.</summary>
        public float Turn { get; private set; }

        /// <summary>Degrees to the side.</summary>
        public float Lean { get; private set; }

        /// <summary>How tall it is made, where 1 is as it was modelled. It gets wider as it gets lower.</summary>
        public float Stretch { get; private set; } = 1;

        /// <summary>From 0 to 1: how far the arms are up and the wings open.</summary>
        public float Joy { get; private set; }

        /// <summary>From 0 to 1: how far it has come up from behind or out of its prop.</summary>
        public float Peek { get; private set; }

        /// <summary>
        /// Where the child is, in degrees from the way the creature was hidden. Each spin ends facing there, also when the child
        /// walks on meanwhile.
        /// </summary>
        public float ChildAt { get; set; }

        public void Play(Move move)
        {
            turnsFrom = facing;
            turnsBy = Mathf.DeltaAngle(facing, ChildAt);
            Move = move;
            since = 0;
            if (move == Move.Dance)
                Rest = Move.Dance;
        }

        /// <summary>Dances from now on, once the move it is making has ended.</summary>
        public void DanceWhenDone()
        {
            Rest = Move.Dance;
            if (Move == Move.Idle || Move == Move.Peek)
                Play(Move.Dance);
        }

        public void Tick(float seconds)
        {
            Time += seconds;
            since += seconds;
            float length = Move switch
            {
                Move.Found => FoundSeconds,
                Move.Trick => FoundSeconds,
                Move.TooFar => TooFarSeconds,
                Move.Peek => PeekSeconds,
                _ => float.PositiveInfinity,
            };
            if (since >= length)
            {
                if (Move == Move.Found || Move == Move.Trick)
                    facing = turnsFrom + turnsBy;
                since -= length;
                Move = Rest;
                length = float.PositiveInfinity;
            }

            float t = Time + ahead;
            Up = Joy = Peek = 0;
            Turn = facing + 5.7f * Mathf.Sin(t * 0.7f);
            Lean = 1.4f * Mathf.Sin(t * 1.2f);
            Stretch = 1 + 0.018f * Mathf.Sin(t * 2.4f);
            switch (Move)
            {
                case Move.Found:
                    Hop(since / length, FoundMeters);
                    break;
                case Move.Trick:
                    Hop(since / length, TrickMeters);
                    break;
                case Move.TooFar:
                    Wiggle(since / length);
                    break;
                case Move.Peek:
                    Peek = Mathf.SmoothStep(0, 1, Mathf.Min(since, length - since) / 0.35f);
                    Up = PeekMeters * Peek;
                    break;
                case Move.Dance:
                    Dance();
                    break;
            }
        }

        // Down, up with one turn, and a small bounce after landing.
        void Hop(float part, float meters)
        {
            const float jump = 0.16f, land = 0.72f;
            Joy = Mathf.Sin(Mathf.PI * Mathf.Clamp01(part * 1.05f));
            float before = facing, air = Mathf.Clamp01((part - jump) / (land - jump));
            Up = 4 * air * (1 - air) * meters;
            // Once round, and on to where the child is.
            float turned = air * air * (3 - 2 * air);
            turnsBy += Mathf.DeltaAngle(turnsFrom + turnsBy, ChildAt);
            facing = turnsFrom + turnsBy * turned;
            Turn += facing - before + 360 * turned;
            float after = (part - land) / (1 - land);
            Stretch = part < jump ? 1 - 0.24f * Mathf.Sin(part / jump * Mathf.PI / 2)
                : part < land ? Mathf.Lerp(0.8f, 1.1f, (part - jump) / 0.1f)
                : 1 - 0.2f * Mathf.Sin(after * Mathf.PI * 2) * (1 - after);
        }

        void Wiggle(float part)
        {
            float strength = Mathf.Sin(Mathf.PI * part);
            Turn += 14 * strength * Mathf.Sin(part * 6 * Mathf.PI);
            Lean += 7 * strength * Mathf.Sin(part * 6 * Mathf.PI);
            Joy = 0.25f * strength;
        }

        void Dance()
        {
            float beat = since * DanceBeatsPerSecond * Mathf.PI, strength = Mathf.Clamp01(since / 0.4f);
            Up = 0.04f * strength * Mathf.Abs(Mathf.Sin(beat));
            Turn += 28 * strength * Mathf.Sin(beat / 2);
            Lean += 5 * strength * Mathf.Sin(beat);
            Stretch -= 0.06f * strength * Mathf.Cos(beat * 2);
            Joy = strength * (0.55f + 0.25f * Mathf.Sin(beat));
        }
    }
}
