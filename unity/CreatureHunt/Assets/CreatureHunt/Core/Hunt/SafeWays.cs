using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>A way along the floor that a child may be sent, from where the iPad is to a creature.</summary>
    public sealed class SafeWay
    {
        /// <summary>The corners of the way, from the iPad to the creature. Between two of them it goes straight.</summary>
        public IReadOnlyList<Vec3> Points { get; }

        public float Meters { get; }

        internal SafeWay(IReadOnlyList<Vec3> points)
        {
            Points = points;
            for (int i = 1; i < points.Count; i++)
                Meters += Flat.Distance(points[i - 1], points[i]);
        }

        /// <summary>The place this far along the way.</summary>
        public Vec3 At(float meters)
        {
            for (int i = 1; i < Points.Count; i++)
            {
                float length = Flat.Distance(Points[i - 1], Points[i]);
                if (meters <= length && length > 0)
                    return Between(Points[i - 1], Points[i], meters / length);
                meters -= length;
            }
            return Points[Points.Count - 1];
        }

        internal static Vec3 Between(Vec3 a, Vec3 b, float part) =>
            new Vec3(a.X + (b.X - a.X) * part, a.Y + (b.Y - a.Y) * part, a.Z + (b.Z - a.Z) * part);
    }

    /// <summary>
    /// Finds ways through a room that keep to the same ground as the footprints: floor that was seen, near where the grown-up
    /// walked, away from every drop, and never through a gate, a wall or furniture. When there is no such way there is none,
    /// however near the creature is.
    /// </summary>
    public sealed class SafeWays
    {
        // Half of SafeGround.Grid, so every place where a creature may be is a point of this grid too. A gap of 0.53 m
        // between two things is always found.
        internal const float Grid = SafeGround.Grid / 2;

        // Half of a child, who can also turn sideways.
        const float FromThings = 0.2f;

        // A child who has left the safe ground is led back over seen floor from at most this far.
        const float LongestWayBack = 1.5f;

        // Of the points where the safe ground can be reached, those up to this much further than the nearest are compared.
        const float WayBackSpread = 0.3f;
        const int MostWaysBackTried = 24;

        // Close by a wall the nearest safe point is often sideways. The way then cuts across to a point this far along.
        static readonly float[] CutsAcross = { 1.0f, 0.6f };

        const float LineStep = Grid / 2;
        const float OnGrid = 0.001f;
        static readonly (int x, int z)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

        /// <summary>A creature's place, with how far it is from every point of the grid.</summary>
        internal sealed class Goal
        {
            public Vec3 Place;
            public float[] Meters;
            public int[] Next;
        }

        /// <summary>Where the iPad is, and the points of the grid that can be reached straight from there.</summary>
        internal sealed class Start
        {
            public Vec3 From;
            public bool IsOnSafeGround;
            public List<int> Points = new List<int>();
        }

        readonly RoomModel room;
        readonly int firstX, firstZ, width, depth;
        readonly bool[] isSafe;
        readonly IEnumerator<bool> work;
        bool isDone;

        internal SafeWays(RoomModel room)
        {
            this.room = room;
            if (room.FloorY != null && room.Safe.Steps.Count > 0)
            {
                firstX = Index(room.Safe.Steps.Min(step => step.X) - SafeArea.Reach) - 1;
                firstZ = Index(room.Safe.Steps.Min(step => step.Z) - SafeArea.Reach) - 1;
                width = Index(room.Safe.Steps.Max(step => step.X) + SafeArea.Reach) + 2 - firstX;
                depth = Index(room.Safe.Steps.Max(step => step.Z) + SafeArea.Reach) + 2 - firstZ;
            }
            isSafe = new bool[width * depth];
            work = Work().GetEnumerator();
        }

        /// <summary>Does a small part of the work, so that it can be spread over many frames. Gives true when all is done.</summary>
        public bool Continue(int parts)
        {
            for (int i = 0; i < parts && !isDone; i++)
                isDone = !work.MoveNext();
            return isDone;
        }

        IEnumerable<bool> Work()
        {
            for (int i = 0; i < isSafe.Length; i++)
            {
                Vec3 p = PointAt(i);
                if (!room.Safe.Contains(p))
                    continue;
                isSafe[i] = (room.Floors.Any(floor => floor.Covers(p)) || IsSmallHole(p))
                    && SafeGround.IsClear(room.Raised, p, FromThings)
                    && SafeGround.IsClear(room.Uprights, p, FromThings)
                    && room.Ground.IsAwayFromDrops(p);
                yield return true;
            }
        }

        /// <summary>The safe way from a place to another, or null when there is none.</summary>
        public SafeWay Find(Vec3 from, Vec3 to) => Find(StartAt(from), GoalAt(to));

        /// <summary>Works out once how to get to a place from everywhere. Gives null when no safe way can end there.</summary>
        internal Goal GoalAt(Vec3 place)
        {
            Continue(int.MaxValue);
            int end = PointNear(place);
            if (end < 0 || !isSafe[end])
                return null;
            var goal = new Goal { Place = place, Meters = new float[isSafe.Length], Next = new int[isSafe.Length] };
            for (int i = 0; i < isSafe.Length; i++)
                goal.Meters[i] = float.PositiveInfinity;
            goal.Meters[end] = Flat.Distance(PointAt(end), place);
            goal.Next[end] = -1;
            var open = new SortedSet<(float meters, int point)> { (goal.Meters[end], end) };
            while (open.Count > 0)
            {
                (float meters, int point) nearest = open.Min;
                open.Remove(nearest);
                foreach ((int x, int z) in Sides)
                {
                    int next = Beside(nearest.point, x, z);
                    // Past a corner only when both points beside it are safe too.
                    if (next < 0 || !isSafe[next] || x != 0 && z != 0 && !(isSafe[Beside(nearest.point, x, 0)] && isSafe[Beside(nearest.point, 0, z)]))
                        continue;
                    float meters = nearest.meters + (x != 0 && z != 0 ? Grid * 1.41421356f : Grid);
                    if (meters >= goal.Meters[next])
                        continue;
                    open.Remove((goal.Meters[next], next));
                    goal.Meters[next] = meters;
                    goal.Next[next] = nearest.point;
                    open.Add((meters, next));
                }
            }
            return goal;
        }

        internal Start StartAt(Vec3 from)
        {
            Continue(int.MaxValue);
            // A place that is no number is nowhere.
            var start = new Start { From = from };
            if (float.IsNaN(from.X + from.Z) || float.IsInfinity(from.X + from.Z))
                return start;
            start.IsOnSafeGround = IsLineSafe(from, from);
            if (!start.IsOnSafeGround)
            {
                FindWaysBack(start);
                return start;
            }
            (int x1, int x2, int z1, int z2) = Square(from);
            start.Points.Add(Point(x1, z1));
            start.Points.Add(Point(x2, z1));
            start.Points.Add(Point(x1, z2));
            start.Points.Add(Point(x2, z2));
            return start;
        }

        /// <summary>How far it is to a creature along a safe way, or infinity when there is none.</summary>
        internal float MetersTo(Start start, Goal goal)
        {
            if (goal == null)
                return float.PositiveInfinity;
            if (start.IsOnSafeGround && IsLineSafe(start.From, goal.Place))
                return Flat.Distance(start.From, goal.Place);
            int first = Best(start, goal);
            return first < 0 ? float.PositiveInfinity : Flat.Distance(start.From, PointAt(first)) + goal.Meters[first];
        }

        internal SafeWay Find(Start start, Goal goal)
        {
            int first = goal == null ? -1 : Best(start, goal);
            if (first < 0)
                return null;
            var all = new List<Vec3>();
            for (int point = first; point >= 0; point = goal.Next[point])
                all.Add(PointAt(point));
            all.Add(goal.Place);

            var way = new List<Vec3> { start.From };
            int at = 0;
            if (!start.IsOnSafeGround)
                way.Add(all[at++]);
            while (at < all.Count)
            {
                // The farthest point that can be reached in a straight line. The next one always can.
                int farthest = all.Count - 1;
                while (farthest > at && !IsLineSafe(way[way.Count - 1], all[farthest]))
                    farthest--;
                if (Flat.Distance(way[way.Count - 1], all[farthest]) > OnGrid || farthest == all.Count - 1)
                    way.Add(all[farthest]);
                at = farthest + 1;
            }
            var found = new SafeWay(way);
            return start.IsOnSafeGround ? found : CutAcross(found);
        }

        SafeWay CutAcross(SafeWay way)
        {
            foreach (float meters in CutsAcross)
            {
                if (meters >= way.Meters)
                    continue;
                Vec3 to = way.At(meters);
                if (!room.Ground.CanGoBack(way.Points[0], to))
                    continue;
                var shorter = new List<Vec3> { way.Points[0], to };
                float passed = 0;
                for (int i = 1; i < way.Points.Count; i++)
                {
                    passed += Flat.Distance(way.Points[i - 1], way.Points[i]);
                    if (passed > meters + OnGrid)
                        shorter.Add(way.Points[i]);
                }
                return new SafeWay(shorter);
            }
            return way;
        }

        int Best(Start start, Goal goal)
        {
            int best = -1;
            float bestMeters = float.PositiveInfinity;
            foreach (int point in start.Points)
            {
                float meters = Flat.Distance(start.From, PointAt(point)) + goal.Meters[point];
                if (meters >= bestMeters)
                    continue;
                best = point;
                bestMeters = meters;
            }
            return best;
        }

        // From beside a wall, or from floor that nobody checked: straight back to the nearest safe points.
        void FindWaysBack(Start start)
        {
            int middleX = Index(start.From.X), middleZ = Index(start.From.Z), reach = (int)Math.Ceiling(LongestWayBack / Grid);
            var near = new List<(float meters, int point)>();
            for (int x = middleX - reach; x <= middleX + reach; x++)
                for (int z = middleZ - reach; z <= middleZ + reach; z++)
                {
                    int point = Point(x, z);
                    if (point < 0 || !isSafe[point])
                        continue;
                    float meters = Flat.Distance(start.From, PointAt(point));
                    if (meters <= LongestWayBack)
                        near.Add((meters, point));
                }
            near.Sort();
            float nearest = float.PositiveInfinity;
            foreach ((float meters, int point) in near.Take(MostWaysBackTried))
            {
                if (meters > nearest + WayBackSpread)
                    break;
                if (!room.Ground.CanGoBack(start.From, PointAt(point)))
                    continue;
                nearest = Math.Min(nearest, meters);
                start.Points.Add(point);
            }
        }

        // Every point of the grid round the line is safe. As those keep their distance, the line keeps nearly the same.
        bool IsLineSafe(Vec3 a, Vec3 b)
        {
            int parts = Math.Max(1, (int)Math.Ceiling(Flat.Distance(a, b) / LineStep));
            for (int i = 0; i <= parts; i++)
            {
                (int x1, int x2, int z1, int z2) = Square(SafeWay.Between(a, b, (float)i / parts));
                if (!IsSafe(x1, z1) || !IsSafe(x2, z1) || !IsSafe(x1, z2) || !IsSafe(x2, z2))
                    return false;
            }
            return true;
        }

        bool IsSafe(int x, int z) => Point(x, z) is int point && point >= 0 && isSafe[point];

        // The lines round the square that a place is in. Two of them are the same when it lies right on one.
        static (int x1, int x2, int z1, int z2) Square(Vec3 p)
        {
            float x = p.X / Grid, z = p.Z / Grid;
            return ((int)Math.Floor(x + OnGrid), (int)Math.Ceiling(x - OnGrid), (int)Math.Floor(z + OnGrid), (int)Math.Ceiling(z - OnGrid));
        }

        // Between two pieces of floor a scan leaves gaps that are no gaps in the real floor.
        bool IsSmallHole(Vec3 p)
        {
            const int parts = 20;
            foreach ((int x, int z) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
                for (int part = 1; part < parts; part++)
                {
                    float before = SafeGround.SmallHole * part / parts, after = SafeGround.SmallHole - before, length = x != 0 && z != 0 ? 0.70710678f : 1;
                    var a = new Vec3(p.X + x * before * length, p.Y, p.Z + z * before * length);
                    var b = new Vec3(p.X - x * after * length, p.Y, p.Z - z * after * length);
                    if (room.Floors.Any(floor => floor.Covers(a)) && room.Floors.Any(floor => floor.Covers(b)))
                        return true;
                }
            return false;
        }

        static int Index(float along) => (int)Math.Round(along / Grid);

        int Point(int x, int z)
        {
            x -= firstX;
            z -= firstZ;
            return x < 0 || z < 0 || x >= width || z >= depth ? -1 : x * depth + z;
        }

        int PointNear(Vec3 p) => float.IsNaN(p.X + p.Z) || float.IsInfinity(p.X + p.Z) ? -1 : Point(Index(p.X), Index(p.Z));

        int Beside(int point, int x, int z) => Point(point / depth + firstX + x, point % depth + firstZ + z);

        Vec3 PointAt(int point) => new Vec3((point / depth + firstX) * Grid, room.FloorY ?? 0, (point % depth + firstZ) * Grid);
    }
}
