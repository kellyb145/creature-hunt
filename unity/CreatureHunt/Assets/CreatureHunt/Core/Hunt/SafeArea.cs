using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>The floor near where someone walked while scanning. Creatures go nowhere else.</summary>
    public sealed class SafeArea
    {
        public const float Reach = 1.0f;
        const float StepLength = 0.25f;

        // Farther than anyone walks between two readings, which come 0.3 s apart.
        const float Jump = 0.5f;
        const int SteadyReadings = 3;
        const float Cell = 0.1f;

        readonly List<Vec3> steps = new List<Vec3>();
        readonly HashSet<(int, int)> cells = new HashSet<(int, int)>();

        // Readings in a row that agree with each other but not yet with the walk.
        readonly List<Vec3> doubtful = new List<Vec3>();
        Vec3 last;
        bool jumpedAtTheStart;

        public IReadOnlyList<Vec3> Steps => steps;

        /// <summary>Square metres of floor within reach of the walk, each counted once.</summary>
        public float WalkedArea => cells.Count * Cell * Cell;

        /// <summary>
        /// Takes in where the iPad is. The first place, and any place after a sudden jump, counts only once three readings in a
        /// row agree on it. Gives true when a jump turned out to last: the iPad now measures from somewhere else, so every
        /// place from before was forgotten, and the surfaces seen before are worth nothing either.
        /// </summary>
        /// <param name="isWatched">True when a PlaceGuard saw the whole way here, so that a long step is only a fast one.</param>
        public bool AddStep(Vec3 ipad, bool isWatched = false)
        {
            if (!IsFinite(ipad.X) || !IsFinite(ipad.Y) || !IsFinite(ipad.Z))
                return false;
            // Near the walk and near the doubtful readings too: it does not show which of them is right, so the doubt stays.
            bool isUnclear = doubtful.Count > 0 && IsNear(doubtful[doubtful.Count - 1], ipad);
            if (steps.Count > 0 && (isWatched || IsNear(last, ipad) && !isUnclear))
            {
                doubtful.Clear();
                Keep(ipad);
                return false;
            }

            if (doubtful.Count > 0 && !isUnclear)
            {
                doubtful.Clear();
                jumpedAtTheStart |= steps.Count == 0;
            }
            doubtful.Add(ipad);
            if (doubtful.Count < SteadyReadings)
                return false;

            bool jumped = steps.Count > 0 || jumpedAtTheStart;
            jumpedAtTheStart = false;
            steps.Clear();
            cells.Clear();
            foreach (Vec3 step in doubtful)
                Keep(step);
            doubtful.Clear();
            return jumped;
        }

        public bool Contains(Vec3 p)
        {
            foreach (Vec3 step in steps)
                if (Flat.Distance(step, p) <= Reach)
                    return true;
            return false;
        }

        /// <summary>True when a place is within reach of some step with no wall between the two.</summary>
        public bool CanReach(Vec3 p, IEnumerable<RoomSurface> walls)
        {
            foreach (Vec3 step in steps)
                if (Flat.Distance(step, p) <= Reach && !IsBlocked(step, p, walls))
                    return true;
            return false;
        }

        static bool IsBlocked(Vec3 from, Vec3 to, IEnumerable<RoomSurface> walls)
        {
            foreach (RoomSurface wall in walls)
                if (Flat.Crosses(from, to, wall))
                    return true;
            return false;
        }

        static bool IsNear(Vec3 a, Vec3 b) => Flat.Distance(a, b) <= Jump && Math.Abs(a.Y - b.Y) <= Jump;

        void Keep(Vec3 step)
        {
            last = step;
            if (steps.Count > 0 && Flat.Distance(steps[steps.Count - 1], step) < StepLength)
                return;
            steps.Add(step);
            int reach = (int)Math.Ceiling(Reach / Cell);
            int middleX = (int)Math.Floor(step.X / Cell), middleZ = (int)Math.Floor(step.Z / Cell);
            for (int x = middleX - reach; x <= middleX + reach; x++)
                for (int z = middleZ - reach; z <= middleZ + reach; z++)
                    if (Flat.Distance(step, new Vec3((x + 0.5f) * Cell, 0, (z + 0.5f) * Cell)) <= Reach)
                        cells.Add((x, z));
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
