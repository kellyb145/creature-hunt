using System;

namespace CreatureHunt.Core
{
    /// <summary>Low: over the approved floor and only held too low. Off: on the stairs, on another floor, or nobody can tell.</summary>
    public enum HeightState { Fine, Low, Off }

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

        /// <summary>An iPad that lies on the floor may seem this much below it, as the height of the floor is not known better.</summary>
        public const float BelowFloor = 0.05f;

        // Once outside it has to come this much further back, or everything would flicker at the edge.
        const float Back = 0.05f;

        HeightState state;

        /// <param name="isOverFloor">Asked only when it matters: whether this is surely over the approved floor, and no stairs are near.</param>
        public HeightState Read(float aboveFloor, Func<bool> isOverFloor)
        {
            float back = state == HeightState.Fine ? 0 : Back;
            if (aboveFloor >= Lowest + back && aboveFloor <= Highest - back)
                state = HeightState.Fine;
            // Who came from the stairs is low again on the way up, and is not invited to go on before all is fine. No number is off too.
            else if (state == HeightState.Off || !(aboveFloor >= -BelowFloor && aboveFloor < Highest / 2) || !isOverFloor())
                state = HeightState.Off;
            else
                state = HeightState.Low;
            return state;
        }
    }
}
