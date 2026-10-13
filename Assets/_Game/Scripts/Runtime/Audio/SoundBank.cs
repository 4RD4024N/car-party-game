using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// Procedurally synthesised sounds, generated once on first use, so the prototype needs no audio files.
    /// Loops are built from whole cycles so they repeat without clicks.
    /// </summary>
    public static class SoundBank
    {
        const int Rate = 44100;

        static AudioClip siren, skid, boost, bump, explosion, beep, go, horn, ding, whistle;

        public static AudioClip Skid => skid ??= Build("Skid", 1f, NoiseFilter(0.35f, 0.02f, 0.6f));
        public static AudioClip Boost => boost ??= Build("Boost", 1f, NoiseFilter(0.12f, 0.004f, 0.8f));
        public static AudioClip Bump => bump ??= Build("Bump", 0.35f, BumpSample);
        public static AudioClip Explosion => explosion ??= Build("Explosion", 1.6f, ExplosionSample);
        public static AudioClip Beep => beep ??= Build("Beep", 0.18f, t => Tone(t, 660f, 0.18f));
        public static AudioClip Go => go ??= Build("Go", 0.5f, t => Tone(t, 990f, 0.5f));
        public static AudioClip Horn => horn ??= Build("Horn", 1.1f, HornSample);
        public static AudioClip Siren => siren ??= Build("Siren", 1f, SirenSample);
        public static AudioClip Ding => ding ??= Build("Ding", 0.5f, DingSample);
        public static AudioClip Whistle => whistle ??= Build("Whistle", 0.6f, WhistleSample);

        /// <summary>2D one-shot (UI / announcer style sounds).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            var source = Shared2D;
            if (source) source.PlayOneShot(clip, volume);
        }

        /// <summary>3D one-shot at a world position.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            var go = new GameObject("OneShot_" + clip.name);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            Configure3D(source);
            source.clip = clip;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
            source.Play();
            UnityEngine.Object.Destroy(go, clip.length + 0.1f);
        }

        public static void Configure3D(AudioSource source)
        {
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 6f;
            source.maxDistance = 90f;
            source.dopplerLevel = 0.3f;
            source.playOnAwake = false;
        }

        static AudioSource shared2D;

        static AudioSource Shared2D
        {
            get
            {
                if (shared2D) return shared2D;
                var go = new GameObject("SoundBank2D");
                UnityEngine.Object.DontDestroyOnLoad(go);
                shared2D = go.AddComponent<AudioSource>();
                shared2D.spatialBlend = 0f;
                shared2D.playOnAwake = false;
                return shared2D;
            }
        }

        // ================= Generators =================

        static AudioClip Build(string name, float seconds, Func<float, float> sample)
        {
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static readonly System.Random Random = new(1234);
        static float Noise() => (float)(Random.NextDouble() * 2.0 - 1.0);

        /// <summary>Band-limited noise: one-pole low-pass with <paramref name="lowpass"/> and DC-blocking high-pass.</summary>
        static Func<float, float> NoiseFilter(float lowpass, float highpass, float gain)
        {
            float low = 0f, slow = 0f;
            return _ =>
            {
                low += (Noise() - low) * lowpass;
                slow += (low - slow) * highpass;
                return (low - slow) * gain * 2.5f;
            };
        }

        static float BumpSample(float t)
        {
            float thump = Mathf.Sin(2f * Mathf.PI * (90f - 120f * t) * t) * Mathf.Exp(-t * 14f);
            float crunch = Noise() * Mathf.Exp(-t * 25f) * 0.6f;
            return (thump + crunch) * 0.9f;
        }

        static float explosionLow;

        static float ExplosionSample(float t)
        {
            explosionLow += (Noise() - explosionLow) * Mathf.Lerp(0.5f, 0.04f, Mathf.Clamp01(t * 2f));
            float rumble = Mathf.Sin(2f * Mathf.PI * 45f * t) * Mathf.Exp(-t * 3f) * 0.5f;
            return (explosionLow * 1.8f + rumble) * Mathf.Exp(-t * 2.2f) * Attack(t, 0.005f);
        }

        static float Tone(float t, float frequency, float length) =>
            Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.5f * Attack(t, 0.01f) * Release(t, length, 0.06f);

        static float HornSample(float t)
        {
            float v = 0f;
            foreach (float f in new[] { 233f, 294f, 349f })
                v += (Mathf.Repeat(f * t, 1f) * 2f - 1f) * 0.18f;
            return v * Attack(t, 0.03f) * Release(t, 1.1f, 0.25f);
        }

        /// <summary>Two-tone police siren (hi-lo, half a second each); whole cycles per half, so it loops cleanly.</summary>
        static float SirenSample(float t)
        {
            bool high = t % 1f < 0.5f;
            float f = high ? 960f : 720f;
            float w = 2f * Mathf.PI * f * t;
            // Square-ish (odd harmonics), the edges between tones softened over 15 ms.
            float tone = Mathf.Sin(w) + 0.3f * Mathf.Sin(3f * w) + 0.15f * Mathf.Sin(5f * w);
            float edge = Mathf.Min(Mathf.Repeat(t, 0.5f), 0.5f - Mathf.Repeat(t, 0.5f));
            return tone * 0.35f * Mathf.Clamp01(edge / 0.015f);
        }

        static float DingSample(float t) =>
            (Mathf.Sin(2f * Mathf.PI * 1320f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1980f * t)) * 0.35f * Mathf.Exp(-t * 7f);

        static float WhistleSample(float t)
        {
            float trill = 1f + 0.03f * Mathf.Sin(2f * Mathf.PI * 28f * t);
            return Mathf.Sin(2f * Mathf.PI * 2800f * trill * t) * 0.3f * Attack(t, 0.02f) * Release(t, 0.6f, 0.1f);
        }

        static float Attack(float t, float time) => Mathf.Clamp01(t / time);
        static float Release(float t, float length, float time) => Mathf.Clamp01((length - t) / time);
    }
}
