using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>A sum such as 7 x 6 with several answers, which a grown-up solves and a small child does not.</summary>
    public sealed class GrownUpSum
    {
        public const int AnswerCount = 6;

        const int Smallest = 6, Largest = 9;

        public int A { get; }
        public int B { get; }
        public int Product => A * B;
        public string Question => $"{A} x {B}";

        /// <summary>The right answer and wrong ones near it, in an order that changes.</summary>
        public IReadOnlyList<int> Answers { get; }

        public GrownUpSum(Random random)
        {
            A = random.Next(Smallest, Largest + 1);
            B = random.Next(Smallest, Largest + 1);
            // Mistakes a person could make, so that the right one does not stand out.
            var wrong = new[] { (A - 1) * B, (A + 1) * B, A * (B - 1), A * (B + 1), Product - 10, Product + 10, Product - 2, Product + 2, Product - 1, Product + 1 };
            Answers = wrong.Distinct().OrderBy(_ => random.Next()).Take(AnswerCount - 1).Append(Product).OrderBy(_ => random.Next()).ToArray();
        }
    }
}
