using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.ParkGen
{
    /// <summary>
    /// A city by a bay (PARK USTASI's fairground): level ground behind a straight quay, the bay before it, hills over the city's back and on the far shore.
    /// Sits beside the Track Generator, which runs it on every build. Local metres, the bay toward -Z.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParkBay : MonoBehaviour, ITerrainShaper
    {
        [Tooltip("The quay's face and the far shore (z), the water's level and the bed's (m).")]
        [SerializeField] float quay = -150f, across = -640f, sea = -1.8f, bed = -9f;
        [Tooltip("The city's level ground: half its width, how far back it goes, and how high the hills past it are (m).")]
        [SerializeField] float wide = 250f, back = 215f, hills = 105f;

        public void Set(float quay, float across, float sea, float wide, float back, float hills) =>
            (this.quay, this.across, this.sea, this.wide, this.back, this.hills) = (quay, across, sea, wide, back, hills);

        static float Noise(Vector2 p, float size, float shift) => Mathf.PerlinNoise(p.x / size + shift, p.y / size + shift * 0.41f);

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> land)
        {
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    var p = field.PointOf(x, z);
                    ref var cell = ref field.At(x, z);
                    float ridge = 1f - Mathf.Abs(2f * Noise(p, 230f, 7.7f) - 1f), small = Noise(p, 48f, 3.1f);
                    if (p.y < quay)
                    {
                        float beyond = across + (Noise(p, 160f, 12.9f) - 0.5f) * 70f - p.y;
                        heights[z, x] = beyond < 0f ? Mathf.Lerp(bed, sea - 0.4f, Mathf.Clamp01(1f + beyond / 30f))
                            : sea - 0.4f + Mathf.Min(beyond * 0.2f, 3f) + Mathf.SmoothStep(0f, 1f, (beyond - 20f) / 190f) * hills * 1.05f * (0.45f + 0.65f * ridge) + small * 5f * Mathf.Clamp01(beyond / 50f);
                        continue;
                    }
                    if (cell.segment >= 0 && cell.beyond < 3f) continue;
                    // how far out of the level city, back or to a side
                    float out1 = new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - wide), Mathf.Max(0f, p.y - back)).magnitude;
                    float shore = Mathf.SmoothStep(0f, 1f, (p.y - quay - 40f) / 120f);
                    float up = Mathf.SmoothStep(0f, 1f, out1 / 230f) * hills * (0.4f + 0.75f * ridge) * shore + small * 4f * Mathf.Clamp01(out1 / 40f);
                    float clear = cell.segment >= 0 ? Mathf.SmoothStep(0f, 1f, (cell.beyond - 4f) / 30f) : 1f;
                    heights[z, x] = -0.05f + up * clear;
                }
            });
        }
    }
}
