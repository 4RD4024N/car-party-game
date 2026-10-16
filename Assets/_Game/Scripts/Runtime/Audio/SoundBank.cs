using System;
using CarParty.Core;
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

        static AudioClip siren, skid, bump, tap, clank, crunch, glass, explosion, beep, go, horn, ding, whistle;
        static AudioClip launch, gunshot, powerUp, shieldUp, mineDrop, zap, backfire, scare;

        public static AudioClip Skid => skid ? skid : skid = Build("Skid", 1f, NoiseFilter(0.35f, 0.02f, 0.6f));
        public static AudioClip Bump => bump ? bump : bump = Build("Bump", 0.55f, BumpSample());
        public static AudioClip Tap => tap ? tap : tap = Build("Tap", 0.28f, TapSample());
        public static AudioClip Clank => clank ? clank : clank = Build("Clank", 0.6f, ClankSample);
        public static AudioClip Crunch => crunch ? crunch : crunch = Build("Crunch", 0.8f, CrunchSample());
        public static AudioClip Glass => glass ? glass : glass = Build("Glass", 0.7f, GlassSample());

        /// <summary>
        /// The layers of a car hitting a car at <paramref name="impact"/> m/s closing speed, with their volumes: a
        /// rubbery tap for a nudge, a thump with a clank of panels for a proper hit, and on a big one the crunch of
        /// metal folding and a scatter of glass.
        /// </summary>
        public static int ImpactLayers(float impact, (AudioClip clip, float volume)[] layers)
        {
            int n = 0;
            float soft = 1f - Mathf.InverseLerp(4f, 9f, impact);
            float hard = Mathf.InverseLerp(4f, 12f, impact);
            float wreck = Mathf.InverseLerp(12f, 22f, impact);
            // The body of the sound is the low thud; the metal and the glass only colour it.
            if (soft > 0.05f) layers[n++] = (Tap, Mathf.Lerp(0.45f, 0.9f, Mathf.InverseLerp(2f, 6f, impact)) * soft);
            if (hard > 0.05f) layers[n++] = (Bump, Mathf.Lerp(0.6f, 1f, hard));
            if (hard > 0.3f) layers[n++] = (Clank, 0.12f + 0.25f * hard);
            if (wreck > 0.05f) layers[n++] = (Crunch, 0.45f + 0.55f * wreck);
            if (wreck > 0.4f) layers[n++] = (Glass, 0.35f * wreck);
            return n;
        }

        static readonly (AudioClip, float)[] ImpactScratch = new (AudioClip, float)[5];

        /// <summary>A car-on-car hit at a world position, layered by how hard it was.</summary>
        public static void PlayImpact(Vector3 position, float impact)
        {
            int n = ImpactLayers(impact, ImpactScratch);
            for (int i = 0; i < n; i++) PlayAt(ImpactScratch[i].Item1, position, ImpactScratch[i].Item2);
        }
        public static AudioClip Explosion => explosion ? explosion : explosion = Build("Explosion", 1.6f, ExplosionSample);
        public static AudioClip Beep => beep ? beep : beep = Build("Beep", 0.18f, t => Tone(t, 660f, 0.18f));
        public static AudioClip Go => go ? go : go = Build("Go", 0.5f, t => Tone(t, 990f, 0.5f));
        public static AudioClip Horn => horn ? horn : horn = Build("Horn", 1.1f, HornSample);
        public static AudioClip Siren => siren ? siren : siren = Build("Siren", 1f, SirenSample);
        public static AudioClip Ding => ding ? ding : ding = Build("Ding", 0.5f, DingSample);
        public static AudioClip Whistle => whistle ? whistle : whistle = Build("Whistle", 0.6f, WhistleSample);
        public static AudioClip Launch => launch ? launch : launch = Build("Launch", 0.7f, LaunchSample());
        public static AudioClip Gunshot => gunshot ? gunshot : gunshot = Build("Gunshot", 0.09f, GunshotSample());
        public static AudioClip PowerUp => powerUp ? powerUp : powerUp = Build("PowerUp", 0.4f, PowerUpSample);
        public static AudioClip ShieldUp => shieldUp ? shieldUp : shieldUp = Build("ShieldUp", 0.7f, ShieldUpSample);
        public static AudioClip MineDrop => mineDrop ? mineDrop : mineDrop = Build("MineDrop", 0.35f, MineDropSample);
        public static AudioClip Zap => zap ? zap : zap = Build("Zap", 0.6f, ZapSample());
        /// <summary>An exhaust held shut too long: "PATTT" - a hard pop, two more crackling after it.</summary>
        public static AudioClip Backfire => backfire ? backfire : backfire = Build("Backfire", 0.9f, BackfireSample());
        /// <summary>Caught by a hunter: a rising, beating shriek over a low thump.</summary>
        public static AudioClip Scare => scare ? scare : scare = Build("Scare", 1.4f, ScareSample);

        /// <summary>2D one-shot (UI / announcer style sounds).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            var source = Shared2D;
            if (source && clip) source.PlayOneShot(clip, volume * GameSettings.EffectsVolume);
        }

        /// <summary>3D one-shot at a world position.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (!clip) return;
            var go = new GameObject("OneShot_" + clip.name);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            Configure3D(source);
            source.clip = clip;
            source.volume = volume * GameSettings.EffectsVolume;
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
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset; // kept across scene loads (only the statics hold it)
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

        /// <summary>
        /// A solid hit: a deep thud falling from ~75 to ~40 Hz with a sub under it, and the smack of the panels as dull,
        /// low-passed noise - heavy rather than bright.
        /// </summary>
        static Func<float, float> BumpSample()
        {
            float low = 0f, lower = 0f;
            return t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * (75f - 70f * t) * t) * Mathf.Exp(-t * 9f);
                float sub = Mathf.Sin(2f * Mathf.PI * 44f * t) * Mathf.Exp(-t * 6f) * 0.55f;
                float n = Noise();
                low += (n - low) * 0.09f;        // ~650 Hz
                lower += (low - lower) * 0.09f;  // twice: a soft, muffled smack
                float smack = lower * Mathf.Exp(-t * 28f) * 2.2f;
                return SoftClip((body + sub + smack) * 0.95f) * Attack(t, 0.0015f) * Release(t, 0.55f, 0.08f);
            };
        }

        /// <summary>A light knock: a short, low, rubbery bump (bumper on bumper).</summary>
        /// <summary>A light knock, bumper on bumper: a short low knock and a muffled scuff.</summary>
        static Func<float, float> TapSample()
        {
            float low = 0f;
            return t =>
            {
                float knock = Mathf.Sin(2f * Mathf.PI * (105f - 70f * t) * t) * Mathf.Exp(-t * 20f);
                float sub = Mathf.Sin(2f * Mathf.PI * 58f * t) * Mathf.Exp(-t * 16f) * 0.4f;
                low += (Noise() - low) * 0.12f;
                float scuff = low * Mathf.Exp(-t * 45f) * 1.2f;
                return SoftClip((knock + sub + scuff) * 0.85f) * Attack(t, 0.002f) * Release(t, 0.28f, 0.05f);
            };
        }

        /// <summary>Body panels ringing after a hit: inharmonic partials (a struck sheet), the high ones dying first.</summary>
        static float ClankSample(float t)
        {
            // Big, thick panels: low partials, the upper ones quiet and quickly gone.
            float ring = Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Exp(-t * 10f) * 0.4f
                         + Mathf.Sin(2f * Mathf.PI * 563f * t) * Mathf.Exp(-t * 16f) * 0.22f
                         + Mathf.Sin(2f * Mathf.PI * 934f * t) * Mathf.Exp(-t * 26f) * 0.1f
                         + Mathf.Sin(2f * Mathf.PI * 1451f * t) * Mathf.Exp(-t * 40f) * 0.05f;
            float strike = Noise() * Mathf.Exp(-t * 120f) * 0.2f;
            return (ring + strike) * 0.8f * Attack(t, 0.002f);
        }

        /// <summary>Metal folding: a dense burst of crackles thinning out, through a mid-range band, over a dull thud.</summary>
        static Func<float, float> CrunchSample()
        {
            float low = 0f, band = 0f, grain = 0f;
            var random = new System.Random(4242);
            return t =>
            {
                float density = Mathf.Exp(-t * 6f);
                if (random.NextDouble() < 0.004 * density * 4f) grain = (float)(0.5 + random.NextDouble());
                grain *= 0.993f;
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                // A crude band-pass (two one-poles): the grit kept low, about 200 Hz - 1 kHz.
                low += (n - low) * 0.14f;
                band += (low - band) * 0.03f;
                float grit = (low - band) * grain * 2.2f;
                float thud = Mathf.Sin(2f * Mathf.PI * (60f - 30f * t) * t) * Mathf.Exp(-t * 5f) * 0.9f;
                return SoftClip(grit + thud) * Attack(t, 0.003f) * Release(t, 0.8f, 0.15f);
            };
        }

        /// <summary>Glass scattering: a handful of bright pings at random moments, each a short high ring.</summary>
        static Func<float, float> GlassSample()
        {
            var random = new System.Random(777);
            var times = new float[9];
            var pitches = new float[9];
            for (int i = 0; i < times.Length; i++)
            {
                times[i] = 0.02f + (float)random.NextDouble() * (float)random.NextDouble() * 0.5f;
                pitches[i] = 3200f + (float)random.NextDouble() * 3800f;
            }
            return t =>
            {
                float v = 0f;
                for (int i = 0; i < times.Length; i++)
                {
                    float age = t - times[i];
                    if (age < 0f) continue;
                    v += Mathf.Sin(2f * Mathf.PI * pitches[i] * age) * Mathf.Exp(-age * 45f) * 0.22f;
                }
                return v * Release(t, 0.7f, 0.1f);
            };
        }

        // ---------- Combat race ----------

        /// <summary>A rocket leaving: a burst of thrust whooshing up and away.</summary>
        static Func<float, float> LaunchSample()
        {
            float low = 0f, band = 0f;
            var random = new System.Random(31);
            return t =>
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                float open = Mathf.Lerp(0.08f, 0.4f, Mathf.Clamp01(t * 3f));
                low += (n - low) * open;
                band += (low - band) * 0.02f;
                float roar = (low - band) * 1.6f;
                float thump = Mathf.Sin(2f * Mathf.PI * (110f - 90f * t) * t) * Mathf.Exp(-t * 18f) * 0.6f;
                return (roar * Mathf.Exp(-t * 3.5f) + thump) * Attack(t, 0.004f) * Release(t, 0.7f, 0.15f);
            };
        }

        /// <summary>One round of the gun: a sharp crack and a short knock.</summary>
        static Func<float, float> GunshotSample()
        {
            var random = new System.Random(57);
            return t =>
            {
                float crack = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
                float knock = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * 60f) * 0.5f;
                return (crack + knock) * 0.8f * Attack(t, 0.001f);
            };
        }

        /// <summary>Picking a power-up: three quick rising notes.</summary>
        static float PowerUpSample(float t)
        {
            int step = Mathf.Min(2, (int)(t / 0.1f));
            float f = step == 0 ? 660f : step == 1 ? 880f : 1320f;
            float local = t - step * 0.1f;
            return Mathf.Sin(2f * Mathf.PI * f * t) * 0.3f * Mathf.Exp(-local * 9f) * Attack(local, 0.005f) * Release(t, 0.4f, 0.05f);
        }

        /// <summary>The shield going up: a shimmering sweep.</summary>
        static float ShieldUpSample(float t)
        {
            float f = 300f + 900f * t;
            float shimmer = 1f + 0.4f * Mathf.Sin(2f * Mathf.PI * 22f * t);
            float v = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t)) * shimmer;
            return v * 0.2f * Attack(t, 0.02f) * Release(t, 0.7f, 0.3f);
        }

        /// <summary>An EMP: a crackling electric buzz sliding down, the hum of a shorted circuit.</summary>
        static Func<float, float> ZapSample()
        {
            var random = new System.Random(91);
            float crackle = 0f;
            return t =>
            {
                if (random.NextDouble() < 0.02) crackle = (float)(random.NextDouble() * 2.0 - 1.0);
                crackle *= 0.97f;
                float hum = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (180f - 120f * t) * t)) * 0.25f; // square buzz
                float whine = Mathf.Sin(2f * Mathf.PI * (2400f - 2600f * t) * t) * 0.12f;
                return (hum + whine + crackle * 0.6f) * Attack(t, 0.004f) * Release(t, 0.6f, 0.25f);
            };
        }

        /// <summary>A mine set down: a metal clunk, then its arming beep.</summary>
        static float MineDropSample(float t)
        {
            float clunk = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 40f) * 0.7f;
            float beep = t > 0.2f ? Mathf.Sin(2f * Mathf.PI * 1500f * t) * 0.25f * Release(t, 0.35f, 0.03f) : 0f;
            return clunk + beep;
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

        /// <summary>
        /// Three pops (a big one, two smaller ones 0.12 and 0.27 s on), each a burst of noise through a closing filter
        /// with a low thud in it: the bang of fuel lighting in the pipe.
        /// </summary>
        static Func<float, float> BackfireSample()
        {
            float low = 0f;
            (float at, float level)[] pops = { (0f, 1f), (0.12f, 0.55f), (0.27f, 0.35f) };
            return t =>
            {
                float v = 0f;
                foreach (var (at, level) in pops)
                {
                    float u = t - at;
                    if (u < 0f) continue;
                    float thud = Mathf.Sin(2f * Mathf.PI * (90f - 50f * u) * u) * Mathf.Exp(-u * 30f);
                    v += (thud * 0.9f + Noise() * Mathf.Exp(-u * 55f) * 1.6f) * level;
                }
                low += (v - low) * 0.35f;
                return SoftClip(low * 1.4f) * Attack(t, 0.001f) * Release(t, 0.9f, 0.1f);
            };
        }

        /// <summary>Two out-of-tune saws gliding up a fifth, beating against each other, over a heartbeat thump.</summary>
        static float ScareSample(float t)
        {
            float glide = Mathf.Lerp(380f, 1150f, Mathf.Clamp01(t / 1.1f));
            float a = Mathf.Repeat(glide * t, 1f) * 2f - 1f;
            float b = Mathf.Repeat(glide * 1.06f * t, 1f) * 2f - 1f;
            float shriek = (a + b) * 0.28f * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 13f * t));
            float thump = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 7f) * 0.9f;
            return SoftClip(shriek + thump) * Attack(t, 0.01f) * Release(t, 1.4f, 0.35f);
        }

        /// <summary>Rounds off peaks instead of clipping them (a hit stacks its layers).</summary>
        static float SoftClip(float x) => x / Mathf.Sqrt(1f + x * x); // never past 1, nearly straight below 0.5

        static float Attack(float t, float time) => Mathf.Clamp01(t / time);
        static float Release(float t, float length, float time) => Mathf.Clamp01((length - t) / time);
    }
}
