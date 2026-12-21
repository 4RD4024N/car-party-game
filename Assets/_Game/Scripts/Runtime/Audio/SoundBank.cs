using System;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Game sounds: recorded samples from Resources/Sfx (CC0, see CREDITS.txt) where present, else synthesised once on first use</summary>
    public static partial class SoundBank
    {
        const int Rate = 44100;

        static AudioClip siren, skid, glass, beep, go, ding;
        static AudioClip launch, gunshot, shieldUp, mineDrop, zap, backfire, scare, bombTick, alarm, gust, fanfare, cardIn;
        static AudioClip uiSwoosh, uiReady;

        // Kenney Interface Sounds, CC0
        public static AudioClip UiHover => Take("UiHover", 0.96f, 1.04f, 3, i => Synth("UiHover", 0.05f, UiHoverSample(i)));

        public static AudioClip UiClick => Take("UiClick", 0.96f, 1.04f, 3, i => Synth("UiClick", 0.14f, UiClickSample(i)));

        public static AudioClip UiSwoosh => uiSwoosh ? uiSwoosh : uiSwoosh = Build("UiSwoosh", 0.26f, UiSwooshSample());

        public static AudioClip UiTick => Take("UiTick", 0.96f, 1.04f, 3, i => Synth("UiTick", 0.03f, UiTickSample(i)));

        public static AudioClip UiBoostReady => Take("UiBoostReady", 0.97f, 1.03f, 2, i => Synth("UiBoostReady", 0.3f, UiBoostReadySample(i)));

        public static AudioClip UiReady => uiReady ? uiReady : uiReady = Build("UiReady", 0.5f, UiReadySample);

        static Func<float, float> UiHoverSample(int take)
        {
            var random = new System.Random(2400 + take);
            float f = 1500f + take * 230f, low = 0f, band = 0f;
            return t =>
            {
                low += (Noise(random) - low) * 0.35f;
                band += (low - band) * 0.12f;
                float tick = (low - band) * Mathf.Exp(-t * 160f) * 1.4f;
                float ring = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 120f) * 0.25f;
                return (tick + ring) * 0.45f * Attack(t, 0.001f);
            };
        }

        static Func<float, float> UiClickSample(int take)
        {
            var random = new System.Random(3800 + take);
            float start = 900f + take * 120f, low = 0f;
            return t =>
            {
                float pitch = 300f + start * Mathf.Exp(-t * 50f);
                float pop = Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 34f);
                low += (Noise(random) - low) * 0.5f;
                float snap = low * Mathf.Exp(-t * 500f) * 0.6f;
                return SoftClip((pop * 0.8f + snap) * 0.9f) * 0.7f * Attack(t, 0.0008f) * Release(t, 0.14f, 0.03f);
            };
        }

        /// <summary>Going back a step: the click's pop twice, the second lower, so it reads as "down" without a jingle</summary>
        public static AudioClip UiBack => Take("UiBack", 0.97f, 1.03f, 2, i => Synth("UiBack", 0.2f, UiBackSample(i)));

        static Func<float, float> UiBackSample(int take)
        {
            var random = new System.Random(4700 + take);
            float first = 760f + take * 60f, second = first * 0.7f, low = 0f;
            const float Gap = 0.065f;
            float Pop(float t, float hz)
            {
                if (t < 0f) return 0f;
                float pitch = hz * (0.75f + 0.25f * Mathf.Exp(-t * 60f));
                return Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 40f) * Attack(t, 0.0008f);
            }
            return t =>
            {
                low += (Noise(random) - low) * 0.45f;
                float snap = low * (Mathf.Exp(-t * 500f) + 0.7f * (t >= Gap ? Mathf.Exp(-(t - Gap) * 500f) : 0f)) * 0.5f;
                float pops = Pop(t, first) * 0.75f + Pop(t - Gap, second) * 0.65f;
                return SoftClip((pops + snap) * 0.9f) * 0.65f * Release(t, 0.2f, 0.03f);
            };
        }

        /// <summary>A starter turning the engine over until it catches (~0.6 s): solenoid clack, then a whirring motor
        /// that labours on every compression stroke. Resources/Sfx/EngineStarter_N wins.</summary>
        public static AudioClip EngineStarter => Take("EngineStarter", 0.94f, 1.06f, 2, i => Synth("EngineStarter", 0.7f, StarterSample(i)));

        static Func<float, float> StarterSample(int take)
        {
            var random = new System.Random(5100 + take);
            float strokes = 6.5f + take * 0.8f, phase = 0f, low = 0f, band = 0f, grind = 0f;
            return t =>
            {
                // labours on each compression: pitch and level sag, then the crank swings through
                float stroke = Mathf.Repeat(t * strokes, 1f);
                float labour = Mathf.Pow(Mathf.Sin(stroke * Mathf.PI), 3f);
                float spinUp = 1f - Mathf.Exp(-t / 0.06f);
                float hz = (115f + 45f * spinUp) * (1f - 0.18f * labour);
                phase += hz / Rate;
                if (phase >= 1f) phase -= 1f;
                // a gear-cut buzz, not a sine: saw softened through a one-pole
                float saw = 2f * phase - 1f;
                low += (saw - low) * 0.18f;
                band += (Noise(random) - band) * 0.12f;
                grind += (band - grind) * 0.05f;
                float motor = (low * 0.8f + (band - grind) * 0.5f) * (0.55f + 0.45f * (1f - labour)) * spinUp;
                // the solenoid at the turn of the key
                float clack = Noise(random) * Mathf.Exp(-t * 400f) * 0.9f + Mathf.Sin(2f * Mathf.PI * 2100f * t) * Mathf.Exp(-t * 180f) * 0.25f;
                return SoftClip((motor * 0.9f + clack) * 1.2f) * 0.75f * Attack(t, 0.001f) * Release(t, 0.7f, 0.12f);
            };
        }

        static Func<float, float> UiSwooshSample()
        {
            float low = 0f, band = 0f;
            return t =>
            {
                float k = t / 0.26f;
                float open = Mathf.Lerp(0.03f, 0.35f, k);
                low += (Noise() - low) * open;
                band += (low - band) * open * 0.25f;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k));
                return (low - band) * swell * swell * 0.9f;
            };
        }

        static Func<float, float> UiTickSample(int take)
        {
            var random = new System.Random(3200 + take);
            float low = 0f;
            return t =>
            {
                float n = Noise(random);
                low += (n - low) * (0.3f + take * 0.08f);
                return (n - low) * Mathf.Exp(-t * 300f) * 0.45f * Attack(t, 0.0005f);
            };
        }

        static Func<float, float> UiBoostReadySample(int take)
        {
            var random = new System.Random(6800 + take);
            float low = 0f, f = 1320f * (take == 0 ? 1f : 1.06f);
            return t =>
            {
                float k = Mathf.Clamp01(t / 0.12f);
                low += (Noise(random) - low) * Mathf.Lerp(0.05f, 0.5f, k);
                float rise = low * k * Mathf.Clamp01((0.14f - t) / 0.03f) * 0.35f;
                float u = t - 0.11f;
                float ping = u < 0f ? 0f : (Mathf.Sin(2f * Mathf.PI * f * u) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2.76f * u) * Mathf.Exp(-u * 30f) * 0.2f
                                           + Mathf.Sin(2f * Mathf.PI * f * 1.5f * u) * 0.15f) * Mathf.Exp(-u * 14f) * Attack(u, 0.002f);
                return SoftClip(rise + ping * 0.6f) * Release(t, 0.3f, 0.04f);
            };
        }

        static float UiReadySample(float t)
        {
            float v = 0f;
            foreach (float f in new[] { 523f, 659f, 784f })
                v += Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t);
            return v * 0.16f * Attack(t, 0.005f) * Mathf.Exp(-t * 6f);
        }

        public static AudioClip Skid => skid ? skid : skid = Build("Skid", 1f, NoiseFilter(0.35f, 0.02f, 0.6f));
        // recorded takes: dull metal collisions by Black Lodge Games and qubodup's crash (CC0)
        public static AudioClip Tap => Take("Tap", 0.88f, 1.1f, 3, i => Synth("Tap", 0.28f, TapSample()));
        public static AudioClip Bump => Take("Bump", 0.88f, 1.08f, 3, i => Synth("Bump", 0.55f, BumpSample()));
        public static AudioClip Clank => Take("Clank", 0.9f, 1.08f, 3, i => Synth("Clank", 0.6f, ClankSample(i)));
        public static AudioClip Crunch => Take("Crunch", 0.86f, 1.05f, 3, i => Synth("Crunch", 0.8f, CrunchSample(4242 + i * 31)));
        public static AudioClip Thud => Take("Thud", 0.85f, 1.1f, 3, i => Synth("Thud", 0.55f, BumpSample()));
        public static AudioClip Glass => Take("Glass", 0.95f, 1.05f, 1, i => glass ? glass : glass = Build("Glass", 0.7f, GlassSample()));

        /// <summary>Layers and volumes for a car hit at impact m/s: tap, thump and clank, crunch on a big one</summary>
        public static int ImpactLayers(float impact, (AudioClip clip, float volume)[] layers)
        {
            int n = 0;
            float soft = 1f - Mathf.InverseLerp(4f, 9f, impact);
            float hard = Mathf.InverseLerp(4f, 12f, impact);
            float wreck = Mathf.InverseLerp(12f, 22f, impact);
            if (soft > 0.05f) layers[n++] = (Tap, Mathf.Lerp(0.45f, 0.9f, Mathf.InverseLerp(2f, 6f, impact)) * soft);
            if (hard > 0.05f) layers[n++] = (Bump, Mathf.Lerp(0.6f, 1f, hard));
            // recorded metal is the hit, the synthesised thud adds weight
            if (hard > 0.05f && IsRecorded(layers[n - 1].clip)) layers[n++] = (Thud, Mathf.Lerp(0.3f, 0.6f, hard));
            if (hard > 0.3f) layers[n++] = (Clank, 0.12f + 0.25f * hard);
            if (wreck > 0.05f) layers[n++] = (Crunch, 0.45f + 0.55f * wreck);
            // no glass: a breaking lamp says it (CarLights)
            return n;
        }

        static readonly (AudioClip, float)[] ImpactScratch = new (AudioClip, float)[5];

        /// <summary>Car-on-car hit layered by force, through the hit limiter (BeginImpact)</summary>
        public static void PlayImpact(Vector3 position, float impact)
        {
            int group = BeginImpact(position, impact);
            if (group == 0) return;
            int n = ImpactLayers(impact, ImpactScratch);
            for (int i = 0; i < n; i++)
                OneShotPool.Play(ImpactScratch[i].Item1, position, ImpactScratch[i].Item2,
                    PitchOf(ImpactScratch[i].Item1), true, group);
        }

        // Kenney Sci-fi Sounds, CC0
        public static AudioClip Explosion => Take("Explosion", 0.84f, 1.1f, 3, i => Synth("Explosion", 1.9f, ExplosionSample(4242 + i * 101)));
        public static AudioClip Firework => Take("Firework", 0.9f, 1.1f, 3, i => Synth("Firework", 1.6f, FireworkSample(808 + i * 17)));
        public static AudioClip Splat => Take("Splat", 0.92f, 1.08f, 1, i => splat ? splat : splat = Build("Splat", 0.9f, SplatSample()));
        public static AudioClip Thunder => Take("Thunder", 0.95f, 1.05f, 1, i => thunder ? thunder : thunder = Build("Thunder", 2.2f, ThunderSample()));
        static AudioClip splat, thunder;
        public static AudioClip Beep => beep ? beep : beep = Build("Beep", 0.18f, BeepSample);
        public static AudioClip BombTick => Take("BombTick", 0.98f, 1.02f, 1, i => bombTick ? bombTick : bombTick = Build("BombTick", 0.11f, BombTickSample));
        public static AudioClip BombBlast => Take("BombBlast", 0.86f, 1.06f, 2, i => Synth("BombBlast", 3.4f, BombBlastSample(2718 + i * 7)));

        /// <summary>3D one-shot with real-sound fall-off, full out to near m; PlayAt's is short and straight</summary>
        public static void PlayBig(AudioClip clip, Vector3 position, float volume, float near, float far)
        {
            OneShotPool.PlayFar(clip, position, volume, PitchOf(clip, 0.88f, 1.08f), near, far);
        }

        public static AudioClip Fanfare => fanfare ? fanfare : fanfare = Build("Fanfare", 2.4f, FanfareSample());

        public static AudioClip CardIn => cardIn ? cardIn : cardIn = Build("CardIn", 0.9f, CardInSample());

        public static AudioClip Alarm => alarm ? alarm : alarm = Build("Alarm", 1.5f, AlarmSample);
        public static AudioClip Gust => Take("Gust", 0.94f, 1.06f, 1, i => gust ? gust : gust = Build("Gust", 5.5f, GustSample()));
        public static AudioClip Go => go ? go : go = Build("Go", 0.9f, GoSample());
        /// <summary>Short honk; a player's car holds its own horn as a loop (HornLoop)</summary>
        public static AudioClip Horn => Take("HornHonk", 0.96f, 1.04f, 3, i => Honk(i, i == 0 ? 0.42f : i == 1 ? 0.55f : 0.75f));
        public static AudioClip Siren => siren ? siren : siren = Build("Siren", 1f, SirenSample);
        public static AudioClip Ding => ding ? ding : ding = Build("Ding", 0.5f, DingSample);
        public static AudioClip Whistle => Take("Whistle", 0.97f, 1.03f, 3, i => Synth("Whistle", 0.75f, WhistleSample(i)));
        public static AudioClip Launch => Take("RocketLaunch", 0.95f, 1.05f, 1, i => launch ? launch : launch = Build("Launch", 0.7f, LaunchSample()));
        public static AudioClip Gunshot => Take("GunShot", 0.94f, 1.06f, 1, i => gunshot ? gunshot : gunshot = Build("Gunshot", 0.09f, GunshotSample()));
        // Kenney Digital Audio, CC0
        public static AudioClip PowerUp => Take("PowerUp", 0.95f, 1.05f, 3, i => Synth("PowerUp", 0.4f, PowerUpSample(i)));
        public static AudioClip ShieldUp => Take("ShieldOn", 0.98f, 1.02f, 1, i => shieldUp ? shieldUp : shieldUp = Build("ShieldUp", 0.7f, ShieldUpSample));
        public static AudioClip MineDrop => Take("MineDrop", 0.94f, 1.06f, 1, i => mineDrop ? mineDrop : mineDrop = Build("MineDrop", 0.35f, MineDropSample));
        public static AudioClip Zap => Take("Zap", 0.95f, 1.05f, 1, i => zap ? zap : zap = Build("Zap", 0.6f, ZapSample()));
        public static AudioClip Backfire => Take("Backfire", 0.94f, 1.06f, 1, i => backfire ? backfire : backfire = Build("Backfire", 0.9f, BackfireSample()));
        public static AudioClip Scare => scare ? scare : scare = Build("Scare", 1.4f, ScareSample);

        /// <summary>2D one-shot at the sound's own pitch spread</summary>
        public static void Play2D(AudioClip clip, float volume = 1f) => Play2D(clip, volume, PitchOf(clip, 1f, 1f));

        public static void Play2D(AudioClip clip, float volume, float pitch)
        {
            var source = Next2D();
            if (!source || !clip) return;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * GameSettings.EffectsVolume);
        }

        /// <summary>A menu sound (2D), by the interface slider (<see cref="GameSettings.UiVolume"/>) rather than the effects one.</summary>
        public static void PlayUi(AudioClip clip, float volume = 1f)
        {
            var source = Next2D();
            if (!source || !clip) return;
            source.pitch = PitchOf(clip, 1f, 1f);
            source.PlayOneShot(clip, volume * GameSettings.UiVolume);
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            OneShotPool.Play(clip, position, volume, PitchOf(clip));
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

        // sources taken in turn so each one-shot keeps its own pitch
        static readonly AudioSource[] shared2D = new AudioSource[8];
        static int next2D;

        static AudioSource Next2D()
        {
            next2D = (next2D + 1) % shared2D.Length;
            if (shared2D[next2D]) return shared2D[next2D];
            GameObject host = null;
            foreach (var other in shared2D)
                if (other) { host = other.gameObject; break; }
            if (!host)
            {
                host = new GameObject("SoundBank2D");
                UnityEngine.Object.DontDestroyOnLoad(host);
            }
            var source = host.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            return shared2D[next2D] = source;
        }

        static AudioClip Build(string name, float seconds, Func<float, float> sample)
        {
            var recorded = Recorded(name);
            if (recorded) return recorded;
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        /// <summary>Recorded clip from Resources/Sfx or null; name_1, name_2... belong to sound sets (Variants)</summary>
        public static AudioClip Recorded(string name) => Resources.Load<AudioClip>("Sfx/" + name);

        static readonly System.Random Random = new(1234);
        static float Noise() => (float)(Random.NextDouble() * 2.0 - 1.0);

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

        static Func<float, float> BumpSample()
        {
            float low = 0f, lower = 0f;
            return t =>
            {
                float body = Mathf.Sin(2f * Mathf.PI * (75f - 70f * t) * t) * Mathf.Exp(-t * 9f);
                float sub = Mathf.Sin(2f * Mathf.PI * 44f * t) * Mathf.Exp(-t * 6f) * 0.55f;
                float n = Noise();
                low += (n - low) * 0.09f;
                lower += (low - lower) * 0.09f;
                float smack = lower * Mathf.Exp(-t * 28f) * 2.2f;
                return SoftClip((body + sub + smack) * 0.95f) * Attack(t, 0.0015f) * Release(t, 0.55f, 0.08f);
            };
        }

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

        static Func<float, float> ClankSample(int take)
        {
            float k = take == 0 ? 1f : take == 1 ? 0.91f : 1.09f;
            return t =>
            {
                float ring = Mathf.Sin(2f * Mathf.PI * 210f * k * t) * Mathf.Exp(-t * 10f) * 0.4f
                             + Mathf.Sin(2f * Mathf.PI * 563f * k * t) * Mathf.Exp(-t * 16f) * 0.22f
                             + Mathf.Sin(2f * Mathf.PI * 934f * k * t) * Mathf.Exp(-t * 26f) * 0.1f
                             + Mathf.Sin(2f * Mathf.PI * 1451f * k * t) * Mathf.Exp(-t * 40f) * 0.05f;
                float strike = Noise() * Mathf.Exp(-t * 120f) * 0.2f;
                return (ring + strike) * 0.8f * Attack(t, 0.002f);
            };
        }

        static Func<float, float> CrunchSample(int seed)
        {
            float low = 0f, band = 0f, grain = 0f;
            var random = new System.Random(seed);
            return t =>
            {
                float density = Mathf.Exp(-t * 6f);
                if (random.NextDouble() < 0.004 * density * 4f) grain = (float)(0.5 + random.NextDouble());
                grain *= 0.993f;
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                // crude band-pass, ~200 Hz to 1 kHz
                low += (n - low) * 0.14f;
                band += (low - band) * 0.03f;
                float grit = (low - band) * grain * 2.2f;
                float thud = Mathf.Sin(2f * Mathf.PI * (60f - 30f * t) * t) * Mathf.Exp(-t * 5f) * 0.9f;
                return SoftClip(grit + thud) * Attack(t, 0.003f) * Release(t, 0.8f, 0.15f);
            };
        }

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

        static Func<float, float> PowerUpSample(int take)
        {
            var random = new System.Random(5500 + take);
            float phase = 0f, low = 0f;
            float from = 500f + take * 60f, to = 1700f + take * 150f;
            return t =>
            {
                float k = Mathf.Clamp01(t / 0.3f);
                float f = Mathf.Lerp(from, to, Mathf.Sqrt(k));
                phase += 2f * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase + 1.2f * Mathf.Sin(phase * 2.01f) * (1f - k));
                low += (Noise(random) - low) * 0.6f;
                float sparkle = (Noise(random) - low) * 0.15f * k;
                return SoftClip((tone * 0.4f + sparkle) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 18f * t))) * Attack(t, 0.006f) * Release(t, 0.4f, 0.1f);
            };
        }

        static float ShieldUpSample(float t)
        {
            float f = 300f + 900f * t;
            float shimmer = 1f + 0.4f * Mathf.Sin(2f * Mathf.PI * 22f * t);
            float v = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t)) * shimmer;
            return v * 0.2f * Attack(t, 0.02f) * Release(t, 0.7f, 0.3f);
        }

        static Func<float, float> ZapSample()
        {
            var random = new System.Random(91);
            float crackle = 0f;
            return t =>
            {
                if (random.NextDouble() < 0.02) crackle = (float)(random.NextDouble() * 2.0 - 1.0);
                crackle *= 0.97f;
                float hum = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (180f - 120f * t) * t)) * 0.25f;
                float whine = Mathf.Sin(2f * Mathf.PI * (2400f - 2600f * t) * t) * 0.12f;
                return (hum + whine + crackle * 0.6f) * Attack(t, 0.004f) * Release(t, 0.6f, 0.25f);
            };
        }

        static float MineDropSample(float t)
        {
            float clunk = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 40f) * 0.7f;
            float beep = t > 0.2f ? Mathf.Sin(2f * Mathf.PI * 1500f * t) * 0.25f * Release(t, 0.35f, 0.03f) : 0f;
            return clunk + beep;
        }

        static Func<float, float> ExplosionSample(int seed)
        {
            var random = new System.Random(seed);
            float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            float roarLow = 0f, roarLower = 0f, rumbleLow = 0f, rumbleLower = 0f, debrisLow = 0f, grain = 0f;
            return t =>
            {
                float crack = N() * Mathf.Exp(-t * 200f) * 1.2f;
                float open = Mathf.Lerp(0.6f, 0.035f, Mathf.Clamp01(t / 0.6f));
                roarLow += (N() - roarLow) * open;
                roarLower += (roarLow - roarLower) * 0.005f;
                float roar = (roarLow - roarLower) * Mathf.Exp(-t * 3.4f) * 2f;
                float thumpHz = Mathf.Lerp(95f, 38f, Mathf.Clamp01(t / 0.4f));
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 5f) * 1f;
                float hail = Mathf.Clamp01((t - 0.08f) / 0.08f) * Mathf.Exp(-t * 2.4f);
                if (random.NextDouble() < 0.0016 * hail) grain = (float)(0.3 + random.NextDouble() * 0.7);
                grain *= 0.99f;
                float n = N();
                debrisLow += (n - debrisLow) * 0.4f;
                float debris = (n - debrisLow) * grain * 0.7f;
                rumbleLow += (N() - rumbleLow) * 0.025f;
                rumbleLower += (rumbleLow - rumbleLower) * 0.002f;
                float rumble = (rumbleLow - rumbleLower) * Mathf.Clamp01(t / 0.15f) * Mathf.Exp(-t * 1.8f) * 2.4f;
                return SoftClip((crack + roar + thump + debris + rumble) * 0.85f) * Attack(t, 0.0008f) * Release(t, 1.9f, 0.3f);
            };
        }

        static Func<float, float> FireworkSample(int seed)
        {
            var random = new System.Random(seed);
            float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            float low = 0f, lower = 0f, crackle = 0f, crackleHp = 0f;
            return t =>
            {
                float pop = N() * Mathf.Exp(-t * 120f) + Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f) * 0.8f;
                low += (N() - low) * Mathf.Lerp(0.4f, 0.05f, Mathf.Clamp01(t / 0.3f));
                lower += (low - lower) * 0.01f;
                float boom = (low - lower) * Mathf.Exp(-t * 5f) * 1.2f;
                float shower = Mathf.Clamp01((t - 0.25f) / 0.1f) * Mathf.Exp(-(t - 0.25f) * 2.2f);
                if (random.NextDouble() < 0.006 * shower) crackle = (float)(0.4 + random.NextDouble() * 0.6) * (random.NextDouble() < 0.5 ? -1f : 1f);
                crackle *= 0.9f;
                crackleHp += (crackle - crackleHp) * 0.5f;
                float snaps = (crackle - crackleHp) * 1.4f;
                return SoftClip(pop + boom + snaps) * 0.8f * Attack(t, 0.0005f) * Release(t, 1.6f, 0.2f);
            };
        }

        static Func<float, float> SplatSample()
        {
            var random = new System.Random(515);
            float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            float low = 0f, band = 0f, drip = 0f, dripLow = 0f;
            return t =>
            {
                low += (N() - low) * Mathf.Lerp(0.5f, 0.08f, Mathf.Clamp01(t / 0.15f));
                band += (low - band) * 0.06f;
                float slap = (low - band) * Mathf.Exp(-t * 11f) * 2.2f;
                float plop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 90f, Mathf.Clamp01(t / 0.12f)) * t) * Mathf.Exp(-t * 18f) * 0.7f;
                float rain = Mathf.Clamp01((t - 0.08f) / 0.05f) * Mathf.Exp(-t * 4f);
                if (random.NextDouble() < 0.004 * rain) drip = (float)(0.3 + random.NextDouble() * 0.5);
                drip *= 0.985f;
                float n = N();
                dripLow += (n - dripLow) * 0.25f;
                float drops = dripLow * drip * 1.2f;
                return SoftClip(slap + plop + drops) * 0.85f * Attack(t, 0.002f) * Release(t, 0.9f, 0.15f);
            };
        }

        static Func<float, float> ThunderSample()
        {
            var random = new System.Random(1337);
            float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            float tear = 0f, rollLow = 0f, rollLower = 0f, crackleHp = 0f;
            return t =>
            {
                float bursts = Mathf.Exp(-t * 40f) + 0.6f * Mathf.Exp(-Mathf.Abs(t - 0.05f) * 120f) + 0.4f * Mathf.Exp(-Mathf.Abs(t - 0.09f) * 120f);
                float n = N();
                crackleHp += (n - crackleHp) * 0.6f;
                tear = (n - crackleHp) * bursts * 1.4f;
                rollLow += (N() - rollLow) * 0.03f;
                rollLower += (rollLow - rollLower) * 0.003f;
                float waves = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 2.3f * t) * Mathf.Sin(2f * Mathf.PI * 0.9f * t + 0.5f);
                float roll = (rollLow - rollLower) * Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-t * 1.3f) * 3.4f * waves;
                return SoftClip(tear + roll) * 0.85f * Attack(t, 0.0005f) * Release(t, 2.2f, 0.4f);
            };
        }

        static float BombTickSample(float t)
        {
            float click = Mathf.Sin(2f * Mathf.PI * 3400f * t) * Mathf.Exp(-t * 400f) * 0.6f;
            // two tones a little apart: harsh, heard through the engines
            float beep = (Mathf.Sin(2f * Mathf.PI * 2100f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2230f * t)) * 0.3f;
            return (click + beep * Release(t, 0.11f, 0.03f)) * Attack(t, 0.001f);
        }

        static Func<float, float> BombBlastSample(int seed)
        {
            var random = new System.Random(seed);
            float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
            float roarLow = 0f, roarLower = 0f, rumbleLow = 0f, rumbleLower = 0f, debrisLow = 0f, grain = 0f;
            const int EchoDelay = (int)(Rate * 0.27f);
            var echo = new float[EchoDelay];
            int echoAt = 0;
            float echoLow = 0f;
            return t =>
            {
                float crack = Noise() * Mathf.Exp(-t * 160f) * 1.4f;

                float open = Mathf.Lerp(0.55f, 0.03f, Mathf.Clamp01(t / 0.9f));
                roarLow += (Noise() - roarLow) * open;
                roarLower += (roarLow - roarLower) * 0.004f;
                float roar = (roarLow - roarLower) * Mathf.Exp(-t * 2.6f) * 2.2f;

                float thumpHz = Mathf.Lerp(85f, 32f, Mathf.Clamp01(t / 0.6f));
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 3.2f) * 1.1f
                              + Mathf.Sin(2f * Mathf.PI * 38f * t) * Mathf.Exp(-t * 2.2f) * 0.6f;

                float hail = Mathf.Clamp01((t - 0.12f) / 0.1f) * Mathf.Exp(-t * 1.6f);
                if (random.NextDouble() < 0.0018 * hail) grain = (float)(0.4 + random.NextDouble() * 0.8);
                grain *= 0.992f;
                float n = Noise();
                debrisLow += (n - debrisLow) * 0.35f;
                float debris = (n - debrisLow) * grain * 0.9f;

                rumbleLow += (Noise() - rumbleLow) * 0.02f;
                rumbleLower += (rumbleLow - rumbleLower) * 0.002f;
                float roll = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 1.7f * t) * Mathf.Sin(2f * Mathf.PI * 0.6f * t + 1f);
                float rumble = (rumbleLow - rumbleLower) * Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-t * 0.9f) * 3.2f * roll;

                float dry = crack + roar + thump;
                float wet = echo[echoAt];
                echoLow += (wet - echoLow) * 0.08f;
                echo[echoAt] = dry;
                echoAt = (echoAt + 1) % EchoDelay;

                float mix = dry + debris + rumble + echoLow * 0.28f;
                return SoftClip(mix * 0.85f) * Attack(t, 0.0008f) * Release(t, 3.4f, 0.4f);
            };
        }

        static Func<float, float> FanfareSample()
        {
            var random = new System.Random(1999);
            (float at, float length, float hz)[] notes = { (0f, 0.16f, 392f), (0.18f, 0.16f, 494f), (0.36f, 0.16f, 587f), (0.56f, 1.7f, 784f) };
            float low = 0f, drum = 0f;
            return t =>
            {
                float v = 0f;
                foreach (var (at, length, hz) in notes)
                {
                    float u = t - at;
                    if (u < 0f || u > length + 0.25f) continue;
                    float swell = Mathf.Clamp01(u / 0.04f) * Mathf.Clamp01((length + 0.25f - u) / 0.25f);
                    float vibrato = 1f + (u > 0.3f ? 0.006f * Mathf.Sin(2f * Mathf.PI * 5.5f * u) : 0f);
                    float saw = Mathf.Repeat(hz * vibrato * u, 1f) * 2f - 1f;
                    float fifth = Mathf.Repeat(hz * 1.5f * vibrato * u, 1f) * 2f - 1f;
                    v += (saw * 0.6f + fifth * 0.25f) * swell;
                }
                low += (v - low) * 0.25f;
                float roll = t < 0.56f ? 0f : Mathf.Clamp01((2.2f - t) / 1.6f);
                if (Mathf.Repeat(t * 22f, 1f) < 0.05f) drum = (float)(random.NextDouble() * 2.0 - 1.0) * roll;
                drum *= 0.995f;
                return SoftClip(low * 0.55f + drum * 0.25f) * Attack(t, 0.005f) * Release(t, 2.4f, 0.3f);
            };
        }

        static Func<float, float> CardInSample()
        {
            var random = new System.Random(77);
            float low = 0f;
            return t =>
            {
                float rise = Mathf.Clamp01(t / 0.35f);
                low += ((float)(random.NextDouble() * 2.0 - 1.0) - low) * Mathf.Lerp(0.03f, 0.4f, rise);
                float swoosh = low * rise * Mathf.Clamp01((0.42f - t) / 0.08f) * 0.6f;
                float u = t - 0.35f;
                float hit = u < 0f ? 0f : (Mathf.Sin(2f * Mathf.PI * 880f * u) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1320f * u)) * Mathf.Exp(-u * 6f) * 0.35f;
                return SoftClip(swoosh + hit) * Release(t, 0.9f, 0.1f);
            };
        }

        static float AlarmSample(float t)
        {
            float cycle = Mathf.Repeat(t, 0.5f);
            float f = cycle < 0.25f ? 520f : 400f;
            float w = 2f * Mathf.PI * f * t;
            float tone = Mathf.Sin(w) + 0.35f * Mathf.Sin(3f * w) + 0.15f * Mathf.Sin(5f * w);
            float gap = Mathf.Clamp01(Mathf.Min(cycle, 0.5f - cycle) / 0.01f);
            return tone * 0.3f * gap * Attack(t, 0.01f) * Release(t, 1.5f, 0.1f);
        }

        static Func<float, float> GustSample()
        {
            float low = 0f, lower = 0f;
            var random = new System.Random(606);
            return t =>
            {
                float swell = Mathf.Sin(Mathf.Clamp01(t / 5.5f) * Mathf.PI);
                float n = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (n - low) * Mathf.Lerp(0.02f, 0.12f, swell);
                lower += (low - lower) * 0.004f;
                float waver = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.9f * t) * Mathf.Sin(2f * Mathf.PI * 2.3f * t + 1f);
                return (low - lower) * 3.2f * swell * waver;
            };
        }

        static float BeepSample(float t)
        {
            float w = 2f * Mathf.PI * 660f * t;
            float tone = Mathf.Sin(w) + Mathf.Sin(3f * w) * 0.25f + Mathf.Sin(5f * w) * 0.08f;
            float click = Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-t * 500f) * 0.3f;
            return (tone * 0.32f + click) * Attack(t, 0.003f) * Release(t, 0.18f, 0.04f);
        }

        static Func<float, float> GoSample()
        {
            var random = new System.Random(9900);
            float low = 0f, lower = 0f, stab = 0f;
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            return t =>
            {
                float hz = Mathf.Lerp(120f, 40f, Mathf.Clamp01(t / 0.3f));
                float boom = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * 6f) * 0.9f;
                low += (Noise(random) - low) * Mathf.Lerp(0.7f, 0.05f, Mathf.Clamp01(t / 0.25f));
                lower += (low - lower) * 0.02f;
                float burst = (low - lower) * Mathf.Exp(-t * 9f) * 1.1f;
                float raw = 0f;
                foreach (float f in notes)
                {
                    raw += (Mathf.Repeat(f * t, 1f) < 0.4f ? 1f : -0.65f) * 0.5f;
                    raw += (Mathf.Repeat(f * 1.004f * t, 1f) < 0.4f ? 1f : -0.65f) * 0.5f;
                }
                stab += (raw - stab) * Mathf.Lerp(0.5f, 0.08f, Mathf.Clamp01(t / 0.5f));
                float chord = stab * 0.16f * Mathf.Exp(-t * 3.2f) * Attack(t, 0.006f);
                return SoftClip(boom + burst + chord) * Attack(t, 0.0008f) * Release(t, 0.9f, 0.2f);
            };
        }

        static float SirenSample(float t)
        {
            bool high = t % 1f < 0.5f;
            float f = high ? 960f : 720f;
            float w = 2f * Mathf.PI * f * t;
            float tone = Mathf.Sin(w) + 0.3f * Mathf.Sin(3f * w) + 0.15f * Mathf.Sin(5f * w);
            float edge = Mathf.Min(Mathf.Repeat(t, 0.5f), 0.5f - Mathf.Repeat(t, 0.5f));
            return tone * 0.35f * Mathf.Clamp01(edge / 0.015f);
        }

        static float DingSample(float t)
        {
            float shimmer = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 4.5f * t);
            float bell = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 6f) * shimmer
                         + Mathf.Sin(2f * Mathf.PI * 1320f * 2.01f * t) * Mathf.Exp(-t * 10f) * 0.3f
                         + Mathf.Sin(2f * Mathf.PI * 1320f * 2.76f * t) * Mathf.Exp(-t * 16f) * 0.22f
                         + Mathf.Sin(2f * Mathf.PI * 1320f * 5.4f * t) * Mathf.Exp(-t * 35f) * 0.1f;
            float strike = Noise() * Mathf.Exp(-t * 300f) * 0.25f;
            return (bell * 0.3f + strike) * Attack(t, 0.0008f);
        }

        static Func<float, float> WhistleSample(int take)
        {
            var random = new System.Random(2800 + take * 7);
            float baseHz = 2850f + take * 70f;
            float phase = 0f, peaPhase = 0f, peaRate = 36f, low = 0f, band = 0f;
            float length = 0.75f - take * 0.08f;
            return t =>
            {
                if (random.NextDouble() < 20.0 / Rate) peaRate = 30f + (float)random.NextDouble() * 15f;
                peaPhase += 2f * Mathf.PI * peaRate / Rate;
                float pea = Mathf.Sin(peaPhase);
                float rattle = 0.5f + 0.5f * pea;
                float hz = baseHz * (1f + 0.035f * pea) * (1f - 0.02f * Mathf.Exp(-t * 12f));
                phase += 2f * Mathf.PI * hz / Rate;
                float tone = Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * 0.12f;
                float n = Noise(random);
                low += (n - low) * 0.55f;
                band += (low - band) * 0.25f;
                float breath = (low - band) * 0.5f;
                float chiff = n * Mathf.Exp(-t * 60f) * 0.3f;
                float blow = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((length - t) / 0.12f) * (0.85f + 0.15f * Mathf.Exp(-t * 4f));
                return (tone * (0.45f + 0.55f * rattle) * 0.32f + breath * (0.4f + 0.6f * rattle) * 0.5f + chiff) * blow;
            };
        }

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

        static float ScareSample(float t)
        {
            float glide = Mathf.Lerp(380f, 1150f, Mathf.Clamp01(t / 1.1f));
            float a = Mathf.Repeat(glide * t, 1f) * 2f - 1f;
            float b = Mathf.Repeat(glide * 1.06f * t, 1f) * 2f - 1f;
            float shriek = (a + b) * 0.28f * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 13f * t));
            float thump = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 7f) * 0.9f;
            return SoftClip(shriek + thump) * Attack(t, 0.01f) * Release(t, 1.4f, 0.35f);
        }

        // rounds off peaks; a hit stacks its layers
        static float SoftClip(float x) => x / Mathf.Sqrt(1f + x * x);

        static float Attack(float t, float time) => Mathf.Clamp01(t / time);
        static float Release(float t, float length, float time) => Mathf.Clamp01((length - t) / time);
    }
}
