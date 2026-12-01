using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// The grounds' roll loops (<see cref="SurfaceRollSound"/>), synthesised once on first use (three seconds of mono
    /// audio each, a few milliseconds' work) and looped seamlessly: the tail is crossfaded into the head. Nothing in a
    /// loop is periodic (no steady swells, no identical hits), so its length is never heard; the mixer wanders its
    /// level and pitch on top (<see cref="SurfaceRollMixer"/>). A ground
    /// with a recorded loop (<see cref="DriveSurface.rollClip"/>) never gets here.
    /// </summary>
    public static class SurfaceRollSynth
    {
        const int Rate = 22050;
        /// <summary>The kerb's drum: about this many stripes a second at pitch 1 (each a little different).</summary>
        public const int RumbleHz = 42;
        /// <summary>Seconds of each loop.</summary>
        public const int LoopSeconds = 3;

        static readonly AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(SurfaceRollSound)).Length];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => System.Array.Clear(clips, 0, clips.Length);

        /// <summary>The loop for <paramref name="sound"/> (null for <see cref="SurfaceRollSound.None"/>).</summary>
        public static AudioClip Clip(SurfaceRollSound sound)
        {
            if (sound == SurfaceRollSound.None) return null;
            ref var clip = ref clips[(int)sound];
            if (clip) return clip;
            var samples = Samples(sound, 7919 + (int)sound * 131);
            clip = AudioClip.Create("SurfaceRoll_" + sound, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>The loop's samples (<see cref="LoopSeconds"/>, seamless), for tests and for <see cref="Clip"/>.</summary>
        public static float[] Samples(SurfaceRollSound sound, int seed)
        {
            const int length = Rate * LoopSeconds, fade = Rate / 4;
            var raw = new float[length + fade];
            var random = new System.Random(seed);
            float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
            switch (sound)
            {
                case SurfaceRollSound.Gravel: Gravel(raw, Noise, random); break;
                case SurfaceRollSound.Grass: Grass(raw, Noise, random); break;
                case SurfaceRollSound.Dirt: Dirt(raw, Noise, random); break;
                case SurfaceRollSound.Sand: Sand(raw, Noise); break;
                case SurfaceRollSound.Rumble:
                    // Whole hits up to the loop's end: no crossfade (it would smear them).
                    var drum = new float[length];
                    Rumble(drum, Noise, random);
                    Normalize(drum, 0.8f);
                    return drum;
            }
            var loop = new float[length];
            for (int i = 0; i < length; i++)
            {
                float w = i < fade ? (float)i / fade : 1f;
                loop[i] = i < fade ? raw[i] * w + raw[length + i] * (1f - w) : raw[i];
            }
            Normalize(loop, 0.8f);
            return loop;
        }

        // Stones under the tread: a gritty bed of noise, a dense patter of tiny clicks and now and then a stone flicked.
        static void Gravel(float[] s, System.Func<float> noise, System.Random random)
        {
            float low = 0f, band = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = noise();
                low += (n - low) * 0.25f;
                band += (low - band) * 0.08f;
                s[i] = (low - band) * 0.35f;
            }
            Grains(s, noise, random, 320, 0.0015f, 0.004f, 0.5f, 0.9f, 0.55f);
            Grains(s, noise, random, 22, 0.004f, 0.012f, 0.25f, 1.6f, 0.9f);
        }

        // Blades brushing the car: airy noise that swells and sinks at no steady pace, and soft swishes of thicker
        // clumps scattered through it.
        static void Grass(float[] s, System.Func<float> noise, System.Random random)
        {
            float last = 0f, hp = 0f, lp = 0f;
            var swell = Wander(s.Length, random, 0.35f, 0.08f);
            for (int i = 0; i < s.Length; i++)
            {
                float n = noise();
                hp = 0.92f * (hp + n - last);
                last = n;
                lp += (hp - lp) * 0.45f;
                s[i] = lp * 0.4f * swell[i];
            }
            Swishes(s, noise, random, 5, 0.08f, 0.3f, 0.15f, 0.45f);
        }

        // Earth: a low, gritty rumble with the odd clod knocking.
        static void Dirt(float[] s, System.Func<float> noise, System.Random random)
        {
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp += (noise() - lp) * 0.06f;
                lp2 += (lp - lp2) * 0.12f;
                s[i] = lp2 * 1.6f;
            }
            Grains(s, noise, random, 70, 0.003f, 0.01f, 0.2f, 1.2f, 0.5f);
        }

        // Sand: a dry, even hiss, a little uneven.
        static void Sand(float[] s, System.Func<float> noise)
        {
            float last = 0f, hp = 0f, lp = 0f;
            var swell = Wander(s.Length, new System.Random(4242), 0.2f, 0.1f);
            for (int i = 0; i < s.Length; i++)
            {
                float n = noise();
                hp = 0.8f * (hp + n - last);
                last = n;
                lp += (hp - lp) * 0.3f;
                s[i] = lp * swell[i];
            }
        }

        // A kerb's stripes drumming: a short, low thump per stripe and a hard edge of grit. No two alike - each stripe's
        // spacing, weight, note and grit differ a little, and now and then one is hit squarely - with the whole drum
        // swelling and easing as the tyre's load comes and goes.
        static void Rumble(float[] s, System.Func<float> noise, System.Random random)
        {
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var load = Wander(s.Length, random, 0.25f, 0.12f);
            int meanPeriod = Rate / RumbleHz;
            int at = 0;
            while (at < s.Length)
            {
                int period = Mathf.RoundToInt(meanPeriod * Range(0.9f, 1.1f));
                float level = Range(0.65f, 1.05f) * (random.NextDouble() < 0.12 ? 1.35f : 1f);
                float note = Range(78f, 112f), decay = Range(55f, 90f), grit = Range(0.35f, 0.8f);
                float edgeDecay = Range(300f, 520f);
                // A hit ringing past the loop's end rings on at its start: the loop has no seam.
                for (int k = 0; k < period * 2; k++)
                {
                    int i = (at + k) % s.Length;
                    float t = (float)k / Rate;
                    float body = Mathf.Sin(t * Mathf.PI * 2f * note) * Mathf.Exp(-t * decay);
                    float edge = noise() * Mathf.Exp(-t * edgeDecay) * grit;
                    s[i] += (body + edge) * level * load[i];
                }
                at += period;
            }
            for (int i = 0; i < s.Length; i++) s[i] += noise() * 0.035f;
        }

        // A slow random swell (around 1, give or take depth), smooth and never repeating within the loop: a random walk,
        // low-passed twice. Its ends meet (eased back to its start over the last fifth), so the loop has no jump.
        static float[] Wander(int length, System.Random random, float depth, float rate)
        {
            var w = new float[length];
            float target = 0f, a = 0f, b = 0f;
            int next = 0;
            float k = rate * 40f / Rate;
            for (int i = 0; i < length; i++)
            {
                if (i >= next)
                {
                    target = (float)(random.NextDouble() * 2.0 - 1.0);
                    next = i + random.Next(Rate / 6, Rate / 2);
                }
                a += (target - a) * k;
                b += (a - b) * k;
                w[i] = b;
            }
            int tail = length / 5;
            for (int i = length - tail; i < length; i++)
                w[i] = Mathf.Lerp(w[i], w[0], Mathf.SmoothStep(0f, 1f, (float)(i - (length - tail)) / tail));
            for (int i = 0; i < length; i++) w[i] = Mathf.Max(0.1f, 1f + depth * 2.5f * w[i]);
            return w;
        }

        // Soft swishes: a swell of airy noise rising and falling over a fraction of a second, at random moments.
        static void Swishes(float[] s, System.Func<float> noise, System.Random random, int perSecond, float minLength,
            float maxLength, float minLevel, float maxLevel)
        {
            int count = perSecond * s.Length / Rate;
            for (int g = 0; g < count; g++)
            {
                int start = random.Next(s.Length);
                int length = (int)(Rate * Mathf.Lerp(minLength, maxLength, (float)random.NextDouble()));
                float level = Mathf.Lerp(minLevel, maxLevel, (float)random.NextDouble());
                float last = 0f, hp = 0f;
                for (int k = 0; k < length && start + k < s.Length; k++)
                {
                    float n = noise();
                    hp = 0.85f * (hp + n - last);
                    last = n;
                    float u = (float)k / length;
                    s[start + k] += hp * level * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * Mathf.PI);
                }
            }
        }

        // Short decaying bursts of noise scattered at random: clicks of grit (count a second, lengths, levels, brightness).
        static void Grains(float[] s, System.Func<float> noise, System.Random random, int perSecond, float minLength,
            float maxLength, float minLevel, float maxLevel, float bright)
        {
            int count = perSecond * s.Length / Rate;
            for (int g = 0; g < count; g++)
            {
                int start = random.Next(s.Length);
                int length = Mathf.Max(8, (int)(Rate * Mathf.Lerp(minLength, maxLength, (float)random.NextDouble())));
                float level = Mathf.Lerp(minLevel, maxLevel, (float)random.NextDouble());
                float lp = 0f;
                for (int k = 0; k < length && start + k < s.Length; k++)
                {
                    lp += (noise() - lp) * bright;
                    float env = Mathf.Exp(-6f * k / length);
                    s[start + k] += lp * env * level;
                }
            }
        }

        static void Normalize(float[] s, float peak)
        {
            float max = 0f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            if (max < 1e-6f) return;
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }
    }
}
