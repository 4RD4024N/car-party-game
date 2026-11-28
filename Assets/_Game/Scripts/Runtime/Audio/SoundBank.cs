using System;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// The game's sounds: recorded samples from Resources/Sfx where there are any (CC0, see CREDITS.txt there; several
    /// takes of a sound picked without repeating, SoundBank.Variants.cs), procedurally synthesised ones otherwise -
    /// generated once on first use. Loops are built from whole cycles so they repeat without clicks.
    /// </summary>
    public static partial class SoundBank
    {
        const int Rate = 44100;

        static AudioClip siren, skid, glass, beep, go, ding;
        static AudioClip launch, gunshot, shieldUp, mineDrop, zap, backfire, scare, bombTick, alarm, gust, fanfare, cardIn;
        static AudioClip uiSwoosh, uiReady;

        // ---------- The menus ----------

        /// <summary>The pointer onto a button: a soft little tick, in takes (Kenney Interface Sounds, CC0).</summary>
        public static AudioClip UiHover => Take("UiHover", 0.96f, 1.04f, 3, i => Synth("UiHover", 0.05f, UiHoverSample(i)));

        /// <summary>A button pressed: a soft snap and a round pop, in takes.</summary>
        public static AudioClip UiClick => Take("UiClick", 0.96f, 1.04f, 3, i => Synth("UiClick", 0.14f, UiClickSample(i)));

        /// <summary>A panel or page coming in: a short rising whoosh of air.</summary>
        public static AudioClip UiSwoosh => uiSwoosh ? uiSwoosh : uiSwoosh = Build("UiSwoosh", 0.26f, UiSwooshSample());

        /// <summary>A slider moved a notch: a dry little click, in takes.</summary>
        public static AudioClip UiTick => Take("UiTick", 0.96f, 1.04f, 3, i => Synth("UiTick", 0.03f, UiTickSample(i)));

        /// <summary>The boost tank full again: a quick airy rise into a bright ping.</summary>
        public static AudioClip UiBoostReady => Take("UiBoostReady", 0.97f, 1.03f, 2, i => Synth("UiBoostReady", 0.3f, UiBoostReadySample(i)));

        /// <summary>A player in the room ready: a soft major chord, bell-like.</summary>
        public static AudioClip UiReady => uiReady ? uiReady : uiReady = Build("UiReady", 0.5f, UiReadySample);

        // A soft tick: band-passed noise with a faint woody ring, its centre a little different per take.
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

        // A short noise riser opening up, landing on a bell-like ping (inharmonic partials), the takes a little apart.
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
        // The car's body in a hit, each in several takes (recorded: dull metal collisions by Black Lodge Games and
        // qubodup's crash, CC0), never the same take twice running, each with its own spread of pitch.
        /// <summary>A light knock, bumper on bumper.</summary>
        public static AudioClip Tap => Take("Tap", 0.88f, 1.1f, 3, i => Synth("Tap", 0.28f, TapSample()));
        /// <summary>A solid hit: the body's thump.</summary>
        public static AudioClip Bump => Take("Bump", 0.88f, 1.08f, 3, i => Synth("Bump", 0.55f, BumpSample()));
        /// <summary>The panels ringing after a proper hit.</summary>
        public static AudioClip Clank => Take("Clank", 0.9f, 1.08f, 3, i => Synth("Clank", 0.6f, ClankSample(i)));
        /// <summary>Metal folding in a big crash.</summary>
        public static AudioClip Crunch => Take("Crunch", 0.86f, 1.05f, 3, i => Synth("Crunch", 0.8f, CrunchSample(4242 + i * 31)));
        /// <summary>The deep thud under a recorded hit (the recordings are the metal; this is the car's weight).</summary>
        public static AudioClip Thud => Take("Thud", 0.85f, 1.1f, 3, i => Synth("Thud", 0.55f, BumpSample()));
        public static AudioClip Glass => Take("Glass", 0.95f, 1.05f, 1, i => glass ? glass : glass = Build("Glass", 0.7f, GlassSample()));

        /// <summary>
        /// The layers of a car hitting a car at <paramref name="impact"/> m/s closing speed, with their volumes: a
        /// rubbery tap for a nudge, a thump with a clank of panels for a proper hit, and on a big one the crunch of
        /// metal folding.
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
            // Recorded metal says the hit; the synthesised thud under it gives it the car's weight.
            if (hard > 0.05f && IsRecorded(layers[n - 1].clip)) layers[n++] = (Thud, Mathf.Lerp(0.3f, 0.6f, hard));
            if (hard > 0.3f) layers[n++] = (Clank, 0.12f + 0.25f * hard);
            if (wreck > 0.05f) layers[n++] = (Crunch, 0.45f + 0.55f * wreck);
            // No glass here any more: a lamp breaking says it, from where it is (CarLights).
            return n;
        }

        static readonly (AudioClip, float)[] ImpactScratch = new (AudioClip, float)[5];

        /// <summary>
        /// A car-on-car hit at a world position, layered by how hard it was. Through the hit limiter
        /// (<see cref="BeginImpact"/>): at most three a frame, two at one spot merged.
        /// </summary>
        public static void PlayImpact(Vector3 position, float impact)
        {
            int group = BeginImpact(position, impact);
            if (group == 0) return;
            int n = ImpactLayers(impact, ImpactScratch);
            for (int i = 0; i < n; i++)
                OneShotPool.Play(ImpactScratch[i].Item1, position, ImpactScratch[i].Item2,
                    PitchOf(ImpactScratch[i].Item1), true, group);
        }

        /// <summary>A blast (a rocket's, a mine's, a party bomb's), in takes (Kenney Sci-fi Sounds, CC0).</summary>
        public static AudioClip Explosion => Take("Explosion", 0.84f, 1.1f, 3, i => Synth("Explosion", 1.9f, ExplosionSample(4242 + i * 101)));
        /// <summary>A firework bursting high up: a sharp pop and a shower of crackles, in takes.</summary>
        public static AudioClip Firework => Take("Firework", 0.9f, 1.1f, 3, i => Synth("Firework", 1.6f, FireworkSample(808 + i * 17)));
        /// <summary>A paint bomb bursting: a wet slap and the paint splattering down.</summary>
        public static AudioClip Splat => Take("Splat", 0.92f, 1.08f, 1, i => splat ? splat : splat = Build("Splat", 0.9f, SplatSample()));
        /// <summary>A bolt of lightning striking: a tearing crack and the thunder rolling after it.</summary>
        public static AudioClip Thunder => Take("Thunder", 0.95f, 1.05f, 1, i => thunder ? thunder : thunder = Build("Thunder", 2.2f, ThunderSample()));
        static AudioClip splat, thunder;
        /// <summary>An electronic beep (a gate, a machine): a rounded square with a click, not a bare sine.</summary>
        public static AudioClip Beep => beep ? beep : beep = Build("Beep", 0.18f, BeepSample);
        /// <summary>A bomb's timer in its last seconds: a hard click and a short, piercing beep.</summary>
        public static AudioClip BombTick => Take("BombTick", 0.98f, 1.02f, 1, i => bombTick ? bombTick : bombTick = Build("BombTick", 0.11f, BombTickSample));
        /// <summary>
        /// The bomb going off (bomb mode): a sharp crack, the fireball's roar closing down from bright to dull, a deep
        /// thump that drops in pitch, debris rattling down, a long rolling rumble and a faint echo off the far walls.
        /// </summary>
        public static AudioClip BombBlast => Take("BombBlast", 0.86f, 1.06f, 2, i => Synth("BombBlast", 3.4f, BombBlastSample(2718 + i * 7)));

        /// <summary>
        /// A 3D one-shot heard far (an explosion): full out to <paramref name="near"/> m, then falling off like real
        /// sound (half as loud at twice the distance) - not the short, straight fall-off of <see cref="PlayAt"/>.
        /// </summary>
        public static void PlayBig(AudioClip clip, Vector3 position, float volume, float near, float far)
        {
            OneShotPool.PlayFar(clip, position, volume, PitchOf(clip, 0.88f, 1.08f), near, far);
        }

        /// <summary>The match's champion: a short brass fanfare - three rising notes and a long one held over a drum roll.</summary>
        public static AudioClip Fanfare => fanfare ? fanfare : fanfare = Build("Fanfare", 2.4f, FanfareSample());

        /// <summary>The mode's card coming up before a round: a quick rising swoosh and a bright hit.</summary>
        public static AudioClip CardIn => cardIn ? cardIn : cardIn = Build("CardIn", 0.9f, CardInSample());

        /// <summary>An arena hazard coming: a two-tone klaxon, three times.</summary>
        public static AudioClip Alarm => alarm ? alarm : alarm = Build("Alarm", 1.5f, AlarmSample);
        /// <summary>A gust over the arena: a rush of wind swelling up and dying away.</summary>
        public static AudioClip Gust => Take("Gust", 0.94f, 1.06f, 1, i => gust ? gust : gust = Build("Gust", 5.5f, GustSample()));
        /// <summary>"Go!": a big hit - a falling boom, a burst of noise and a bright chord stab over it.</summary>
        public static AudioClip Go => go ? go : go = Build("Go", 0.9f, GoSample());
        /// <summary>
        /// A short honk (traffic, a gate): one of the recorded horns at a size's pitch. A player's car holds its own
        /// horn as a loop instead (<see cref="HornLoop"/>).
        /// </summary>
        public static AudioClip Horn => Take("HornHonk", 0.96f, 1.04f, 3, i => Honk(i, i == 0 ? 0.42f : i == 1 ? 0.55f : 0.75f));
        public static AudioClip Siren => siren ? siren : siren = Build("Siren", 1f, SirenSample);
        public static AudioClip Ding => ding ? ding : ding = Build("Ding", 0.5f, DingSample);
        /// <summary>A referee's pea whistle: breathy, the pea rattling the tone; a few takes.</summary>
        public static AudioClip Whistle => Take("Whistle", 0.97f, 1.03f, 3, i => Synth("Whistle", 0.75f, WhistleSample(i)));
        /// <summary>A rocket leaving (also the stand-in for the gadgets with no take of their own).</summary>
        public static AudioClip Launch => Take("RocketLaunch", 0.95f, 1.05f, 1, i => launch ? launch : launch = Build("Launch", 0.7f, LaunchSample()));
        public static AudioClip Gunshot => Take("GunShot", 0.94f, 1.06f, 1, i => gunshot ? gunshot : gunshot = Build("Gunshot", 0.09f, GunshotSample()));
        /// <summary>A power-up picked (Kenney Digital Audio, CC0), in takes.</summary>
        public static AudioClip PowerUp => Take("PowerUp", 0.95f, 1.05f, 3, i => Synth("PowerUp", 0.4f, PowerUpSample(i)));
        public static AudioClip ShieldUp => Take("ShieldOn", 0.98f, 1.02f, 1, i => shieldUp ? shieldUp : shieldUp = Build("ShieldUp", 0.7f, ShieldUpSample));
        public static AudioClip MineDrop => Take("MineDrop", 0.94f, 1.06f, 1, i => mineDrop ? mineDrop : mineDrop = Build("MineDrop", 0.35f, MineDropSample));
        public static AudioClip Zap => Take("Zap", 0.95f, 1.05f, 1, i => zap ? zap : zap = Build("Zap", 0.6f, ZapSample()));
        /// <summary>An exhaust held shut too long: "PATTT" - a hard pop, two more crackling after it.</summary>
        public static AudioClip Backfire => Take("Backfire", 0.94f, 1.06f, 1, i => backfire ? backfire : backfire = Build("Backfire", 0.9f, BackfireSample()));
        /// <summary>Caught by a hunter: a rising, beating shriek over a low thump.</summary>
        public static AudioClip Scare => scare ? scare : scare = Build("Scare", 1.4f, ScareSample);

        /// <summary>2D one-shot (UI / announcer style sounds), at its sound's own pitch spread (none for most).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f) => Play2D(clip, volume, PitchOf(clip, 1f, 1f));

        /// <summary>2D one-shot at a given pitch.</summary>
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

        /// <summary>3D one-shot at a world position.</summary>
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

        // A few 2D sources taken in turn: each one-shot can have its own pitch without bending the others.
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

        // ================= Generators =================

        static AudioClip Build(string name, float seconds, Func<float, float> sample)
        {
            // A recorded clip at Resources/Sfx/<name> (wav/ogg) wins over the synth; the synth is the fallback.
            var recorded = Recorded(name);
            if (recorded) return recorded;
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset; // kept across scene loads (only the statics hold it)
            return clip;
        }

        /// <summary>
        /// A recorded sample for a sound by name, from Resources/Sfx; null when there is none. Takes named
        /// <c>name_1</c>, <c>name_2</c>... are the sound sets' (SoundBank.Variants.cs), not picked here.
        /// </summary>
        public static AudioClip Recorded(string name) => Resources.Load<AudioClip>("Sfx/" + name);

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
        static Func<float, float> ClankSample(int take)
        {
            // Big, thick panels: low partials, the upper ones quiet and quickly gone; each take a slightly other panel.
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

        /// <summary>Metal folding: a dense burst of crackles thinning out, through a mid-range band, over a dull thud.</summary>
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

        /// <summary>Picking a power-up: a sparkly upward sweep (FM, a shimmer of noise), each take bending its own way.</summary>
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
        static Func<float, float> BombBlastSample(int seed)
        {
            var random = new System.Random(seed);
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

        // A rounded square (odd harmonics, rolled off) with a tiny click on the front: a cheap speaker's beep.
        static float BeepSample(float t)
        {
            float w = 2f * Mathf.PI * 660f * t;
            float tone = Mathf.Sin(w) + Mathf.Sin(3f * w) * 0.25f + Mathf.Sin(5f * w) * 0.08f;
            float click = Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-t * 500f) * 0.3f;
            return (tone * 0.32f + click) * Attack(t, 0.003f) * Release(t, 0.18f, 0.04f);
        }

        // "Go": a boom falling from 120 to 40 Hz, a burst of noise closing down, and a bright major chord stab of
        // detuned, filtered pulses (brassy, not a bare tone) that rings out.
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
                stab += (raw - stab) * Mathf.Lerp(0.5f, 0.08f, Mathf.Clamp01(t / 0.5f)); // the brass closing as it fades
                float chord = stab * 0.16f * Mathf.Exp(-t * 3.2f) * Attack(t, 0.006f);
                return SoftClip(boom + burst + chord) * Attack(t, 0.0008f) * Release(t, 0.9f, 0.2f);
            };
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

        // A small struck bell: a soft strike and inharmonic partials (the high ones dying first), a slow shimmer.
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

        // A pea whistle: a tone near 2.9 kHz whose pitch and loudness the rattling pea shakes irregularly (about
        // 30-45 times a second, never quite steady), breath noise around the tone, a chiff at the start, a blow that
        // swells and tails off. Each take blows a little differently.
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
