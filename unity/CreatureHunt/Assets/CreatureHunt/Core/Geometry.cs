using System;

namespace CreatureHunt.Core
{
    public readonly struct Vec3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static float Distance(Vec3 a, Vec3 b)
        {
            double dx = (double)a.X - b.X;
            double dy = (double)a.Y - b.Y;
            double dz = (double)a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>A position and a rotation (as a quaternion).</summary>
    public readonly struct PoseData
    {
        public readonly Vec3 Position;
        public readonly float Qx;
        public readonly float Qy;
        public readonly float Qz;
        public readonly float Qw;

        public PoseData(Vec3 position, float qx, float qy, float qz, float qw)
        {
            Position = position;
            Qx = qx;
            Qy = qy;
            Qz = qz;
            Qw = qw;
        }
    }
}
