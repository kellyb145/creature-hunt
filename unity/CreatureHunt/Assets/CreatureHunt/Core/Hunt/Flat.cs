using System;
using System.Collections.Generic;

namespace CreatureHunt.Core
{
    /// <summary>Distances and shapes seen from above: height is ignored.</summary>
    public static class Flat
    {
        public static float Distance(Vec3 a, Vec3 b)
        {
            double dx = (double)a.X - b.X;
            double dz = (double)a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static bool Inside(IReadOnlyList<Vec3> outline, Vec3 p)
        {
            bool inside = false;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Vec3 a = outline[i];
                Vec3 b = outline[j];
                if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>How far a place is from the nearest edge, whether it is inside or outside.</summary>
        public static float EdgeDistance(IReadOnlyList<Vec3> outline, Vec3 p)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < outline.Count; i++)
                nearest = Math.Min(nearest, DistanceToLine(p, outline[i], outline[(i + 1) % outline.Count]));
            return nearest;
        }

        /// <summary>How far a place is from a surface: 0 when it is over or under it.</summary>
        public static float DistanceTo(RoomSurface surface, Vec3 p) =>
            Inside(surface.Outline, p) ? 0f : EdgeDistance(surface.Outline, p);

        /// <summary>True when the straight way from a to b goes through the wall, or touches it.</summary>
        public static bool Crosses(Vec3 a, Vec3 b, RoomSurface wall)
        {
            (Vec3 from, Vec3 to) = Ends(wall);
            return Meet(a, b, from, to);
        }

        /// <summary>True when the straight way from a to b goes over a shape, even partly, or touches it.</summary>
        public static bool GoesOver(Vec3 a, Vec3 b, IReadOnlyList<Vec3> outline)
        {
            if (Inside(outline, a) || Inside(outline, b))
                return true;
            for (int i = 0; i < outline.Count; i++)
                if (Meet(a, b, outline[i], outline[(i + 1) % outline.Count]))
                    return true;
            return false;
        }

        // Do the lines a-b and from-to cross or touch?
        static bool Meet(Vec3 a, Vec3 b, Vec3 from, Vec3 to)
        {
            double sideA = Side(from, to, a), sideB = Side(from, to, b);
            double sideFrom = Side(a, b, from), sideTo = Side(a, b, to);
            if (sideA * sideB < 0 && sideFrom * sideTo < 0)
                return true;
            const float touching = 0.001f;
            return DistanceToLine(a, from, to) < touching || DistanceToLine(b, from, to) < touching
                || DistanceToLine(from, a, b) < touching || DistanceToLine(to, a, b) < touching;
        }

        // From above an upright surface is a line. These are its two ends.
        static (Vec3, Vec3) Ends(RoomSurface wall)
        {
            Vec3 first = Farthest(wall.Outline, wall.Outline[0]);
            return (first, Farthest(wall.Outline, first));
        }

        static Vec3 Farthest(IReadOnlyList<Vec3> points, Vec3 from)
        {
            Vec3 best = from;
            foreach (Vec3 point in points)
                if (Distance(point, from) > Distance(best, from))
                    best = point;
            return best;
        }

        static double Side(Vec3 a, Vec3 b, Vec3 p) =>
            ((double)b.X - a.X) * ((double)p.Z - a.Z) - ((double)b.Z - a.Z) * ((double)p.X - a.X);

        static float DistanceToLine(Vec3 p, Vec3 a, Vec3 b)
        {
            double dx = (double)b.X - a.X, dz = (double)b.Z - a.Z;
            double length = dx * dx + dz * dz;
            double along = length == 0 ? 0 : (((double)p.X - a.X) * dx + ((double)p.Z - a.Z) * dz) / length;
            along = Math.Max(0, Math.Min(1, along));
            double x = a.X + along * dx - p.X, z = a.Z + along * dz - p.Z;
            return (float)Math.Sqrt(x * x + z * z);
        }
    }
}
