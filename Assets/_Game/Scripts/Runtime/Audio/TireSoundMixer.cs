using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// A car's tyre noise, layered as driving simulators do it (ported from Muavin Sim): three seamless loops
    /// (<see cref="TireAudioSynth"/>) faded in over their own range of how far past their grip the tyres work, pitched
    /// by how fast the contact patch rubs over the road:
    ///   scrub  - at the edge of the grip (0.6-1 of the peak): a grainy rush, the tyre talking;
    ///   squeal - past the peak (1-2.5): the howl, rising in pitch as the slip and the rubbing grow;
    ///   skid   - sliding outright (from 1.8: locked, a big drift): a rough, chattering roar, lower.
    /// Louder as the wheel is pressed harder and as more wheels join in; quick to come in, slower to die away. A tyre
    /// letting go all at once gives a short chirp first. The sound comes from the sliding wheel (<see cref="Place"/>).
    /// <para>
    /// Like the engine, never quite steady: each layer's pitch drifts slowly on its own and its loudness flutters, and
    /// now and then the tyre grabs (a short dip and a catch in the note) or lets go (a surge) - a rough patch of
    /// road, the load shifting - at random moments, drawn per car, so a long drift doesn't loop and two cars sliding
    /// side by side don't sound alike.
    /// </para>
    /// </summary>
    public class TireSoundMixer
    {
        readonly AudioSource scrub, squeal, skid, chirp;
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
            scrub = Layer(host, "TireScrub");
            squeal = Layer(host, "TireSqueal");
            skid = Layer(host, "TireSkid");
            chirp = Layer(host, "TireChirp");
            chirp.loop = false;
            BindClips();
        }

        static AudioSource Layer(Transform host, string name)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(host, false);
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

        // The clips are synthesised in the background at start-up; hooked up as soon as they're there.
        void BindClips()
        {
            if (clipsBound || !TireAudioSynth.TryGetClips(out var scrubClip, out var squealClip, out var skidClip, out chirpClip)) return;
            scrub.clip = scrubClip;
            squeal.clip = squealClip;
            skid.clip = skidClip;
            clipsBound = true;
        }

        /// <summary>Where the sound comes from, on its host (the sliding wheel's place), eased there.</summary>
        public void Place(Vector3 localPosition, float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.15f);
            foreach (var source in new[] { scrub, squeal, skid, chirp })
                source.transform.localPosition = Vector3.Lerp(source.transform.localPosition, localPosition, k);
        }

        /// <summary>
        /// slipOverPeak: the tyre's slip over its grip (1: the peak); rubSpeed: m/s the patch rubs the road; load: how
        /// hard it's pressed (1: its share of the weight); sliding: wheels past their grip; heavy: a truck's tyres.
        /// </summary>
        public void Update(float slipOverPeak, float rubSpeed, float load, int sliding, bool heavy, float volume, float dt)
        {
            BindClips();

            surfaceScale = Mathf.MoveTowards(surfaceScale, Mathf.Max(0f, SurfaceScale), dt * 4f);
            volume *= surfaceScale;

            // Let go all at once (gripping a moment ago, well past the peak now, rubbing): the chirp.
            clock += dt;
            if (slipOverPeak < 0.85f) grippedAt = clock;
            if (slipOverPeak > 1.3f && clock - grippedAt < 0.2f && rubSpeed > 1.5f && clock - chirpedAt > 0.5f && chirpClip)
            {
                chirpedAt = clock;
                ChirpCount++;
                chirp.pitch = (heavy ? 0.78f : 1f) * Random.Range(0.92f, 1.08f);
                chirp.PlayOneShot(chirpClip, Mathf.Clamp01(0.9f * Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, load)), 0.6f, 1.3f) * volume));
            }

            // Eased: in at once, away over a quarter second (no flutter from one physics step to the next).
            slip = Mathf.MoveTowards(slip, slipOverPeak, dt * (slipOverPeak > slip ? 30f : 6f));
            rub = Mathf.MoveTowards(rub, rubSpeed, dt * (rubSpeed > rub ? 120f : 40f));

            // Heard only rubbing: a tyre standing on a slope is wound up but makes no sound.
            float moving = Smooth(0.3f, 2f, rub);
            float scrubWant = Smooth(0.6f, 1f, slip) * (1f - 0.65f * Smooth(1.3f, 2.2f, slip)) * moving;
            float squealWant = Smooth(0.95f, 1.5f, slip) * (1f - 0.6f * Smooth(2.2f, 3.4f, slip)) * Smooth(0.5f, 2.5f, rub);
            float skidWant = Smooth(1.8f, 3f, slip) * Smooth(1f, 5f, rub);
            float k = 1f - Mathf.Exp(-dt / 0.05f);
            scrubLevel = Mathf.Lerp(scrubLevel, scrubWant, k);
            squealLevel = Mathf.Lerp(squealLevel, squealWant, k);
            skidLevel = Mathf.Lerp(skidLevel, skidWant, k);

            // Louder pressed harder, and with more wheels singing.
            float gain = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, load)), 0.6f, 1.35f) * (0.75f + 0.25f * Mathf.Clamp01((sliding - 1) / 2f)) * volume;
            float pitchBase = heavy ? 0.78f : 1f;
            float rubbing = Mathf.Clamp01(rub / 15f);
            float grab = Grab();
            Set(scrub, scrubLevel * 0.6f * gain * Flutter(0, 0.18f, grab),
                pitchBase * (0.85f + 0.3f * rubbing) * Drift(0, 0.03f, grab));
            Set(squeal, squealLevel * 1f * gain * Flutter(1, 0.25f, grab),
                pitchBase * (0.88f + 0.12f * Mathf.Clamp01((slip - 1f) / 2f) + 0.22f * rubbing) * Drift(1, 0.04f, grab));
            Set(skid, skidLevel * 0.95f * gain * Flutter(2, 0.22f, grab),
                pitchBase * (0.8f + 0.3f * Mathf.Clamp01(rub / 20f)) * Drift(2, 0.035f, grab));
        }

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
            Set(scrub, 0f, 1f);
            Set(squeal, 0f, 1f);
            Set(skid, 0f, 1f);
        }

        static void Set(AudioSource source, float volume, float pitch)
        {
            volume = Mathf.Min(volume, 1f);
            source.volume = volume;
            source.pitch = pitch;
            if (!source.clip) return;
            if (volume > 0.004f && !source.isPlaying)
            {
                // From a random place in the loop: every slide starting at the same spot would be heard repeating.
                source.timeSamples = Random.Range(0, source.clip.samples);
                source.Play();
            }
            else if (volume <= 0.004f && source.isPlaying)
            {
                source.Stop();
            }
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
