using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Where the rain stands on a wet race road, for the tyres that go through it: RaceShared.hlsl's RaceWetness worked out for a point.
    /// The two are kept alike by RoadPuddlesTests.</summary>
    public static class RoadPuddles
    {
        /// <summary>Across the road 0..1 and metres along the lap at a point, set by the circuit's generator.</summary>
        public delegate bool Placer(Vector3 point, out float side, out float along);

        public static Placer Place;
        /// <summary>_MapWet as the shaders have it: 0 on a dry map.</summary>
        public static float Wet { get; internal set; }

        public static bool At(Vector3 point)
        {
            if (Wet <= 0f) return false;
            float edge = Edge(Wet), low = Low(point.x, point.z);
            // the cars' dried line only takes water away: most points are settled without asking the track
            return low > edge && Place != null && Place(point, out float side, out float along) && low - Dried(side, along) > edge;
        }

        public static float Edge(float wet) => 0.72f - 0.26f * wet;

        public static float Low(float x, float z) => Fbm(x * 0.075f + 21f, z * 0.075f + 21f) + (Fbm(x * 0.5f + 3f, z * 0.5f + 3f) - 0.5f) * 0.3f;

        public static float Dried(float side, float along)
        {
            float line = 0.5f + (Noise(along * 0.012f, 1.7f) - 0.5f) * 0.75f + (Noise(along * 0.045f, 4.3f) - 0.5f) * 0.12f;
            float d = side - line;
            return 0.12f * Mathf.Exp(-d * d * 30f);
        }

        // MapShared.hlsl's
        static float Fbm(float x, float y)
        {
            float v = 0f, a = 0.5f;
            for (int i = 0; i < 3; i++)
            {
                v += a * Noise(x, y);
                (x, y) = ((0.8f * x + 0.6f * y) * 2.03f + 17.1f, (-0.6f * x + 0.8f * y) * 2.03f + 17.1f);
                a *= 0.5f;
            }
            return v / 0.875f;
        }

        static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1f, iy), ux), Mathf.Lerp(Hash(ix, iy + 1f), Hash(ix + 1f, iy + 1f), ux), uy);
        }

        static float Hash(float x, float y)
        {
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) > 1024f)
            {
                float qx = Frac(x * 0.1031f), qy = Frac(y * 0.1031f), qz = qx;
                float add = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
                return Frac((qx + add + qy + add) * (qz + add));
            }
            x = Frac(x * 123.34f);
            y = Frac(y * 456.21f);
            float d = x * (x + 45.32f) + y * (y + 45.32f);
            return Frac((x + d) * (y + d));
        }

        static float Frac(float v) => v - Mathf.Floor(v);
    }
}
