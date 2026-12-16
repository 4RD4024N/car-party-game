using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Horns a player can pick in the garage. -1 is the car's own (pitched by its size). Held ones loop while the key is down;
    /// tunes play through once per press. The clips are Resources/Sfx/Horn_&lt;Kind&gt; (ArtSource/Sfx/_build/make_horns.py); the synth
    /// below is only a fallback.</summary>
    public static partial class SoundBank
    {
        public enum HornKind : byte { Truck, Bicycle, Clown, Goat, Tune, Train, Laser, Duck }

        public static readonly HornKind[] HornChoices =
            { HornKind.Truck, HornKind.Bicycle, HornKind.Clown, HornKind.Goat, HornKind.Tune, HornKind.Train, HornKind.Laser, HornKind.Duck };

        static readonly AudioClip[] hornChoiceClips = new AudioClip[HornChoices.Length];

        /// <summary>True for a horn that plays through once per press rather than for as long as it is held.</summary>
        public static bool HornIsTune(int choice) =>
            choice >= 0 && choice < HornChoices.Length && HornChoices[choice] is HornKind.Bicycle or HornKind.Clown or HornKind.Goat or HornKind.Tune or HornKind.Laser or HornKind.Duck;

        /// <summary>The clip for a choice; -1 or out of range is the car's own horn for its length in m.</summary>
        public static AudioClip HornOf(int choice, float length)
        {
            if (choice < 0 || choice >= HornChoices.Length) return HornLoop(length);
            ref var clip = ref hornChoiceClips[choice];
            if (clip) return clip;
            var kind = HornChoices[choice];
            clip = Recorded("Horn_" + kind);
            if (clip) return clip;
            clip = kind switch
            {
                HornKind.Truck => Synth("Horn_Truck", 1f, ChordLoop(new[] { 155f, 196f, 233f }, 0.42f, 0.5f)),
                HornKind.Bicycle => Synth("Horn_Bicycle", 1.3f, BellSample()),
                HornKind.Train => Synth("Horn_Train", 1f, ChordLoop(new[] { 110f, 138f, 165f, 220f }, 0.38f, 0.45f)),
                HornKind.Clown => Synth("Horn_Clown", 0.5f, ClownSample(0.5f)),
                HornKind.Goat => Synth("Horn_Goat", 0.95f, GoatSample(0.95f)),
                HornKind.Laser => Synth("Horn_Laser", 0.7f, LaserSample()),
                HornKind.Duck => Synth("Horn_Duck", 0.6f, DuckSample()),
                _ => Synth("Horn_Tune", 1.5f, TuneSample()),
            };
            return clip;
        }

        // buzzy pulses, whole cycles in one second so the loop has no seam
        static Func<float, float> ChordLoop(float[] notes, float duty, float gain)
        {
            float low = 0f;
            return t =>
            {
                float sum = 0f;
                foreach (float f in notes) sum += Mathf.Repeat(f * t, 1f) < duty ? 1f : -duty / (1f - duty);
                low += (sum / notes.Length - low) * 0.25f;
                return SoftClip(low * 2.2f) * gain;
            };
        }

        // a dome bell struck twice; two close partials beat against each other
        static Func<float, float> BellSample()
        {
            (float f, float level, float decay)[] modes = { (2960f, 1f, 0.9f), (2975f, 0.7f, 0.8f), (5420f, 0.45f, 0.45f), (7840f, 0.25f, 0.22f) };
            return t =>
            {
                float sum = 0f;
                for (int strike = 0; strike < 2; strike++)
                {
                    float local = t - strike * 0.19f;
                    if (local < 0f) continue;
                    foreach (var m in modes) sum += (1f - 0.2f * strike) * m.level * Mathf.Sin(2f * Mathf.PI * m.f * local) * Mathf.Exp(-local / m.decay);
                }
                return sum * 0.25f;
            };
        }

        // a rubber bulb squeezed: a nasal honk that bends down, then a squeak back up as it lets go
        static Func<float, float> ClownSample(float length)
        {
            float phase = 0f, low = 0f;
            return t =>
            {
                float f = t < 0.32f ? Mathf.Lerp(520f, 380f, t / 0.32f) : Mathf.Lerp(700f, 980f, (t - 0.32f) / 0.18f);
                phase += f / Rate;
                float s = Mathf.Repeat(phase, 1f) < 0.22f ? 1f : -0.3f;
                low += (s - low) * 0.35f;
                float body = t < 0.32f ? Attack(t, 0.01f) * Release(t, 0.32f, 0.04f) : 0.35f * Attack(t - 0.33f, 0.01f) * Release(t, length, 0.05f);
                return SoftClip(low * 1.6f) * body * 0.7f;
            };
        }

        // a bleat: a wobbling voice with a rough edge, falling at the end
        static Func<float, float> GoatSample(float length)
        {
            float phase = 0f, low = 0f;
            var random = new System.Random(77);
            return t =>
            {
                float wobble = Mathf.Sin(t * Mathf.PI * 2f * 7.5f) * (0.08f + 0.05f * t);
                float f = Mathf.Lerp(430f, 330f, Mathf.Clamp01((t - 0.55f) / 0.4f)) * (1f + wobble);
                phase += f / Rate;
                float p = Mathf.Repeat(phase, 1f);
                float voice = (p < 0.5f ? p * 4f - 1f : 3f - p * 4f) + 0.6f * (p < 0.3f ? 1f : -0.43f);
                float rough = (float)(random.NextDouble() * 2.0 - 1.0) * 0.18f;
                low += (voice + rough - low) * 0.4f;
                float shape = Attack(t, 0.04f) * Release(t, length, 0.18f) * (0.8f + 0.2f * Mathf.Sin(t * 40f));
                return SoftClip(low * 1.4f) * shape * 0.65f;
            };
        }

        // a short made-up fanfare on a two-tone horn
        static Func<float, float> TuneSample()
        {
            // semitones above the root and lengths in s
            (int note, float length)[] tune = { (0, 0.16f), (4, 0.16f), (7, 0.16f), (12, 0.3f), (7, 0.14f), (12, 0.5f) };
            float root = 392f, phase = 0f, low = 0f;
            return t =>
            {
                float start = 0f;
                int at = tune.Length - 1;
                for (int i = 0; i < tune.Length; i++)
                {
                    if (t < start + tune[i].length) { at = i; break; }
                    start += tune[i].length;
                }
                float local = t - start, length = tune[at].length;
                float f = root * Mathf.Pow(2f, tune[at].note / 12f);
                phase += f / Rate;
                float p = Mathf.Repeat(phase, 1f);
                float s = (p < 0.35f ? 1f : -0.54f) + 0.5f * (Mathf.Repeat(phase * 1.5f, 1f) < 0.35f ? 1f : -0.54f);
                low += (s - low) * 0.3f;
                return SoftClip(low * 1.3f) * Attack(local, 0.01f) * Release(local, length, 0.03f) * 0.6f;
            };
        }

        // two quick falling zaps
        static Func<float, float> LaserSample()
        {
            float phase = 0f;
            return t =>
            {
                float local = t < 0.32f ? t : t - 0.34f;
                if (local < 0f) return 0f;
                float f = 1800f * Mathf.Exp(-local * 9f) + 180f;
                phase += f / Rate;
                float s = Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;
                return s * Attack(local, 0.004f) * Mathf.Exp(-local * 6f) * 0.35f;
            };
        }

        // two quacks: a nasal buzz with a sharp start, bending down
        static Func<float, float> DuckSample()
        {
            float phase = 0f, low = 0f;
            return t =>
            {
                float local = t < 0.27f ? t : t - 0.3f;
                if (local < 0f) return 0f;
                float f = Mathf.Lerp(620f, 470f, local / 0.27f);
                phase += f / Rate;
                float p = Mathf.Repeat(phase, 1f);
                float s = p < 0.12f ? 1f : -0.14f;
                low += (s - low) * 0.5f;
                return SoftClip(low * 2.5f) * Attack(local, 0.006f) * Release(local, 0.27f, 0.08f) * 0.7f;
            };
        }
    }
}
