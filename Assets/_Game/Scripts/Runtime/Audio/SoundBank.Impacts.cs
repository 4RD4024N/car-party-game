using System;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>The material sounds of a hit (docs/IMPACT_PLAN.md section 5), each in a few takes.</summary>
    public enum ImpactSound
    {
        /// <summary>A hollow plastic "tok": a cone, a bollard, a barrel.</summary>
        Plastic,
        /// <summary>A dull wooden knock: a crate, a fence, a pallet.</summary>
        Wood,
        /// <summary>Wood giving way: splintering cracks (the hard layer of wood).</summary>
        WoodCrack,
        /// <summary>A short, dry, dead thud: a wall, a kerb, a rock.</summary>
        Concrete,
        /// <summary>Grit and chips scattering (the hard layer of concrete).</summary>
        Gravel,
        /// <summary>A ringing sheet of metal: a guardrail, a container, a pole.</summary>
        Metal,
        /// <summary>A springy, muffled "dup": a tyre wall, a ball.</summary>
        Rubber,
        /// <summary>A soft, rustling "puf": hay, a bush, a tarp.</summary>
        Soft,
        /// <summary>Glass breaking: a crack and a shower of shards.</summary>
        Glass,
        /// <summary>A football struck (a rubber prop): a punchy leather thump.</summary>
        Ball,
    }

    /// <summary>The scrape loops (CarScrape): what the car's metal is sliding on.</summary>
    public enum ScrapeSound
    {
        /// <summary>Metal: a guardrail, a container, another car.</summary>
        Metal,
        /// <summary>Concrete, stone, the road, wood (duller).</summary>
        Concrete,
        /// <summary>The car on its roof, sliding on the road.</summary>
        Roof,
    }

    public static partial class SoundBank
    {
        /// <summary>Takes of each material sound (different seeds and a little pitch): never the same twice in a row.</summary>
        public const int ImpactVariants = 3;

        static readonly AudioClip[,] impactClips = new AudioClip[Enum.GetValues(typeof(ImpactSound)).Length, ImpactVariants];
        static readonly AudioClip[,] scrapeClips = new AudioClip[Enum.GetValues(typeof(ScrapeSound)).Length, 2];
        static readonly AudioClip[] scrapeTicks = new AudioClip[ImpactVariants];

        /// <summary>Take <paramref name="variant"/> (0..<see cref="ImpactVariants"/>-1) of a material sound.</summary>
        public static AudioClip ImpactClip(ImpactSound sound, int variant)
        {
            variant = Mathf.Clamp(variant, 0, ImpactVariants - 1);
            ref var clip = ref impactClips[(int)sound, variant];
            if (clip) return clip;
            int seed = 9001 + (int)sound * 97 + variant * 13;
            // The takes differ by their seed and by a few percent of pitch.
            float tune = variant switch { 0 => 1f, 1 => 0.93f, _ => 1.08f };
            clip = sound switch
            {
                ImpactSound.Plastic => Build("Impact_Plastic" + variant, 0.22f, PlasticSample(seed, tune)),
                ImpactSound.Wood => Build("Impact_Wood" + variant, 0.3f, WoodSample(seed, tune)),
                ImpactSound.WoodCrack => Build("Impact_WoodCrack" + variant, 0.55f, WoodCrackSample(seed, tune)),
                ImpactSound.Concrete => Build("Impact_Concrete" + variant, 0.35f, ConcreteSample(seed, tune)),
                ImpactSound.Gravel => Build("Impact_Gravel" + variant, 0.6f, GravelSample(seed, tune)),
                ImpactSound.Metal => Build("Impact_Metal" + variant, 1.1f, MetalSample(seed, tune)),
                ImpactSound.Rubber => Build("Impact_Rubber" + variant, 0.32f, RubberSample(seed, tune)),
                ImpactSound.Soft => Build("Impact_Soft" + variant, 0.45f, SoftSample(seed, tune)),
                ImpactSound.Ball => Build("Impact_Ball" + variant, 0.32f, RubberSample(seed, tune)),
                _ => Build("Impact_Glass" + variant, 0.95f, ShatterSample(seed, tune)),
            };
            return clip;
        }

        /// <summary>Metal on metal, slow band (along a guardrail, door to door).</summary>
        public static AudioClip ScrapeMetal => ScrapeClip(ScrapeSound.Metal, false);
        /// <summary>The car's metal grinding along concrete or stone, slow band.</summary>
        public static AudioClip ScrapeGrind => ScrapeClip(ScrapeSound.Concrete, false);
        /// <summary>The roof sliding on the road, slow band.</summary>
        public static AudioClip ScrapeRoof => ScrapeClip(ScrapeSound.Roof, false);

        /// <summary>
        /// A scrape's loop: the <paramref name="fast"/> band (a dense, bright rasp, crossfaded in as the slide speeds
        /// up) or the slow one (sparse, chattering). Built like the real thing: a stick-slip train of tiny knocks, each
        /// ringing the surface's own resonances, over the hiss of the rub.
        /// </summary>
        public static AudioClip ScrapeClip(ScrapeSound sound, bool fast)
        {
            ref var clip = ref scrapeClips[(int)sound, fast ? 1 : 0];
            if (clip) return clip;
            int seed = 5101 + (int)sound * 37 + (fast ? 11 : 0);
            string name = "Scrape_" + sound + (fast ? "_Fast" : "_Slow");
            // A recorded loop at Resources/Sfx/<name> wins (cut seamless); the stick-slip synth is the fallback.
            clip = Recorded(name);
            if (clip) return clip;
            clip = sound switch
            {
                // A steel panel on a steel rail: bright, ringing modes; the fast band adds the squeal.
                ScrapeSound.Metal => BuildLoop(name, 1.7f, StickSlip(seed, fast ? 1500f : 220f,
                    fast ? new[] { 760f, 1730f, 3150f, 5300f } : new[] { 540f, 1260f, 2410f, 3950f },
                    fast ? new[] { 140f, 200f, 300f, 450f } : new[] { 55f, 85f, 130f, 210f },
                    fast ? new[] { 0.5f, 0.45f, 0.35f, 0.2f } : new[] { 0.55f, 0.45f, 0.3f, 0.15f },
                    fast ? 0.32f : 0.14f, fast ? 0.35f : 0.18f, squeal: fast ? 0.09f : 0.04f)),
                // Metal on concrete: duller, the stone damps it; grit crackling in the hiss.
                ScrapeSound.Concrete => BuildLoop(name, 1.7f, StickSlip(seed, fast ? 1000f : 150f,
                    fast ? new[] { 300f, 690f, 1420f, 2900f } : new[] { 190f, 450f, 960f, 2100f },
                    fast ? new[] { 150f, 240f, 380f, 600f } : new[] { 90f, 150f, 260f, 420f },
                    fast ? new[] { 0.55f, 0.45f, 0.3f, 0.15f } : new[] { 0.6f, 0.45f, 0.25f, 0.1f },
                    fast ? 0.45f : 0.3f, fast ? 0.22f : 0.12f, grit: fast ? 0.0035f : 0.0018f)),
                // The roof on the road: heavy and low, the whole shell drumming.
                _ => BuildLoop(name, 1.9f, StickSlip(seed, fast ? 900f : 260f,
                    fast ? new[] { 170f, 420f, 880f, 1800f } : new[] { 130f, 330f, 720f, 1500f },
                    fast ? new[] { 90f, 150f, 240f, 380f } : new[] { 60f, 100f, 170f, 280f },
                    fast ? new[] { 0.6f, 0.45f, 0.3f, 0.15f } : new[] { 0.65f, 0.45f, 0.25f, 0.12f },
                    fast ? 0.4f : 0.25f, fast ? 0.15f : 0.08f, grit: 0.002f)),
            };
            return clip;
        }

        /// <summary>A short metallic tick (a burr catching, a chip flying): the chatter over a scrape, in a few takes.</summary>
        public static AudioClip ScrapeTick(int variant)
        {
            variant = Mathf.Clamp(variant, 0, ImpactVariants - 1);
            ref var clip = ref scrapeTicks[variant];
            if (clip) return clip;
            var random = new System.Random(7301 + variant * 17);
            float f = 900f + (float)random.NextDouble() * 800f, g = f * 1.73f; // a dull tick, not a ping
            return clip = Build("Scrape_Tick" + variant, 0.08f, t =>
                (Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * g * t) * 0.3f + Noise(random) * Mathf.Exp(-t * 400f) * 0.6f)
                * Mathf.Exp(-t * 60f) * Attack(t, 0.0005f));
        }

        // ================= The hit limiter (all hit sounds) =================

        const int MaxImpactsPerFrame = 3;
        const float ImpactMergeDistance = 4f;   // m
        const float ImpactMergeTime = 0.15f;    // s

        // The last few hit events: two at one spot close in time are one sound (only the louder one plays).
        struct RecentImpact { public Vector3 position; public float time, loudness; public int group; }
        static readonly RecentImpact[] RecentImpacts = new RecentImpact[8];
        static int recentImpactNext, impactFrame = -1, impactsThisFrame, impactGroup;

        /// <summary>
        /// Starts a hit's sound at <paramref name="position"/>: its group for <see cref="OneShotPool.Play"/>, or 0 when it
        /// is not to be heard. At most three hit events a frame; a second one within 4 m and 0.15 s of another is merged
        /// with it - the louder of the two (by <paramref name="loudness"/>) is heard, the quieter one stopped or dropped.
        /// </summary>
        public static int BeginImpact(Vector3 position, float loudness)
        {
            if (Time.frameCount != impactFrame)
            {
                impactFrame = Time.frameCount;
                impactsThisFrame = 0;
            }
            if (impactsThisFrame >= MaxImpactsPerFrame) return 0;

            float now = Time.time;
            int merge = -1;
            for (int i = 0; i < RecentImpacts.Length; i++)
            {
                ref var r = ref RecentImpacts[i];
                if (r.group == 0 || now - r.time > ImpactMergeTime) continue;
                if ((r.position - position).sqrMagnitude > ImpactMergeDistance * ImpactMergeDistance) continue;
                merge = i;
                break;
            }
            if (merge >= 0)
            {
                if (loudness <= RecentImpacts[merge].loudness) return 0; // the louder one is already playing
                OneShotPool.StopGroup(RecentImpacts[merge].group);
                RecentImpacts[merge].group = 0;
            }

            impactsThisFrame++;
            if (++impactGroup == 0) impactGroup = 1;
            int slot = merge >= 0 ? merge : recentImpactNext++ % RecentImpacts.Length;
            RecentImpacts[slot] = new RecentImpact { position = position, time = now, loudness = loudness, group = impactGroup };
            return impactGroup;
        }

        // ================= Generators =================

        /// <summary>A loop: the sample run for a little longer, its tail cross-faded into its head so it repeats unheard.</summary>
        static AudioClip BuildLoop(string name, float seconds, Func<float, float> sample)
        {
            int count = Mathf.RoundToInt(seconds * Rate);
            int fade = Rate / 5;
            var raw = new float[count + fade];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(i / (float)Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = raw[i] * w + raw[count + i] * (1f - w);
            }
            // Every loop at the same level (0.8 peak): the scrape's volume is the caller's to set.
            float peak = 0f;
            for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float gain = peak > 1e-4f ? 0.8f / peak : 1f;
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        static float Noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

        /// <summary>Hollow plastic: two mid partials of a thin shell, quickly damped, over a sharp click.</summary>
        static Func<float, float> PlasticSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float f1 = (430f + (float)random.NextDouble() * 60f) * tune, f2 = f1 * 2.63f, f3 = f1 * 4.1f;
            float low = 0f;
            return t =>
            {
                float shell = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 38f)
                              + Mathf.Sin(2f * Mathf.PI * f2 * t) * Mathf.Exp(-t * 55f) * 0.45f
                              + Mathf.Sin(2f * Mathf.PI * f3 * t) * Mathf.Exp(-t * 90f) * 0.2f;
                // A hollow body: a short low "pok" of air under the shell.
                float air = Mathf.Sin(2f * Mathf.PI * (180f * tune) * t) * Mathf.Exp(-t * 30f) * 0.35f;
                low += (Noise(random) - low) * 0.5f;
                float click = low * Mathf.Exp(-t * 350f) * 0.6f;
                return SoftClip((shell * 0.55f + air + click) * 1.1f) * Attack(t, 0.0008f) * Release(t, 0.22f, 0.04f);
            };
        }

        /// <summary>Wood: a low, heavily damped knock with a woody mid partial and a short dry thump of noise.</summary>
        static Func<float, float> WoodSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float f1 = (190f + (float)random.NextDouble() * 30f) * tune, f2 = f1 * 2.4f, f3 = f1 * 5.3f;
            float low = 0f, lower = 0f;
            return t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 26f)
                             + Mathf.Sin(2f * Mathf.PI * f2 * t) * Mathf.Exp(-t * 42f) * 0.5f
                             + Mathf.Sin(2f * Mathf.PI * f3 * t) * Mathf.Exp(-t * 80f) * 0.18f;
                low += (Noise(random) - low) * 0.25f;
                lower += (low - lower) * 0.25f;
                float thump = lower * Mathf.Exp(-t * 60f) * 1.6f;
                return SoftClip((body * 0.6f + thump) * 1.1f) * Attack(t, 0.001f) * Release(t, 0.3f, 0.05f);
            };
        }

        /// <summary>Wood splitting: a quick run of sharp cracks, each a burst of bright noise, thinning out.</summary>
        static Func<float, float> WoodCrackSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float grain = 0f, low = 0f, band = 0f;
            return t =>
            {
                float density = Mathf.Exp(-t * 7f);
                if (random.NextDouble() < 0.0025 * density) grain = (float)(0.6 + random.NextDouble() * 0.6);
                grain *= 0.985f;
                low += (Noise(random) - low) * (0.35f * tune);
                band += (low - band) * 0.05f;
                float crack = (low - band) * grain * 2.4f;
                float knock = Mathf.Sin(2f * Mathf.PI * 140f * tune * t) * Mathf.Exp(-t * 18f) * 0.4f;
                return SoftClip(crack + knock) * Attack(t, 0.001f) * Release(t, 0.55f, 0.1f);
            };
        }

        /// <summary>Concrete: dead and dry - a low thud with almost no ring, and a gritty slap of filtered noise.</summary>
        static Func<float, float> ConcreteSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float low = 0f, band = 0f;
            float f = (85f + (float)random.NextDouble() * 15f) * tune;
            return t =>
            {
                float thud = Mathf.Sin(2f * Mathf.PI * (f - 35f * t) * t) * Mathf.Exp(-t * 22f);
                low += (Noise(random) - low) * 0.3f;
                band += (low - band) * 0.04f;
                float slap = (low - band) * Mathf.Exp(-t * 45f) * 1.4f;
                return SoftClip((thud + slap) * 0.95f) * Attack(t, 0.001f) * Release(t, 0.35f, 0.06f);
            };
        }

        /// <summary>Grit and chips scattering: sparse little ticks falling away.</summary>
        static Func<float, float> GravelSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float grain = 0f, low = 0f;
            float sign = 1f;
            return t =>
            {
                float density = Mathf.Exp(-t * 5f);
                if (random.NextDouble() < 0.0016 * density)
                {
                    grain = (float)(0.3 + random.NextDouble() * 0.7);
                    sign = random.NextDouble() < 0.5 ? -1f : 1f;
                }
                grain *= 0.96f;
                low += (Noise(random) - low) * (0.6f * tune);
                return low * grain * sign * 0.9f * Release(t, 0.6f, 0.1f);
            };
        }

        /// <summary>A struck sheet of steel: bright inharmonic partials ringing on, the high ones going first.</summary>
        static Func<float, float> MetalSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float b = (330f + (float)random.NextDouble() * 50f) * tune;
            float[] ratios = { 1f, 2.27f, 3.71f, 5.73f, 8.04f };
            float[] decays = { 4.5f, 6f, 8.5f, 12f, 18f };
            float[] gains = { 0.35f, 0.3f, 0.22f, 0.14f, 0.08f };
            return t =>
            {
                float ring = 0f;
                for (int i = 0; i < ratios.Length; i++)
                    ring += Mathf.Sin(2f * Mathf.PI * b * ratios[i] * t) * Mathf.Exp(-t * decays[i]) * gains[i];
                // A slow beat between two near partials: the shimmer of a big sheet.
                ring *= 1f + 0.15f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                float strike = Noise(random) * Mathf.Exp(-t * 140f) * 0.5f;
                float thud = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 25f) * 0.35f;
                return SoftClip((ring + strike + thud) * 1.1f) * Attack(t, 0.001f) * Release(t, 1.1f, 0.2f);
            };
        }

        /// <summary>Rubber: a springy "dup" - a low tone that bends down and bounces once, muffled.</summary>
        static Func<float, float> RubberSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float f = (120f + (float)random.NextDouble() * 20f) * tune;
            float low = 0f;
            float phase = 0f;
            return t =>
            {
                float pitch = f * (0.6f + 0.4f * Mathf.Exp(-t * 18f)) * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * 14f * t) * Mathf.Exp(-t * 8f));
                phase += 2f * Mathf.PI * pitch / Rate;
                float tone = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
                low += (Noise(random) - low) * 0.06f;
                float squish = low * Mathf.Exp(-t * 30f) * 1.5f;
                return SoftClip((tone + squish) * 1.05f) * Attack(t, 0.003f) * Release(t, 0.32f, 0.06f);
            };
        }

        /// <summary>Something soft: a muffled "puf" of noise with a slow onset, and a rustle of straw or leaves after it.</summary>
        static Func<float, float> SoftSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            float low = 0f, lower = 0f, hi = 0f, prev = 0f, rustle = 0f;
            return t =>
            {
                float n = Noise(random);
                low += (n - low) * 0.08f;
                lower += (low - lower) * 0.08f;
                float puff = lower * Mathf.Exp(-t * 16f) * 3.2f * Attack(t, 0.012f);
                // The rustle: high-passed noise in little bursts.
                if (random.NextDouble() < 0.004 * Mathf.Exp(-t * 6f)) rustle = (float)(0.3 + random.NextDouble() * 0.5);
                rustle *= 0.992f;
                hi = n - prev;
                prev = n;
                float rustling = hi * rustle * 0.35f * tune;
                return SoftClip(puff + rustling) * Release(t, 0.45f, 0.08f);
            };
        }

        /// <summary>Glass breaking: a sharp crack, then a shower of bright shards pinging and tinkling down.</summary>
        static Func<float, float> ShatterSample(int seed, float tune)
        {
            var random = new System.Random(seed);
            const int Shards = 18;
            var times = new float[Shards];
            var pitches = new float[Shards];
            var gains = new float[Shards];
            for (int i = 0; i < Shards; i++)
            {
                float u = (float)random.NextDouble();
                times[i] = 0.01f + u * u * 0.7f;
                pitches[i] = (2600f + (float)random.NextDouble() * 5200f) * tune;
                gains[i] = 0.08f + (float)random.NextDouble() * 0.14f;
            }
            float prev = 0f;
            return t =>
            {
                float n = Noise(random);
                float crack = (n - prev) * Mathf.Exp(-t * 70f) * 0.9f;
                prev = n;
                float v = 0f;
                for (int i = 0; i < Shards; i++)
                {
                    float age = t - times[i];
                    if (age < 0f) continue;
                    v += Mathf.Sin(2f * Mathf.PI * pitches[i] * age) * Mathf.Exp(-age * 38f) * gains[i];
                }
                return SoftClip(crack + v) * Release(t, 0.95f, 0.15f);
            };
        }

        /// <summary>
        /// Stick-slip friction: random tiny knocks (about <paramref name="density"/> a second, random strength and sign)
        /// ring a bank of resonators (the surface's modes: centre frequencies, bandwidths in Hz, gains), with the rub's
        /// hiss (low-passed noise, <paramref name="hiss"/>) and its high edge (<paramref name="air"/>) under them. A
        /// slow random flutter of the density makes it catch and release; <paramref name="squeal"/> adds a thin
        /// wavering tone (metal on metal), <paramref name="grit"/> sparse crackles (stone).
        /// </summary>
        static Func<float, float> StickSlip(int seed, float density, float[] freqs, float[] bandwidths, float[] gains,
            float hiss, float air, float squeal = 0f, float grit = 0f)
        {
            var random = new System.Random(seed);
            int n = freqs.Length;
            var a1 = new float[n];
            var a2 = new float[n];
            var y1 = new float[n];
            var y2 = new float[n];
            for (int i = 0; i < n; i++)
            {
                float r = Mathf.Exp(-Mathf.PI * bandwidths[i] / Rate);
                a1[i] = 2f * r * Mathf.Cos(2f * Mathf.PI * freqs[i] / Rate);
                a2[i] = -r * r;
            }
            float low = 0f, prevNoise = 0f, flutter = 1f, flutterTarget = 1f, grain = 0f, squealPhase = 0f;
            return t =>
            {
                // The catch-and-release: the knock rate drifts between sticking and slipping.
                if (random.NextDouble() < 25.0 / Rate) flutterTarget = 0.35f + (float)random.NextDouble() * 1.3f;
                flutter += (flutterTarget - flutter) * 0.002f;
                float x = 0f;
                if (random.NextDouble() < density * flutter / Rate)
                    x = (float)(0.3 + random.NextDouble() * 0.7) * (random.NextDouble() < 0.5 ? -1f : 1f);
                float ring = 0f;
                for (int i = 0; i < n; i++)
                {
                    float y = a1[i] * y1[i] + a2[i] * y2[i] + x * (1f - Mathf.Abs(a2[i]));
                    y2[i] = y1[i];
                    y1[i] = y;
                    ring += y * gains[i];
                }
                float noise = Noise(random);
                low += (noise - low) * 0.12f;
                float edge = noise - prevNoise;
                prevNoise = noise;
                float rub = (low * hiss * 1.8f + edge * air * 0.5f) * (0.7f + 0.3f * flutter);
                if (grit > 0f && random.NextDouble() < grit) grain = (float)(0.4 + random.NextDouble() * 0.6);
                grain *= 0.97f;
                float crackle = grain * noise * 0.5f;
                float tone = 0f;
                if (squeal > 0f)
                {
                    float pitch = 2350f + 160f * Mathf.Sin(2f * Mathf.PI * 0.625f * t) + 70f * Mathf.Sin(2f * Mathf.PI * 3.125f * t);
                    squealPhase += 2f * Mathf.PI * pitch / Rate;
                    tone = Mathf.Sin(squealPhase) * squeal * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 1.25f * t)) * flutter;
                }
                return SoftClip(ring * 6f + rub + crackle + tone);
            };
        }
    }
}
