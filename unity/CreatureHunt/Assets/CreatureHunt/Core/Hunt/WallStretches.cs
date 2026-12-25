using System;
using System.Collections.Generic;
using System.Linq;

namespace CreatureHunt.Core
{
    /// <summary>
    /// Cuts something upright into stretches that are tall and stretches that are not. One outline can hold a whole wall with a
    /// doorway in it, or a wall that goes on as a railing, and only the tall stretches keep a child from what is behind them.
    /// </summary>
    static class WallStretches
    {
        // Tall means unbroken from the first height to the second, above the floor.
        const float TallFrom = 0.5f, TallTo = 1.5f;
        const float Shortest = 0.002f;

        public static void Sort(RoomSurface upright, float floorY, List<RoomSurface> tall, List<RoomSurface> low)
        {
            float length = Flat.Distance(upright.End1, upright.End2);
            if (!upright.IsUpright || length < Shortest)
            {
                low.Add(upright);
                return;
            }

            // The outline as a flat drawing: how far along, and how high above the floor.
            Vec3 from = upright.End1, to = upright.End2;
            float unitX = (to.X - from.X) / length, unitZ = (to.Z - from.Z) / length;
            List<(float along, float height)> drawing = upright.Outline
                .Select(p => ((p.X - from.X) * unitX + (p.Z - from.Z) * unitZ, p.Y - floorY)).ToList();

            // Between two neighboring cuts nothing changes, so the middle says it for the whole stretch.
            List<float> cuts = CutsOf(drawing);
            var stretches = new List<(float start, float end, bool isTall)>();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                if (cuts[i + 1] - cuts[i] < Shortest)
                    continue;
                bool isTall = IsTallAt(drawing, (cuts[i] + cuts[i + 1]) / 2);
                if (stretches.Count > 0 && stretches[stretches.Count - 1].isTall == isTall)
                    stretches[stretches.Count - 1] = (stretches[stretches.Count - 1].start, cuts[i + 1], isTall);
                else
                    stretches.Add((cuts[i], cuts[i + 1], isTall));
            }
            if (stretches.Count == 1)
            {
                (stretches[0].isTall ? tall : low).Add(upright);
                return;
            }

            foreach ((float start, float end, bool isTall) in stretches)
            {
                Vec3 At(float along, float height) => new Vec3(from.X + unitX * along, floorY + height, from.Z + unitZ * along);
                (isTall ? tall : low).Add(new RoomSurface(upright.Id, upright.Kind, At((start + end) / 2, (TallFrom + TallTo) / 2), upright.Normal,
                    new[] { At(start, TallFrom), At(start, TallTo), At(end, TallTo), At(end, TallFrom) }));
            }
        }

        // Every corner, and every place where a side passes one of the two heights.
        static List<float> CutsOf(List<(float along, float height)> drawing)
        {
            var cuts = new List<float>();
            for (int i = 0; i < drawing.Count; i++)
            {
                (float along, float height) a = drawing[i], b = drawing[(i + 1) % drawing.Count];
                cuts.Add(a.along);
                foreach (float height in new[] { TallFrom, TallTo })
                    if (a.height < height != b.height < height)
                        cuts.Add(a.along + (b.along - a.along) * (height - a.height) / (b.height - a.height));
            }
            cuts.Sort();
            return cuts;
        }

        static bool IsTallAt(List<(float along, float height)> drawing, float along)
        {
            var sides = new List<float>();
            for (int i = 0; i < drawing.Count; i++)
            {
                (float along, float height) a = drawing[i], b = drawing[(i + 1) % drawing.Count];
                if (a.along < along != b.along < along)
                    sides.Add(a.height + (b.height - a.height) * (along - a.along) / (b.along - a.along));
            }
            sides.Sort();
            // From below: into the wall, out of it, into it again and so on.
            for (int i = 0; i + 1 < sides.Count; i += 2)
                if (sides[i] <= TallFrom && sides[i + 1] >= TallTo)
                    return true;
            return false;
        }
    }
}
