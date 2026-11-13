using System;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// Procedurally synthesised sounds, generated once on first use, so the prototype needs no audio files.
    /// Loops are built from whole cycles so they repeat without clicks.
    /// </summary>
    public static partial class SoundBank
    {
        const int Rate = 44100;

        static AudioClip siren, skid, bump, tap, clank, crunch, glass, explosion, beep, go, horn, ding, whistle;
        static AudioClip launch, gunshot, powerUp, shieldUp, mineDrop, zap, backfire, scare, bombTick, alarm, gust, bombBlast, fanfare, cardIn;
        static AudioClip uiHover, uiClick, uiSwoosh, uiTick, uiBoostReady, uiReady;

        // ---------- The menus ----------

        /// <summary>The pointer onto a button: a tiny bright tick.</summary>
        public static AudioClip UiHover => uiHover ? uiHover : uiHover = Build("UiHover", 0.05f, UiHoverSample);

        /// <summary>A button pressed: a round "pop", its pitch dropping fast.</summary>
        public static AudioClip UiClick => uiClick ? uiClick : uiClick = Build("UiClick", 0.14f, UiClickSample);

        /// <summary>A panel or page coming in: a short rising whoosh of air.</summary>
        public static AudioClip UiSwoosh => uiSwoosh ? uiSwoosh : uiSwoosh = Build("UiSwoosh", 0.26f, UiSwooshSample());

        /// <summary>A slider moved a notch: a dry little click.</summary>
        public static AudioClip UiTick => uiTick ? uiTick : uiTick = Build("UiTick", 0.03f, UiTickSample);

        /// <summary>The boost tank full again: two quick rising blips.</summary>
        public static AudioClip UiBoostReady => uiBoostReady ? uiBoostReady : uiBoostReady = Build("UiBoostReady", 0.22f, UiBoostReadySample);

        /// <summary>A player in the room ready: a soft major chord, bell-like.</summary>
        public static AudioClip UiReady => uiReady ? uiReady : uiReady = Build("UiReady", 0.5f, UiReadySample);

        static float UiHoverSample(float t) =>
            (Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.6f + Noise() * 0.15f) * Mathf.Exp(-t * 110f) * 0.5f * Attack(t, 0.001f);

        static float UiClickSample(float t)
        {
            float pitch = 380f + 620f * Mathf.Exp(-t * 45f);
            float pop = Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 32f);
            float body = Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 40f) * 0.35f;
            return SoftClip((pop + body) * 0.9f) * 0.7f * Attack(t, 0.001f) * Release(t, 0.14f, 0.03f);
        }

        static Func<float, float> UiSwooshSample()
        {
            float low = 0f, band = 0f;
            return t =>
            {
                float k = t / 0.26f;
                // A noise band whose centre climbs: a low-pass that opens, minus a slower one under it.
                float open = Mathf.Lerp(0.03f, 0.35f, k);
                low += (Noise() - low) * open;
                band += (low - band) * open * 0.25f;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k));
                return (low - band) * swell * swell * 0.9f;
            };
        }

        static float UiTickSample(float t) =>
            (Mathf.Sin(2f * Mathf.PI * 3200f * t) * 0.5f + Noise() * 0.3f) * Mathf.Exp(-t * 220f) * 0.5f;

        static float UiBoostReadySample(float t)
        {
            float f = t < 0.08f ? 880f : 1320f;
            float local = t < 0.08f ? t : t - 0.08f;
            return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * 0.3f
                   * Attack(local, 0.004f) * Mathf.Exp(-local * 18f) * Release(t, 0.22f, 0.03f);
        }

        static float UiReadySample(float t)
        {
            float v = 0f;
            foreach (float f in new[] { 523f, 659f, 784f })
                v += Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t);
            return v * 0.16f * Attack(t, 0.005f) * Mathf.Exp(-t * 6f);
        }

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

        const int MaxImpactsPerFrame = 3;
        const float ImpactMergeDistance = 4f;   // m
        const float ImpactMergeTime = 0.15f;    // s

        // The last few hit events: two at one spot close in time are one sound (only the louder one plays).
        struct RecentImpact { public Vector3 position; public float time, impact; public int group; }
        static readonly RecentImpact[] RecentImpacts = new RecentImpact[8];
        static int recentImpactNext, impactFrame = -1, impactsThisFrame, impactGroup;

        /// <summary>
        /// A car-on-car hit at a world position, layered by how hard it was. At most three hit events a frame; a
        /// second one within 4 m and 0.15 s of another is merged with it (the louder of the two is heard).
        /// </summary>
        public static void PlayImpact(Vector3 position, float impact)
        {
            if (Time.frameCount != impactFrame)
            {
                impactFrame = Time.frameCount;
                impactsThisFrame = 0;
            }
            if (impactsThisFrame >= MaxImpactsPerFrame) return;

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
                if (impact <= RecentImpacts[merge].impact) return; // the louder one is already playing
                OneShotPool.StopGroup(RecentImpacts[merge].group);
                RecentImpacts[merge].group = 0;
            }

            impactsThisFrame++;
            if (++impactGroup == 0) impactGroup = 1;
            int slot = merge >= 0 ? merge : recentImpactNext++ % RecentImpacts.Length;
            RecentImpacts[slot] = new RecentImpact { position = position, time = now, impact = impact, group = impactGroup };

            int n = ImpactLayers(impact, ImpactScratch);
            for (int i = 0; i < n; i++)
                OneShotPool.Play(ImpactScratch[i].Item1, position, ImpactScratch[i].Item2,
                    UnityEngine.Random.Range(0.9f, 1.1f), true, impactGroup);
        }
        public static AudioClip Explosion => explosion ? explosion : explosion = Build("Explosion", 1.9f, ExplosionSample());
        /// <summary>A firework bursting high up: a sharp pop and a shower of crackles.</summary>
        public static AudioClip Firework => firework ? firework : firework = Build("Firework", 1.6f, FireworkSample());
        /// <summary>A paint bomb bursting: a wet slap and the paint splattering down.</summary>
        public static AudioClip Splat => splat ? splat : splat = Build("Splat", 0.9f, SplatSample());
        /// <summary>A bolt of lightning striking: a tearing crack and the thunder rolling after it.</summary>
        public static AudioClip Thunder => thunder ? thunder : thunder = Build("Thunder", 2.2f, ThunderSample());
        static AudioClip firework, splat, thunder;
        public static AudioClip Beep => beep ? beep : beep = Build("Beep", 0.18f, t => Tone(t, 660f, 0.18f));
        /// <summary>A bomb's timer in its last seconds: a hard click and a short, piercing beep.</summary>
        public static AudioClip BombTick => bombTick ? bombTick : bombTick = Build("BombTick", 0.11f, BombTickSample);
        /// <summary>
        /// The bomb going off (bomb mode): a sharp crack, the fireball's roar closing down from bright to dull, a deep
        /// thump that drops in pitch, debris rattling down, a long rolling rumble and a faint echo off the far walls.
        /// </summary>
        public static AudioClip BombBlast => bombBlast ? bombBlast : bombBlast = Build("BombBlast", 3.4f, BombBlastSample());

        /// <summary>
        /// A 3D one-shot heard far (an explosion): full out to <paramref name="near"/> m, then falling off like real
        /// sound (half as loud at twice the distance) - not the short, straight fall-off of <see cref="PlayAt"/>.
        /// </summary>
        public static void PlayBig(AudioClip clip, Vector3 position, float volume, float near, float far)
        {
            OneShotPool.PlayFar(clip, position, volume, UnityEngine.Random.Range(0.94f, 1.04f), near, far);
        }

        /// <summary>The match's champion: a short brass fanfare - three rising notes and a long one held over a drum roll.</summary>
        public static AudioClip Fanfare => fanfare ? fanfare : fanfare = Build("Fanfare", 2.4f, FanfareSample());

        /// <summary>The mode's card coming up before a round: a quick rising swoosh and a bright hit.</summary>
        public static AudioClip CardIn => cardIn ? cardIn : cardIn = Build("CardIn", 0.9f, CardInSample());

        /// <summary>An arena hazard coming: a two-tone klaxon, three times.</summary>
        public static AudioClip Alarm => alarm ? alarm : alarm = Build("Alarm", 1.5f, AlarmSample);
        /// <summary>A gust over the arena: a rush of wind swelling up and dying away.</summary>
        public static AudioClip Gust => gust ? gust : gust = Build("Gust", 5.5f, GustSample());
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
            OneShotPool.Play(clip, position, volume, UnityEngine.Random.Range(0.9f, 1.1f));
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

        /// <summary>
        /// A blast (a rocket's, a mine's, a party bomb's): a snap, a roar closing from bright to dull, a deep thump
        /// dropping in pitch, grit raining down and a short dark rumble - the bomb blast's layers, quicker.
        /// </summary>
        static Func<float, float> ExplosionSample()
        {
            var random = new System.Random(4242);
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

        static Func<float, float> FireworkSample()
        {
            var random = new System.Random(808);
            float N() => (float)(random.NextDouble() * 2.0 - 1.0);
            float low = 0f, lower = 0f, crackle = 0f, crackleHp = 0f;
            return t =>
            {
                // The pop: a hard snap with a hollow body under it.
                float pop = N() * Mathf.Exp(-t * 120f) + Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f) * 0.8f;
                low += (N() - low) * Mathf.Lerp(0.4f, 0.05f, Mathf.Clamp01(t / 0.3f));
                lower += (low - lower) * 0.01f;
                float boom = (low - lower) * Mathf.Exp(-t * 5f) * 1.2f;
                // The crackle: a shower of tiny snaps starting a moment after, thinning out.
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
                // The slap: wet, mid-heavy noise, its filter closing fast; a soft low "plop" under it.
                low += (N() - low) * Mathf.Lerp(0.5f, 0.08f, Mathf.Clamp01(t / 0.15f));
                band += (low - band) * 0.06f;
                float slap = (low - band) * Mathf.Exp(-t * 11f) * 2.2f;
                float plop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 90f, Mathf.Clamp01(t / 0.12f)) * t) * Mathf.Exp(-t * 18f) * 0.7f;
                // The splatter: drops landing, little ticks of filtered noise.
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
                // The crack: bright noise in a few jagged bursts over the first tenth of a second.
                float bursts = Mathf.Exp(-t * 40f) + 0.6f * Mathf.Exp(-Mathf.Abs(t - 0.05f) * 120f) + 0.4f * Mathf.Exp(-Mathf.Abs(t - 0.09f) * 120f);
                float n = N();
                crackleHp += (n - crackleHp) * 0.6f;
                tear = (n - crackleHp) * bursts * 1.4f;
                // The thunder: dark noise rolling on, swelling and fading in waves.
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
            // Two tones a little apart: harsh, and heard through the engines.
            float beep = (Mathf.Sin(2f * Mathf.PI * 2100f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2230f * t)) * 0.3f;
            return (click + beep * Release(t, 0.11f, 0.03f)) * Attack(t, 0.001f);
        }

        // Built layer by layer, sample by sample; the filters keep their state from one sample to the next.
        static Func<float, float> BombBlastSample()
        {
            var random = new System.Random(2718);
            float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
            float roarLow = 0f, roarLower = 0f, rumbleLow = 0f, rumbleLower = 0f, debrisLow = 0f, grain = 0f;
            // The echo: the crack, roar and thump again a quarter second on, dull and quiet (a ring buffer).
            const int EchoDelay = (int)(Rate * 0.27f);
            var echo = new float[EchoDelay];
            int echoAt = 0;
            float echoLow = 0f;
            return t =>
            {
                // The crack: a hard, bright snap of noise in the first few milliseconds.
                float crack = Noise() * Mathf.Exp(-t * 160f) * 1.4f;

                // The roar: noise through a low-pass closing from wide open to dull as the fireball rolls out.
                float open = Mathf.Lerp(0.55f, 0.03f, Mathf.Clamp01(t / 0.9f));
                roarLow += (Noise() - roarLow) * open;
                roarLower += (roarLow - roarLower) * 0.004f;
                float roar = (roarLow - roarLower) * Mathf.Exp(-t * 2.6f) * 2.2f;

                // The thump: a deep body dropping from 85 to 32 Hz, and a sub under it.
                float thumpHz = Mathf.Lerp(85f, 32f, Mathf.Clamp01(t / 0.6f));
                float thump = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 3.2f) * 1.1f
                              + Mathf.Sin(2f * Mathf.PI * 38f * t) * Mathf.Exp(-t * 2.2f) * 0.6f;

                // Debris: grit and bits coming down - scattered clicks through a band, thinning out after the first second.
                float hail = Mathf.Clamp01((t - 0.12f) / 0.1f) * Mathf.Exp(-t * 1.6f);
                if (random.NextDouble() < 0.0018 * hail) grain = (float)(0.4 + random.NextDouble() * 0.8);
                grain *= 0.992f;
                float n = Noise();
                debrisLow += (n - debrisLow) * 0.35f;
                float debris = (n - debrisLow) * grain * 0.9f;

                // The rumble: dark noise rolling on, swelling a little and dying slowly.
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

        // Brass: a sawtooth and its fifth through a low-pass that opens as the note swells; a snare roll under it.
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
                // The snare roll: quick noise hits, rising, stopping on the long note.
                float roll = t < 0.56f ? 0f : Mathf.Clamp01((2.2f - t) / 1.6f);
                if (Mathf.Repeat(t * 22f, 1f) < 0.05f) drum = (float)(random.NextDouble() * 2.0 - 1.0) * roll;
                drum *= 0.995f;
                return SoftClip(low * 0.55f + drum * 0.25f) * Attack(t, 0.005f) * Release(t, 2.4f, 0.3f);
            };
        }

        // A rising, opening noise swoosh into a bright two-tone hit.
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

        // Noise through a filter that opens as the wind swells (a whistle in the gusts), its loudness wavering.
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
