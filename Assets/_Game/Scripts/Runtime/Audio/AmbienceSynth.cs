using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>A map's steady background layer (a loop)</summary>
    public enum AmbienceLoop
    {
        Wind,
        WindStrong,
        Leaves,
        Surf,
        Lapping,
        RoomTone,
        FridgeBuzz,
        OvenHum,
        StationDrone,
        Vent,
        Cicadas,
        Crickets,
        Traffic,
        Rain,
        Waterfall,
        Lava,
        Hum,
        Underwater,
        Bees,
    }

    /// <summary>A short sound a map plays now and then</summary>
    public enum AmbienceCall
    {
        Songbird,
        JungleBird,
        Gull,
        Creak,
        Owl,
        Crow,
        Hawk,
        Drip,
        VentHiss,
        Clank,
        Grumble,
        Bubbles,
        Bleep,
        Horn,
        Bell,
        Thunder,
    }

    /// <summary>
    /// Map ambience made in code (no audio files): loops of filtered noise and tones, and short calls. Pure maths on arrays,
    /// so it runs off the main thread; <see cref="MapAmbience"/> turns the arrays into clips.
    /// </summary>
    public static class AmbienceSynth
    {
        public const int Rate = 22050;
        const float LoopRms = 0.2f;

        sealed class Gen
        {
            readonly System.Random random;
            public Gen(int seed) => random = new System.Random(seed);
            public float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            public float U(float a, float b) => a + (b - a) * (float)random.NextDouble();
            public int I(int a, int b) => random.Next(a, b);
        }

        // state-variable filter: band (and low) of a signal; width ~1/Q
        struct Svf
        {
            float f, q, low, band;
            public float Low => low;

            public Svf(float frequency, float width)
            {
                f = Coef(frequency);
                q = width * 2f;
                low = band = 0f;
            }

            public void Tune(float frequency) => f = Coef(frequency);

            static float Coef(float frequency) => 2f * Mathf.Sin(Mathf.PI * Mathf.Min(frequency, Rate * 0.2f) / Rate);

            public float Band(float x)
            {
                low += f * band;
                float high = x - low - q * band;
                band += f * high;
                return band;
            }
        }

        // ---------------------------------------------------------------- loops

        /// <summary>A seamless loop (tail crossfaded into head), its rms set so loops sit at like levels</summary>
        public static float[] Loop(AmbienceLoop kind, int seed)
        {
            var g = new Gen(seed);
            float seconds = kind is AmbienceLoop.Surf ? 18f : 10f;
            int length = Mathf.RoundToInt(seconds * Rate), fade = Rate;
            var raw = new float[length + fade];
            switch (kind)
            {
                case AmbienceLoop.Wind: Wind(raw, g, 0.25f, 0.35f, 0.08f); break;
                case AmbienceLoop.WindStrong: Wind(raw, g, 0.45f, 0.12f, 0.2f); break;
                case AmbienceLoop.Leaves: Leaves(raw, g); break;
                case AmbienceLoop.Surf: Surf(raw, g); break;
                case AmbienceLoop.Lapping: Lapping(raw, g); break;
                case AmbienceLoop.RoomTone: RoomTone(raw, g); break;
                case AmbienceLoop.FridgeBuzz: FridgeBuzz(raw, g); break;
                case AmbienceLoop.OvenHum: OvenHum(raw, g); break;
                case AmbienceLoop.StationDrone: StationDrone(raw, g); break;
                case AmbienceLoop.Vent: Vent(raw, g); break;
                case AmbienceLoop.Cicadas: Cicadas(raw, g); break;
                case AmbienceLoop.Crickets: Crickets(raw, g); break;
                case AmbienceLoop.Traffic: Traffic(raw, g); break;
                case AmbienceLoop.Rain: Rain(raw, g); break;
                case AmbienceLoop.Waterfall: Waterfall(raw, g); break;
                case AmbienceLoop.Lava: Lava(raw, g); break;
                case AmbienceLoop.Hum: Hum(raw, g); break;
                case AmbienceLoop.Underwater: Underwater(raw, g); break;
                case AmbienceLoop.Bees: Bees(raw, g); break;
            }
            var loop = new float[length];
            for (int i = 0; i < length; i++)
            {
                if (i < fade)
                {
                    // equal power: noise beds keep their level through the seam
                    float w = (float)i / fade;
                    loop[i] = raw[i] * Mathf.Sin(w * Mathf.PI * 0.5f) + raw[length + i] * Mathf.Cos(w * Mathf.PI * 0.5f);
                }
                else loop[i] = raw[i];
            }
            double power = 0.0;
            foreach (float v in loop) power += v * v;
            float k = LoopRms / Mathf.Max(1e-6f, (float)Math.Sqrt(power / length));
            for (int i = 0; i < length; i++) loop[i] = SoftClip(loop[i] * k);
            return loop;
        }

        // smooth random level wandering between lo and hi, a new aim every few seconds
        static float[] Swell(int length, Gen g, float minSeconds, float maxSeconds, float lo, float hi)
        {
            var w = new float[length];
            float target = g.U(lo, hi), a = target, b = target;
            int next = 0;
            float k = 1f / (Rate * minSeconds * 0.35f);
            for (int i = 0; i < length; i++)
            {
                if (i >= next)
                {
                    target = g.U(lo, hi);
                    next = i + (int)(Rate * g.U(minSeconds, maxSeconds));
                }
                a += (target - a) * k;
                b += (a - b) * k;
                w[i] = b;
            }
            return w;
        }

        // rushing air in gusts, a faint howl riding on the gusts
        static void Wind(float[] s, Gen g, float bright, float calm, float howl)
        {
            var gust = Swell(s.Length, g, 1.5f, 4.5f, calm, 1f);
            float a = 0.01f + 0.05f * bright, lp1 = 0f, lp2 = 0f, slow = 0f;
            var whistle = new Svf(600f, 0.04f);
            float pitch = g.U(450f, 700f);
            for (int i = 0; i < s.Length; i++)
            {
                float w = gust[i];
                lp1 += (g.N() - lp1) * a * (0.5f + w);
                lp2 += (lp1 - lp2) * a;
                slow += (lp2 - slow) * 0.002f;
                if ((i & 31) == 0) whistle.Tune(pitch * (0.7f + 0.6f * w));
                float howlBand = whistle.Band(g.N());
                s[i] = (lp2 - slow) * w * 6f + howlBand * howl * w * w;
            }
        }

        // leaves stirring: bright noise in soft waves
        static void Leaves(float[] s, Gen g)
        {
            var stir = Swell(s.Length, g, 0.4f, 1.6f, 0.05f, 1f);
            float lp = 0f, top = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = g.N();
                lp += (n - lp) * 0.3f;
                top += ((n - lp) - top) * 0.6f;
                s[i] = top * stir[i] * stir[i];
            }
        }

        // waves coming in at uneven times, each a rumble then a long hissing wash
        static void Surf(float[] s, Gen g)
        {
            var wave = new float[s.Length];
            float at = 0f;
            while (at < s.Length)
            {
                float period = g.U(4.5f, 8f) * Rate, rise = period * g.U(0.25f, 0.4f), size = g.U(0.6f, 1f);
                for (int k = 0; k < period * 1.6f; k++)
                {
                    int i = (int)at + k;
                    if (i >= s.Length) break;
                    float e = k < rise ? Mathf.SmoothStep(0f, 1f, k / rise) : Mathf.Exp(-(k - rise) / (period * 0.35f));
                    wave[i] = Mathf.Max(wave[i], e * size);
                }
                at += period;
            }
            float body = 0f, lower = 0f, lp = 0f, hiss = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = g.N(), e = 0.2f + 0.8f * wave[i];
                body += (n - body) * 0.03f;
                lower += (body - lower) * 0.03f;
                lp += (n - lp) * 0.3f;
                hiss += ((n - lp) - hiss) * 0.4f;
                s[i] = lower * 12f * e + hiss * 0.35f * e * e;
            }
        }

        // water slapping on a hull or quay: a low murmur and small irregular slaps
        static void Lapping(float[] s, Gen g)
        {
            float murmur = 0f, lower = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                murmur += (g.N() - murmur) * 0.02f;
                lower += (murmur - lower) * 0.05f;
                s[i] = lower * 5f;
            }
            int at = 0;
            while (at < s.Length)
            {
                int length = (int)(Rate * g.U(0.06f, 0.18f));
                float level = g.U(0.15f, 0.5f), glug = g.U(170f, 320f), phase = 0f;
                var band = new Svf(g.U(350f, 900f), 0.35f);
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float u = (float)k / length, env = Mathf.Sin(u * Mathf.PI);
                    phase += 2f * Mathf.PI * glug * (1f - 0.3f * u) / Rate;
                    s[at + k] += (band.Band(g.N() * env) * 1.5f + Mathf.Sin(phase) * env * 0.3f) * level;
                }
                at += (int)(Rate * g.U(0.2f, 0.9f));
            }
        }

        // a big quiet room: air, a far rumble and a faint mains hum
        static void RoomTone(float[] s, Gen g)
        {
            float air = 0f, rumble = 0f, lower = 0f;
            var hiss = new Svf(500f, 0.9f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, n = g.N();
                air += (n - air) * 0.03f;
                rumble += (n - rumble) * 0.004f;
                lower += (rumble - lower) * 0.01f;
                float hum = Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * 150f * t);
                s[i] = air * 0.6f + lower * 8f + hum * 0.012f + hiss.Band(n) * 0.08f;
            }
        }

        // a fridge's compressor: a buzzy 100 Hz that breathes a little
        static void FridgeBuzz(float[] s, Gen g)
        {
            float wobble = g.U(0.2f, 0.4f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, v = 0f;
                for (int h = 1; h <= 8; h++) v += Mathf.Sin(2f * Mathf.PI * 50f * h * t) / h * (h % 2 == 0 ? 1f : 0.55f);
                s[i] = v * (1f + 0.12f * Mathf.Sin(2f * Mathf.PI * wobble * t)) + g.N() * 0.03f;
            }
        }

        // an oven's fan: a whirring band, the blades' beat and the element's hum
        static void OvenHum(float[] s, Gen g)
        {
            var whir = new Svf(170f, 0.25f);
            float blades = g.U(34f, 42f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * blades * t)), 3f);
                s[i] = whir.Band(g.N()) * (0.7f + 0.3f * beat) + beat * 0.08f + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.05f;
            }
        }

        // a hull's low drone, two close tones beating, and a slow throb
        static void StationDrone(float[] s, Gen g)
        {
            float root = g.U(38f, 46f), throb = g.U(0.1f, 0.2f), rumble = 0f, lower = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, n = g.N();
                rumble += (n - rumble) * 0.006f;
                lower += (rumble - lower) * 0.02f;
                float tone = Mathf.Sin(2f * Mathf.PI * root * t) + Mathf.Sin(2f * Mathf.PI * (root + 0.6f) * t)
                             + 0.5f * Mathf.Sin(2f * Mathf.PI * root * 2f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * root * 3f * t);
                s[i] = tone * 0.15f * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * throb * t)) + lower * 5f;
            }
        }

        // air through a duct: a steady band with a little flutter
        static void Vent(float[] s, Gen g)
        {
            var duct = new Svf(g.U(900f, 1300f), 0.8f);
            float lp = 0f, flutter = g.U(5f, 9f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, n = g.N();
                lp += (n - lp) * 0.08f;
                s[i] = (duct.Band(n) * 0.6f + lp * 0.6f) * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * flutter * t));
            }
        }

        // cicadas: buzzing bands pulsing fast, the chorus rising and falling
        static void Cicadas(float[] s, Gen g)
        {
            for (int v = 0; v < 2; v++)
            {
                var band = new Svf(g.U(3900f, 5800f), 0.08f);
                float rate = g.U(36f, 50f);
                var chorus = Swell(s.Length, g, 2f, 5f, 0f, 1f);
                for (int i = 0; i < s.Length; i++)
                {
                    float t = (float)i / Rate, pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * rate * t), 4f);
                    s[i] += band.Band(g.N()) * pulse * chorus[i] * chorus[i];
                }
            }
        }

        // a few crickets, each its own pitch and rhythm
        static void Crickets(float[] s, Gen g)
        {
            int count = g.I(3, 5);
            for (int c = 0; c < count; c++)
            {
                float pitch = g.U(3800f, 4900f), period = g.U(0.45f, 0.9f), level = g.U(0.3f, 1f);
                int pulses = g.I(3, 5);
                float at = g.U(0f, period) * Rate;
                while (at < s.Length)
                {
                    for (int p = 0; p < pulses; p++)
                    {
                        int start = (int)at + (int)(p * 0.032f * Rate), length = (int)(0.013f * Rate);
                        for (int k = 0; k < length && start + k < s.Length; k++)
                        {
                            float u = (float)k / length;
                            s[start + k] += Mathf.Sin(2f * Mathf.PI * pitch * k / Rate) * Mathf.Sin(u * Mathf.PI) * level;
                        }
                    }
                    at += period * g.U(0.95f, 1.05f) * Rate;
                }
            }
        }

        // a far city: a deep rumble, cars swelling past
        static void Traffic(float[] s, Gen g)
        {
            var passing = Swell(s.Length, g, 2.5f, 6f, 0.15f, 1f);
            float deep = 0f, deeper = 0f, mid = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = g.N();
                deep += (n - deep) * 0.008f;
                deeper += (deep - deeper) * 0.02f;
                mid += (n - mid) * 0.05f;
                lp += (n - lp) * 0.4f;
                s[i] = deeper * 7f + mid * 0.5f * passing[i] + (n - lp) * 0.04f * passing[i];
            }
        }

        // rain: a soft hiss and many tiny drops
        static void Rain(float[] s, Gen g)
        {
            float lp = 0f, top = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = g.N();
                lp += (n - lp) * 0.15f;
                top += ((n - lp) - top) * 0.5f;
                s[i] = top * 0.4f + lp * 0.15f;
            }
            int drops = s.Length / Rate * 180;
            for (int d = 0; d < drops; d++)
            {
                int at = g.I(0, s.Length), length = (int)(Rate * g.U(0.001f, 0.004f));
                float level = g.U(0.05f, 0.35f);
                for (int k = 0; k < length && at + k < s.Length; k++) s[at + k] += g.N() * level * Mathf.Exp(-6f * k / length);
            }
        }

        // falling water: pink-ish noise, a little flutter
        static void Waterfall(float[] s, Gen g)
        {
            var flutter = Swell(s.Length, g, 0.3f, 1f, 0.85f, 1f);
            float b1 = 0f, b2 = 0f, b3 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float n = g.N();
                b1 += (n - b1) * 0.5f;
                b2 += (n - b2) * 0.1f;
                b3 += (n - b3) * 0.02f;
                s[i] = (b1 * 0.3f + b2 * 0.6f + b3 * 1.4f) * flutter[i];
            }
        }

        // lava: a deep rumble and thick bubbles rising and bursting softly
        static void Lava(float[] s, Gen g)
        {
            var swell = Swell(s.Length, g, 2f, 5f, 0.5f, 1f);
            float deep = 0f, deeper = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                deep += (g.N() - deep) * 0.004f;
                deeper += (deep - deeper) * 0.01f;
                s[i] = deeper * 40f * swell[i];
            }
            int at = 0;
            while (at < s.Length)
            {
                int length = (int)(Rate * g.U(0.12f, 0.3f));
                float level = g.U(0.2f, 0.6f), from = g.U(40f, 60f), to = g.U(90f, 130f), phase = 0f, lp = 0f;
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float u = (float)k / length;
                    phase += 2f * Mathf.PI * Mathf.Lerp(from, to, u * u) / Rate;
                    lp += (g.N() - lp) * 0.1f;
                    float burst = u > 0.85f ? lp * (1f - u) * 8f : 0f;
                    s[at + k] += (Mathf.Sin(phase) * Mathf.Sin(u * Mathf.PI) + burst) * level;
                }
                at += (int)(Rate * g.U(0.3f, 1.2f));
            }
        }

        // electric hum: mains and its overtones, a band of shimmer sweeping slowly
        static void Hum(float[] s, Gen g)
        {
            var sweep = Swell(s.Length, g, 2f, 5f, 0f, 1f);
            var shimmer = new Svf(1500f, 0.05f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate;
                float hum = Mathf.Sin(2f * Mathf.PI * 60f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 120f * t)
                            + 0.35f * Mathf.Sin(2f * Mathf.PI * 180f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * 240f * t);
                if ((i & 31) == 0) shimmer.Tune(900f + 1500f * sweep[i]);
                s[i] = hum * 0.2f * (1f + 0.05f * Mathf.Sin(2f * Mathf.PI * 0.2f * t)) + shimmer.Band(g.N()) * 0.04f;
            }
        }

        // under water: a muffled rumble swelling, bubbles now and then
        static void Underwater(float[] s, Gen g)
        {
            var swell = Swell(s.Length, g, 3f, 6f, 0.5f, 1f);
            float deep = 0f, deeper = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                deep += (g.N() - deep) * 0.006f;
                deeper += (deep - deeper) * 0.02f;
                s[i] = deeper * 30f * swell[i];
            }
            int at = 0;
            while (at < s.Length)
            {
                Blip(s, at, g.U(250f, 400f), g.U(600f, 900f), g.U(0.025f, 0.06f), g.U(0.05f, 0.2f));
                at += (int)(Rate * g.U(0.15f, 1f));
            }
        }

        // a swarm: buzzing voices drifting nearer and further
        static void Bees(float[] s, Gen g)
        {
            var buzz = new float[s.Length];
            for (int v = 0; v < 7; v++)
            {
                float pitch = g.U(170f, 250f), rate = g.U(4f, 9f), depth = g.U(0.01f, 0.03f), phase = g.U(0f, 1f);
                var near = Swell(s.Length, g, 0.5f, 2f, 0.1f, 1f);
                for (int i = 0; i < s.Length; i++)
                {
                    float t = (float)i / Rate;
                    phase += pitch * (1f + depth * Mathf.Sin(2f * Mathf.PI * rate * t)) / Rate;
                    phase -= Mathf.Floor(phase);
                    buzz[i] += (phase * 2f - 1f) * near[i];
                }
            }
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                lp += (buzz[i] - lp) * 0.25f;
                s[i] = lp + g.N() * 0.02f;
            }
        }

        // ---------------------------------------------------------------- calls

        /// <summary>One take of a call (peak 0.8)</summary>
        public static float[] Call(AmbienceCall kind, int seed)
        {
            var g = new Gen(seed);
            float[] s = kind switch
            {
                AmbienceCall.Songbird => Songbird(g),
                AmbienceCall.JungleBird => JungleBird(g, seed),
                AmbienceCall.Gull => Gull(g),
                AmbienceCall.Creak => Creak(g),
                AmbienceCall.Owl => Owl(g),
                AmbienceCall.Crow => Crow(g),
                AmbienceCall.Hawk => Hawk(g),
                AmbienceCall.Drip => Drip(g),
                AmbienceCall.VentHiss => VentHiss(g),
                AmbienceCall.Clank => Clank(g),
                AmbienceCall.Grumble => Grumble(g),
                AmbienceCall.Bubbles => Bubbles(g),
                AmbienceCall.Bleep => Bleep(g),
                AmbienceCall.Horn => Horn(g),
                AmbienceCall.Bell => Bell(g),
                AmbienceCall.Thunder => Thunder(g),
                _ => new float[Rate / 10],
            };
            float max = 0f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 1e-6f)
            {
                float k = 0.8f / max;
                for (int i = 0; i < s.Length; i++) s[i] *= k;
            }
            return s;
        }

        static float[] Seconds(float seconds) => new float[Mathf.Max(1, Mathf.RoundToInt(seconds * Rate))];

        // a rising whistle under water, or a chirp
        static void Blip(float[] s, int at, float from, float to, float seconds, float level)
        {
            int length = (int)(seconds * Rate);
            float phase = 0f;
            for (int k = 0; k < length && at + k < s.Length; k++)
            {
                float u = (float)k / length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, u) / Rate;
                s[at + k] += Mathf.Sin(phase) * Mathf.Sin(u * Mathf.PI) * level;
            }
        }

        // a glide from one pitch to another, with vibrato and a soft second harmonic
        static int Note(float[] s, int at, float seconds, float from, float to, float vibratoRate, float vibratoDepth, float level, float second = 0.15f)
        {
            int length = (int)(seconds * Rate);
            float phase = 0f;
            for (int k = 0; k < length && at + k < s.Length; k++)
            {
                float u = (float)k / length, t = (float)k / Rate;
                float f = Mathf.Lerp(from, to, u) * (1f + vibratoDepth * Mathf.Sin(2f * Mathf.PI * vibratoRate * t));
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(u / 0.1f) * Mathf.Clamp01((1f - u) / 0.3f);
                s[at + k] += (Mathf.Sin(phase) + second * Mathf.Sin(2f * phase)) * env * level;
            }
            return at + length;
        }

        static float[] Songbird(Gen g)
        {
            var s = Seconds(1.4f);
            int at = (int)(0.02f * Rate), notes = g.I(3, 8);
            float pitch = g.U(2600f, 4600f);
            bool trill = g.U(0f, 1f) < 0.35f;
            for (int n = 0; n < notes && at < s.Length - Rate / 10; n++)
            {
                float from = pitch * g.U(0.85f, 1.15f), to = from * g.U(0.7f, 1.4f);
                at = Note(s, at, g.U(0.04f, 0.11f), from, to, trill ? 32f : 0f, trill ? 0.08f : 0f, g.U(0.6f, 1f));
                at += (int)(Rate * g.U(0.02f, 0.08f));
            }
            return s;
        }

        static float[] JungleBird(Gen g, int seed)
        {
            var s = Seconds(1.6f);
            int at = (int)(0.02f * Rate);
            switch (Mathf.Abs(seed) % 3)
            {
                case 0: // whoops climbing
                    for (int n = g.I(2, 4); n > 0; n--)
                    {
                        float from = g.U(550f, 750f);
                        at = Note(s, at, g.U(0.22f, 0.32f), from, from * g.U(1.7f, 2.1f), 7f, 0.03f, 1f, 0.25f);
                        at += (int)(Rate * g.U(0.08f, 0.16f));
                    }
                    break;
                case 1: // a falling run of quick notes
                {
                    float pitch = g.U(1900f, 2300f);
                    for (int n = g.I(5, 9); n > 0 && at < s.Length - Rate / 10; n--)
                    {
                        at = Note(s, at, 0.07f, pitch, pitch * 0.92f, 0f, 0f, 1f);
                        at += (int)(Rate * 0.03f);
                        pitch *= g.U(0.9f, 0.95f);
                    }
                    break;
                }
                default: // a parrot's squawk
                    for (int n = g.I(1, 3); n > 0; n--)
                    {
                        int length = (int)(Rate * g.U(0.18f, 0.28f));
                        var formant = new Svf(g.U(1300f, 1800f), 0.3f);
                        float pitch = g.U(450f, 600f), phase = 0f;
                        for (int k = 0; k < length && at + k < s.Length; k++)
                        {
                            float u = (float)k / length;
                            phase += pitch * (1f - 0.2f * u) / Rate;
                            phase -= Mathf.Floor(phase);
                            float voice = (phase * 2f - 1f) + g.N() * 0.6f;
                            s[at + k] += formant.Band(voice) * Mathf.Sin(u * Mathf.PI);
                        }
                        at += length + (int)(Rate * 0.1f);
                    }
                    break;
            }
            return s;
        }

        // gull: harsh cries falling in pitch, a catch in each
        static float[] Gull(Gen g)
        {
            int calls = g.I(1, 4);
            var s = Seconds(calls * 0.6f + 0.1f);
            int at = 0;
            for (int c = 0; c < calls; c++)
            {
                float seconds = g.U(0.3f, 0.5f), high = g.U(1600f, 1900f), low = high * g.U(0.58f, 0.68f), phase = 0f;
                int length = (int)(seconds * Rate);
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float t = (float)k / Rate, u = (float)k / length;
                    float f = Mathf.Lerp(high, low, u) * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 22f * t));
                    phase += 2f * Mathf.PI * f / Rate;
                    float voice = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.25f * Mathf.Sin(3f * phase);
                    float env = Mathf.Clamp01(u / 0.05f) * Mathf.Clamp01((1f - u) / 0.3f) * (u > 0.38f && u < 0.46f ? 0.4f : 1f);
                    s[at + k] += voice * env;
                }
                at += length + (int)(Rate * g.U(0.06f, 0.15f));
            }
            return s;
        }

        // wood or rope under strain: stick-slip ticks speeding up through a hollow resonance
        static float[] Creak(Gen g)
        {
            float seconds = g.U(0.6f, 1.3f);
            var s = Seconds(seconds);
            var body = new Svf(g.U(450f, 900f), 0.06f);
            var low = new Svf(g.U(160f, 220f), 0.15f);
            float from = g.U(18f, 40f), to = g.U(40f, 90f), next = 0f;
            if (g.U(0f, 1f) < 0.5f) (from, to) = (to, from);
            for (int i = 0; i < s.Length; i++)
            {
                float u = (float)i / s.Length, tick = 0f;
                if (i >= next)
                {
                    tick = g.U(0.6f, 1f);
                    next = i + Rate / Mathf.Lerp(from, to, u) * g.U(0.8f, 1.2f);
                }
                float env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.7f);
                s[i] = (body.Band(tick) + low.Band(tick) * 0.6f) * env;
            }
            return s;
        }

        static float[] Owl(Gen g)
        {
            var s = Seconds(1.8f);
            float pitch = g.U(360f, 420f);
            int at = (int)(0.02f * Rate);
            at = Note(s, at, g.U(0.3f, 0.4f), pitch, pitch * 0.94f, 0f, 0f, 1f, 0.12f);
            at += (int)(Rate * g.U(0.25f, 0.35f));
            for (int n = g.I(1, 3); n > 0; n--)
            {
                at = Note(s, at, g.U(0.2f, 0.28f), pitch * 1.02f, pitch * 0.95f, 0f, 0f, 0.85f, 0.12f);
                at += (int)(Rate * 0.14f);
            }
            return s;
        }

        static float[] Crow(Gen g)
        {
            var s = Seconds(1.3f);
            int at = 0;
            for (int n = g.I(2, 4); n > 0; n--)
            {
                int length = (int)(Rate * g.U(0.2f, 0.28f));
                var formant = new Svf(g.U(1100f, 1400f), 0.4f);
                float pitch = g.U(480f, 620f), phase = 0f;
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float u = (float)k / length;
                    phase += pitch * (1f - 0.15f * u) / Rate;
                    phase -= Mathf.Floor(phase);
                    s[at + k] += formant.Band((phase * 2f - 1f) + g.N() * 0.5f) * Mathf.Clamp01(u / 0.05f) * Mathf.Clamp01((1f - u) / 0.4f);
                }
                at += length + (int)(Rate * g.U(0.08f, 0.15f));
            }
            return s;
        }

        // a hawk's scream: high, falling, rough
        static float[] Hawk(Gen g)
        {
            float seconds = g.U(0.8f, 1.2f);
            var s = Seconds(seconds);
            float from = g.U(2900f, 3400f), to = from * g.U(0.65f, 0.75f), phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float u = (float)i / s.Length, t = (float)i / Rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, u) / Rate;
                float rough = 1f - 0.4f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 55f * t));
                float env = Mathf.Clamp01(u / 0.06f) * Mathf.Clamp01((1f - u) / 0.45f);
                s[i] = (Mathf.Sin(phase) + 0.2f * Mathf.Sin(2f * phase)) * rough * env;
            }
            return s;
        }

        // a drop into water: a quick rising plip and its echoes
        static float[] Drip(Gen g)
        {
            var s = Seconds(0.6f);
            float from = g.U(800f, 1200f);
            for (int e = 0; e < 3; e++)
            {
                int at = (int)(Rate * (0.01f + e * g.U(0.1f, 0.13f)));
                float level = e == 0 ? 1f : e == 1 ? 0.3f : 0.12f, phase = 0f;
                int length = (int)(Rate * 0.12f);
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float t = (float)k / Rate;
                    phase += 2f * Mathf.PI * from * (1f + 1.2f * (1f - Mathf.Exp(-t * 60f))) / Rate;
                    s[at + k] += Mathf.Sin(phase) * Mathf.Exp(-t * 30f) * Mathf.Clamp01(t / 0.002f) * level;
                }
            }
            return s;
        }

        static float[] VentHiss(Gen g)
        {
            var s = Seconds(g.U(1.2f, 2f));
            var band = new Svf(g.U(1500f, 2600f), 0.5f);
            for (int i = 0; i < s.Length; i++)
            {
                float u = (float)i / s.Length;
                float env = Mathf.SmoothStep(0f, 1f, u / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.55f);
                s[i] = band.Band(g.N()) * env;
            }
            return s;
        }

        // something metal knocked somewhere off: ringing partials and an echo
        static float[] Clank(Gen g)
        {
            var s = Seconds(1.5f);
            float k1 = g.U(0.9f, 1.1f);
            float[] partials = { 410f * k1, 1090f * k1 * g.U(0.97f, 1.03f), 1870f * k1, 2950f * k1 };
            float[] decays = { 6f, 9f, 13f, 18f }, levels = { 1f, 0.6f, 0.4f, 0.2f };
            for (int e = 0; e < 2; e++)
            {
                int at = e == 0 ? 0 : (int)(Rate * g.U(0.16f, 0.22f));
                float echo = e == 0 ? 1f : 0.35f;
                for (int k = 0; at + k < s.Length; k++)
                {
                    float t = (float)k / Rate, v = 0f;
                    for (int p = 0; p < partials.Length; p++) v += Mathf.Sin(2f * Mathf.PI * partials[p] * t) * Mathf.Exp(-t * decays[p]) * levels[p];
                    if (t < 0.005f) v += g.N() * (1f - t / 0.005f);
                    s[at + k] += v * echo * Mathf.Clamp01(t / 0.001f);
                }
            }
            return s;
        }

        // a far deep grumble from the ground
        static float[] Grumble(Gen g)
        {
            var s = Seconds(g.U(2.2f, 3.2f));
            var swell = Swell(s.Length, g, 0.2f, 0.6f, 0.4f, 1f);
            float deep = 0f, deeper = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float u = (float)i / s.Length;
                deep += (g.N() - deep) * 0.008f;
                deeper += (deep - deeper) * 0.015f;
                s[i] = deeper * swell[i] * Mathf.SmoothStep(0f, 1f, u / 0.2f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.5f);
            }
            return s;
        }

        static float[] Bubbles(Gen g)
        {
            var s = Seconds(1f);
            for (int n = g.I(5, 10); n > 0; n--)
                Blip(s, g.I(0, (int)(Rate * 0.85f)), g.U(300f, 500f), g.U(700f, 1300f), g.U(0.02f, 0.05f), g.U(0.4f, 1f));
            return s;
        }

        // a machine's soft beeps
        static float[] Bleep(Gen g)
        {
            float[] scale = { 880f, 988f, 1109f, 1319f, 1480f, 1760f };
            var s = Seconds(0.7f);
            int at = 0;
            for (int n = g.I(2, 5); n > 0; n--)
            {
                float f = scale[g.I(0, scale.Length)];
                int length = (int)(Rate * 0.06f);
                for (int k = 0; k < length && at + k < s.Length; k++)
                {
                    float t = (float)k / Rate, u = (float)k / length;
                    s[at + k] += (Mathf.Sin(2f * Mathf.PI * f * t) + 0.2f * Mathf.Sin(6f * Mathf.PI * f * t)) * Mathf.Clamp01(u / 0.1f) * Mathf.Clamp01((1f - u) / 0.2f);
                }
                at += length + (int)(Rate * g.U(0.03f, 0.08f));
            }
            return s;
        }

        // a ship's horn across the water: a deep chord, muffled by distance
        static float[] Horn(Gen g)
        {
            float seconds = g.U(3f, 4f), root = g.U(92f, 104f);
            var s = Seconds(seconds);
            float lp = 0f, lower = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, v = 0f;
                for (int h = 0; h < 3; h++)
                    v += (Mathf.Repeat(root * (1f + 0.5f * h) * t, 1f) * 2f - 1f) * 0.3f;
                lp += (v - lp) * 0.08f;
                lower += (lp - lower) * 0.15f;
                s[i] = lower * Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((seconds - t) / 0.8f);
            }
            return s;
        }

        // a bell buoy: inharmonic partials ringing out, struck once or twice
        static float[] Bell(Gen g)
        {
            var s = Seconds(3f);
            float k = g.U(0.94f, 1.06f);
            int strikes = g.I(1, 3);
            for (int n = 0; n < strikes; n++)
            {
                int at = (int)(Rate * n * g.U(0.7f, 1.1f));
                float level = n == 0 ? 1f : 0.6f;
                for (int i = 0; at + i < s.Length; i++)
                {
                    float t = (float)i / Rate;
                    float v = Mathf.Sin(2f * Mathf.PI * 520f * k * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1310f * k * t) * Mathf.Exp(-t * 3f)
                              + 0.35f * Mathf.Sin(2f * Mathf.PI * 2210f * k * t) * Mathf.Exp(-t * 5f);
                    s[at + i] += v * Mathf.Exp(-t * 1.4f) * Mathf.Clamp01(t / 0.003f) * level;
                }
            }
            return s;
        }

        // far thunder: a dull crack then a long rolling rumble
        static float[] Thunder(Gen g)
        {
            var s = Seconds(g.U(3.5f, 5f));
            var roll = Swell(s.Length, g, 0.2f, 0.7f, 0.3f, 1f);
            float crack = 0f, deep = 0f, deeper = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / Rate, u = (float)i / s.Length, n = g.N();
                crack += (n - crack) * 0.2f;
                deep += (n - deep) * 0.01f;
                deeper += (deep - deeper) * 0.02f;
                float early = Mathf.Exp(-t * 8f) * Mathf.Clamp01(t / 0.02f);
                s[i] = crack * early * 0.5f + deeper * 40f * roll[i] * Mathf.Clamp01(t / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.6f);
            }
            return s;
        }

        static float SoftClip(float x) => x > 0.9f || x < -0.9f ? Mathf.Sign(x) * (0.9f + 0.1f * (float)Math.Tanh((Mathf.Abs(x) - 0.9f) * 10f)) : x;
    }
}
