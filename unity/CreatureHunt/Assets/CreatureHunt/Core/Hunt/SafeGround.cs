using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// The floor a child may be sent to. A place counts only when floor was recognized all the way from where the grown-up
    /// walked, nothing stands in the way, and it is well away from every drop and from every edge of the floor that has no
    /// wall, since stairs may begin there. When in doubt a place is left out.
    /// </summary>
    public sealed class SafeGround
    {
        public const float Grid = 0.25f;
        internal const float Rounding = 0.0005f;

        /// <summary>Room for the creature's own body, with its wings and tail, also while it spins and dances.</summary>
        public const float BodyRadius = 0.25f;

        /// <summary>A bush, log or box and its creature stay within this distance of the creature's place.</summary>
        public const float PropReach = 0.4f;

        // A bush or log stands 0.2 m in front of its creature, and children step round it to look. So a place with a prop is
        // this much further from everything that a place must be away from.
        const float ExtraWithProp = 0.25f;
        const int PointsRoundProp = 16;

        const float FromDrops = 0.5f;
        const float FromThings = 0.5f;

        /// <summary>Half of a child, who can also turn sideways.</summary>
        internal const float WayFromThings = 0.2f;

        // The way there may not come nearer to a drop than this, unless the grown-up already stood nearer.
        const float WayFromDrops = 0.25f;

        // A scan leaves small holes. Anything narrower than this between two pieces of floor, or before a wall, is one.
        internal const float SmallHole = 0.2f;

        const float EdgesKnownWithin = SafeArea.Reach + FromDrops + ExtraWithProp;
        static readonly List<RoomSurface> NoSurfaces = new List<RoomSurface>();

        const float EdgeStep = 0.025f;
        const float PastCorner = 0.005f;
        const float WayStep = 0.025f;
        static readonly float[] AcrossHole = { 0.01f, 0.05f, 0.10f, 0.15f, SmallHole };

        readonly RoomModel room;
        readonly List<Vec3> steps;
        readonly List<RoomSurface> keptAwayFrom;

        // Points along every edge of the floor where a drop may begin, and along the edges of drops that were seen.
        readonly List<Vec3> edges = new List<Vec3>();

        readonly List<Vec3> places = new List<Vec3>();
        readonly HashSet<(float x, float z)> placesForProps = new HashSet<(float, float)>();
        readonly IEnumerator<bool> work;

        // Used again each time by CanGoBack.
        readonly List<Vec3> edgesNear = new List<Vec3>();
        readonly List<(RoomSurface thing, float keep)> thingsNear = new List<(RoomSurface, float)>();
        bool isDone;

        /// <summary>
        /// The places on open floor, on a grid, each at the height of the floor there. Asking for them does what is left of
        /// the work.
        /// </summary>
        public IReadOnlyList<Vec3> Places
        {
            get
            {
                Continue(int.MaxValue);
                return places;
            }
        }

        internal SafeGround(RoomModel room)
        {
            this.room = room;
            steps = Thinned(room.Safe.Steps);
            // Furniture the iPad can name may have a creature beside it only when its names are believed.
            keptAwayFrom = room.Raised.Where(surface => !room.TableAndWallSpots
                || surface.Kind != SurfaceKind.Table && surface.Kind != SurfaceKind.Seat).ToList();
            work = Work().GetEnumerator();
        }

        /// <summary>Does a small part of the work, so that it can be spread over many frames. Gives true when all is done.</summary>
        public bool Continue(int parts)
        {
            for (int i = 0; i < parts && !isDone; i++)
                isDone = !work.MoveNext();
            return isDone;
        }

        // Each value given is one part of the work done.
        IEnumerable<bool> Work()
        {
            if (room.FloorY == null || steps.Count == 0)
                yield break;
            // One point of an edge is far less work than one place.
            const int edgePointsInPart = 5;
            int points = 0;
            foreach (bool point in FindEdges())
                if (++points % edgePointsInPart == 0)
                    yield return true;
            foreach (Vec3 p in GridNearWalk())
            {
                if (FloorAt(p) is RoomSurface floor && IsClear(room.Raised, p, BodyRadius) && IsSafe(p) && MetersIn(p) != null)
                {
                    places.Add(new Vec3(p.X, floor.Center.Y, p.Z));
                    if (FitsProp(p))
                        placesForProps.Add((p.X, p.Z));
                }
                yield return true;
            }
        }

        /// <summary>True for one of the Places where a bush, log or box may stand as well, whichever way it faces.</summary>
        public bool HasRoomForProp(Vec3 place)
        {
            Continue(int.MaxValue);
            return placesForProps.Contains((place.X, place.Z));
        }

        bool FitsProp(Vec3 p)
        {
            if (!IsClear(room.Raised, p, FromThings + ExtraWithProp)
                || !IsClear(room.LowUprights, p, FromThings + ExtraWithProp)
                || !IsClear(room.TallUprights, p, FromThings)
                || !IsAwayFromDrops(p, FromDrops + ExtraWithProp))
                return false;
            // Small holes in the floor are forgiven on the way to a place, but nothing is drawn over one.
            for (int i = 0; i < PointsRoundProp; i++)
            {
                double angle = i * 2 * Math.PI / PointsRoundProp;
                for (int part = 1; part <= 3; part++)
                {
                    double away = PropReach * part / 3;
                    var point = new Vec3((float)(p.X + away * Math.Cos(angle)), 0, (float)(p.Z + away * Math.Sin(angle)));
                    if (!IsOver(room.Floors, point))
                        return false;
                }
            }
            return true;
        }

        /// <summary>True for open floor near the walk and away from every drop, where a child may be led along.</summary>
        internal bool CanStep(Vec3 p) => !IsOver(room.Raised, p) && IsOverFloor(p);

        // What is asked many times in a frame is written with plain loops: a lambda would leave some memory behind each time.
        internal static bool IsOver(IReadOnlyList<RoomSurface> surfaces, Vec3 p) => FirstUnder(surfaces, p) != null;

        static RoomSurface FirstUnder(IReadOnlyList<RoomSurface> surfaces, Vec3 p)
        {
            for (int i = 0; i < surfaces.Count; i++)
                if (surfaces[i].Covers(p))
                    return surfaces[i];
            return null;
        }

        static bool CrossesAny(IReadOnlyList<RoomSurface> uprights, Vec3 a, Vec3 b)
        {
            for (int i = 0; i < uprights.Count; i++)
                if (Flat.Crosses(a, b, uprights[i]))
                    return true;
            return false;
        }

        internal static bool GoesOverAny(IReadOnlyList<RoomSurface> surfaces, Vec3 a, Vec3 b)
        {
            // What is surely farther away than the whole way is long cannot be in it. Leaving it alone saves most of the work.
            float reach = Flat.Distance(a, b) + PastCorner;
            for (int i = 0; i < surfaces.Count; i++)
                if (!surfaces[i].IsFar(a, reach) && Flat.GoesOver(a, b, surfaces[i].Outline))
                    return true;
            return false;
        }

        bool IsStepWithin(Vec3 p, float distance)
        {
            foreach (Vec3 step in steps)
                if (Flat.Distance(step, p) <= distance)
                    return true;
            return false;
        }

        /// <summary>True over floor that was seen, near the walk and away from every drop, also where furniture stands on it.</summary>
        internal bool IsOverFloor(Vec3 p)
        {
            Continue(int.MaxValue);
            return room.Safe.Contains(p) && IsOver(room.Floors, p) && IsAwayFromDrops(p);
        }

        /// <summary>
        /// True when a child who has left the safe ground, or stands close by a wall, may go straight back to a place on it:
        /// through nothing, over floor that was seen, and never nearer to a drop, to furniture or to a wall than the child already is.
        /// </summary>
        internal bool CanGoBack(Vec3 from, Vec3 to)
        {
            Continue(int.MaxValue);
            if (CrossesAny(room.Uprights, from, to) || GoesOverAny(room.Raised, from, to) || GoesOverAny(room.Lower, from, to)
                || !HasFloorAllTheWay(from, to, NoSurfaces))
                return false;
            float length = Flat.Distance(from, to);
            edgesNear.Clear();
            foreach (Vec3 edge in edges)
                if (Flat.Distance(edge, from) <= length + FromDrops)
                    edgesNear.Add(edge);
            thingsNear.Clear();
            AddNear(room.Raised, from, length);
            AddNear(room.Uprights, from, length);
            int parts = Math.Max(1, (int)Math.Ceiling(length / 0.1f));
            for (int i = 1; i <= parts; i++)
            {
                Vec3 here = SafeWay.Between(from, to, (float)i / parts);
                // An unknown distance is not far enough.
                foreach ((RoomSurface thing, float keep) in thingsNear)
                    if (!thing.IsFar(here, keep) && !(Flat.DistanceTo(thing, here) >= keep - Rounding))
                        return false;
                // So far from the walk nobody looked for edges.
                if (!IsStepWithin(here, EdgesKnownWithin - FromDrops) && FloorAt(here, FromDrops) == null)
                    return false;
                foreach (Vec3 edge in edgesNear)
                    if (Flat.Distance(edge, here) < Math.Min(FromDrops, Flat.Distance(edge, from)) - Rounding && !IsWalledOff(here, edge, FromDrops))
                        return false;
                for (int drop = 0; drop < room.Lower.Count; drop++)
                    if (Flat.DistanceTo(room.Lower[drop], here) < Math.Min(FromDrops, Flat.DistanceTo(room.Lower[drop], from)) - Rounding)
                        return false;
            }
            return true;
        }

        void AddNear(IReadOnlyList<RoomSurface> things, Vec3 from, float length)
        {
            for (int i = 0; i < things.Count; i++)
                if (!things[i].IsFar(from, length + WayFromThings))
                    thingsNear.Add((things[i], Math.Min(WayFromThings, Flat.DistanceTo(things[i], from))));
        }

        /// <summary>Every point of the grid within reach of the walk, safe or not, at the height of the floor.</summary>
        internal IEnumerable<Vec3> GridNearWalk()
        {
            var cells = new HashSet<(int, int)>();
            int reach = (int)Math.Ceiling(SafeArea.Reach / Grid);
            foreach (Vec3 step in steps)
            {
                int middleX = (int)Math.Round(step.X / Grid), middleZ = (int)Math.Round(step.Z / Grid);
                for (int x = middleX - reach; x <= middleX + reach; x++)
                    for (int z = middleZ - reach; z <= middleZ + reach; z++)
                        if (Flat.Distance(step, new Vec3(x * Grid, 0, z * Grid)) <= SafeArea.Reach)
                            cells.Add((x, z));
            }
            return cells.OrderBy(cell => cell).Select(cell => new Vec3(cell.Item1 * Grid, room.FloorY.Value, cell.Item2 * Grid));
        }

        /// <summary>The rules every place keeps, on the floor or not. Nothing relaxes these.</summary>
        internal bool IsSafe(Vec3 p) =>
            IsClear(keptAwayFrom, p, FromThings)
            && IsClear(room.LowUprights, p, FromThings)
            && IsClear(room.TallUprights, p, BodyRadius)
            && IsAwayFromDrops(p);

        public bool IsAwayFromDrops(Vec3 p, float distance = FromDrops)
        {
            if (!IsClear(room.Lower, p, distance))
                return false;
            foreach (Vec3 edge in edges)
                if (Flat.Distance(edge, p) < distance - Rounding && !IsWalledOff(p, edge, distance))
                    return false;
            return true;
        }

        /// <summary>
        /// How far in over or under furniture a place is, from the side where someone walked: 0 on open floor. Nothing when
        /// there is no safe way there.
        /// </summary>
        internal float? MetersIn(Vec3 p)
        {
            List<RoomSurface> around = room.Raised.Where(surface => surface.Covers(p)).ToList();
            List<RoomSurface> inTheWay = room.Raised.Except(around).Where(surface => !surface.IsFar(p, SafeArea.Reach)).ToList();
            List<RoomSurface> uprights = room.Uprights.Where(surface => !surface.IsFar(p, SafeArea.Reach)).ToList();
            List<RoomSurface> lower = room.Lower.Where(surface => !surface.IsFar(p, SafeArea.Reach)).ToList();
            List<Vec3> edgesInReach = null;
            float? best = null;
            foreach (Vec3 step in steps.Where(step => Flat.Distance(step, p) <= SafeArea.Reach).OrderBy(step => Flat.Distance(step, p)))
            {
                if (IsOver(around, step) || CrossesAny(uprights, step, p) || GoesOverAny(inTheWay, step, p) || GoesOverAny(lower, step, p)
                    || !HasFloorAllTheWay(step, p, around))
                    continue;
                edgesInReach ??= edges.FindAll(edge => Flat.Distance(edge, p) <= SafeArea.Reach + WayFromDrops);
                if (IsTooNearAny(edgesInReach, step, p))
                    continue;
                float metersIn = around.Count == 0 ? 0f : LastInside(around, p, step);
                if (best == null || metersIn < best)
                    best = metersIn;
                if (best == 0f)
                    break;
            }
            return best;
        }

        internal static bool IsClear(IEnumerable<RoomSurface> things, Vec3 p, float distance) => IsClear(things.ToList(), p, distance);

        internal static bool IsClear(IReadOnlyList<RoomSurface> things, Vec3 p, float distance)
        {
            for (int i = 0; i < things.Count; i++)
                if (!things[i].IsFar(p, distance) && !(Flat.DistanceTo(things[i], p) >= distance - Rounding)) // an unknown distance is not clear
                    return false;
            return true;
        }

        internal static bool IsInside(RoomSurface surface, Vec3 p, float margin) =>
            surface.Covers(p) && Flat.EdgeDistance(surface.Outline, p) >= margin - Rounding;

        // The piece of floor a creature fits on here.
        RoomSurface FloorAt(Vec3 p, float margin = BodyRadius)
        {
            for (int i = 0; i < room.Floors.Count; i++)
                if (IsInside(room.Floors[i], p, margin))
                    return room.Floors[i];
            return null;
        }

        static bool IsTooNearAny(List<Vec3> edges, Vec3 step, Vec3 p)
        {
            foreach (Vec3 edge in edges)
                if (IsTooNear(step, p, edge))
                    return true;
            return false;
        }

        static bool IsTooNear(Vec3 step, Vec3 p, Vec3 edge)
        {
            float distance = Flat.DistanceToLine(edge, step, p);
            return distance < WayFromDrops - Rounding && distance < Flat.Distance(edge, step) - Rounding;
        }

        // Someone who walked up and down for a long time stood in the same places again and again. Once is enough.
        static List<Vec3> Thinned(IReadOnlyList<Vec3> walk)
        {
            const float apart = 0.1f;
            var seen = new HashSet<(int, int)>();
            return walk.Where(step => seen.Add(((int)Math.Floor(step.X / apart), (int)Math.Floor(step.Z / apart)))).ToList();
        }

        bool HasFloorAllTheWay(Vec3 step, Vec3 p, List<RoomSurface> around)
        {
            float distance = Flat.Distance(step, p);
            int parts = (int)Math.Ceiling(distance / WayStep);
            float missing = 0;
            RoomSurface floor = null;
            for (int i = 0; i <= parts; i++)
            {
                float part = parts == 0 ? 0 : (float)i / parts;
                var here = new Vec3(step.X + (p.X - step.X) * part, 0, step.Z + (p.Z - step.Z) * part);
                if (floor == null || !floor.Covers(here))
                    floor = FirstUnder(room.Floors, here) ?? FirstUnder(around, here);
                missing = floor != null ? 0 : missing + distance / parts;
                if (missing > SmallHole + Rounding)
                    return false;
            }
            return true;
        }

        IEnumerable<bool> FindEdges()
        {
            // The iPad rarely sees the floor under furniture. Only furniture whose name is believed says that floor goes on there.
            List<RoomSurface> standing = room.Raised.Except(keptAwayFrom).ToList();
            foreach (RoomSurface floor in room.Floors)
                foreach ((Vec3 point, Vec3 along) in PointsRound(floor))
                {
                    if (IsNearWalk(point) && !HasGroundBeyond(floor, point, along, standing))
                        edges.Add(point);
                    yield return true;
                }
            foreach (RoomSurface lower in room.Lower)
                foreach ((Vec3 point, Vec3 _) in PointsRound(lower))
                {
                    if (IsNearWalk(point))
                        edges.Add(point);
                    yield return true;
                }
        }

        bool IsNearWalk(Vec3 p) => IsStepWithin(p, EdgesKnownWithin);

        // Points along the outline, and the direction of the outline there. Each side starts just past its corner and
        // ends just before the next, where it is clear which way is out.
        static IEnumerable<(Vec3 point, Vec3 along)> PointsRound(RoomSurface surface)
        {
            for (int i = 0; i < surface.Outline.Count; i++)
            {
                Vec3 a = surface.Outline[i], b = surface.Outline[(i + 1) % surface.Outline.Count];
                float length = Flat.Distance(a, b);
                int parts = Math.Max(1, (int)Math.Ceiling(length / EdgeStep));
                Vec3 along = length == 0 ? new Vec3(0, 0, 0) : new Vec3((b.X - a.X) / length, 0, (b.Z - a.Z) / length);
                for (int part = 0; part <= parts; part++)
                {
                    float at = part == 0 ? Math.Min(PastCorner, length / 2) : part == parts ? Math.Max(length - PastCorner, length / 2) : length * part / parts;
                    yield return (new Vec3(a.X + along.X * at, 0, a.Z + along.Z * at), along);
                }
            }
        }

        // Just past an edge of the floor there may be more floor, a wall or known furniture. If not, it may be a drop.
        bool HasGroundBeyond(RoomSurface floor, Vec3 point, Vec3 along, List<RoomSurface> standing)
        {
            Vec3 Past(float sideways, float distance) =>
                new Vec3(point.X + along.Z * sideways * distance, 0, point.Z - along.X * sideways * distance);

            bool insideOneWay = floor.Covers(Past(1, AcrossHole[0])), insideOther = floor.Covers(Past(-1, AcrossHole[0]));
            if (insideOneWay == insideOther)
                return false;
            float side = insideOneWay ? -1 : 1;
            foreach (float distance in AcrossHole)
            {
                Vec3 past = Past(side, distance);
                if (CrossesAny(room.TallUprights, point, past))
                    return true;
                if (IsOver(room.Lower, past))
                    return false;
                if (IsOver(room.Floors, past) || IsOver(standing, past))
                    return true;
            }
            return false;
        }

        // A wall between a place and an edge counts only when the way round its nearer end is long enough too.
        bool IsWalledOff(Vec3 p, Vec3 edge, float distance)
        {
            for (int i = 0; i < room.TallUprights.Count; i++)
            {
                RoomSurface wall = room.TallUprights[i];
                if (!wall.IsFar(p, distance) && Flat.Crosses(p, edge, wall)
                    && Flat.Distance(p, wall.End1) + Flat.Distance(wall.End1, edge) >= distance
                    && Flat.Distance(p, wall.End2) + Flat.Distance(wall.End2, edge) >= distance)
                    return true;
            }
            return false;
        }

        // Goes from p toward the step in centimeters and gives the last place still over or under one of the surfaces.
        static float LastInside(List<RoomSurface> around, Vec3 p, Vec3 step)
        {
            const float centimeter = 0.01f;
            float distance = Flat.Distance(p, step), last = 0f;
            for (float along = centimeter; along < distance; along += centimeter)
            {
                float part = along / distance;
                var here = new Vec3(p.X + (step.X - p.X) * part, 0, p.Z + (step.Z - p.Z) * part);
                if (IsOver(around, here))
                    last = along;
            }
            return last;
        }
    }
}
