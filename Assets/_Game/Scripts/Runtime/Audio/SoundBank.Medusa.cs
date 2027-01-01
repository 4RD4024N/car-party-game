using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>The gorgon's sounds (RedLightMode).</summary>
    public static partial class SoundBank
    {
        /// <summary>Stone grinding round under a nest of snakes: she is turning.</summary>
        public static AudioClip Hiss => Take("MedusaHiss", 0.95f, 1.05f, 3, i => Synth("MedusaHiss", 1.5f, HissSample(1300 + i * 7)));
        /// <summary>Her eyes open: a low chord that swells and dies.</summary>
        public static AudioClip Gaze => Take("MedusaGaze", 0.99f, 1.01f, 1, i => Synth("MedusaGaze", 1.9f, GazeSample()));

        static Func<float, float> HissSample(int seed)
        {
            var random = new System.Random(seed);
            float last = 0f, air = 0f, rumble = 0f;
            return t =>
            {
                float noise = Noise(random);
                // what is left of the noise over a few kHz
                air += (noise - last - air) * 0.55f;
                last = noise;
                float swell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.55f)), 0.7f) * 0.6f + Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.42f) / 1.05f)), 0.8f);
                float rattle = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 27f * t);
                rumble += (noise - rumble) * 0.016f;
                float grind = rumble * 4.2f * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 9f * t));
                return SoftClip(air * 0.55f * swell * rattle + grind) * Attack(t, 0.03f) * Release(t, 1.5f, 0.35f);
            };
        }

        static Func<float, float> GazeSample() => t =>
        {
            float low = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 77.8f * t) * 0.4f;
            float beat = Mathf.Sin(2f * Mathf.PI * 220f * t) + Mathf.Sin(2f * Mathf.PI * 226f * t) + Mathf.Sin(2f * Mathf.PI * 311f * t);
            float strike = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 48f, Mathf.Clamp01(t / 0.2f)) * t) * Mathf.Exp(-t * 7f);
            return SoftClip(strike + (low + beat * 0.16f) * 0.75f * Mathf.Exp(-t * 1.6f)) * Attack(t, 0.006f) * Release(t, 1.9f, 0.5f);
        };
    }
}
