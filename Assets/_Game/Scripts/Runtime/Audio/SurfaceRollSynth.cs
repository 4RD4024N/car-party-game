using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Synthesised ground roll loops (3 s mono, nothing periodic, tail crossfaded into head); a recorded rollClip skips this</summary>
    public static class SurfaceRollSynth
    {
        const int Rate = 22050;
        /// <summary>The kerb's drum: about this many stripes a second at pitch 1 (each a little different).</summary>
        public const int RumbleHz = 42;
        public const int LoopSeconds = 3;

        static readonly AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(SurfaceRollSound)).Length];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => System.Array.Clear(clips, 0, clips.Length);

        /// <summary>Loops of hits at the ground's seams, so pitched with the car's speed (kerb, planks, slabs)</summary>
        public static bool Seamed(SurfaceRollSound sound) =>
            sound is SurfaceRollSound.Rumble or SurfaceRollSound.Wood or SurfaceRollSound.Concrete;

        public static AudioClip Clip(SurfaceRollSound sound)
        {
            if (sound == SurfaceRollSound.None) return null;
            ref var clip = ref clips[(int)sound];
            if (clip) return clip;
            // a recorded loop in Resources/Sfx wins
            clip = SoundBank.Recorded("SurfaceRoll_" + sound);
            if (clip) return clip;
            var samples = Samples(sound, 7919 + (int)sound * 131);
            clip = AudioClip.Create("SurfaceRoll_" + sound, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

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
                case SurfaceRollSound.Snow: Snow(raw, Noise, random); break;
                case SurfaceRollSound.Ice: Ice(raw, Noise, random); break;
                case SurfaceRollSound.Road: Road(raw, Noise, random); break;
                case SurfaceRollSound.Chocolate: Chocolate(raw, Noise, random); break;
                case SurfaceRollSound.Honey: Honey(raw, Noise, random); break;
                case SurfaceRollSound.Metal: Plates(raw, Noise, random); break;
                case SurfaceRollSound.Stone: Flagstones(raw, Noise, random); break;
                case SurfaceRollSound.Rumble:
                case SurfaceRollSound.Wood:
                case SurfaceRollSound.Concrete:
                    // whole hits to the loop's end, a crossfade would smear them
                    var drum = new float[length];
                    if (sound == SurfaceRollSound.Rumble) Rumble(drum, Noise, random);
                    else if (sound == SurfaceRollSound.Wood) Planks(drum, Noise, random);
                    else Slabs(drum, Noise, random);
                    Normalize(drum, 0.8f);
                    return drum;
            }
            var loop = new float[length];
            for (int i = 0; i < length; i++)
            {
                // equal power: the two ends are unrelated noise, a straight fade dipped 3 dB at the seam every lap
                float w = i < fade ? (float)i / fade * Mathf.PI * 0.5f : 0f;
                loop[i] = i < fade ? raw[i] * Mathf.Sin(w) + raw[length + i] * Mathf.Cos(w) : raw[i];
            }
            Normalize(loop, 0.8f);
            return loop;
        }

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

        // kerb stripes: a low thump and a grit edge each, no two alike, swelling with tyre load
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
                // hit rings on at the loop's start so there is no seam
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

        // planks: a hollow knock at each seam (about 16 a second at pitch 1) over the boards' low drumming
        static void Planks(float[] s, System.Func<float> noise, System.Random random)
        {
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var load = Wander(s.Length, random, 0.2f, 0.1f);
            Resonant(s, noise, 210f, 0.08f, 0.09f, load);
            int at = 0;
            while (at < s.Length)
            {
                int period = Mathf.RoundToInt(Rate / 16f * Range(0.8f, 1.2f));
                float level = Range(0.55f, 1f), note = Range(120f, 190f), knock = Range(380f, 620f), decay = Range(40f, 70f);
                Hit(s, at, period * 2, level * load[at % s.Length], t =>
                    Mathf.Sin(t * Mathf.PI * 2f * note) * Mathf.Exp(-t * decay)
                    + 0.45f * Mathf.Sin(t * Mathf.PI * 2f * knock) * Mathf.Exp(-t * decay * 3f)
                    + noise() * 0.3f * Mathf.Exp(-t * 600f));
                at += period;
            }
        }

        // a deck of steel: the hollow hum of the plate under the tread and, a few times a second, the soft boom of the next one taking the load.
        // No clicks: at speed they ran together into a crackle
        static void Plates(float[] s, System.Func<float> noise, System.Random random)
        {
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var load = Wander(s.Length, random, 0.2f, 0.12f);
            Roar(s, noise, 0.10f, 0.3f, load);
            Resonant(s, noise, 165f, 0.10f, 0.11f, load);
            Resonant(s, noise, 330f, 0.06f, 0.06f, load);
            Resonant(s, noise, 610f, 0.05f, 0.018f, load);
            Thuds(s, random, 3f, 0.9f, 0.16f, () => Range(72f, 98f), load);
        }

        // flagstones and basalt: the road's roar a little deeper and rougher, and a dull thud at a joint here and there.
        // No grit and no clicks, for the same reason
        static void Flagstones(float[] s, System.Func<float> noise, System.Random random)
        {
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var load = Wander(s.Length, random, 0.25f, 0.12f);
            Roar(s, noise, 0.11f, 0.5f, load);
            Resonant(s, noise, 210f, 0.14f, 0.07f, load);
            Thuds(s, random, 5f, 0.6f, 0.13f, () => Range(58f, 82f), load);
        }

        // noise with nothing sharp in it, added at an rms level
        static void Roar(float[] s, System.Func<float> noise, float cut, float level, float[] load)
        {
            float a = 0f, b = 0f, c = 0f;
            var roar = new float[s.Length];
            double power = 0.0;
            for (int i = 0; i < s.Length; i++)
            {
                a += (noise() - a) * cut;
                b += (a - b) * cut;
                c += (b - c) * 0.02f;
                roar[i] = b - c;
                power += roar[i] * roar[i];
            }
            float k = level * 0.25f / Mathf.Max(1e-6f, (float)System.Math.Sqrt(power / s.Length));
            for (int i = 0; i < s.Length; i++) s[i] += roar[i] * k * load[i];
        }

        // low hits that swell in over some milliseconds instead of starting with an edge
        static void Thuds(float[] s, System.Random random, float perSecond, float uneven, float level, System.Func<float> note, float[] load)
        {
            for (float t = 0f; t < (float)s.Length / Rate;)
            {
                int at = (int)(t * Rate);
                float hz = note(), loud = level * Mathf.Lerp(0.5f, 1f, (float)random.NextDouble());
                Hit(s, at, Rate / 5, loud * load[at % s.Length], u =>
                    Mathf.Sin(u * Mathf.PI * 2f * hz) * Mathf.Exp(-u * 32f) * Mathf.SmoothStep(0f, 1f, u / 0.012f));
                t += (1f + uneven * ((float)random.NextDouble() - 0.5f)) / perSecond;
            }
        }

        // slabs about 4 m long at the mixer's 16 m/s: a joint every quarter second, the front axle's knock then the rear's
        static void Slabs(float[] s, System.Func<float> noise, System.Random random)
        {
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var load = Wander(s.Length, random, 0.2f, 0.1f);
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp += (noise() - lp) * 0.35f;
                s[i] += lp * 0.025f * load[i];
            }
            int rear = Mathf.RoundToInt(Rate * 0.16f);
            int at = 0;
            while (at < s.Length)
            {
                int period = Mathf.RoundToInt(Rate / 4f * Range(0.94f, 1.06f));
                // some joints are worn wider and knock harder
                float level = Range(0.55f, 0.9f) * (random.NextDouble() < 0.15 ? 1.4f : 1f);
                float note = Range(115f, 150f), decay = Range(70f, 105f), click = Range(0.25f, 0.45f);
                for (int axle = 0; axle < 2; axle++)
                {
                    float hit = level * (axle == 0 ? 1f : Range(0.75f, 0.9f));
                    Hit(s, at + axle * rear, Rate / 8, hit * load[(at + axle * rear) % s.Length], t =>
                        Mathf.Sin(t * Mathf.PI * 2f * note) * Mathf.Exp(-t * decay) + noise() * click * Mathf.Exp(-t * 700f));
                }
                at += period;
            }
        }

        // packed snow: dense soft crunch with a squeak in it
        static void Snow(float[] s, System.Func<float> noise, System.Random random)
        {
            var swell = Wander(s.Length, random, 0.25f, 0.15f);
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp += (noise() - lp) * 0.3f;
                s[i] = lp * 0.12f * swell[i];
            }
            Grains(s, noise, random, 260, 0.004f, 0.012f, 0.15f, 0.55f, 0.35f);
            Grains(s, noise, random, 40, 0.01f, 0.03f, 0.1f, 0.3f, 0.12f);
        }

        // smooth ice: a thin hiss and a faint glassy whine
        static void Ice(float[] s, System.Func<float> noise, System.Random random)
        {
            var swell = Wander(s.Length, random, 0.2f, 0.1f);
            float last = 0f, hp = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = noise();
                hp = 0.75f * (hp + n - last);
                last = n;
                lp += (hp - lp) * 0.5f;
                s[i] = lp * 0.5f * swell[i];
            }
            Resonant(s, noise, 1900f, 0.01f, 0.03f, swell);
        }

        // asphalt: a dark roar (mostly 90-600 Hz) that breathes as the load moves, a faint tread hum in it and fine grit on top;
        // nothing above ~1.5 kHz, or it reads as wind or rain
        static void Road(float[] s, System.Func<float> noise, System.Random random)
        {
            var swell = Wander(s.Length, random, 0.12f, 0.12f);
            float lp1 = 0f, lp2 = 0f, hp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp1 += (noise() - lp1) * 0.13f;
                lp2 += (lp1 - lp2) * 0.13f;
                // off the rumble under ~80 Hz: the engine owns the bottom
                hp += (lp2 - hp) * 0.023f;
                s[i] = (lp2 - hp) * 2.2f * swell[i];
            }
            Resonant(s, noise, 520f, 0.06f, 0.035f, swell);
            Resonant(s, noise, 1040f, 0.08f, 0.012f, swell);
            Grains(s, noise, random, 140, 0.001f, 0.003f, 0.03f, 0.09f, 0.35f);
        }

        // chocolate: a dull tread under a felt cloth, now and then a flake snapping
        static void Chocolate(float[] s, System.Func<float> noise, System.Random random)
        {
            var swell = Wander(s.Length, random, 0.2f, 0.12f);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp1 += (noise() - lp1) * 0.09f;
                lp2 += (lp1 - lp2) * 0.09f;
                s[i] = lp2 * 2.4f * swell[i];
            }
            Grains(s, noise, random, 55, 0.008f, 0.02f, 0.2f, 0.6f, 0.12f);
            Grains(s, noise, random, 9, 0.002f, 0.005f, 0.35f, 0.9f, 0.6f);
        }

        // honey: a thick low drag, and slow smacks that slide up in pitch as the tread pulls free
        static void Honey(float[] s, System.Func<float> noise, System.Random random)
        {
            var swell = Wander(s.Length, random, 0.3f, 0.1f);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp1 += (noise() - lp1) * 0.05f;
                lp2 += (lp1 - lp2) * 0.07f;
                s[i] = lp2 * 2.6f * swell[i];
            }
            int count = 13 * s.Length / Rate;
            for (int g = 0; g < count; g++)
            {
                int start = random.Next(s.Length), length = (int)(Rate * (0.03 + 0.05 * random.NextDouble()));
                float level = 0.1f + 0.22f * (float)random.NextDouble(), note = 130f + 150f * (float)random.NextDouble(), turn = 0f;
                for (int k = 0; k < length && start + k < s.Length; k++)
                {
                    float u = (float)k / length;
                    turn += (note + 420f * u * u) / Rate * Mathf.PI * 2f;
                    s[start + k] += (Mathf.Sin(turn) + noise() * 0.25f) * Mathf.Sin(u * Mathf.PI) * u * level;
                }
            }
        }

        // band of noise ringing at a frequency (two-pole resonator), added at an rms level
        static void Resonant(float[] s, System.Func<float> noise, float frequency, float width, float level, float[] load)
        {
            float f = 2f * Mathf.Sin(Mathf.PI * frequency / Rate), q = width * 2f, low = 0f, band = 0f;
            var ring = new float[s.Length];
            double power = 0.0;
            for (int i = 0; i < s.Length; i++)
            {
                low += f * band;
                float high = noise() - low - q * band;
                band += f * high;
                ring[i] = band;
                power += band * band;
            }
            float k = level / Mathf.Max(1e-6f, (float)System.Math.Sqrt(power / s.Length));
            for (int i = 0; i < s.Length; i++) s[i] += ring[i] * k * load[i];
        }

        // one hit rung for a while, wrapping round the loop's end
        static void Hit(float[] s, int at, int length, float level, System.Func<float, float> shape)
        {
            for (int k = 0; k < length; k++)
                s[(at + k) % s.Length] += shape((float)k / Rate) * level;
        }

        // slow random walk around 1, eased back to its start so the loop has no jump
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
