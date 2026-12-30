using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.ParkGen
{
    /// <summary>
    /// Puts a car park on a quay by a strait (PARK USTASI's ferry map): open sea before it, beaches either side, the far shore with its hills across the
    /// water. Sits beside <see cref="ParkShaper"/>, which calls it after its own work. Local metres, the quay's surface at 0, the sea toward -z and -x.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParkStrait : MonoBehaviour, ITerrainShaper
    {
        [Tooltip("The quay: x0, z0, x1, z1. Its -x and -z sides stand in the water.")]
        [SerializeField] Vector4 quay = new(-80f, -24f, 80f, 48f);
        [SerializeField] float sea = -2.2f, bed = -11f;
        [Tooltip("The far shore's line (z), how far inland its hills take to rise and how high they are (m).")]
        [SerializeField] float across = -470f, rising = 170f, hills = 74f;

        public void Set(Vector4 quay, float sea, float across, float hills) => (this.quay, this.sea, this.across, this.hills) = (quay, sea, across, hills);

        static float Wander(float along, float scale, float shift) => (Mathf.PerlinNoise(along / scale + shift, shift * 0.37f) - 0.5f) * 2f;

        /// <summary>Metres in from this side's shore, about; negative at sea.</summary>
        public float Inland(Vector2 p)
        {
            float shore = p.x > quay.z ? quay.y + 5f + (p.x - quay.z) * 0.14f + Wander(p.x, 70f, 4.1f) * Mathf.Min(16f, (p.x - quay.z) * 0.4f)
                : p.x < quay.x ? quay.w + 7f + (quay.x - p.x) * 0.52f + Wander(p.x, 60f, 9.3f) * Mathf.Min(14f, (quay.x - p.x) * 0.3f)
                : quay.w;
            return (p.y - shore) * 0.9f;
        }

        /// <summary>Metres in from the far shore; negative at sea.</summary>
        public float Beyond(Vector2 p) => across + Wander(p.x, 150f, 2.7f) * 38f - p.y;

        // a beach out of the water, then the land as it was
        float Shore(float inland, float land)
        {
            if (inland < 0f) return Mathf.Lerp(sea - 0.35f, bed, Mathf.SmoothStep(0f, 1f, -inland / 34f));
            float beach = sea - 0.35f + inland * 0.17f;
            return Mathf.Lerp(beach, Mathf.Max(land, sea + 0.8f), Mathf.SmoothStep(0f, 1f, (inland - 6f) / 16f));
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> land)
        {
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    var p = field.PointOf(x, z);
                    // under the quay: low, and as deep as the sea by its two wet sides
                    if (p.x > quay.x && p.x < quay.z && p.y > quay.y - 40f && p.y < quay.w)
                    {
                        float wet = Mathf.Min(p.x - quay.x, p.y - quay.y);
                        heights[z, x] = wet > 7f ? -0.5f : wet > 3f ? -6f : bed;
                        continue;
                    }
                    float beyond = Beyond(p);
                    if (beyond > -60f)
                    {
                        float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(p.x / 210f + 11.3f, p.y / 210f + 3.9f) - 1f), small = Mathf.PerlinNoise(p.x / 46f + 5.1f, p.y / 46f + 8.2f);
                        float up = Mathf.SmoothStep(0f, 1f, (beyond - 14f) / rising) * hills * (0.45f + 0.65f * ridge) + small * Mathf.Clamp01(beyond / 40f) * 7f;
                        heights[z, x] = Shore(beyond, up);
                        continue;
                    }
                    heights[z, x] = Shore(Inland(p), heights[z, x]);
                }
            });
        }
    }
}
