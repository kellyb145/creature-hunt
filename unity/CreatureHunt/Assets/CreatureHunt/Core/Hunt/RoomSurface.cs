using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>What the iPad says a surface is. Other means it could not say, or it is something else.</summary>
    public enum SurfaceKind { Floor, Table, Seat, Wall, Other }

    /// <summary>One flat surface of the room: its label and its outline, in session space.</summary>
    public sealed class RoomSurface
    {
        public string Id { get; }
        public SurfaceKind Kind { get; }
        public Vec3 Center { get; }
        public Vec3 Normal { get; }
        public IReadOnlyList<Vec3> Outline { get; }
        public float Area { get; }

        /// <summary>False when the iPad gave no usable outline. It then counts as a circle, and is never floor or a wall.</summary>
        public bool HasOutline { get; }

        const float UnknownSize = 1.0f;
        const float SmallestArea = 0.001f;

        // The smallest box round the outline seen from above, and how low and high it goes.
        readonly float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        readonly float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;

        public float Bottom { get; } = float.PositiveInfinity;
        public float Top { get; } = float.NegativeInfinity;

        /// <summary>From above an upright surface is a line. These are its two ends.</summary>
        internal Vec3 End1 { get; }
        internal Vec3 End2 { get; }

        public RoomSurface(string id, SurfaceKind kind, Vec3 center, Vec3 normal, IReadOnlyList<Vec3> outline)
        {
            Id = id;
            Kind = kind;
            Center = center;
            Normal = normal;
            HasOutline = outline.Count >= 3 && outline.All(IsFinite) && AreaOf(outline) >= SmallestArea;
            Outline = HasOutline ? outline.ToArray() : CircleRound(center, outline);
            Area = HasOutline ? AreaOf(Outline) : 0;
            foreach (Vec3 p in Outline)
            {
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minZ = Math.Min(minZ, p.Z);
                maxZ = Math.Max(maxZ, p.Z);
                Bottom = Math.Min(Bottom, p.Y);
                Top = Math.Max(Top, p.Y);
            }
            // A thing at an unknown place is never far away.
            if (!IsFinite(center))
                minX = maxX = minZ = maxZ = float.NaN;
            End1 = Farthest(Outline, Outline[0]);
            End2 = Farthest(Outline, End1);
        }

        /// <summary>True when a place is over or under this surface.</summary>
        public bool Covers(Vec3 p) => !(p.X < minX || p.X > maxX || p.Z < minZ || p.Z > maxZ) && Flat.Inside(Outline, p);

        /// <summary>Quick and rough: true only when a place is surely farther than this from the surface.</summary>
        internal bool IsFar(Vec3 p, float distance) =>
            p.X < minX - distance || p.X > maxX + distance || p.Z < minZ - distance || p.Z > maxZ + distance;

        /// <summary>Flat enough to stand on: within 10 degrees of level.</summary>
        public bool IsUp => Normal.Y > 0.985f;

        /// <summary>Within 12 degrees of straight up. Whatever is neither this nor flat leans or slopes, and only gets in the way.</summary>
        public bool IsUpright => HasOutline && Math.Abs(Normal.Y) <= 0.2f;

        static bool IsFinite(Vec3 p) => !float.IsNaN(p.X + p.Y + p.Z) && !float.IsInfinity(p.X + p.Y + p.Z);

        // Something stands here, but nobody knows how big it is.
        static Vec3[] CircleRound(Vec3 center, IReadOnlyList<Vec3> points)
        {
            const int corners = 16;
            double radius = UnknownSize + points.Where(IsFinite).Select(p => Flat.Distance(p, center)).DefaultIfEmpty(0).Max();
            // The sides of the drawing must not cut into the circle.
            radius /= Math.Cos(Math.PI / corners);
            return Enumerable.Range(0, corners).Select(i => i * 2 * Math.PI / corners).Select(angle =>
                new Vec3(center.X + (float)(radius * Math.Cos(angle)), center.Y, center.Z + (float)(radius * Math.Sin(angle)))).ToArray();
        }

        static Vec3 Farthest(IReadOnlyList<Vec3> points, Vec3 from)
        {
            Vec3 best = from;
            foreach (Vec3 point in points)
                if (Flat.Distance(point, from) > Flat.Distance(best, from))
                    best = point;
            return best;
        }

        // Newell's method: works for a flat shape at any angle.
        static float AreaOf(IReadOnlyList<Vec3> outline)
        {
            double x = 0, y = 0, z = 0;
            for (int i = 0; i < outline.Count; i++)
            {
                Vec3 a = outline[i];
                Vec3 b = outline[(i + 1) % outline.Count];
                x += ((double)a.Y - b.Y) * ((double)a.Z + b.Z);
                y += ((double)a.Z - b.Z) * ((double)a.X + b.X);
                z += ((double)a.X - b.X) * ((double)a.Y + b.Y);
            }
            return (float)(Math.Sqrt(x * x + y * y + z * z) / 2);
        }
    }
}
