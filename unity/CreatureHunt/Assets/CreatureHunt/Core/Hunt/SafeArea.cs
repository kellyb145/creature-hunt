using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>The floor near where someone walked while scanning. Creatures go nowhere else.</summary>
    public sealed class SafeArea
    {
        public const float Reach = 1.0f;
        const float StepLength = 0.25f;
        const float Jump = 1.0f;
        const float SteadyWithin = 0.5f;
        const int SteadyReadings = 3;
        const float Cell = 0.1f;

        readonly List<Vec3> steps = new List<Vec3>();
        readonly HashSet<(int, int)> cells = new HashSet<(int, int)>();
        Vec3 jumpedTo;
        int jumpReadings;

        public IReadOnlyList<Vec3> Steps => steps;

        /// <summary>Square metres of floor within reach of the walk, each counted once.</summary>
        public float WalkedArea => cells.Count * Cell * Cell;

        /// <summary>
        /// Takes in where the iPad is. A sudden jump is usually the iPad losing its place for a moment, so it is held back
        /// until three readings in a row agree on it.
        /// </summary>
        public void AddStep(Vec3 ipad)
        {
            if (!IsFinite(ipad.X) || !IsFinite(ipad.Y) || !IsFinite(ipad.Z))
                return;
            if (steps.Count == 0)
            {
                Keep(ipad);
                return;
            }

            float moved = Flat.Distance(steps[steps.Count - 1], ipad);
            if (moved <= Jump)
            {
                jumpReadings = 0;
                if (moved >= StepLength)
                    Keep(ipad);
                return;
            }

            if (jumpReadings > 0 && Flat.Distance(jumpedTo, ipad) <= SteadyWithin)
            {
                jumpReadings++;
            }
            else
            {
                jumpedTo = ipad;
                jumpReadings = 1;
            }
            if (jumpReadings < SteadyReadings)
                return;
            jumpReadings = 0;
            Keep(ipad);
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

        void Keep(Vec3 step)
        {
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
