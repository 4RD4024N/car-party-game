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
    }

    public static partial class SoundBank
    {
        /// <summary>Takes of each material sound (different seeds and a little pitch): never the same twice in a row.</summary>
        public const int ImpactVariants = 3;

        static readonly AudioClip[,] impactClips = new AudioClip[Enum.GetValues(typeof(ImpactSound)).Length, ImpactVariants];
        static AudioClip scrapeGrind, scrapeMetal, scrapeRoof;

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
                _ => Build("Impact_Glass" + variant, 0.95f, ShatterSample(seed, tune)),
            };
            return clip;
        }

        /// <summary>Metal grinding over concrete or the road: a gritty, rasping loop (a car's side along a wall).</summary>
        public static AudioClip ScrapeGrind => scrapeGrind ? scrapeGrind : scrapeGrind = BuildLoop("Scrape_Grind", 1.6f, GrindSample(5101));
        /// <summary>Metal on metal: a hard rasp with a thin squeal over it (along a guardrail, door to door).</summary>
        public static AudioClip ScrapeMetal => scrapeMetal ? scrapeMetal : scrapeMetal = BuildLoop("Scrape_Metal", 1.6f, MetalScrapeSample(5203));
        /// <summary>The roof sliding on the ground: a lower, heavier grind.</summary>
        public static AudioClip ScrapeRoof => scrapeRoof ? scrapeRoof : scrapeRoof = BuildLoop("Scrape_Roof", 1.8f, GrindSample(5307, 0.6f));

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
                data[i] = Mathf.Clamp(raw[i] * w + raw[count + i] * (1f - w), -1f, 1f);
            }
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

        /// <summary>A grind: band-limited rasp, roughened by a fast random flutter, with grit crackling in it.</summary>
        static Func<float, float> GrindSample(int seed, float darkness = 1f)
        {
            var random = new System.Random(seed);
            float low = 0f, band = 0f, flutter = 1f, grain = 0f;
            return t =>
            {
                float n = Noise(random);
                low += (n - low) * (0.22f * darkness);
                band += (low - band) * 0.02f;
                if (random.NextDouble() < 0.02) flutter = 0.6f + (float)random.NextDouble() * 0.8f;
                if (random.NextDouble() < 0.003) grain = 1f;
                grain *= 0.97f;
                float rasp = (low - band) * flutter * 2.2f;
                return SoftClip(rasp + n * grain * 0.25f) * 0.8f;
            };
        }

        /// <summary>Metal on metal: the grind, brighter, with a thin wavering squeal over it.</summary>
        static Func<float, float> MetalScrapeSample(int seed)
        {
            var grind = GrindSample(seed, 1.6f);
            float phase = 0f;
            return t =>
            {
                float pitch = 1850f + 140f * Mathf.Sin(2f * Mathf.PI * 0.625f * t) + 60f * Mathf.Sin(2f * Mathf.PI * 3.125f * t);
                phase += 2f * Mathf.PI * pitch / Rate;
                float squeal = Mathf.Sin(phase) * (0.12f + 0.06f * Mathf.Sin(2f * Mathf.PI * 1.25f * t));
                return SoftClip(grind(t) * 0.9f + squeal);
            };
        }
    }
}
