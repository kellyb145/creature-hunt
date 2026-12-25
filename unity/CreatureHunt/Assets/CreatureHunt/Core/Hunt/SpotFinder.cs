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
    /// Lists every place in a room where a creature may hide. SafeGround says where a child may be sent; the limits here keep
    /// children from climbing and reaching over things. Unless the room was made with TableAndWallSpots, creatures only stand
    /// on open floor. Too few spots means fewer creatures, never a bad spot.
    /// </summary>
    public static class SpotFinder
    {
        public const float CreatureHeight = 0.30f;
        const float HighestTop = 1.2f;
        const float Grid = SafeGround.Grid;
        const float Rounding = SafeGround.Rounding;
        const float BodyRadius = SafeGround.BodyRadius;
        const float HeadRoom = 0.05f;

        const float OpenFromThings = 0.5f;
        const float SameTable = 0.05f;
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

            foreach (Vec3 place in room.Ways.HidingPlaces)
                AddOnFloor(spots, room, seeker, place);
            if (!room.TableAndWallSpots)
                return spots;
            // Before these are switched on, somebody has to decide how a child gets to them: no safe way ends under a table.

            foreach (Vec3 p in room.Ground.GridNearWalk())
            {
                if (!room.Raised.Any(surface => surface.Covers(p)) || !room.Ground.IsSafe(p) || !(room.Ground.MetersIn(p) is float metersIn))
                    continue;
                AddUnderFurniture(spots, room, seeker, p, metersIn);
                AddOnTables(spots, room, seeker, p, metersIn);
            }
            foreach (RoomSurface wall in room.Walls.Intersect(room.TallUprights))
                AddOnWall(spots, room, wall);
            return spots;
        }

        static bool IsLowEnough(RoomModel room, float baseY) => baseY + CreatureHeight <= room.FloorY.Value + HighestTop + Rounding;

        static void AddOnFloor(List<Spot> spots, RoomModel room, Vec3 seeker, Vec3 p)
        {
            PoseData pose = Facing(p, seeker);
            if (IsClear(room.Raised, p, OpenFromThings) && IsClear(room.Uprights, p, OpenFromThings))
            {
                bool isEven = (Math.Round(p.X / Grid) + Math.Round(p.Z / Grid)) % 2 == 0;
                spots.Add(new Spot(pose, Band.Open, SurfaceKind.Floor, PropKind.None, false));
                if (room.Ground.HasRoomForProp(p))
                {
                    spots.Add(new Spot(pose, Band.Tucked, SurfaceKind.Floor, isEven ? PropKind.Bush : PropKind.Log, false));
                    spots.Add(new Spot(pose, Band.Tricky, SurfaceKind.Floor, PropKind.Box, true));
                }
            }
            if (!IsClear(room.TallUprights, p, BesideUpright + 2 * Rounding))
                spots.Add(new Spot(pose, Band.Tucked, SurfaceKind.Floor, PropKind.None, false));
            if (Flat.Distance(p, seeker) >= CornerFromSeeker && IsInCorner(room.TallUprights, p))
                spots.Add(new Spot(pose, Band.Tricky, SurfaceKind.Floor, PropKind.None, false));
        }

        // The iPad rarely sees the floor under furniture, so floor right beside it is enough.
        static void AddUnderFurniture(List<Spot> spots, RoomModel room, Vec3 seeker, Vec3 p, float metersIn)
        {
            // Everything over the creature must leave room for it, such as a shelf low under a table.
            if (metersIn > UnderEdgeMax + Rounding
                || !room.Floors.Any(floor => Flat.DistanceTo(floor, p) <= UnderFromFloor)
                || !IsClear(room.Raised.Where(surface => surface.Center.Y - p.Y < CreatureHeight + HeadRoom), p, BodyRadius)
                || !room.Tables.Concat(room.Seats).Any(furniture => IsInside(furniture, p, UnderEdgeMin)))
                return;
            spots.Add(new Spot(Facing(p, seeker), Band.Tucked, SurfaceKind.Floor, PropKind.None, false));
        }

        static void AddOnTables(List<Spot> spots, RoomModel room, Vec3 seeker, Vec3 above, float metersIn)
        {
            // One piece of furniture can be seen as both a seat and a table, so a seat at the same place rules it out.
            if (metersIn > TableEdgeMax + Rounding
                || !IsClear(room.Raised.Where(surface => surface.Kind != SurfaceKind.Table), above, BodyRadius))
                return;
            foreach (RoomSurface table in room.Tables)
            {
                var p = new Vec3(above.X, table.Center.Y, above.Z);
                // Another top just above would go through the creature. One at nearly the same height is this table again.
                bool HasTopAbove() => !IsClear(room.Raised.Where(other => other.Center.Y > p.Y + SameTable
                    && other.Center.Y < p.Y + CreatureHeight + HeadRoom), p, BodyRadius);
                if (!room.Raised.Contains(table) || !IsLowEnough(room, p.Y) || !IsInside(table, p, TableEdgeMin) || HasTopAbove())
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
                if (!room.Floors.Any(floor => floor.Covers(front)))
                    continue;

                for (float above = WallBaseMin; above <= WallBaseMax + Rounding; above += Grid)
                {
                    float y = room.FloorY.Value + above;
                    var p = new Vec3(wallX + outX * OffWall, y, wallZ + outZ * OffWall);
                    if (!IsLowEnough(room, y)
                        || !IsInDrawing(drawing, new Vec3(along, 0, y + CreatureHeight / 2))
                        || !IsClear(room.Raised, p, WallFromRaised)
                        || !room.Ground.IsAwayFromDrops(p)
                        || !IsClear(room.Uprights.Where(other => other != wall && !IsSameWay(other, wall)), p, BodyRadius)
                        || room.Ground.MetersIn(p) == null)
                        continue;
                    spots.Add(new Spot(Turned(p, outX, outZ), Band.Tricky, SurfaceKind.Wall, PropKind.None, false));
                }
            }
        }

        static bool IsClear(IEnumerable<RoomSurface> things, Vec3 p, float distance) => SafeGround.IsClear(things, p, distance);

        static bool IsInside(RoomSurface surface, Vec3 p, float margin) => SafeGround.IsInside(surface, p, margin);

        static bool IsInDrawing(IReadOnlyList<Vec3> drawing, Vec3 p) =>
            Flat.Inside(drawing, p) && Flat.EdgeDistance(drawing, p) >= BodyRadius - Rounding;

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
