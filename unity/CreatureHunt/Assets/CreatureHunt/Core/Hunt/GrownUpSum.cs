using System;

namespace CreatureHunt.Core
{
    /// <summary>
    /// A sum such as 7 x 6 whose answer is typed, which a grown-up solves and a small child does not. After each wrong answer
    /// there is a new sum and a wait that gets longer, or tapping at random would soon be right.
    /// </summary>
    public sealed class GrownUpSum
    {
        /// <summary>How long nothing can be typed after the first wrong answer. It doubles each time.</summary>
        public const double SecondsAfterWrongAnswer = 10;

        const double LongestWait = 160;

        // Every answer has two digits, and never the same one twice, as when a child hits one key again and again.
        const int Smallest = 6, Largest = 9, Digits = 2;

        readonly Random random;
        int a, b;
        int wrongAnswers;
        double now;
        double nextAnswerAt = double.NegativeInfinity;

        public string Question => $"{a} x {b}";
        public int Answer => a * b;

        /// <summary>What was typed so far.</summary>
        public string Typed { get; private set; } = "";

        public bool IsRight { get; private set; }

        /// <summary>Seconds until something can be typed again, or 0.</summary>
        public double Wait => Math.Max(0, nextAnswerAt - now);

        public bool CanType => !IsRight && Wait == 0;

        public GrownUpSum(Random random)
        {
            this.random = random;
            Next();
        }

        public void Tick(double now) => this.now = now;

        /// <summary>Asks again, for something else or somebody else. The wait after a wrong answer goes on.</summary>
        public void Renew()
        {
            IsRight = false;
            Next();
        }

        public void Type(int digit)
        {
            if (digit < 0 || digit > 9)
                throw new ArgumentOutOfRangeException(nameof(digit), digit, null);
            if (CanType && Typed.Length < Digits)
                Typed += digit;
        }

        public void Delete()
        {
            if (CanType && Typed.Length > 0)
                Typed = Typed.Substring(0, Typed.Length - 1);
        }

        /// <summary>Takes what was typed as the answer. With fewer than two digits nobody is done typing.</summary>
        public void Enter()
        {
            if (!CanType || Typed.Length < Digits)
                return;
            if (Typed == Answer.ToString())
            {
                IsRight = true;
                wrongAnswers = 0;
                return;
            }
            nextAnswerAt = now + Math.Min(LongestWait, SecondsAfterWrongAnswer * Math.Pow(2, wrongAnswers));
            wrongAnswers++;
            Next();
        }

        void Next()
        {
            Typed = "";
            string before = Question;
            do
            {
                a = random.Next(Smallest, Largest + 1);
                b = random.Next(Smallest, Largest + 1);
            }
            while (Question == before);
        }
    }
}
