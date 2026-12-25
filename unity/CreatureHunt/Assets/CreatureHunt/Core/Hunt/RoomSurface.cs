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

        public RoomSurface(string id, SurfaceKind kind, Vec3 center, Vec3 normal, IReadOnlyList<Vec3> outline)
        {
            Id = id;
            Kind = kind;
            Center = center;
            Normal = normal;
            // A surface with no usable outline still stands somewhere, so it counts as the single place at its center.
            Outline = outline.Count > 0 && outline.All(IsFinite) ? outline.ToArray() : new[] { center };
            Area = AreaOf(Outline);
        }

        public bool IsUp => Normal.Y > 0.9f;
        public bool IsUpright => Math.Abs(Normal.Y) <= 0.2f;

        static bool IsFinite(Vec3 p) => !float.IsNaN(p.X + p.Y + p.Z) && !float.IsInfinity(p.X + p.Y + p.Z);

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
