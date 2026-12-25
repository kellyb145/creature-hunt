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

    /// <summary>A level rectangle of floor, along the grid.</summary>
    public readonly struct FloorPiece
    {
        public readonly Vec3 Middle;

        /// <summary>Along X and along Z.</summary>
        public readonly float Width, Depth;

        public FloorPiece(Vec3 middle, float width, float depth)
        {
            Middle = middle;
            Width = width;
            Depth = depth;
        }
    }

    /// <summary>
    /// Finds ways through a room that keep to the same ground as the footprints: floor that was seen, near where the grown-up
    /// walked, away from every drop, and never through a gate, a wall or furniture. When there is no such way there is none,
    /// however near the creature is. All of it is one piece of floor: what cannot be reached from the most hiding places is left
    /// out, for hiding as well as for walking.
    /// </summary>
    public sealed class SafeWays
    {
        // Half of SafeGround.Grid, so every place where a creature may be is a point of this grid too. A gap of 0.53 m
        // between two things is always found.
        public const float Grid = SafeGround.Grid / 2;

        /// <summary>How wide the color is where a way has room for a line only.</summary>
        public const float NarrowWidth = 0.05f;

        // Half of a child, who can also turn sideways.
        const float FromThings = SafeGround.WayFromThings;

        // Floor where no creature hides is nearer to a stove or a table. A way over it has to be this many times as short.
        const float OffGreen = 1.5f;

        // A child who has left the safe ground is led back over seen floor from at most this far.
        const float LongestWayBack = 1.5f;

        // Of the points where the safe ground can be reached, those up to this much further than the nearest are compared.
        const float WayBackSpread = 0.3f;
        const int MostWaysBackTried = 24;

        // Close by a wall the nearest safe point is often sideways. The way then cuts across to a point this far along.
        static readonly float[] CutsAcross = { 1.0f, 0.6f };

        const float LineStep = Grid / 2;
        const float ColorStep = 0.01f;
        const float OnGrid = 0.001f;

        // A straight line is measured in pieces, so its cost is not exact.
        const float CostRounding = 0.05f;
        static readonly (int x, int z)[] AcrossHole = { (1, 0), (0, 1), (1, 1), (1, -1) };
        static readonly (int x, int z)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

        /// <summary>A creature's place, with how far it is from every point of the grid.</summary>
        internal sealed class Goal
        {
            public Vec3 Place;

            /// <summary>Real meters along the way, and what the way was chosen by, in which floor without a hiding place counts for more.</summary>
            public float[] Meters, Cost;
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

        // The hiding places themselves, and all points under or right beside their squares.
        readonly bool[] isHidingPlace, isGreen;

        readonly List<Vec3> hidingPlaces = new List<Vec3>();
        readonly List<FloorPiece> otherFloor = new List<FloorPiece>();
        readonly IEnumerator<bool> work, floorWork;

        // Used again each time.
        readonly Start start = new Start();
        readonly List<(float meters, int point)> near = new List<(float, int)>();
        readonly List<Vec3> all = new List<Vec3>();
        bool isDone, isFloorDone;

        /// <summary>The places of SafeGround between which a child can walk safely. Creatures hide nowhere else.</summary>
        public IReadOnlyList<Vec3> HidingPlaces
        {
            get
            {
                Continue(int.MaxValue);
                return hidingPlaces;
            }
        }

        /// <summary>
        /// All other floor that a hint can lead over from a hiding place or from this floor itself. A child who strayed to anywhere
        /// else is led back over floor that is not in here: a color there would say that children belong there.
        /// </summary>
        public IReadOnlyList<FloorPiece> OtherFloor
        {
            get
            {
                ContinueFloor(int.MaxValue);
                return otherFloor;
            }
        }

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
            isHidingPlace = new bool[width * depth];
            isGreen = new bool[width * depth];
            work = Work().GetEnumerator();
            floorWork = FindOtherFloor().GetEnumerator();
        }

        /// <summary>Does a small part of the work, so that it can be spread over many frames. Gives true when all is done.</summary>
        public bool Continue(int parts)
        {
            for (int i = 0; i < parts && !isDone; i++)
                isDone = !work.MoveNext();
            return isDone;
        }

        /// <summary>The same for OtherFloor, which only a grown-up needs who looks at the area.</summary>
        public bool ContinueFloor(int parts)
        {
            if (!Continue(parts))
                return false;
            for (int i = 0; i < parts && !isFloorDone; i++)
                isFloorDone = !floorWork.MoveNext();
            return isFloorDone;
        }

        IEnumerable<bool> Work()
        {
            // Only then are all the drops and open edges known.
            while (!room.Ground.Continue(1))
                yield return true;
            for (int i = 0; i < isSafe.Length; i++)
            {
                Vec3 p = PointAt(i);
                if (!room.Safe.Contains(p))
                    continue;
                isSafe[i] = (SafeGround.IsOver(room.Floors, p) || IsSmallHole(p))
                    && SafeGround.IsClear(room.Raised, p, FromThings)
                    && SafeGround.IsClear(room.Uprights, p, FromThings)
                    && room.Ground.IsAwayFromDrops(p);
                yield return true;
            }
            KeepLargestGroup();
        }

        // Of the pieces of floor that no safe way joins, only the one with the most hiding places is used.
        void KeepLargestGroup()
        {
            var groups = new int[isSafe.Length];
            int count = 0;
            var open = new Stack<int>();
            for (int first = 0; first < isSafe.Length; first++)
            {
                if (!isSafe[first] || groups[first] != 0)
                    continue;
                groups[first] = ++count;
                open.Push(first);
                while (open.Count > 0)
                {
                    int point = open.Pop();
                    for (int side = 0; side < Sides.Length; side++)
                    {
                        int next = SafeBeside(point, side);
                        if (next < 0 || groups[next] != 0)
                            continue;
                        groups[next] = count;
                        open.Push(next);
                    }
                }
            }
            var places = new List<Vec3>[count + 1];
            foreach (Vec3 place in room.Ground.Places)
                if (PointNear(place) is int point && point >= 0 && isSafe[point])
                    (places[groups[point]] ??= new List<Vec3>()).Add(place);
            int largest = 0;
            for (int group = 1; group <= count; group++)
                if (places[group] != null && (largest == 0 || places[group].Count > places[largest].Count))
                    largest = group;
            for (int i = 0; i < isSafe.Length; i++)
                isSafe[i] &= groups[i] == largest;
            if (largest == 0)
                return;
            hidingPlaces.AddRange(places[largest]);
            foreach (Vec3 place in hidingPlaces)
            {
                isHidingPlace[PointNear(place)] = true;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        if (Beside(PointNear(place), x, z) is int point && point >= 0)
                            isGreen[point] = true;
            }
        }

        // A way goes only through squares with four safe corners, or along a line between two safe points. Each value is one row.
        IEnumerable<bool> FindOtherFloor()
        {
            for (int x = firstX; x < firstX + width; x++)
            {
                for (int z = firstZ; z < firstZ + depth; z++)
                {
                    if (IsSafeSquare(x, z) && !IsUnderGreen(x, z))
                        otherFloor.Add(new FloorPiece(PlaceOf(x + 0.5f, z + 0.5f), Grid, Grid));
                    if (IsNarrowAlongX(x, z))
                        otherFloor.Add(new FloorPiece(PlaceOf(x + 0.5f, z), Grid, NarrowWidth));
                    if (IsNarrowAlongZ(x, z))
                        otherFloor.Add(new FloorPiece(PlaceOf(x, z + 0.5f), NarrowWidth, Grid));
                }
                yield return true;
            }
        }

        // The square between a point of the grid and the next ones.
        bool IsSafeSquare(int x, int z) => IsSafe(x, z) && IsSafe(x + 1, z) && IsSafe(x, z + 1) && IsSafe(x + 1, z + 1);

        // The line from a point to the next one, with nothing safe beside it.
        bool IsNarrowAlongX(int x, int z) => IsSafe(x, z) && IsSafe(x + 1, z) && !IsSafeSquare(x, z) && !IsSafeSquare(x, z - 1);
        bool IsNarrowAlongZ(int x, int z) => IsSafe(x, z) && IsSafe(x, z + 1) && !IsSafeSquare(x, z) && !IsSafeSquare(x - 1, z);

        // Each small square is a quarter of one that a hiding place may have, whose middle is the corner with two even numbers.
        bool IsUnderGreen(int x, int z) => Point((x + 1) & ~1, (z + 1) & ~1) is int place && place >= 0 && isHidingPlace[place];

        // True on floor that is green or yellow for the grown-up.
        bool IsColored(Vec3 p)
        {
            if (!IsKnown(p))
                return false;
            int x = (int)Math.Floor(p.X / Grid), z = (int)Math.Floor(p.Z / Grid), lineX = Index(p.X), lineZ = Index(p.Z);
            return IsUnderGreen(x, z) || IsPlaceSafe(p)
                || Math.Abs(p.Z - lineZ * Grid) <= NarrowWidth / 2 && IsNarrowAlongX(x, lineZ)
                || Math.Abs(p.X - lineX * Grid) <= NarrowWidth / 2 && IsNarrowAlongZ(lineX, z);
        }

        bool IsLineColored(Vec3 a, Vec3 b)
        {
            int parts = Math.Max(1, (int)Math.Ceiling(Flat.Distance(a, b) / ColorStep));
            for (int i = 0; i <= parts; i++)
                if (!IsColored(SafeWay.Between(a, b, (float)i / parts)))
                    return false;
            return true;
        }

        static bool IsCorner(int side) => Sides[side].x != 0 && Sides[side].z != 0;

        // The safe point on one of the sides of a safe point, or -1. Past a corner only when both points beside it are safe too.
        int SafeBeside(int point, int side)
        {
            (int x, int z) = Sides[side];
            int next = Beside(point, x, z);
            if (next < 0 || !isSafe[next])
                return -1;
            return !IsCorner(side) || isSafe[Beside(point, x, 0)] && isSafe[Beside(point, 0, z)] ? next : -1;
        }

        /// <summary>
        /// True when a child may walk straight from one place to another. Only then may it be told to walk to what it sees.
        /// </summary>
        public bool IsStraightSafe(Vec3 from, Vec3 to)
        {
            Continue(int.MaxValue);
            return IsKnown(from) && IsKnown(to) && IsLineSafe(from, to);
        }

        static bool IsKnown(Vec3 p) => !float.IsNaN(p.X + p.Z) && !float.IsInfinity(p.X + p.Z);

        /// <summary>The safe way from a place to another, or null when there is none.</summary>
        public SafeWay Find(Vec3 from, Vec3 to) => Find(StartAt(from), GoalAt(to));

        /// <summary>Works out once how to get to a place from everywhere. Gives null when no safe way can end there.</summary>
        internal Goal GoalAt(Vec3 place)
        {
            Continue(int.MaxValue);
            int end = PointNear(place);
            if (end < 0 || !isSafe[end])
                return null;
            var goal = new Goal { Place = place, Meters = new float[isSafe.Length], Cost = new float[isSafe.Length], Next = new int[isSafe.Length] };
            for (int i = 0; i < isSafe.Length; i++)
                goal.Meters[i] = goal.Cost[i] = float.PositiveInfinity;
            goal.Meters[end] = goal.Cost[end] = Flat.Distance(PointAt(end), place);
            goal.Next[end] = -1;
            var open = new SortedSet<(float cost, int point)> { (goal.Cost[end], end) };
            while (open.Count > 0)
            {
                (float cost, int point) nearest = open.Min;
                open.Remove(nearest);
                for (int side = 0; side < Sides.Length; side++)
                {
                    int next = SafeBeside(nearest.point, side);
                    if (next < 0)
                        continue;
                    float meters = IsCorner(side) ? Grid * 1.41421356f : Grid;
                    float cost = nearest.cost + meters * (Weight(nearest.point) + Weight(next)) / 2;
                    if (cost >= goal.Cost[next])
                        continue;
                    open.Remove((goal.Cost[next], next));
                    goal.Cost[next] = cost;
                    goal.Meters[next] = goal.Meters[nearest.point] + meters;
                    goal.Next[next] = nearest.point;
                    open.Add((cost, next));
                }
            }
            return goal;
        }

        float Weight(int point) => point >= 0 && isGreen[point] ? 1 : OffGreen;

        // What a straight line counts for, by the same rule as the ways over the grid.
        float Cost(Vec3 a, Vec3 b)
        {
            float meters = Flat.Distance(a, b), cost = 0;
            int parts = Math.Max(1, (int)Math.Ceiling(meters / LineStep));
            for (int i = 0; i < parts; i++)
                cost += Weight(PointNear(SafeWay.Between(a, b, (i + 0.5f) / parts)));
            return cost * meters / parts;
        }

        /// <summary>Good until the next call, which uses the same one again: it is asked for with nearly every step of the child.</summary>
        internal Start StartAt(Vec3 from)
        {
            Continue(int.MaxValue);
            start.From = from;
            start.IsOnSafeGround = false;
            start.Points.Clear();
            // A place that is no number is nowhere.
            if (!IsKnown(from))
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
            all.Clear();
            for (int point = first; point >= 0; point = goal.Next[point])
                all.Add(PointAt(point));
            all.Add(goal.Place);

            var way = new List<Vec3> { start.From };
            int at = 0;
            // What the way over the grid counts for from here to its end.
            float CostFrom(int i) => i >= all.Count - 1 ? 0 : goal.Cost[PointNear(all[i])];
            float left = Cost(start.From, all[0]) + CostFrom(0);
            if (!start.IsOnSafeGround)
            {
                way.Add(all[at++]);
                left = CostFrom(0);
            }
            while (at < all.Count)
            {
                // The farthest point that can be reached in a straight line, without giving up a green way. The next one always can.
                int farthest = all.Count - 1;
                while (farthest > at && !(Cost(way[way.Count - 1], all[farthest]) <= left - CostFrom(farthest) + CostRounding
                    && IsLineSafe(way[way.Count - 1], all[farthest])))
                    farthest--;
                if (Flat.Distance(way[way.Count - 1], all[farthest]) > OnGrid || farthest == all.Count - 1)
                    way.Add(all[farthest]);
                left = CostFrom(farthest);
                at = farthest + 1;
            }
            var found = new SafeWay(way);
            return start.IsOnSafeGround ? found : CutAcross(found);
        }

        SafeWay CutAcross(SafeWay way)
        {
            bool staysOnColor = IsColored(way.Points[0]);
            foreach (float meters in CutsAcross)
            {
                if (meters >= way.Meters)
                    continue;
                Vec3 to = way.At(meters);
                if (staysOnColor && !IsLineColored(way.Points[0], to) || !room.Ground.CanGoBack(way.Points[0], to))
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
            float bestCost = float.PositiveInfinity;
            foreach (int point in start.Points)
            {
                float cost = Cost(start.From, PointAt(point)) + goal.Cost[point];
                if (cost >= bestCost)
                    continue;
                best = point;
                bestCost = cost;
            }
            return best;
        }

        // From beside a wall, or from floor that nobody checked: straight back to the nearest safe points. Who stands on a color
        // stays on it.
        void FindWaysBack(Start start)
        {
            int middleX = Index(start.From.X), middleZ = Index(start.From.Z), reach = (int)Math.Ceiling(LongestWayBack / Grid);
            near.Clear();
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
            bool staysOnColor = IsColored(start.From);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < near.Count && i < MostWaysBackTried; i++)
            {
                (float meters, int point) = near[i];
                if (meters > nearest + WayBackSpread)
                    break;
                if (staysOnColor && !IsLineColored(start.From, PointAt(point)) || !room.Ground.CanGoBack(start.From, PointAt(point)))
                    continue;
                nearest = Math.Min(nearest, meters);
                start.Points.Add(point);
            }
        }

        // Every point of the grid round the line is safe. As those keep their distance, the line keeps nearly the same. It is
        // looked at once in each square it goes through, so that it cannot cut a corner between two looks.
        bool IsLineSafe(Vec3 a, Vec3 b)
        {
            if (!IsPlaceSafe(a) || !IsPlaceSafe(b))
                return false;
            float meters = Flat.Distance(a, b);
            for (float at = 0; at < 1;)
            {
                float next = Math.Min(1, Math.Min(NextCrossing(a.X, b.X, at), NextCrossing(a.Z, b.Z, at)));
                // Less than a millimeter is only the rounding where two lines of the grid meet.
                if ((next - at) * meters > OnGrid && !IsPlaceSafe(SafeWay.Between(a, b, (at + next) / 2)))
                    return false;
                at = next;
            }
            return true;
        }

        // How far along from one number to another, from 0 to 1, the next line of the grid is crossed.
        static float NextCrossing(float from, float to, float at)
        {
            const float past = 1e-5f;
            float here = (from + (to - from) * at) / Grid, along = (to - from) / Grid;
            if (Math.Abs(along) < past)
                return 1;
            float line = along > 0 ? (float)Math.Floor(here + past) + 1 : (float)Math.Ceiling(here - past) - 1;
            return Math.Max(at + past, (line - from / Grid) / along);
        }

        bool IsPlaceSafe(Vec3 p)
        {
            (int x1, int x2, int z1, int z2) = Square(p);
            return IsSafe(x1, z1) && IsSafe(x2, z1) && IsSafe(x1, z2) && IsSafe(x2, z2);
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
            foreach ((int x, int z) in AcrossHole)
                for (int part = 1; part < parts; part++)
                {
                    float before = SafeGround.SmallHole * part / parts, after = SafeGround.SmallHole - before, length = x != 0 && z != 0 ? 0.70710678f : 1;
                    var a = new Vec3(p.X + x * before * length, p.Y, p.Z + z * before * length);
                    var b = new Vec3(p.X - x * after * length, p.Y, p.Z - z * after * length);
                    if (SafeGround.IsOver(room.Floors, a) && SafeGround.IsOver(room.Floors, b))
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

        int PointNear(Vec3 p) => IsKnown(p) ? Point(Index(p.X), Index(p.Z)) : -1;

        int Beside(int point, int x, int z) => Point(point / depth + firstX + x, point % depth + firstZ + z);

        Vec3 PointAt(int point) => PlaceOf(point / depth + firstX, point % depth + firstZ);

        Vec3 PlaceOf(float x, float z) => new Vec3(x * Grid, room.FloorY ?? 0, z * Grid);
    }
}
