using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// How far and how long the prize wheel turns for a hit, and where it stops. Degrees are clockwise as seen from the front;
    /// slice k's middle is k steps clockwise of the pointer while the wheel stands at 0.
    /// </summary>
    public static class WheelSpin
    {
        /// <summary>m/s: a nudge below the first does nothing; past the second (140 km/h) a harder hit turns it no further.</summary>
        public const float LightestHit = 2f, HardestHit = 140f / 3.6f;
        const float FewestTurns = 2f, MostTurns = 8f;
        const float ShortestSpin = 4f, LongestSpin = 10f;
        // how much of a slice, either side of its middle, the pointer may stop on: never on a line between two
        const float SliceShare = 0.38f;

        static float Hardness(float speed) => Mathf.InverseLerp(LightestHit, HardestHit, speed);

        public static float Turns(float speed) => Mathf.Lerp(FewestTurns, MostTurns, Hardness(speed));

        public static float Seconds(float speed) => Mathf.Lerp(ShortestSpin, LongestSpin, Hardness(speed));

        /// <summary>
        /// The angle it stops at: at least <see cref="Turns"/> on from <paramref name="from"/> (less than one more), the pointer on
        /// <paramref name="slice"/>, <paramref name="within"/> (-1..1) off its middle.
        /// </summary>
        public static float Stop(float from, float speed, int slice, int slices, float within)
        {
            float step = 360f / slices;
            float rest = -slice * step + Mathf.Clamp(within, -1f, 1f) * step * SliceShare;
            float least = from + Turns(speed) * 360f;
            return least + Mathf.Repeat(rest - least, 360f);
        }

        /// <summary>The angle <paramref name="t"/> seconds after the hit: fastest at first, slower and slower to the end.</summary>
        public static float At(float from, float stop, float seconds, float t)
        {
            float left = 1f - Mathf.Clamp01(t / seconds);
            return Mathf.Lerp(from, stop, 1f - left * left * left);
        }

        /// <summary>The slice under the pointer.</summary>
        public static int SliceAt(float angle, int slices)
        {
            float step = 360f / slices;
            return Mathf.FloorToInt(Mathf.Repeat(-angle + step * 0.5f, 360f) / step) % slices;
        }
    }
}
