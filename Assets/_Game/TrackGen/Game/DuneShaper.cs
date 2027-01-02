using System;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Lays wind-blown dunes over the land, clear of the track: long crests across the wind, a slow rise on the windward side
    /// and a steep slip face in the lee, higher further out. Sits beside the Track Generator, which runs it on every build.
    /// </summary>
    [DisallowMultipleComponent]
    public class DuneShaper : MonoBehaviour, ITerrainShaper
    {
        [SerializeField] int seed = 5;
        [Tooltip("No dune nearer the barriers than this (m); full height this much further out again.")]
        [SerializeField] float clear = 10f, rise = 70f;
        [SerializeField] float height = 15f;
        [Tooltip("From crest to crest (m).")]
        [SerializeField] float length = 95f;
        [Tooltip("Heading the wind blows to (degrees).")]
        [SerializeField] float wind = 60f;

        public bool KeepsPads => true;

        public void Set(int seed, float height, float length, float wind)
        {
            (this.seed, this.height, this.length, this.wind) = (seed, height, length, wind);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            var random = new System.Random(seed);
            float ox = (float)random.NextDouble() * 5000f, oz = (float)random.NextDouble() * 5000f;
            float a = wind * Mathf.Deg2Rad;
            Vector2 downwind = new(Mathf.Sin(a), Mathf.Cos(a)), across = new(downwind.y, -downwind.x);
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    float ramp = cell.segment < 0 ? 1f : Mathf.Clamp01((cell.beyond - clear) / Mathf.Max(1f, rise));
                    if (ramp <= 0f) continue;
                    Vector2 p = field.PointOf(x, z);
                    float u = Vector2.Dot(p, downwind), v = Vector2.Dot(p, across);
                    float Noise(float su, float sv, float shift) => Mathf.PerlinNoise(u / su + ox + shift, v / sv + oz - shift);
                    // crests wander and run out: crescents, not waves in step
                    float phase = Mathf.Repeat(u / length + (Noise(260f, 190f, 0f) - 0.5f) * 3.2f + (Noise(90f, 70f, 31f) - 0.5f) * 0.5f, 1f);
                    float profile = phase < 0.72f ? Mathf.SmoothStep(0f, 1f, phase / 0.72f) : 1f - Mathf.SmoothStep(0f, 1f, (phase - 0.72f) / 0.28f);
                    float tall = Mathf.SmoothStep(0f, 1f, (Noise(330f, 240f, 77f) - 0.28f) / 0.4f) * 0.85f + 0.15f;
                    heights[z, x] += profile * tall * height * Mathf.SmoothStep(0f, 1f, ramp);
                }
            });
        }
    }
}
