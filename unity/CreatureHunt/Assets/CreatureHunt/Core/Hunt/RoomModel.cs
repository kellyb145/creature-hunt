using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>The room's surfaces sorted by what they mean for hiding creatures. Doubtful surfaces are never floor.</summary>
    public sealed class RoomModel
    {
        const float SameHeight = 0.10f;
        const float RaisedBy = 0.15f;
        const float SmallestUnnamedFloor = 1.0f;
        const float IpadAboveFloorMin = 1.0f, IpadAboveFloorMax = 1.8f;
        const float BesideWalk = 0.5f;
        const float TallUpright = 1.0f;

        public float? FloorY { get; }
        public IReadOnlyList<RoomSurface> Floors { get; }
        public IReadOnlyList<RoomSurface> Tables { get; }
        public IReadOnlyList<RoomSurface> Seats { get; }

        /// <summary>Only surfaces labeled as walls.</summary>
        public IReadOnlyList<RoomSurface> Walls { get; }

        /// <summary>Walls, and anything else tall and upright. Nobody walks through these.</summary>
        public IReadOnlyList<RoomSurface> Uprights { get; }

        /// <summary>Everything above the floor that something could stand on, labeled or not.</summary>
        public IReadOnlyList<RoomSurface> Raised { get; }

        /// <summary>Everything clearly below the floor, such as a landing down some stairs.</summary>
        public IReadOnlyList<RoomSurface> Lower { get; }

        public SafeArea Safe { get; }

        public RoomModel(IReadOnlyList<RoomSurface> surfaces, SafeArea safe)
        {
            Safe = safe;
            List<RoomSurface> ups = surfaces.Where(surface => surface.IsUp).ToList();
            Tables = ups.Where(surface => surface.Kind == SurfaceKind.Table).ToList();
            Seats = ups.Where(surface => surface.Kind == SurfaceKind.Seat).ToList();
            Walls = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall).ToList();
            Uprights = surfaces.Where(surface => surface.Kind == SurfaceKind.Wall
                || surface.Kind == SurfaceKind.Other && surface.IsUpright && Height(surface) >= TallUpright).ToList();

            RoomSurface floor = FindFloor(ups, safe);
            FloorY = floor?.Center.Y;
            Floors = floor == null
                ? new List<RoomSurface>()
                : ups.Where(surface => surface.Kind == floor.Kind && IsLevelWith(floor, surface)).ToList();
            // Written as "not low" so that a surface at an unknown height counts as raised.
            Raised = floor == null ? ups : ups.Where(surface => !(Above(floor, surface) <= RaisedBy)).ToList();
            Lower = floor == null
                ? new List<RoomSurface>()
                : ups.Where(surface => Above(floor, surface) < -RaisedBy).ToList();
        }

        // The floor is what the grown-up walked on: under the walk, and as far below the iPad as a standing person holds it.
        // The label or the size alone is not enough: a bed can be called floor, and a landing can be bigger than the room.
        static RoomSurface FindFloor(List<RoomSurface> ups, SafeArea safe)
        {
            if (safe.Steps.Count == 0)
                return null;
            float ipad = safe.Steps.Average(step => step.Y);
            List<RoomSurface> likely = ups.Where(surface => surface.Kind == SurfaceKind.Floor
                    || surface.Kind == SurfaceKind.Other && surface.Area >= SmallestUnnamedFloor)
                .Where(surface => ipad - surface.Center.Y >= IpadAboveFloorMin && ipad - surface.Center.Y <= IpadAboveFloorMax).ToList();

            int StepsWithin(RoomSurface floor, float distance)
            {
                List<RoomSurface> level = likely.Where(surface => IsLevelWith(floor, surface)).ToList();
                return safe.Steps.Count(step => level.Any(surface => Flat.DistanceTo(surface, step) <= distance));
            }

            return likely.Where(surface => StepsWithin(surface, BesideWalk) > 0)
                .OrderByDescending(surface => StepsWithin(surface, 0))
                .ThenByDescending(surface => StepsWithin(surface, BesideWalk))
                .ThenBy(surface => surface.Kind == SurfaceKind.Floor ? 0 : 1)
                .ThenByDescending(surface => surface.Area).FirstOrDefault();
        }

        static bool IsLevelWith(RoomSurface floor, RoomSurface surface) => Math.Abs(Above(floor, surface)) <= SameHeight;

        static float Above(RoomSurface floor, RoomSurface surface) => surface.Center.Y - floor.Center.Y;

        static float Height(RoomSurface surface) =>
            surface.Outline.Count == 0 ? 0f : surface.Outline.Max(point => point.Y) - surface.Outline.Min(point => point.Y);
    }
}
