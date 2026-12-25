using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// The room's surfaces sorted by what they mean for hiding creatures. Doubtful surfaces are never floor. Height counts for
    /// more than the label, as the iPad may call a bed a floor or a stove a table.
    /// </summary>
    public sealed class RoomModel
    {
        const float SameHeight = 0.10f;
        const float SmallestUnnamedFloor = 1.0f;
        const float IpadAboveFloorMin = 1.0f, IpadAboveFloorMax = 1.8f;
        const float WalkOverFloor = 0.5f;

        // A named floor may have pieces up to SameHeight apart. Anything else this far from the floor's height is not part of it.
        const float SameHeightUnnamed = 0.05f;

        // A lower surface this big and this near to the walk may be the real floor.
        const float SizeableArea = 0.3f;
        const float NearWalk = 0.5f;

        // Something that leans or faces down, such as a ceiling, is out of a child's way from here up.
        const float OverHead = 2.0f;

        SafeGround ground;
        SafeWays ways;

        public float? FloorY { get; }
        public IReadOnlyList<RoomSurface> Floors { get; }

        /// <summary>Only what the iPad calls a table. Seats and Walls are the same: believed only with TableAndWallSpots.</summary>
        public IReadOnlyList<RoomSurface> Tables { get; }

        public IReadOnlyList<RoomSurface> Seats { get; }
        public IReadOnlyList<RoomSurface> Walls { get; }

        /// <summary>Walls and everything else upright, such as gates and cupboard fronts. Nobody walks through these.</summary>
        public IReadOnlyList<RoomSurface> Uprights { get; }

        /// <summary>
        /// The stretches of the uprights that reach unbroken from near the floor to above a grown-up's chest. Only these end a
        /// room safely.
        /// </summary>
        public IReadOnlyList<RoomSurface> TallUprights { get; }

        /// <summary>All other stretches: gates, railings, and also doorways and windows in a tall wall.</summary>
        public IReadOnlyList<RoomSurface> LowUprights { get; }

        /// <summary>Everything above the floor that is not upright, labeled or not, level or not.</summary>
        public IReadOnlyList<RoomSurface> Raised { get; }

        /// <summary>Everything that lies or goes below the floor, such as a step or a landing down some stairs.</summary>
        public IReadOnlyList<RoomSurface> Lower { get; }

        /// <summary>True when a lower surface near the walk may be the real floor. There is no floor then: the room must be scanned again.</summary>
        public bool IsFloorInDoubt { get; }

        public SafeArea Safe { get; }
        public bool TableAndWallSpots { get; }

        /// <summary>Where on the floor a child may be sent. Worked out once, when first asked for.</summary>
        public SafeGround Ground => ground ??= new SafeGround(this);

        /// <summary>The ways a child may be sent along. Worked out once, when first asked for.</summary>
        public SafeWays Ways => ways ??= new SafeWays(this);

        public RoomModel(IReadOnlyList<RoomSurface> surfaces, SafeArea safe, bool tableAndWallSpots = HuntSettings.TableAndWallSpots)
        {
            Safe = safe;
            TableAndWallSpots = tableAndWallSpots;
            List<RoomSurface> ups = surfaces.Where(surface => surface.IsUp).ToList();
            Tables = ups.Where(surface => surface.Kind == SurfaceKind.Table).ToList();
            Seats = ups.Where(surface => surface.Kind == SurfaceKind.Seat).ToList();
            Walls = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall).ToList();
            Uprights = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall || surface.IsUpright).ToList();
            List<RoomSurface> leaning = surfaces.Where(surface => !surface.IsUp && !surface.IsUpright).ToList();

            RoomSurface floor = FindFloor(ups, safe);
            if (floor != null && ups.Any(surface => surface.Area >= SizeableArea && floor.Center.Y - surface.Center.Y > SameHeight
                && safe.Steps.Any(step => !surface.IsFar(step, NearWalk) && Flat.DistanceTo(surface, step) <= NearWalk)))
            {
                IsFloorInDoubt = true;
                floor = null;
            }
            FloorY = floor?.Center.Y;
            if (floor == null)
            {
                Floors = Lower = TallUprights = LowUprights = new List<RoomSurface>();
                Raised = ups.Concat(leaning).ToList();
                return;
            }
            // Measured down from the highest piece, so that no two pieces of floor are more than a small step apart.
            List<RoomSurface> level = ups.Where(surface => IsLevelWith(floor, surface)).ToList();
            float floorY = floor.Center.Y, highest = level.Max(surface => surface.Center.Y);
            Floors = level.Where(surface => highest - surface.Center.Y <= StepWithin(surface, floor)).ToList();
            // Something that slopes can be both a drop and in the way. The heights are asked for as "not low" and so on, so that
            // a surface at an unknown height counts as raised.
            Lower = ups.Where(surface => highest - surface.Center.Y > StepWithin(surface, floor))
                .Concat(leaning.Where(surface => highest - surface.Bottom > SameHeightUnnamed)).ToList();
            Raised = ups.Where(surface => !(surface.Center.Y - floorY <= StepWithin(surface, floor)))
                .Concat(leaning.Where(surface => !(surface.Top - floorY <= SameHeightUnnamed) && !(surface.Bottom - floorY >= OverHead))).ToList();

            var tall = new List<RoomSurface>();
            var low = new List<RoomSurface>();
            foreach (RoomSurface upright in Uprights)
                WallStretches.Sort(upright, floorY, tall, low);
            TallUprights = tall;
            LowUprights = low;
        }

        // The floor is what the grown-up walked on: right under at least half of the walk, with nothing lower under any of it,
        // and as far below the iPad as a standing person holds it. A label or a size alone is not enough: a bed can be called
        // floor, a landing can be bigger than the room, and people walk close round beds and tables.
        static RoomSurface FindFloor(List<RoomSurface> ups, SafeArea safe)
        {
            if (safe.Steps.Count == 0)
                return null;
            float ipad = safe.Steps.Average(step => step.Y);
            List<RoomSurface> walkedOver = ups.Where(surface => safe.Steps.Any(surface.Covers)).ToList();
            if (walkedOver.Count == 0)
                return null;
            float lowest = walkedOver.Min(surface => surface.Center.Y);

            int StepsOver(RoomSurface floor)
            {
                List<RoomSurface> level = ups.Where(surface => IsLevelWith(floor, surface)).ToList();
                return safe.Steps.Count(step => level.Any(surface => surface.Covers(step)));
            }

            return walkedOver.Where(surface => surface.HasOutline && (surface.Kind == SurfaceKind.Floor
                    || surface.Kind == SurfaceKind.Other && surface.Area >= SmallestUnnamedFloor))
                .Where(surface => ipad - surface.Center.Y >= IpadAboveFloorMin && ipad - surface.Center.Y <= IpadAboveFloorMax)
                .Where(surface => surface.Center.Y - lowest <= SameHeight)
                .Select(surface => (surface, steps: StepsOver(surface)))
                .Where(found => found.steps >= safe.Steps.Count * WalkOverFloor)
                .OrderByDescending(found => found.steps)
                .ThenBy(found => found.surface.Kind == SurfaceKind.Floor ? 0 : 1)
                .ThenByDescending(found => found.surface.Area)
                .Select(found => found.surface).FirstOrDefault();
        }

        static bool IsLevelWith(RoomSurface floor, RoomSurface surface) => surface.Kind == floor.Kind && surface.HasOutline
            && Math.Abs(surface.Center.Y - floor.Center.Y) <= StepWithin(surface, floor);

        static float StepWithin(RoomSurface surface, RoomSurface floor) =>
            surface.Kind == SurfaceKind.Floor && floor.Kind == SurfaceKind.Floor ? SameHeight : SameHeightUnnamed;
    }
}
