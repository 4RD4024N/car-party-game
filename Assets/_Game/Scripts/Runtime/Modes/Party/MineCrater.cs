using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The hole one mine leaves, in the field's own space: a lopsided bowl with an uneven outline. By the round's seed and the square, so every machine digs the same.</summary>
    public struct MineCrater
    {
        /// <summary>No hole changes the ground further off than this (m), what it throws out included.</summary>
        public const float Reach = 9f;
        public const float RimHeight = 0.16f;

        public Vector2 middle;
        public float radius, depth, cos, sin, aspect, phase, roughness;

        public static MineCrater Of(Vector3 spot, int index, int seed)
        {
            float turn = MineLane.Chance(index, seed, 2) * Mathf.PI * 2f, radius = Mathf.Lerp(2.6f, 4.8f, MineLane.Chance(index, seed, 1));
            return new MineCrater
            {
                middle = new Vector2(spot.x, spot.z),
                radius = radius,
                // a car that slides in gets out again
                depth = radius * Mathf.Lerp(0.24f, 0.36f, MineLane.Chance(index, seed, 6)),
                cos = Mathf.Cos(turn),
                sin = Mathf.Sin(turn),
                aspect = Mathf.Lerp(0.78f, 1.18f, MineLane.Chance(index, seed, 3)),
                phase = MineLane.Chance(index, seed, 4) * Mathf.PI * 2f,
                roughness = Mathf.Lerp(0.02f, 0.18f, MineLane.Chance(index, seed, 5)),
            };
        }

        /// <summary>0 outside .. 1 in the middle; <paramref name="rim"/>: the lip round it, <paramref name="thrown"/>: the earth flung out over the ground.</summary>
        public readonly float Bowl(float x, float z, out float rim, out float thrown)
        {
            x -= middle.x;
            z -= middle.y;
            rim = thrown = 0f;
            if (x * x + z * z > Reach * Reach) return 0f;
            float u = cos * x - sin * z, v = sin * x + cos * z;
            float theta = Mathf.Atan2(v, u);
            float outline = 1f + roughness * (0.65f * Mathf.Sin(theta * 3f + phase) + 0.35f * Mathf.Sin(theta * 5f - phase));
            float share = Mathf.Sqrt(u * u + v * v / (aspect * aspect)) / (radius * outline);
            rim = Mathf.Clamp01(1f - Mathf.Abs(share - 1.05f) / 0.3f);
            float tongue = 0.62f + 0.25f * Mathf.Sin(theta * 7f + phase * 3f) + 0.13f * Mathf.Sin(theta * 13f - phase);
            thrown = Mathf.Clamp01((Reach - Mathf.Sqrt(x * x + z * z)) * 0.8f) * Mathf.Clamp01(1f - (share - 1f) / (0.35f + 0.75f * tongue));
            float t = Mathf.Clamp01(1f - share);
            return t * t * (3f - 2f * t);
        }
    }
}
