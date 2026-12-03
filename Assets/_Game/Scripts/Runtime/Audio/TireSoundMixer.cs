using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// A car's tyre noise, layered as driving simulators do it (ported from Muavin Sim): three loops
    /// (<see cref="TireAudioSynth"/>) faded in over their own range of how far past their grip the tyres work, pitched
    /// by how fast the contact patch rubs over the road:
    ///   scrub  - just past the grip (1.1-1.6 of the peak): a grainy rush, the tyre talking;
    ///   squeal - well past the peak (1.5-2.8): the howl, rising in pitch as the slip and the rubbing grow;
    ///   skid   - sliding outright (from 2.4: locked, a big drift): a rough, chattering roar, lower.
    /// A tyre only working near its grip - a quick turn, a little wheelspin - stays quiet; the whole is kept low
    /// (<see cref="Loudness"/>Scale) under the engine.
    /// How loud is how hard the tyre slides (<see cref="SlideAmount"/>): a tyre just past its grip only whispers the
    /// squeal, a full drift screams it. Louder too as the wheel is pressed harder and as more wheels join in; eased in
    /// over a tenth of a second and away over a fifth. A tyre letting go all at once gives a short chirp first, louder
    /// the faster it rubs. The sound comes from the sliding wheel (<see cref="Place"/>).
    /// <para>
    /// Never heard repeating: each loop is played by two voices taking turns (<see cref="Layer"/>) - every half second
    /// or so the idle one comes in from a random place in a random take and the other fades out under it - and like
    /// the engine, each layer's pitch drifts slowly on its own and its loudness flutters, and now and then the tyre
    /// grabs (a short dip and a catch in the note) or lets go (a surge) at random moments, drawn per car, so a long
    /// drift doesn't loop and two cars sliding side by side don't sound alike.
    /// </para>
    /// </summary>
    public class TireSoundMixer
    {
        readonly Layer scrub, squeal, skid;
        readonly AudioSource chirp;
        AudioClip chirpClip;
        bool clipsBound;
        float scrubLevel, squealLevel, skidLevel;
        float slip, rub;
        float clock, grippedAt = -10f, chirpedAt = -10f;
        // The unevenness: this car's own noise seeds, and the grab or let-go playing now (its depth, start, length).
        readonly float seed = Random.Range(0f, 1000f);
        float nextEvent, eventAt = -10f, eventLength = 0.1f, eventDepth;

        public float ScrubLevel => scrubLevel;
        public float SquealLevel => squealLevel;
        public float SkidLevel => skidLevel;
        public float Loudness => Mathf.Max(scrubLevel, Mathf.Max(squealLevel, skidLevel));
        /// <summary>
        /// Times the squeal for the ground the tyres are on (<see cref="Surfaces.DriveSurface.tireSqueal"/>): gravel and
        /// grass barely squeal, they crunch (<see cref="SurfaceRollMixer"/>). Eased here, so crossing onto the grass
        /// doesn't cut the note.
        /// </summary>
        public float SurfaceScale { get; set; } = 1f;
        float surfaceScale = 1f;
        /// <summary>How many chirps have played (for tests).</summary>
        public int ChirpCount { get; private set; }

        public TireSoundMixer(Transform host)
        {
            scrub = new Layer(host, "TireScrub");
            squeal = new Layer(host, "TireSqueal");
            skid = new Layer(host, "TireSkid");
            chirp = Source(new GameObject("TireChirp"), host);
            chirp.loop = false;
            BindClips();
        }

        static AudioSource Source(GameObject layer, Transform host)
        {
            if (layer.transform.parent != host) layer.transform.SetParent(host, false);
            var source = layer.AddComponent<AudioSource>();
            SoundBank.Configure3D(source);
            // Full out to 8 m (past the chase camera, so your own car isn't faint); a tyre screaming carries.
            source.minDistance = 8f;
            source.maxDistance = 90f;
            // Proxies move in network steps: doppler would make them warble.
            source.dopplerLevel = 0f;
            source.loop = true;
            source.volume = 0f;
            return source;
        }

        // The clips are synthesised in the background at start-up (or recorded); hooked up as soon as they're there.
        void BindClips()
        {
            if (clipsBound || !TireAudioSynth.TryGetTakes(out var scrubTakes, out var squealTakes, out var skidTakes, out chirpClip)) return;
            scrub.Takes = scrubTakes;
            squeal.Takes = squealTakes;
            skid.Takes = skidTakes;
            clipsBound = true;
        }

        /// <summary>Where the sound comes from, on its host (the sliding wheel's place), eased there.</summary>
        public void Place(Vector3 localPosition, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.15f);
            foreach (var t in new[] { scrub.Transform, squeal.Transform, skid.Transform, chirp.transform })
                t.localPosition = Vector3.Lerp(t.localPosition, localPosition, k);
        }

        /// <summary>
        /// How hard a tyre slides, 0..1: how far past its grip it works (from just past the peak to a full drift's
        /// 4.5 times it) and how fast its patch rubs over the road (up to 15 m/s), the slip counting most.
        /// </summary>
        public static float SlideAmount(float slipOverPeak, float rubSpeed) =>
            0.65f * Mathf.Pow(Mathf.Clamp01((slipOverPeak - 1.3f) / 3.2f), 0.8f)
            + 0.35f * Mathf.Pow(Mathf.Clamp01(rubSpeed / 15f), 0.7f);

        /// <summary>
        /// slipOverPeak: the tyre's slip over its grip (1: the peak); rubSpeed: m/s the patch rubs the road; load: how
        /// hard it's pressed (1: its share of the weight); sliding: wheels past their grip; heavy: a truck's tyres.
        /// </summary>
        /// <summary>All the tyre noise this much of what it was: under the engine, not over it.</summary>
        const float LoudnessScale = 0.55f;

        public void Update(float slipOverPeak, float rubSpeed, float load, int sliding, bool heavy, float volume, float dt)
        {
            BindClips();

            surfaceScale = Mathf.MoveTowards(surfaceScale, Mathf.Max(0f, SurfaceScale), dt * 4f);
            volume *= surfaceScale * LoudnessScale;

            // Let go all at once (gripping a moment ago, well past the peak now, rubbing): the chirp, louder rubbing faster.
            clock += dt;
            if (slipOverPeak < 1.0f) grippedAt = clock;
            if (slipOverPeak > 1.9f && clock - grippedAt < 0.2f && rubSpeed > 3f && clock - chirpedAt > 0.5f && chirpClip)
            {
                chirpedAt = clock;
                ChirpCount++;
                var take = TireAudioSynth.NextChirp();
                chirp.pitch = (heavy ? 0.78f : 1f) * Random.Range(0.92f, 1.08f);
                float hard = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(rubSpeed / 10f));
                chirp.PlayOneShot(take ? take : chirpClip,
                    Mathf.Clamp01(0.9f * hard * Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, load)), 0.6f, 1.3f) * volume));
            }

            // Eased: in at once, away over a quarter second (no flutter from one physics step to the next).
            slip = Mathf.MoveTowards(slip, slipOverPeak, dt * (slipOverPeak > slip ? 30f : 6f));
            rub = Mathf.MoveTowards(rub, rubSpeed, dt * (rubSpeed > rub ? 120f : 40f));

            // Heard only rubbing: a tyre standing on a slope is wound up but makes no sound. The squeal and the skid as
            // loud as the slide is hard: from a whisper just past the grip to full in a big drift.
            float hardness = Mathf.Lerp(0.12f, 1f, SlideAmount(slip, rub));
            float moving = Smooth(1f, 3.5f, rub);
            float scrubWant = Smooth(1.1f, 1.6f, slip) * (1f - 0.65f * Smooth(1.8f, 2.6f, slip)) * moving;
            float squealWant = Smooth(1.5f, 2.3f, slip) * (1f - 0.6f * Smooth(3f, 4.5f, slip)) * Smooth(1.5f, 4f, rub) * hardness;
            float skidWant = Smooth(2.4f, 4f, slip) * Smooth(2f, 6f, rub) * hardness;
            scrubLevel = Ease(scrubLevel, scrubWant, dt);
            squealLevel = Ease(squealLevel, squealWant, dt);
            skidLevel = Ease(skidLevel, skidWant, dt);

            // Louder pressed harder, and with more wheels singing.
            float gain = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, load)), 0.6f, 1.35f) * (0.75f + 0.25f * Mathf.Clamp01((sliding - 1) / 2f)) * volume;
            float pitchBase = heavy ? 0.78f : 1f;
            float rubbing = Mathf.Clamp01(rub / 15f);
            float grab = Grab();
            scrub.Set(scrubLevel * 0.6f * gain * Flutter(0, 0.18f, grab),
                pitchBase * (0.85f + 0.3f * rubbing) * Drift(0, 0.03f, grab), dt);
            squeal.Set(squealLevel * 1f * gain * Flutter(1, 0.25f, grab),
                pitchBase * (0.88f + 0.12f * Mathf.Clamp01((slip - 1f) / 2f) + 0.22f * rubbing) * Drift(1, 0.04f, grab), dt);
            skid.Set(skidLevel * 0.95f * gain * Flutter(2, 0.22f, grab),
                pitchBase * (0.8f + 0.3f * Mathf.Clamp01(rub / 20f)) * Drift(2, 0.035f, grab), dt);
        }

        // In over a tenth of a second, away over a fifth: a slide starting swells rather than switching on.
        static float Ease(float level, float want, float dt) =>
            Mathf.Lerp(level, want, 1f - Mathf.Exp(-dt / (want > level ? 0.1f : 0.2f)));

        // A smooth random value -1..1, this car's own, for a layer (each layer its own row of the noise).
        float Noise(int layer, float rate, float offset = 0f) =>
            (Mathf.PerlinNoise(seed + layer * 37.1f + offset, clock * rate) - 0.5f) * 2f;

        // The layer's pitch: a slow wander and a quicker waver, bent by a grab (down) or a let-go (up).
        float Drift(int layer, float depth, float grab) =>
            1f + depth * (0.7f * Noise(layer, 0.35f) + 0.3f * Noise(layer, 2.3f, 11f)) + 0.05f * grab;

        // The layer's loudness: flutter at a few hertz, its depth wandering too, and the grab or let-go.
        float Flutter(int layer, float depth, float grab)
        {
            float deep = depth * (0.6f + 0.4f * Noise(layer, 0.5f, 23f));
            return Mathf.Max(0.2f, 1f + deep * (0.6f * Noise(layer, 4.5f, 51f) + 0.4f * Noise(layer, 9f, 77f)) + 0.45f * grab);
        }

        // Now and then while the tyres sing: a grab (the note dips and catches, -1) or a let-go (a surge, +1), shaped
        // as a quick rise and a slower fall; nothing between.
        float Grab()
        {
            if (Loudness < 0.05f)
            {
                nextEvent = clock + Random.Range(0.2f, 0.9f);
                return 0f;
            }
            if (clock >= nextEvent)
            {
                eventAt = clock;
                eventLength = Random.Range(0.06f, 0.22f);
                eventDepth = Random.value < 0.6f ? -Random.Range(0.4f, 1f) : Random.Range(0.3f, 0.8f);
                // Rough road comes in clusters: sometimes another one right after.
                nextEvent = clock + (Random.value < 0.3f ? Random.Range(0.08f, 0.2f) : Random.Range(0.35f, 1.4f));
            }
            float age = (clock - eventAt) / eventLength;
            if (age < 0f || age > 1f) return 0f;
            float shape = age < 0.25f ? age / 0.25f : 1f - (age - 0.25f) / 0.75f;
            return eventDepth * shape * shape;
        }

        public void Silence()
        {
            scrubLevel = squealLevel = skidLevel = 0f;
            slip = rub = 0f;
            scrub.Set(0f, 1f, 0f);
            squeal.Set(0f, 1f, 0f);
            skid.Set(0f, 1f, 0f);
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// One loop of the tyre noise, played by two voices taking turns so it is never heard coming round: every
        /// 0.35-0.9 s the idle voice comes in from a random place in a random take (another take than the last, when
        /// there are several), a hair off in pitch, and the playing one fades out under it (equal power, so the level
        /// holds). The takes are seamless loops, so a voice running on past a take's end just wraps.
        /// </summary>
        sealed class Layer
        {
            const float Crossfade = 0.18f, HoldMin = 0.35f, HoldMax = 0.9f;
            readonly AudioSource[] voices = new AudioSource[2];
            readonly float[] voicePitch = { 1f, 1f };
            int live, lastTake = -1;
            float fade = 1f, hold;

            public AudioClip[] Takes { get; set; } = System.Array.Empty<AudioClip>();
            public Transform Transform { get; }

            public Layer(Transform host, string name)
            {
                var layer = new GameObject(name);
                layer.transform.SetParent(host, false);
                Transform = layer.transform;
                voices[0] = Source(layer, host);
                voices[1] = Source(layer, host);
            }

            public void Set(float volume, float pitch, float dt)
            {
                volume = Mathf.Min(volume, 1f);
                var playing = voices[live];
                var other = voices[1 - live];
                if (Takes.Length == 0) return;
                if (volume <= 0.004f)
                {
                    if (playing.isPlaying) playing.Stop();
                    if (other.isPlaying) other.Stop();
                    fade = 1f;
                    return;
                }
                if (!playing.isPlaying)
                {
                    Begin(live);
                    fade = 1f;
                }
                else if ((hold -= dt) <= 0f && fade >= 1f)
                {
                    // The turn: the idle voice in from somewhere else, this one fading out under it.
                    live = 1 - live;
                    (playing, other) = (other, playing);
                    Begin(live);
                    fade = 0f;
                }
                fade = Mathf.Min(1f, fade + dt / Crossfade);
                float angle = fade * Mathf.PI * 0.5f;
                playing.volume = volume * Mathf.Sin(angle);
                playing.pitch = pitch * voicePitch[live];
                if (fade < 1f)
                {
                    other.volume = volume * Mathf.Cos(angle);
                    other.pitch = pitch * voicePitch[1 - live];
                }
                else if (other.isPlaying)
                {
                    other.Stop();
                }
            }

            void Begin(int index)
            {
                int n = Takes.Length;
                int take = Random.Range(0, n);
                if (n > 1 && take == lastTake) take = (take + 1 + Random.Range(0, n - 1)) % n;
                lastTake = take;
                var source = voices[index];
                source.clip = Takes[take];
                source.timeSamples = Random.Range(0, source.clip.samples);
                source.volume = 0f;
                source.Play();
                voicePitch[index] = Random.Range(0.97f, 1.03f);
                hold = Random.Range(HoldMin, HoldMax);
            }
        }
    }
}
