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
        const float SmallestUpright = 0.3f;
        const float WallTop = 1.5f, WallBottom = 0.5f;

        SafeGround ground;

        public float? FloorY { get; }
        public IReadOnlyList<RoomSurface> Floors { get; }

        /// <summary>Only what the iPad calls a table. Seats and Walls are the same: believed only with TableAndWallSpots.</summary>
        public IReadOnlyList<RoomSurface> Tables { get; }

        public IReadOnlyList<RoomSurface> Seats { get; }
        public IReadOnlyList<RoomSurface> Walls { get; }

        /// <summary>Walls and everything else upright, such as gates and cupboard fronts. Nobody walks through these.</summary>
        public IReadOnlyList<RoomSurface> Uprights { get; }

        /// <summary>The uprights that reach from near the floor to above a grown-up's chest. Only these end a room safely.</summary>
        public IReadOnlyList<RoomSurface> TallUprights { get; }

        /// <summary>Everything above the floor that something could stand on, labeled or not.</summary>
        public IReadOnlyList<RoomSurface> Raised { get; }

        /// <summary>Everything more than 0.10 m below the floor, such as a step or a landing down some stairs.</summary>
        public IReadOnlyList<RoomSurface> Lower { get; }

        public SafeArea Safe { get; }
        public bool TableAndWallSpots { get; }

        /// <summary>Where on the floor a child may be sent. Worked out once, when first asked for.</summary>
        public SafeGround Ground => ground ??= new SafeGround(this);

        public RoomModel(IReadOnlyList<RoomSurface> surfaces, SafeArea safe, bool tableAndWallSpots = HuntSettings.TableAndWallSpots)
        {
            Safe = safe;
            TableAndWallSpots = tableAndWallSpots;
            List<RoomSurface> ups = surfaces.Where(surface => surface.IsUp).ToList();
            Tables = ups.Where(surface => surface.Kind == SurfaceKind.Table).ToList();
            Seats = ups.Where(surface => surface.Kind == SurfaceKind.Seat).ToList();
            Walls = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall).ToList();
            // One without a usable outline has no height that can be trusted, so it counts too.
            Uprights = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall || surface.IsUpright
                && (surface.Outline.Count < 3 || surface.Top - surface.Bottom >= SmallestUpright)).ToList();

            RoomSurface floor = FindFloor(ups, safe);
            FloorY = floor?.Center.Y;
            if (floor == null)
            {
                Floors = Lower = TallUprights = new List<RoomSurface>();
                Raised = ups;
                return;
            }
            // Measured down from the highest piece, so that no two pieces of floor are more than a small step apart.
            List<RoomSurface> level = ups.Where(surface => surface.Kind == floor.Kind && IsLevelWith(floor, surface)).ToList();
            float highest = level.Max(surface => surface.Center.Y);
            Floors = level.Where(surface => highest - surface.Center.Y <= SameHeight).ToList();
            Lower = ups.Where(surface => highest - surface.Center.Y > SameHeight).ToList();
            // Written as "not low" so that a surface at an unknown height counts as raised.
            Raised = ups.Where(surface => !(surface.Center.Y - floor.Center.Y <= SameHeight)).ToList();
            TallUprights = Uprights.Where(surface => surface.IsUpright
                && surface.Top - floor.Center.Y >= WallTop && surface.Bottom - floor.Center.Y <= WallBottom).ToList();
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
                List<RoomSurface> level = ups.Where(surface => surface.Kind == floor.Kind && IsLevelWith(floor, surface)).ToList();
                return safe.Steps.Count(step => level.Any(surface => surface.Covers(step)));
            }

            return walkedOver.Where(surface => surface.Kind == SurfaceKind.Floor
                    || surface.Kind == SurfaceKind.Other && surface.Area >= SmallestUnnamedFloor)
                .Where(surface => ipad - surface.Center.Y >= IpadAboveFloorMin && ipad - surface.Center.Y <= IpadAboveFloorMax)
                .Where(surface => surface.Center.Y - lowest <= SameHeight)
                .Select(surface => (surface, steps: StepsOver(surface)))
                .Where(found => found.steps >= safe.Steps.Count * WalkOverFloor)
                .OrderByDescending(found => found.steps)
                .ThenBy(found => found.surface.Kind == SurfaceKind.Floor ? 0 : 1)
                .ThenByDescending(found => found.surface.Area)
                .Select(found => found.surface).FirstOrDefault();
        }

        static bool IsLevelWith(RoomSurface floor, RoomSurface surface) => Math.Abs(surface.Center.Y - floor.Center.Y) <= SameHeight;
    }
}
