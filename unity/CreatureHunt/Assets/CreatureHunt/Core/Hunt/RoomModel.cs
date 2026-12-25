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
        const float FloorBelowIpad = 0.5f;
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

            // Without a label the lowest large surface is taken as the floor. Once one is labeled, unnamed ones never are.
            RoomSurface floor = ups.Where(surface => surface.Kind == SurfaceKind.Floor)
                .OrderByDescending(surface => surface.Area).FirstOrDefault() ?? LikelyFloor(ups, safe);
            FloorY = floor?.Center.Y;
            Floors = floor == null
                ? new List<RoomSurface>()
                : ups.Where(surface => surface.Kind == floor.Kind && Above(floor, surface) <= SameHeight
                    && Above(floor, surface) >= -SameHeight).ToList();
            Raised = floor == null ? ups : ups.Where(surface => Above(floor, surface) > RaisedBy).ToList();
            Lower = floor == null
                ? new List<RoomSurface>()
                : ups.Where(surface => Above(floor, surface) < -RaisedBy).ToList();
        }

        static RoomSurface LikelyFloor(IEnumerable<RoomSurface> ups, SafeArea safe)
        {
            if (safe.Steps.Count == 0)
                return null;
            float ipad = safe.Steps.Average(step => step.Y);
            return ups.Where(surface => surface.Kind == SurfaceKind.Other && surface.Area >= SmallestUnnamedFloor
                && ipad - surface.Center.Y >= FloorBelowIpad).OrderBy(surface => surface.Center.Y).FirstOrDefault();
        }

        static float Above(RoomSurface floor, RoomSurface surface) => surface.Center.Y - floor.Center.Y;

        static float Height(RoomSurface surface) =>
            surface.Outline.Count == 0 ? 0f : surface.Outline.Max(point => point.Y) - surface.Outline.Min(point => point.Y);
    }
}
