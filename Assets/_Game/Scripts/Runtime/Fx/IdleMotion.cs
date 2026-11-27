using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Background motion that does not look machine-made: instead of everything bobbing on one clean sine in step,
    /// each thing gets its own seed and drifts on smooth noise - some hop now and then and stand still in between, some
    /// barely move at all. Pure functions of the time and a seed, so the same on every machine given the same clock.
    /// </summary>
    public static class IdleMotion
    {
        /// <summary>A seed in 0..97 from a position (things placed apart get unrelated seeds).</summary>
        public static float Seed(Vector3 at) => Mathf.Repeat(at.x * 0.731f + at.y * 0.173f + at.z * 0.317f, 97f);

        /// <summary>A seed in 0..97 from an index.</summary>
        public static float Seed(int index) => Mathf.Repeat(index * 7.31f + 3.17f, 97f);

        /// <summary>Smooth wandering in -1..1, about <paramref name="rate"/> swings a second, never a clean wave.</summary>
        public static float Drift(float time, float seed, float rate = 1f) =>
            (Mathf.PerlinNoise(time * rate + seed, seed * 0.37f) - 0.5f) * 1.6f
            + (Mathf.PerlinNoise(time * rate * 2.7f + seed * 1.9f, seed + 11.3f) - 0.5f) * 0.4f;

        /// <summary>
        /// Irregular hops in 0..1: rests at 0 for a while, then a hop of its own height, then rests again
        /// (<paramref name="liveliness"/> 0 still .. 1 hopping most of the time).
        /// </summary>
        public static float Hops(float time, float seed, float rate = 1f, float liveliness = 0.5f)
        {
            float n = Mathf.PerlinNoise(time * rate + seed, seed * 0.53f + 5.1f);
            float threshold = Mathf.Lerp(0.72f, 0.3f, Mathf.Clamp01(liveliness));
            return Mathf.Clamp01((n - threshold) / (1f - threshold) * 1.6f);
        }

        /// <summary>
        /// Whether a thing with this seed moves at all: a share (<paramref name="share"/> 0..1) of them do, the rest
        /// stand still (a crowd where everyone sways reads as a loop).
        /// </summary>
        public static bool Moves(float seed, float share) => Mathf.Repeat(seed * 0.618034f, 1f) < share;
    }
}
