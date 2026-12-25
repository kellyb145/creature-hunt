namespace CreatureHunt.Core
{
    /// <summary>
    /// The game knows the way over one floor only. An iPad that is much higher or lower than usual above it is on the stairs, on
    /// another floor, or lies on the ground. What this cannot see: a child on a sofa or a low table, the first steps up a
    /// stairway, and the first steps down.
    /// </summary>
    public sealed class HeightBand
    {
        /// <summary>
        /// Above the floor. A small child who sits on the floor holds an iPad about 0.35 m high, one who stands 0.6 to 0.9 m,
        /// and a grown-up of 2 m holds it 1.8 m high at most, in front of the eyes.
        /// </summary>
        public const float Lowest = 0.3f, Highest = 2.0f;

        // Once outside it has to come this much further back, or everything would flicker at the edge.
        const float Back = 0.05f;

        bool isOutside;

        public bool IsInside(float aboveFloor)
        {
            float back = isOutside ? Back : 0;
            // No number is outside too.
            isOutside = !(aboveFloor >= Lowest + back && aboveFloor <= Highest - back);
            return !isOutside;
        }
    }
}
