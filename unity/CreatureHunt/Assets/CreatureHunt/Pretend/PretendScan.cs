using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;

namespace CreatureHunt.Pretend
{
    /// <summary>Finds a practice room's surfaces bit by bit, as an iPad does: each one once it has been looked at for a while.</summary>
    public sealed class PretendScan
    {
        const float SeesUpTo = 4f;
        const double SecondsToSee = 0.5;
        const double Rounding = 1e-6;
        static readonly double InView = Math.Cos(30 * Math.PI / 180);

        readonly PracticeRoom room;
        readonly double[] looked;
        readonly List<RoomSurface> seen = new List<RoomSurface>();
        double lastNow = double.NaN;

        public IReadOnlyList<RoomSurface> Seen => seen;

        public PretendScan(PracticeRoom room)
        {
            this.room = room;
            looked = new double[room.Surfaces.Count];
        }

        public void Tick(double now, SeekerLook look)
        {
            double passed = double.IsNaN(lastNow) ? 0 : now - lastNow;
            lastNow = now;
            if (!look.Tracking)
                return;
            for (int i = 0; i < looked.Length; i++)
            {
                RoomSurface surface = room.Surfaces[i];
                if (looked[i] >= SecondsToSee - Rounding || !Points(surface).Any(point => IsInView(look, point)))
                    continue;
                looked[i] += passed;
                if (looked[i] >= SecondsToSee - Rounding)
                    seen.Add(surface);
            }
        }

        // The middle, the corners and the middles of the sides stand for the whole surface.
        static IEnumerable<Vec3> Points(RoomSurface surface)
        {
            yield return surface.Center;
            for (int i = 0; i < surface.Outline.Count; i++)
            {
                Vec3 a = surface.Outline[i], b = surface.Outline[(i + 1) % surface.Outline.Count];
                yield return a;
                yield return new Vec3((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
            }
        }

        static bool IsInView(SeekerLook look, Vec3 point)
        {
            float distance = Vec3.Distance(look.Position, point);
            if (distance > SeesUpTo || distance == 0)
                return false;
            Vec3 f = look.Forward;
            double along = ((double)point.X - look.Position.X) * f.X + ((double)point.Y - look.Position.Y) * f.Y + ((double)point.Z - look.Position.Z) * f.Z;
            return along / (distance * Vec3.Distance(f, new Vec3(0, 0, 0))) >= InView;
        }
    }
}
