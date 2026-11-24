using System;
using UnityEngine;
using Random = System.Random;

namespace CarParty.Fx
{
    /// <summary>
    /// The drift port's sounds, made in code once (as SoundBank's, no audio files): the swell washing against the quay
    /// walls, gulls, a diesel engine, a crane's electric motor, a reversing beeper, a ship's horn. Loops are cross-faded
    /// end into start so they go round without a click.
    /// </summary>
    public static class PortSounds
    {
        const int Rate = 44100;
        static AudioClip surf, gull, diesel, motor, beeper, horn, bell;

        public static AudioClip Surf => surf ? surf : surf = Loop("PortSurf", 7f, SurfSample());
        public static AudioClip Gull => gull ? gull : gull = Build("PortGull", 0.75f, GullSample);
        public static AudioClip Diesel => diesel ? diesel : diesel = Loop("PortDiesel", 2f, DieselSample());
        public static AudioClip Motor => motor ? motor : motor = Loop("PortMotor", 1.5f, MotorSample());
        public static AudioClip Beeper => beeper ? beeper : beeper = Build("PortBeeper", 0.32f, t => Tone(t, 1150f, 0.3f));
        public static AudioClip Horn => horn ? horn : horn = Build("PortHorn", 4.2f, HornSample);
        public static AudioClip Bell => bell ? bell : bell = Build("PortBell", 2.6f, BellSample);

        static AudioClip Build(string name, float seconds, Func<float, float> sample)
        {
            var recorded = CarParty.Audio.SoundBank.Recorded(name);
            if (recorded) return recorded;
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            return Clip(name, data);
        }

        // A loop: half a second more than asked, its tail faded into its head.
        static AudioClip Loop(string name, float seconds, Func<float, float> sample)
        {
            var recorded = CarParty.Audio.SoundBank.Recorded(name);
            if (recorded) return recorded;
            int count = Mathf.RoundToInt(seconds * Rate), fade = Rate / 2;
            var raw = new float[count + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(i / (float)Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float w = i / (float)fade;
                    v = raw[i] * w + raw[count + i] * (1f - w);
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            return Clip(name, data);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        static readonly Random Noise = new(77);
        static float White() => (float)(Noise.NextDouble() * 2.0 - 1.0);

        // Low, rushing noise swelling as each wave comes in and drawing back.
        static Func<float, float> SurfSample()
        {
            float low = 0f, lower = 0f;
            return t =>
            {
                low += (White() - low) * 0.08f;
                lower += (low - lower) * 0.02f;
                float swell = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 3.5f), 2f);
                float hiss = (low - lower) * (0.4f + 0.6f * swell);
                return (hiss * 2.2f + lower * 0.8f) * swell * 0.5f; // its gusts stay under full scale
            };
        }

        // A gull's cry: a harsh call falling in pitch, a catch in the middle.
        static float GullSample(float t)
        {
            float f = Mathf.Lerp(1750f, 1050f, t / 0.75f) * (1f + 0.04f * Mathf.Sin(t * 2f * Mathf.PI * 22f));
            float phase = 2f * Mathf.PI * f * t;
            float voice = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.25f * Mathf.Sin(3f * phase);
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.75f - t) / 0.25f) * (t > 0.3f && t < 0.36f ? 0.4f : 1f);
            return voice * env * 0.28f;
        }

        // A diesel at a fast idle: thumps at the firing rate over a rumble.
        static Func<float, float> DieselSample()
        {
            float low = 0f;
            return t =>
            {
                low += (White() - low) * 0.05f;
                float fire = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 25f * t)), 6f);
                return fire * 0.55f + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.15f + low * 0.5f;
            };
        }

        // An electric motor: a whine with a little hum and grit.
        static Func<float, float> MotorSample()
        {
            float low = 0f;
            return t =>
            {
                low += (White() - low) * 0.3f;
                return Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.2f + Mathf.Sin(2f * Mathf.PI * 480f * t) * 0.1f
                       + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.15f + low * 0.06f;
            };
        }

        static float Tone(float t, float frequency, float length) =>
            Mathf.Sign(Mathf.Sin(2f * Mathf.PI * frequency * t)) * 0.25f * Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((length - t) / 0.02f);

        // A ship's horn: a deep chord swelling in and held.
        static float HornSample(float t)
        {
            float v = 0f;
            foreach (float f in new[] { 98f, 147f, 196f })
                v += (Mathf.Repeat(f * t, 1f) * 2f - 1f) * 0.16f;
            return v * Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((4.2f - t) / 0.8f);
        }

        // A bell buoy's clang: inharmonic partials ringing out.
        static float BellSample(float t)
        {
            float v = Mathf.Sin(2f * Mathf.PI * 520f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1310f * t) * Mathf.Exp(-t * 3f)
                      + 0.35f * Mathf.Sin(2f * Mathf.PI * 2210f * t) * Mathf.Exp(-t * 5f);
            return v * 0.22f * Mathf.Exp(-t * 1.4f) * Mathf.Clamp01(t / 0.003f);
        }
    }
}
