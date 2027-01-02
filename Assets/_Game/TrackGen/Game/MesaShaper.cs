using System;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Raises flat-topped mesas with stepped cliffs and scree at their feet, clear of the track and closing in towards the
    /// land's edge, so the course lies in a canyon. Sits beside the Track Generator, which runs it on every build.
    /// </summary>
    [DisallowMultipleComponent]
    public class MesaShaper : MonoBehaviour, ITerrainShaper
    {
        [SerializeField] int seed = 7;
        [Tooltip("No mesa nearer the barriers than this (m); full height this much further out again.")]
        [SerializeField] float clear = 24f, rise = 22f;
        [SerializeField] float height = 34f;
        [Tooltip("Size of the mesas (m).")]
        [SerializeField] float scale = 150f;
        [Tooltip("How much of the land they take inside the course and at the land's edge (0..1).")]
        [SerializeField] Vector2 cover = new(0.3f, 0.72f);
        [Tooltip("No mesa on the track's level pads: the pit and its garages.")]
        [SerializeField] bool keepPads;

        public bool KeepsPads => keepPads;

        public void Set(int seed, float clear, float rise, float height, float scale, Vector2 cover)
        {
            (this.seed, this.clear, this.rise, this.height, this.scale, this.cover) = (seed, clear, rise, height, scale, cover);
            keepPads = true;
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            var random = new System.Random(seed);
            float ox = (float)random.NextDouble() * 5000f, oz = (float)random.NextDouble() * 5000f;
            int res = field.resolution;
            Vector2 middle = field.origin + field.size * 0.5f;
            float edge = Mathf.Min(field.size.x, field.size.y) * 0.5f;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    // cells with no segment are further from the track than the field measures
                    float ramp = cell.segment < 0 ? 1f : Mathf.Clamp01((cell.beyond - clear) / Mathf.Max(1f, rise));
                    if (ramp <= 0f) continue;
                    Vector2 p = field.PointOf(x, z);
                    float Noise(float size, float shift) => Mathf.PerlinNoise(p.x / size + ox + shift, p.y / size + oz - shift);
                    // broken outlines: big shapes nicked by smaller ones
                    float m = Noise(scale, 0f) * 0.72f + Noise(scale * 0.31f, 40f) * 0.2f + Noise(scale * 0.09f, 90f) * 0.08f;
                    float outward = Mathf.SmoothStep(0f, 1f, ((p - middle).magnitude / edge - 0.55f) / 0.4f);
                    // Perlin sits mostly between 0.25 and 0.75
                    float line = Mathf.Lerp(0.74f, 0.26f, Mathf.Lerp(cover.x, cover.y, outward));
                    float over = m * Mathf.Lerp(0.8f, 1f, ramp) - line;
                    float scree = Mathf.SmoothStep(0f, 1f, (over + 0.09f) / 0.09f) * 0.16f;
                    float lower = Mathf.SmoothStep(0f, 1f, over / 0.022f) * 0.36f;
                    float upper = Mathf.SmoothStep(0f, 1f, (over - 0.055f) / 0.022f) * 0.48f;
                    float tall = Mathf.Lerp(0.7f, 1.25f, Noise(scale * 2.2f, 170f)) * Mathf.Lerp(0.75f, 1.2f, outward);
                    heights[z, x] += (scree + lower + upper) * height * tall * ramp;
                }
            });
        }
    }
}
