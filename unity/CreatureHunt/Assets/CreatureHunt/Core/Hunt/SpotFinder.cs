using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>A place where a creature could hide.</summary>
    public readonly struct Spot
    {
        public readonly PoseData Pose;
        public readonly Band Band;

        /// <summary>What the creature stands on, or hangs on if it is a wall.</summary>
        public readonly SurfaceKind On;

        public readonly PropKind Prop;
        public readonly bool InsideProp;

        public Spot(PoseData pose, Band band, SurfaceKind on, PropKind prop, bool insideProp)
        {
            Pose = pose;
            Band = band;
            On = on;
            Prop = prop;
            InsideProp = insideProp;
        }
    }

    /// <summary>
    /// Lists every place in a room where a creature may hide. The limits here keep children from climbing, reaching over
    /// things and going near stairs. When in doubt a place is left out: too few spots means fewer creatures, never a bad spot.
    /// </summary>
    public static class SpotFinder
    {
        public const float CreatureHeight = 0.30f;
        const float HighestTop = 1.2f;
        const float Grid = 0.25f;
        const float Rounding = 0.0005f;

        // Room for the creature's own body.
        const float BodyRadius = 0.15f;
        const float HeadRoom = 0.05f;

        const float OpenFromThings = 0.5f;
        const float FromUnnamedThings = 0.5f;
        const float FromStairsDown = 0.5f;
        const float TableEdgeMin = 0.10f, TableEdgeMax = 0.40f;
        const float UnderEdgeMin = 0.10f, UnderEdgeMax = 0.35f;
        const float UnderFromFloor = 0.5f;
        const float BesideUpright = 0.4f;
        const float InCorner = 0.5f;
        const float CornerFromSeeker = 2.5f;
        const float WallBaseMin = 0.3f, WallBaseMax = 0.9f;
        const float WallFromRaised = 0.5f;
        const float OffWall = 0.10f;
        const float SeenInFrontOfWall = 0.25f;

        public static IReadOnlyList<Spot> Find(RoomModel room, Vec3 seeker)
        {
            var spots = new List<Spot>();
            if (room.FloorY == null || room.Safe.Steps.Count == 0)
                return spots;

            foreach ((int ix, int iz) in GridNear(room.Safe))
            {
                float x = ix * Grid, z = iz * Grid;
                var p = new Vec3(x, room.FloorY.Value, z);
                if (!IsSafePlace(room, p) || !(MetersIn(room, p) is float metersIn))
                    continue;
                AddOnFloor(spots, room, seeker, x, z, (ix + iz) % 2 == 0 ? PropKind.Bush : PropKind.Log);
                AddUnderFurniture(spots, room, seeker, x, z, metersIn);
                AddOnTables(spots, room, seeker, x, z, metersIn);
            }
            foreach (RoomSurface wall in room.Walls)
                AddOnWall(spots, room, wall);
            return spots;
        }

        static IEnumerable<(int, int)> GridNear(SafeArea safe)
        {
            int minX = (int)Math.Floor((safe.Steps.Min(step => step.X) - SafeArea.Reach) / Grid);
            int maxX = (int)Math.Ceiling((safe.Steps.Max(step => step.X) + SafeArea.Reach) / Grid);
            int minZ = (int)Math.Floor((safe.Steps.Min(step => step.Z) - SafeArea.Reach) / Grid);
            int maxZ = (int)Math.Ceiling((safe.Steps.Max(step => step.Z) + SafeArea.Reach) / Grid);
            for (int ix = minX; ix <= maxX; ix++)
                for (int iz = minZ; iz <= maxZ; iz++)
                    yield return (ix, iz);
        }

        // The rules every spot keeps, whatever it is on. Nothing relaxes these.
        static bool IsSafePlace(RoomModel room, Vec3 p) =>
            room.Safe.Contains(p)
            && IsClear(room.Lower, p, FromStairsDown)
            && IsClear(room.Raised.Where(surface => surface.Kind != SurfaceKind.Table && surface.Kind != SurfaceKind.Seat), p, FromUnnamedThings)
            && IsClear(room.Uprights, p, BodyRadius);

        // How far in over or under furniture a creature here is, from the side where someone walked: 0 on open floor. Nothing
        // when nobody could get here without going through a wall or climbing over other furniture.
        static float? MetersIn(RoomModel room, Vec3 p)
        {
            List<RoomSurface> around = room.Raised.Where(surface => Flat.Inside(surface.Outline, p)).ToList();
            List<RoomSurface> inTheWay = room.Raised.Except(around).ToList();
            float? best = null;
            foreach (Vec3 step in room.Safe.Steps)
            {
                float distance = Flat.Distance(step, p);
                if (distance > SafeArea.Reach
                    || around.Any(surface => Flat.Inside(surface.Outline, step))
                    || room.Uprights.Any(wall => Flat.Crosses(step, p, wall))
                    || inTheWay.Any(surface => Flat.GoesOver(step, p, surface.Outline)))
                    continue;
                float metersIn = around.Count == 0 ? 0f : LastInside(around, p, step, distance);
                if (best == null || metersIn < best)
                    best = metersIn;
                if (best == 0f)
                    break;
            }
            return best;
        }

        // Goes from p toward the step in centimeters and gives the last place still over or under one of the surfaces.
        static float LastInside(List<RoomSurface> around, Vec3 p, Vec3 step, float distance)
        {
            const float centimeter = 0.01f;
            float last = 0f;
            for (float along = centimeter; along < distance; along += centimeter)
            {
                float part = along / distance;
                var here = new Vec3(p.X + (step.X - p.X) * part, 0, p.Z + (step.Z - p.Z) * part);
                if (around.Any(surface => Flat.Inside(surface.Outline, here)))
                    last = along;
            }
            return last;
        }

        static bool IsLowEnough(RoomModel room, float baseY) => baseY + CreatureHeight <= room.FloorY.Value + HighestTop + Rounding;

        static void AddOnFloor(List<Spot> spots, RoomModel room, Vec3 seeker, float x, float z, PropKind peekProp)
        {
            var p = new Vec3(x, 0, z);
            RoomSurface floor = room.Floors.FirstOrDefault(surface => IsInside(surface.Outline, p, BodyRadius));
            if (floor == null || !IsClear(room.Raised, p, BodyRadius))
                return;
            PoseData pose = Facing(new Vec3(x, floor.Center.Y, z), seeker);

            if (IsClear(room.Raised, p, OpenFromThings) && IsClear(room.Uprights, p, OpenFromThings))
            {
                spots.Add(new Spot(pose, Band.Open, SurfaceKind.Floor, PropKind.None, false));
                spots.Add(new Spot(pose, Band.Tucked, SurfaceKind.Floor, peekProp, false));
                spots.Add(new Spot(pose, Band.Tricky, SurfaceKind.Floor, PropKind.Box, true));
            }
            if (!IsClear(room.Uprights, p, BesideUpright + 2 * Rounding))
                spots.Add(new Spot(pose, Band.Tucked, SurfaceKind.Floor, PropKind.None, false));
            if (Flat.Distance(p, seeker) >= CornerFromSeeker && IsInCorner(room.Uprights, p))
                spots.Add(new Spot(pose, Band.Tricky, SurfaceKind.Floor, PropKind.None, false));
        }

        // The iPad rarely sees the floor under furniture, so floor right beside it is enough.
        static void AddUnderFurniture(List<Spot> spots, RoomModel room, Vec3 seeker, float x, float z, float metersIn)
        {
            float floorY = room.FloorY.Value;
            var p = new Vec3(x, floorY, z);
            if (metersIn > UnderEdgeMax + Rounding || !room.Floors.Any(floor => Flat.DistanceTo(floor, p) <= UnderFromFloor))
                return;
            foreach (RoomSurface furniture in room.Tables.Concat(room.Seats))
            {
                if (furniture.Center.Y - floorY < CreatureHeight + HeadRoom || !IsInside(furniture.Outline, p, UnderEdgeMin))
                    continue;
                spots.Add(new Spot(Facing(p, seeker), Band.Tucked, SurfaceKind.Floor, PropKind.None, false));
                return;
            }
        }

        static void AddOnTables(List<Spot> spots, RoomModel room, Vec3 seeker, float x, float z, float metersIn)
        {
            // One piece of furniture can be seen as both a seat and a table, so a seat at the same place rules it out.
            var above = new Vec3(x, 0, z);
            if (metersIn > TableEdgeMax + Rounding
                || !IsClear(room.Raised.Where(surface => surface.Kind != SurfaceKind.Table), above, BodyRadius))
                return;
            foreach (RoomSurface table in room.Tables)
            {
                var p = new Vec3(x, table.Center.Y, z);
                if (!room.Raised.Contains(table) || !IsLowEnough(room, p.Y) || !IsInside(table.Outline, p, TableEdgeMin))
                    continue;
                spots.Add(new Spot(Facing(p, seeker), Band.Open, SurfaceKind.Table, PropKind.None, false));
                return;
            }
        }

        static void AddOnWall(List<Spot> spots, RoomModel room, RoomSurface wall)
        {
            double length = Math.Sqrt((double)wall.Normal.X * wall.Normal.X + (double)wall.Normal.Z * wall.Normal.Z);
            if (!wall.IsUpright || length < 0.9)
                return;
            float outX = (float)(wall.Normal.X / length), outZ = (float)(wall.Normal.Z / length);

            // The wall's outline as a flat drawing: how far along the wall, and how high.
            float Along(Vec3 point) => (point.X - wall.Center.X) * outZ - (point.Z - wall.Center.Z) * outX;
            List<Vec3> drawing = wall.Outline.Select(point => new Vec3(Along(point), 0, point.Y)).ToList();
            float from = drawing.Min(point => point.X), to = drawing.Max(point => point.X);

            for (float along = from + Grid; along <= to - Grid + Rounding; along += Grid)
            {
                float wallX = wall.Center.X + along * outZ, wallZ = wall.Center.Z - along * outX;
                var front = new Vec3(wallX + outX * SeenInFrontOfWall, 0, wallZ + outZ * SeenInFrontOfWall);
                if (!room.Floors.Any(floor => Flat.Inside(floor.Outline, front)))
                    continue;

                for (float above = WallBaseMin; above <= WallBaseMax + Rounding; above += Grid)
                {
                    float y = room.FloorY.Value + above;
                    var p = new Vec3(wallX + outX * OffWall, y, wallZ + outZ * OffWall);
                    if (!IsLowEnough(room, y)
                        || !IsInside(drawing, new Vec3(along, 0, y + CreatureHeight / 2), BodyRadius)
                        || !IsClear(room.Raised, p, WallFromRaised)
                        || !IsClear(room.Lower, p, FromStairsDown)
                        || !IsClear(room.Uprights.Where(other => other != wall && !IsSameWay(other, wall)), p, BodyRadius)
                        || MetersIn(room, p) == null)
                        continue;
                    spots.Add(new Spot(Turned(p, outX, outZ), Band.Tricky, SurfaceKind.Wall, PropKind.None, false));
                }
            }
        }

        static bool IsClear(IEnumerable<RoomSurface> things, Vec3 p, float distance)
        {
            foreach (RoomSurface thing in things)
                if (!(Flat.DistanceTo(thing, p) >= distance - Rounding)) // an unknown distance is not clear
                    return false;
            return true;
        }

        static bool IsInside(IReadOnlyList<Vec3> outline, Vec3 p, float margin) =>
            Flat.Inside(outline, p) && Flat.EdgeDistance(outline, p) >= margin - Rounding;

        static bool IsInCorner(IEnumerable<RoomSurface> uprights, Vec3 p)
        {
            List<RoomSurface> near = uprights.Where(upright => Flat.DistanceTo(upright, p) <= InCorner + Rounding).ToList();
            return near.Any(a => near.Any(b => !IsSameWay(a, b)));
        }

        // The iPad often sees one wall as two surfaces. Two that face the same way, or back to back, are not a corner.
        static bool IsSameWay(RoomSurface a, RoomSurface b) => Math.Abs(a.Normal.X * b.Normal.X + a.Normal.Z * b.Normal.Z) > 0.7f;

        static PoseData Facing(Vec3 p, Vec3 toward) => Turned(p, toward.X - p.X, toward.Z - p.Z);

        // Turned about the upright axis so that the creature's front (+Z) points along (x, z).
        static PoseData Turned(Vec3 p, float x, float z)
        {
            double half = Math.Atan2(x, z) / 2;
            return new PoseData(p, 0, (float)Math.Sin(half), 0, (float)Math.Cos(half));
        }
    }
}
