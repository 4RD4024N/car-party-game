using System.Collections.Generic;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// The sound of the ground under a car's tyres (<see cref="DriveSurface.rollSound"/>): gravel crunching, grass
    /// swishing, a kerb drumming. Each ground the wheels are on gets its own loop, as loud as the wheels on it are fast
    /// and sliding, and as many of the wheels as are on it (one wheel of four on the kerb: half as loud); a ground the
    /// car leaves fades out rather than cuts. A few voices at most, reused as grounds come and go.
    /// <para>Per frame: <see cref="Begin"/>, <see cref="Add"/> for each wheel on the ground, <see cref="End"/>.</para>
    /// </summary>
    public class SurfaceRollMixer
    {
        const int MaxVoices = 3;

        class Voice
        {
            public AudioSource source;
            public AudioClip clip;
            public bool rumble;
            public float level, want, share, pitch;
            public float seed;
        }

        readonly Transform host;
        readonly List<Voice> voices = new();
        int wheels;
        float carSpeed, clock;

        public SurfaceRollMixer(Transform host) => this.host = host;

        /// <summary>The loudest ground's level now (for tests and tuning).</summary>
        public float Loudness
        {
            get
            {
                float max = 0f;
                foreach (var v in voices) max = Mathf.Max(max, v.level);
                return max;
            }
        }

        public void Begin(float speed)
        {
            carSpeed = speed;
            wheels = 0;
            foreach (var v in voices) v.want = v.share = v.pitch = 0f;
        }

        /// <summary>A wheel (counted whether on the ground or not, so the shares come out right).</summary>
        public void CountWheel() => wheels++;

        /// <summary>
        /// A wheel on <paramref name="ground"/>, rolling at <paramref name="speed"/> (m/s) with <paramref name="slip"/>
        /// over its grip (1: the peak).
        /// </summary>
        public void Add(DriveSurface ground, float speed, float slip)
        {
            if (!ground || !ground.HasRollSound) return;
            var clip = ground.rollClip ? ground.rollClip : SurfaceRollSynth.Clip(ground.rollSound);
            if (!clip) return;
            var voice = VoiceFor(clip);
            if (voice == null) return;
            voice.rumble = !ground.rollClip && ground.rollSound == SurfaceRollSound.Rumble;
            float rolling = Smooth(1.5f, 14f, speed);
            float sliding = Smooth(1.1f, 2f, slip) * Smooth(1f, 4f, speed); // well past the grip only, as the tyres (TireSoundMixer)
            voice.want += ground.rollVolume * rolling + ground.slideVolume * sliding;
            voice.share += 1f;
            voice.pitch = Mathf.Max(voice.pitch, slip);
        }

        /// <summary>Eases each loop toward what the wheels asked for and sets its volume and pitch.</summary>
        public void End(float volume, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.06f);   // in quickly
            float kOut = 1f - Mathf.Exp(-dt / 0.2f); // out more slowly
            int count = Mathf.Max(1, wheels);
            clock += dt;
            foreach (var v in voices)
            {
                // The wheels on it: their mean loudness, times how many of the car's wheels they are (rooted, so one
                // wheel is still well heard).
                float target = v.share > 0f ? Mathf.Min(1.4f, v.want / v.share) * Mathf.Sqrt(v.share / count) : 0f;
                v.level = Mathf.Lerp(v.level, target, target > v.level ? k : kOut);
                float slip = v.share > 0f ? v.pitch : 0f;
                float pitch = v.rumble
                    ? Mathf.Clamp(carSpeed / 16f, 0.45f, 2.4f) // a stripe per beat: faster over the kerb, faster drum
                    : 0.85f + 0.35f * Mathf.Clamp01(carSpeed / 30f) + 0.08f * Mathf.Clamp01(slip - 1f);
                // Never steady: the level breathes (a slow swell and a quicker flutter) and the pitch wanders a few
                // percent, each voice on its own noise, so the loop's length is never heard.
                float swell = 1f + 0.22f * Wobble(v.seed, 0.45f) + 0.12f * Wobble(v.seed + 31f, 3.7f);
                float drift = 1f + (v.rumble ? 0.045f : 0.03f) * (0.7f * Wobble(v.seed + 57f, 0.3f) + 0.3f * Wobble(v.seed + 83f, 1.9f));
                Set(v, v.level * volume * Mathf.Max(0.3f, swell), pitch * drift);
            }
        }

        public void Silence()
        {
            foreach (var v in voices)
            {
                v.level = v.want = v.share = 0f;
                Set(v, 0f, 1f);
            }
        }

        Voice VoiceFor(AudioClip clip)
        {
            foreach (var v in voices)
                if (v.clip == clip) return v;
            // A silent voice takes the new loop; else a new voice, up to the few.
            foreach (var v in voices)
                if (v.level < 0.004f && v.share <= 0f)
                {
                    v.clip = clip;
                    v.source.Stop();
                    v.source.clip = clip;
                    return v;
                }
            if (voices.Count >= MaxVoices) return null;
            var go = new GameObject("SurfaceRoll");
            go.transform.SetParent(host, false);
            go.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            var source = go.AddComponent<AudioSource>();
            SoundBank.Configure3D(source);
            source.minDistance = 7f;
            source.maxDistance = 70f;
            source.dopplerLevel = 0f; // proxies move in network steps
            source.loop = true;
            source.volume = 0f;
            source.clip = clip;
            var voice = new Voice { source = source, clip = clip, seed = Random.Range(0f, 1000f) };
            voices.Add(voice);
            return voice;
        }

        static void Set(Voice v, float volume, float pitch)
        {
            var source = v.source;
            if (!source) return;
            volume = Mathf.Min(volume, 1f);
            source.volume = volume;
            source.pitch = pitch;
            if (!source.clip) return;
            if (volume > 0.004f && !source.isPlaying)
            {
                // From a random place in the loop: every pass starting at the same spot would be heard repeating.
                source.timeSamples = Random.Range(0, source.clip.samples);
                source.Play();
            }
            else if (volume <= 0.004f && source.isPlaying)
            {
                source.Stop();
            }
        }

        // Smooth noise, -1..1, for a voice's own row.
        float Wobble(float row, float rate) => (Mathf.PerlinNoise(row, clock * rate) - 0.5f) * 2f;

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
