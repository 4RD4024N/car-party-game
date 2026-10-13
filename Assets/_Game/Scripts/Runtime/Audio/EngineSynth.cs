using CarParty.Cars;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// A live engine voice, synthesised on the audio thread instead of a pitched loop: every cylinder firing is a
    /// pulse at the real firing rate (revs x cylinders / 2), rung through an exhaust resonance and a low-pass that
    /// opens with the load. On the throttle the engine sounds hard and bright, off it muffled. On the rev limiter
    /// the firings stop in quick bursts (the fuel cut) and the note stutters. Boosting spools up a turbo: a rising
    /// whistle over the rush of the intake, let go with a blow-off hiss. The AudioSource plays a constant 1 that
    /// this filter multiplies, so Unity's 3D panning and distance fall-off still apply.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [ExecuteAlways] // also heard in edit mode (Car Party/Engine Sound Lab)
    public class EngineSynth : MonoBehaviour
    {
        /// <summary>One engine type's character (a class: swapped whole, never half-written under the audio thread).</summary>
        public sealed class Voice
        {
            public int cylinders;
            public float idleRpm, redlineRpm;
            public float bodyHz;        // exhaust resonance at idle (rises a little with the revs)
            public float bodyQ;
            public float brightness;    // how far the low-pass opens on full load (Hz)
            public float roughness;     // random strength of each firing
            public float uneven;        // cross-plane V8 lope: every other pair of firings weaker
            public float combustion;    // share of each pulse that is noise (rasp, diesel clatter)
            public float drive;         // overdrive on load (an open exhaust's edge)
            public float level;         // loudness match between types
            public float revRange = 1f; // share of the redline actually reached (tuned by ear in the Engine Sound Lab)
            public bool electric;
        }

        public static Voice For(EngineSound sound) => sound switch
        {
            EngineSound.Sport => new Voice { cylinders = 6, idleRpm = 800f, redlineRpm = 6500f, bodyHz = 120f, bodyQ = 2.2f,
                brightness = 2600f, roughness = 0.08f, combustion = 0.1f, drive = 0.6f, level = 0.8f, revRange = 0.88f },
            EngineSound.Buzzy => new Voice { cylinders = 4, idleRpm = 1000f, redlineRpm = 7200f, bodyHz = 260f, bodyQ = 1.6f,
                brightness = 5200f, roughness = 0.18f, combustion = 0.3f, drive = 0.6f, level = 1.2f },
            // A race V10: ten firings a turn, revving to 13 000 - a smooth, sharp howl.
            EngineSound.V10 => new Voice { cylinders = 10, idleRpm = 2000f, redlineRpm = 13000f, bodyHz = 340f, bodyQ = 2.8f,
                brightness = 6000f, roughness = 0.04f, combustion = 0.08f, drive = 1.4f, level = 1.15f, revRange = 0.54f },
            EngineSound.Electric => new Voice { electric = true, idleRpm = 0f, redlineRpm = 16000f, brightness = 3000f, level = 0.9f, revRange = 0.5f },
            EngineSound.V8 => new Voice { cylinders = 8, idleRpm = 700f, redlineRpm = 6400f, bodyHz = 115f, bodyQ = 2.4f,
                brightness = 3000f, roughness = 0.1f, uneven = 0.35f, combustion = 0.12f, drive = 1.1f, level = 1.05f, revRange = 0.77f },
            EngineSound.Diesel => new Voice { cylinders = 6, idleRpm = 650f, redlineRpm = 4200f, bodyHz = 150f, bodyQ = 1.4f,
                brightness = 2400f, roughness = 0.12f, combustion = 0.45f, drive = 0.3f, level = 1.12f, revRange = 0.5f },
            _ => new Voice { cylinders = 4, idleRpm = 800f, redlineRpm = 5800f, bodyHz = 105f, bodyQ = 1.8f,
                brightness = 2200f, roughness = 0.12f, combustion = 0.15f, drive = 0.4f, level = 0.8f, revRange = 0.97f },
        };

        // Set on the main thread, read on the audio thread (plain floats: torn reads cannot happen).
        Voice voice = For(EngineSound.Standard);
        float targetRevs = 0.1f, targetLoad, targetGain;
        float rpmScale = 1f;
        public const float MinRevRange = 0.3f, MaxRevRange = 1.6f;

        // Audio thread state.
        float sampleRate = 48000f;
        float revs, load, gain;
        double firePhase, crankPhase, motorPhase, inverterPhase;
        int firingIndex;
        float pulseAge = 1f, pulseAmp, pulseTau = 0.004f;
        float bodyLow, bodyBand, lp1, lp2, dcIn, dcOut;
        double limiterPhase, turboPhase;
        float spool, whooshLow, whooshBand, blowOff, blowLow;
        bool wasBoosting;
        uint rng = 0x9E3779B9u;

        public EngineSound Sound { get; private set; } = EngineSound.Standard;
        /// <summary>On the rev limiter: the firings stutter.</summary>
        public bool Limiter { get; set; }
        /// <summary>Boosting: the turbo spools up (and blows off when it stops).</summary>
        public bool Boosting { get; set; }

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            rng ^= (uint)GetInstanceID() * 2654435761u;
            var source = GetComponent<AudioSource>();
            source.clip = UnitClip;
            source.loop = true;
            source.dopplerLevel = 0f; // the clip is a constant: nothing to shift
            source.Play();
        }

        /// <summary>
        /// The engine type, and how this car's rev range compares with the type's own (1: the same). The type's own
        /// (<see cref="Voice.revRange"/>) and the car's multiply.
        /// </summary>
        public void SetVoice(EngineSound sound, float revRange = 1f)
        {
            Sound = sound;
            voice = For(sound);
            rpmScale = Mathf.Clamp(voice.revRange * revRange, MinRevRange, MaxRevRange);
        }

        /// <summary>revs: 0 idle .. 1 redline. load: 0 off the throttle (or clutch out) .. 1 full. gain: output level.</summary>
        public void Drive(float revs01, float load01, float level)
        {
            targetRevs = Mathf.Clamp01(revs01);
            targetLoad = Mathf.Clamp01(load01);
            targetGain = Mathf.Max(0f, level);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            if (frames == 0) return;
            var v = voice;
            bool limiter = Limiter;
            bool boosting = Boosting;
            // Let go of the boost with the turbo spun up: the blow-off valve vents.
            if (wasBoosting && !boosting && spool > 0.35f) blowOff = spool;
            wasBoosting = boosting;
            // Parameters glide across the buffer: no zipper noise.
            float revsStep = (targetRevs - revs) / frames;
            float loadStep = (Mathf.MoveTowards(load, targetLoad, frames / sampleRate * 8f) - load) / frames;
            float gainStep = (targetGain - gain) / frames;
            float dt = 1f / sampleRate;

            for (int i = 0; i < frames; i++)
            {
                revs += revsStep;
                load += loadStep;
                gain += gainStep;
                float s = (v.electric ? Motor(v, dt) : Combustion(v, limiter, dt)) + Turbo(v, boosting, dt);
                int o = i * channels;
                for (int c = 0; c < channels; c++) data[o + c] *= s * gain;
            }
        }

        float Combustion(Voice v, bool limiter, float dt)
        {
            // The limiter: about 14 cuts a second, each skipping the firings for 40% of it ("brrrap").
            bool fuelCut = false;
            if (limiter)
            {
                limiterPhase += 14.0 * dt;
                if (limiterPhase >= 1.0) limiterPhase -= 1.0;
                fuelCut = limiterPhase < 0.4;
            }
            else limiterPhase = 0.5;

            float rpm = Mathf.Lerp(v.idleRpm, v.redlineRpm * rpmScale, revs);
            float fireHz = rpm / 60f * v.cylinders * 0.5f;

            // A firing: a sharp pressure pulse, decaying within a fraction of the gap to the next one.
            firePhase += fireHz * dt;
            if (firePhase >= 1.0)
            {
                firePhase -= 1.0;
                firingIndex = (firingIndex + 1) & 7;
                float lope = v.uneven > 0f && (firingIndex & 2) != 0 ? 1f - v.uneven : 1f;
                pulseAmp = fuelCut ? 0.08f : lope * (1f + v.roughness * Noise()) * (0.55f + 0.45f * load);
                pulseTau = Mathf.Clamp(0.35f / fireHz, 0.0006f, 0.012f);
                pulseAge = 0f;
            }
            pulseAge += dt;
            float env = Mathf.Exp(-pulseAge / pulseTau);
            float x = pulseAmp * env * (1f - v.combustion + v.combustion * Noise() * 1.6f);

            // The crank turning, under the firings: weight at low revs.
            crankPhase += rpm / 60f * dt;
            if (crankPhase >= 1.0) crankPhase -= 1.0;
            float crank = Mathf.Sin((float)(crankPhase * 2.0 * Mathf.PI)) * 0.18f * (1f - 0.6f * revs);

            // Exhaust: a resonant body (state-variable band-pass) and a low-pass that opens with load and revs.
            float bodyHz = v.bodyHz * (0.85f + 0.5f * revs);
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(bodyHz, sampleRate * 0.2f) / sampleRate);
            float q = 1f / v.bodyQ;
            bodyLow += f * bodyBand;
            float high = x - bodyLow - q * bodyBand;
            bodyBand += f * high;

            float cutoff = Mathf.Lerp(380f, v.brightness, Mathf.Clamp01(0.2f + 0.55f * load + 0.25f * revs));
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / sampleRate);
            lp1 += (x - lp1) * a;
            lp2 += (lp1 - lp2) * a;

            float y = lp2 * 1.1f + bodyBand * 0.9f + crank;
            // Under load the exhaust note hardens.
            float driveAmount = 1f + v.drive * load * 1.5f;
            y = Tanh(y * driveAmount) / Mathf.Sqrt(driveAmount);
            return DcBlock(y) * v.level * 1.6f;
        }

        float Motor(Voice v, float dt)
        {
            // An electric motor: a whine rising with speed, a quieter inverter tone above it, a hint of hiss.
            float motorHz = Mathf.Lerp(45f, 1100f * rpmScale, revs);
            motorPhase += motorHz * dt;
            if (motorPhase >= 1.0) motorPhase -= 1.0;
            inverterPhase += (motorHz * 3.5f + 900f) * dt;
            if (inverterPhase >= 1.0) inverterPhase -= 1.0;
            float w = (float)(motorPhase * 2.0 * Mathf.PI);
            float whine = Mathf.Sin(w) * 0.55f + Mathf.Sin(2f * w) * 0.18f + Mathf.Sin(3f * w) * 0.07f;
            float inverter = Mathf.Sin((float)(inverterPhase * 2.0 * Mathf.PI)) * 0.06f * (0.3f + load);
            float hiss = Noise() * 0.015f;
            float level = 0.35f + 0.65f * Mathf.Max(load, revs * 0.6f);
            return DcBlock((whine + inverter) * level + hiss) * v.level;
        }

        float Turbo(Voice v, bool boosting, float dt)
        {
            // Spools up over ~0.4 s, winds down a little quicker.
            spool += ((boosting ? 1f : 0f) - spool) * dt / (boosting ? 0.4f : 0.3f);
            float sound = 0f;
            if (spool > 0.002f)
            {
                // The whistle: a thin tone climbing with the spool and the revs (an electric's inverter sings higher).
                float hz = (v.electric ? 3000f : 2200f) + 2600f * spool + 900f * revs;
                turboPhase += hz * dt;
                if (turboPhase >= 1.0) turboPhase -= 1.0;
                float whistle = Mathf.Sin((float)(turboPhase * 2.0 * Mathf.PI)) * 0.1f * spool * spool;
                // The intake: air rushing in, a broad band that brightens as it spools.
                float n = Noise();
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * (700f + 1400f * spool) / sampleRate);
                whooshLow += (n - whooshLow) * a;
                whooshBand += (whooshLow - whooshBand) * 0.02f;
                float whoosh = (whooshLow - whooshBand) * 0.5f * spool;
                sound = whistle + whoosh;
            }
            if (blowOff > 0.002f)
            {
                // Blow-off: a bright hiss, quickly gone.
                float n = Noise();
                blowLow += (n - blowLow) * 0.25f;
                sound += (n - blowLow) * blowOff * 0.3f;
                blowOff *= Mathf.Exp(-dt / 0.12f);
            }
            return sound;
        }

        float DcBlock(float x)
        {
            dcOut = x - dcIn + 0.995f * dcOut;
            dcIn = x;
            return dcOut;
        }

        static float Tanh(float x)
        {
            if (x > 3f) return 1f;
            if (x < -3f) return -1f;
            float x2 = x * x;
            return x * (27f + x2) / (27f + 9f * x2);
        }

        float Random01()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 16777216f;
        }

        float Noise() => Random01() * 2f - 1f;

        static AudioClip unitClip;

        /// <summary>One second of a constant 1, for the filter to multiply.</summary>
        static AudioClip UnitClip
        {
            get
            {
                if (unitClip) return unitClip;
                int count = AudioSettings.outputSampleRate;
                var ones = new float[count];
                for (int i = 0; i < count; i++) ones[i] = 1f;
                unitClip = AudioClip.Create("EngineSynthCarrier", count, 1, count, false);
                unitClip.SetData(ones, 0);
                return unitClip;
            }
        }
    }
}
