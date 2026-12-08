using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    [Serializable]
    public class RoadWidthSettings
    {
        [Tooltip("Half width of a squeeze: mines and oil there are deadly (m).")]
        [Range(3f, 8f)] public float narrow = 4.8f;
        [Tooltip("Half width most of the lap (m).")]
        [Range(4f, 12f)] public float normal = 7f;
        [Tooltip("Half width of the open stretches where the pack spreads out (m).")]
        [Range(8f, 20f)] public float wide = 13f;

        [Tooltip("Length of the noise that picks narrow, normal and wide stretches (m).")]
        [Range(100f, 1500f)] public float wavelength = 420f;
        [Tooltip("Noise below this is narrow (0..1).")]
        [Range(0f, 0.5f)] public float narrowBelow = 0.3f;
        [Tooltip("Noise above this is wide (0..1).")]
        [Range(0.5f, 1f)] public float wideAbove = 0.68f;

        [Tooltip("Width never changes faster than over this much road (m).")]
        [Range(10f, 150f)] public float blend = 45f;
        [Tooltip("The two sides differ by up to this share of the width.")]
        [Range(0f, 0.4f)] public float asymmetry = 0.12f;

        [Tooltip("The first this much road (start straight and grid) is at least this wide (half width, m).")]
        [Range(0f, 400f)] public float startLength = 220f;
        [Range(4f, 14f)] public float startWidth = 9f;

        [Tooltip("On the inside of a bend the road keeps within this share of the bend's radius, so it never folds.")]
        [Range(0.3f, 0.95f)] public float insideRadiusShare = 0.6f;
    }

    /// <summary>Narrow, normal and wide stretches along the lap from a smooth noise, blended so the road funnels rather than steps.</summary>
    public static class RoadWidthPlanner
    {
        public static void Apply(TrackSample[] samples, float length, RoadWidthSettings settings, int seed)
        {
            int n = samples.Length;
            if (n == 0) return;
            var line = new TrackLine(samples, true, length);
            var random = CombatSeed.Random(seed, "widths");
            float phase = random.Range(0f, Mathf.PI * 2f), phase2 = random.Range(0f, Mathf.PI * 2f), side = random.Range(0f, Mathf.PI * 2f);
            // whole waves round the lap, so the width meets itself at the start
            int waves = Mathf.Max(2, Mathf.RoundToInt(length / settings.wavelength));
            int waves2 = waves * 2 + 1, sideWaves = Mathf.Max(3, waves + 2);

            var width = new float[n];
            var skew = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = samples[i].distance / length * Mathf.PI * 2f;
                float noise = 0.5f + 0.34f * Mathf.Sin(waves * t + phase) + 0.16f * Mathf.Sin(waves2 * t + phase2);
                float w = settings.normal;
                if (noise < settings.narrowBelow)
                    w = Mathf.Lerp(settings.normal, settings.narrow, Mathf.SmoothStep(0f, 1f, (settings.narrowBelow - noise) / 0.12f));
                else if (noise > settings.wideAbove)
                    w = Mathf.Lerp(settings.normal, settings.wide, Mathf.SmoothStep(0f, 1f, (noise - settings.wideAbove) / 0.12f));
                float fromStart = Mathf.Min(samples[i].distance, length - samples[i].distance);
                if (fromStart < settings.startLength) w = Mathf.Max(w, settings.startWidth);
                width[i] = w;
                skew[i] = settings.asymmetry * Mathf.Sin(sideWaves * t + side);
            }
            width = line.Smooth(width, settings.blend);

            for (int i = 0; i < n; i++)
            {
                ref var s = ref samples[i];
                float left = width[i] * (1f - skew[i]), right = width[i] * (1f + skew[i]);
                // the inside of a bend may not reach its centre
                float room = s.Radius * settings.insideRadiusShare;
                if (s.curvature > 0f) right = Mathf.Min(right, room);
                else if (s.curvature < 0f) left = Mathf.Min(left, room);
                s.widthLeft = Mathf.Max(TrackDefinition.MinHalfWidth, left);
                s.widthRight = Mathf.Max(TrackDefinition.MinHalfWidth, right);
            }
        }
    }
}
