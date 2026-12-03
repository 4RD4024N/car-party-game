using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Per-seed smooth-noise motion so background things don't bob in lockstep; pure functions of time and seed.</summary>
    public static class IdleMotion
    {
        /// <summary>Seed 0..97 from a position.</summary>
        public static float Seed(Vector3 at) => Mathf.Repeat(at.x * 0.731f + at.y * 0.173f + at.z * 0.317f, 97f);

        /// <summary>Seed 0..97 from an index.</summary>
        public static float Seed(int index) => Mathf.Repeat(index * 7.31f + 3.17f, 97f);

        /// <summary>Smooth wander in -1..1, about rate swings a second.</summary>
        public static float Drift(float time, float seed, float rate = 1f) =>
            (Mathf.PerlinNoise(time * rate + seed, seed * 0.37f) - 0.5f) * 1.6f
            + (Mathf.PerlinNoise(time * rate * 2.7f + seed * 1.9f, seed + 11.3f) - 0.5f) * 0.4f;

        /// <summary>Irregular hops 0..1; liveliness 0 still to 1 hopping constantly.</summary>
        public static float Hops(float time, float seed, float rate = 1f, float liveliness = 0.5f)
        {
            float n = Mathf.PerlinNoise(time * rate + seed, seed * 0.53f + 5.1f);
            float threshold = Mathf.Lerp(0.72f, 0.3f, Mathf.Clamp01(liveliness));
            return Mathf.Clamp01((n - threshold) / (1f - threshold) * 1.6f);
        }

        /// <summary>Whether a seed moves at all: share 0..1 do, the rest stand still.</summary>
        public static bool Moves(float seed, float share) => Mathf.Repeat(seed * 0.618034f, 1f) < share;
    }
}
