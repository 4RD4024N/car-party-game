using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    [Serializable]
    public class ShoulderSettings
    {
        [Tooltip("Loose gravel or dirt beside the road (m): slows a little and throws dust, the first sign of leaving the road.")]
        [Range(0f, 5f)] public float min = 0.8f;
        [Range(0f, 6f)] public float max = 2.6f;
        [Tooltip("Length of its wander between narrow and wide (m).")]
        [Range(10f, 300f)] public float wavelength = 70f;
        [Tooltip("Gravel sits this far below the road edge (m).")]
        [Range(0f, 0.15f)] public float depth = 0.03f;
    }

    /// <summary>
    /// The combat road's cross-section in TrackGen's terms: no edge line, kerb or grass strip, a gravel shoulder of wandering
    /// width as the outer band, and no barrier gap: the land itself (shaped by the edge planner) starts at the shoulder's edge.
    /// </summary>
    public static class NaturalCrossSection
    {
        public static CrossSection[] Build(TrackLine line, ShoulderSettings settings, int seed) => Build(line, settings, 0f, seed);

        public static CrossSection[] Build(TrackLine line, ShoulderSettings settings, float edgeLine, int seed)
        {
            int n = line.Count;
            var sections = new CrossSection[n];
            var random = CombatSeed.Random(seed, "shoulder");
            int waves = Mathf.Max(4, Mathf.RoundToInt(line.length / settings.wavelength));
            float pl = random.Range(0f, Mathf.PI * 2f), pr = random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < n; i++)
            {
                float t = line.samples[i].distance / line.length * Mathf.PI * 2f;
                sections[i] = new CrossSection
                {
                    left = Side(Wander(waves, t, pl), settings, edgeLine),
                    right = Side(Wander(waves, t, pr), settings, edgeLine),
                };
            }
            return sections;
        }

        // 0..1, one slow wave: a ripple on top reads as a ragged, hand-cut edge
        static float Wander(int waves, float t, float phase) => Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(waves * t + phase));

        static SideBands Side(float wander, ShoulderSettings settings, float edgeLine) => new()
        {
            line = edgeLine,
            kerb = 0f,
            grass = 0f,
            outer = Mathf.Lerp(settings.min, settings.max, wander),
            outerType = BandType.Gravel,
            barrierGap = 0f,
        };
    }
}
