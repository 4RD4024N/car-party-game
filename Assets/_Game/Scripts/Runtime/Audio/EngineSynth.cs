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
    [ExecuteAlways] // also heard in edit mode (Car Party/Cars/Engine Sound Lab)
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
            public float sub;           // the low thump under the note: the firings' fundamental, low-passed
            public float imbalance;     // how much the cylinders differ from each other (strength and timing)
            public float jitter;        // random timing of each firing (share of the gap to the next)
            public float wander;        // idle hunting: how far the revs drift about on their own
            public float misfire;       // chance of a weak firing at idle, off the throttle
            public float pipeMs;        // the exhaust pipe: a firing's wave comes back from its open end this late (ms)
            public float intake;        // the intake's breath under load: a rush of air pulsing with the firings
        }

        /// <summary>The high voices (the small four, the race V10, the electric whine) taken 20% lower: they were shrill.</summary>
        const float HighVoiceDepth = 0.8f;

        /// <summary>
        /// A voice made deeper (below 1: bigger, lower and heavier - slower firings, a longer pipe, more thump) or
        /// higher (above 1).
        /// </summary>
        static Voice Deepened(float depth, Voice v)
        {
            if (Mathf.Approximately(depth, 1f)) return v;
            v.idleRpm *= depth;
            v.redlineRpm *= depth;
            v.bodyHz *= depth;
            v.brightness *= depth;
            v.pipeMs /= depth;
            v.sub *= 1f + 2f * (1f - depth);
            return v;
        }

        public static Voice For(EngineSound sound) => sound switch
        {
            // A straight six: the smoothest of them, a low, even hum that hardens into a rasp.
            EngineSound.Sport => new Voice { cylinders = 6, idleRpm = 750f, redlineRpm = 6500f, bodyHz = 88f, bodyQ = 2.2f,
                brightness = 1900f, roughness = 0.1f, combustion = 0.08f, drive = 0.7f, level = 0.85f, revRange = 0.82f,
                sub = 0.5f, imbalance = 0.1f, jitter = 0.025f, wander = 0.015f, pipeMs = 4.5f, intake = 0.25f },
            // A small rasping four: still the highest of them, but with a throat under it.
            EngineSound.Buzzy => Deepened(HighVoiceDepth, new Voice { cylinders = 4, idleRpm = 900f, redlineRpm = 6800f, bodyHz = 150f, bodyQ = 1.6f,
                brightness = 2900f, roughness = 0.22f, combustion = 0.25f, drive = 0.6f, level = 1.1f, revRange = 0.9f,
                sub = 0.35f, imbalance = 0.22f, jitter = 0.05f, wander = 0.03f, misfire = 0.02f, pipeMs = 3.5f, intake = 0.3f }),
            // A race V10: ten firings a turn - a smooth howl, now from the chest instead of the nose.
            EngineSound.V10 => Deepened(HighVoiceDepth, new Voice { cylinders = 10, idleRpm = 1600f, redlineRpm = 12000f, bodyHz = 220f, bodyQ = 2.6f,
                brightness = 4200f, roughness = 0.06f, combustion = 0.06f, drive = 1.3f, level = 1.1f, revRange = 0.52f,
                sub = 0.3f, imbalance = 0.06f, jitter = 0.015f, wander = 0.01f, pipeMs = 3f, intake = 0.2f }),
            EngineSound.Electric => Deepened(HighVoiceDepth, new Voice { electric = true, idleRpm = 0f, redlineRpm = 16000f, brightness = 3000f, level = 0.9f, revRange = 0.5f }),
            // A cross-plane V8: the deepest, its firings uneven - the lope, the burble at idle.
            EngineSound.V8 => new Voice { cylinders = 8, idleRpm = 650f, redlineRpm = 6200f, bodyHz = 78f, bodyQ = 2.4f,
                brightness = 2000f, roughness = 0.14f, uneven = 0.4f, combustion = 0.1f, drive = 1.2f, level = 1.05f, revRange = 0.72f,
                sub = 0.8f, imbalance = 0.2f, jitter = 0.04f, wander = 0.03f, misfire = 0.015f, pipeMs = 6f, intake = 0.2f },
            // A diesel six: low clatter over a heavy drone.
            EngineSound.Diesel => new Voice { cylinders = 6, idleRpm = 600f, redlineRpm = 4000f, bodyHz = 100f, bodyQ = 1.4f,
                brightness = 1700f, roughness = 0.16f, combustion = 0.4f, drive = 0.35f, level = 1.1f, revRange = 0.5f,
                sub = 0.6f, imbalance = 0.15f, jitter = 0.035f, wander = 0.02f, pipeMs = 7f, intake = 0.15f },
            // An ordinary four: a low, slightly lumpy thrum.
            _ => new Voice { cylinders = 4, idleRpm = 750f, redlineRpm = 5800f, bodyHz = 75f, bodyQ = 1.8f,
                brightness = 1500f, roughness = 0.16f, combustion = 0.12f, drive = 0.5f, level = 0.85f, revRange = 0.9f,
                sub = 0.55f, imbalance = 0.18f, jitter = 0.04f, wander = 0.025f, misfire = 0.01f, pipeMs = 5f, intake = 0.2f },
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
        // Each cylinder its own: a little stronger or weaker, a little early or late (drawn per engine, see Shape).
        const int MaxCylinders = 12;
        readonly float[] cylinderAmp = new float[MaxCylinders], cylinderTiming = new float[MaxCylinders];
        float nextFire = 1f;
        float wander, wanderTarget, wanderTimer;
        double cyclePhase;
        float sub1, sub2;
        // The exhaust pipe's echo: the firings, delayed (a ring buffer long enough for the longest pipe at 96 kHz).
        readonly float[] pipe = new float[1024];
        int pipeWrite;
        // The intake: noise band-passed (two one-poles).
        float intakeLow, intakeHigh;
        // The muffler's second resonance (a growl in the mids, opening with load) and the body's boom (a low drone that
        // swells as the firings pass the cabin's own note): two more state-variable band-passes.
        float growlLow, growlBand, boomLow, boomBand;

        public EngineSound Sound { get; private set; } = EngineSound.Standard;
        /// <summary>On the rev limiter: the firings stutter.</summary>
        public bool Limiter { get; set; }
        /// <summary>Boosting: the turbo spools up (and blows off when it stops).</summary>
        public bool Boosting { get; set; }

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            rng ^= (uint)GetEntityId().GetHashCode() * 2654435761u;
            Shape(voice);
            var source = GetComponent<AudioSource>();
            source.clip = UnitClip;
            source.loop = true;
            source.dopplerLevel = 0f; // the clip is a constant: nothing to shift
            source.Play();
        }

        /// <summary>
        /// The engine type, how this car's rev range compares with the type's own (1: the same; the type's own
        /// <see cref="Voice.revRange"/> and the car's multiply), and how deep this car's engine is against its type
        /// (below 1: bigger, lower and heavier - slower firings, a longer pipe, more thump; above 1: smaller, higher).
        /// </summary>
        public void SetVoice(EngineSound sound, float revRange = 1f, float depth = 1f)
        {
            Sound = sound;
            var next = Deepened(Mathf.Clamp(depth, 0.6f, 1.4f), For(sound));
            Shape(next);
            voice = next;
            rpmScale = Mathf.Clamp(voice.revRange * revRange, MinRevRange, MaxRevRange);
        }

        /// <summary>
        /// This engine's own unevenness: every cylinder a little off the others in strength and timing, drawn once per
        /// engine (and the same each time for the same car), so the note has a pattern of its own that repeats every
        /// cycle - what makes a real engine lumpy, unlike a clean tone.
        /// </summary>
        void Shape(Voice v)
        {
            var random = new System.Random(GetEntityId().GetHashCode());
            for (int c = 0; c < MaxCylinders; c++)
            {
                cylinderAmp[c] = 1f + v.imbalance * (float)(random.NextDouble() * 2.0 - 1.0);
                cylinderTiming[c] = v.imbalance * 0.25f * (float)(random.NextDouble() * 2.0 - 1.0);
            }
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

            // Idle hunting: the revs drift about on their own, gliding to a new random point every 0.1-0.4 s; most at
            // idle and off the throttle, hardly at all high up.
            wanderTimer -= dt;
            if (wanderTimer <= 0f)
            {
                wanderTarget = Noise();
                wanderTimer = 0.1f + 0.3f * Random01();
            }
            wander += (wanderTarget - wander) * Mathf.Min(1f, dt * 5f);
            float drift = v.wander * wander * (1f - 0.7f * revs) * (1f - 0.5f * load);

            float rpm = Mathf.Lerp(v.idleRpm, v.redlineRpm * rpmScale, revs) * (1f + drift);
            float fireHz = rpm / 60f * v.cylinders * 0.5f;

            // A firing: a sharp pressure pulse, decaying within a fraction of the gap to the next one. Each cylinder
            // fires with its own strength and a little early or late, every firing jittered a little more; now and then
            // at idle one barely catches.
            firePhase += fireHz * dt;
            if (firePhase >= nextFire)
            {
                firePhase -= nextFire;
                firingIndex = (firingIndex + 1) % Mathf.Clamp(v.cylinders, 1, MaxCylinders);
                nextFire = Mathf.Max(0.5f, 1f + cylinderTiming[firingIndex] + v.jitter * Noise());
                float lope = v.uneven > 0f && (firingIndex & 2) != 0 ? 1f - v.uneven : 1f;
                bool misfire = Random01() < v.misfire * (1f - load) * (1f - revs);
                pulseAmp = fuelCut ? 0.08f
                    : lope * cylinderAmp[firingIndex] * (1f + v.roughness * Noise()) * (0.55f + 0.45f * load) * (misfire ? 0.2f : 1f);
                pulseTau = Mathf.Clamp(0.35f / fireHz, 0.0006f, 0.012f);
                pulseAge = 0f;
            }
            pulseAge += dt;
            // A pressure wave builds over a fraction of a millisecond rather than jumping: a rounder, warmer firing
            // without the click (which turned buzzy high up).
            // (1.45: the rounded pulse peaks at about 0.7 of the sharp one.)
            float env = 1.45f * Mathf.Exp(-pulseAge / pulseTau) * (1f - Mathf.Exp(-pulseAge / (pulseTau * 0.2f)));
            float x = pulseAmp * env * (1f - v.combustion + v.combustion * Noise() * 1.6f);

            // The pipe: each firing's wave comes back inverted from the open end - the hollow, tubular colour of an
            // exhaust (a comb of notches rather than a clean tone).
            int delay = Mathf.Clamp((int)(v.pipeMs * 0.001f * sampleRate), 1, pipe.Length - 1);
            pipe[pipeWrite] = x;
            x -= 0.45f * pipe[(pipeWrite - delay + pipe.Length) % pipe.Length];
            pipeWrite = (pipeWrite + 1) % pipe.Length;

            // The crank turning, under the firings: weight at low revs. And the whole cycle (two turns), heard as the
            // cylinders' differences add up: the slow lump of an idling engine.
            crankPhase += rpm / 60f * dt;
            if (crankPhase >= 1.0) crankPhase -= 1.0;
            cyclePhase += rpm / 120f * dt;
            if (cyclePhase >= 1.0) cyclePhase -= 1.0;
            float lowWeight = 1f - 0.7f * revs;
            float crank = Mathf.Sin((float)(crankPhase * 2.0 * Mathf.PI)) * 0.25f * lowWeight
                          + Mathf.Sin((float)(cyclePhase * 2.0 * Mathf.PI)) * (0.04f + 0.5f * v.imbalance) * lowWeight;

            // The thump under the note: the firings themselves, low-passed just above their own rate.
            float subA = 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Clamp(fireHz * 1.2f, 30f, 220f) / sampleRate);
            sub1 += (x - sub1) * subA;
            sub2 += (sub1 - sub2) * subA;

            // Exhaust: a resonant body (state-variable band-pass), drifting with the revs, and a low-pass that opens
            // with load and revs.
            float bodyHz = v.bodyHz * (0.85f + 0.5f * revs) * (1f + drift);
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(bodyHz, sampleRate * 0.2f) / sampleRate);
            float q = 1f / v.bodyQ;
            bodyLow += f * bodyBand;
            float high = x - bodyLow - q * bodyBand;
            bodyBand += f * high;

            float cutoff = Mathf.Lerp(260f, v.brightness, Mathf.Clamp01(0.15f + 0.55f * load + 0.25f * revs));
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / sampleRate);
            lp1 += (x - lp1) * a;
            lp2 += (lp1 - lp2) * a;

            // The muffler: a second, higher resonance (about 2.7 times the first), gliding with the revs - the throaty
            // growl of a real exhaust under load, almost gone off the throttle.
            float growlHz = Mathf.Min(v.bodyHz * 2.7f * (0.8f + 0.6f * revs) * (1f + drift), sampleRate * 0.15f);
            float gf = 2f * Mathf.Sin(Mathf.PI * growlHz / sampleRate);
            growlLow += gf * growlBand;
            float growlHigh = x - growlLow - 0.33f * growlBand;
            growlBand += gf * growlHigh;

            // The body's boom: a narrow low resonance at half the exhaust's note. It hums along under the firings and
            // swells when their rate passes it - the drone felt in the chest at low revs.
            float boomHz = v.bodyHz * 0.55f;
            float bf = 2f * Mathf.Sin(Mathf.PI * boomHz / sampleRate);
            boomLow += bf * boomBand;
            float boomHigh = sub2 - boomLow - 0.22f * boomBand;
            boomBand += bf * boomHigh;

            float y = lp2 * 1.1f + bodyBand * 0.9f + crank + sub2 * v.sub * 3f
                      + growlBand * 0.15f * (0.25f + 0.75f * load)
                      + boomBand * 0.25f * v.sub * lowWeight;

            // The intake breathing under load: air rushing in, a band of noise, pulsing with each firing.
            float n = Noise();
            intakeLow += (n - intakeLow) * 0.11f;            // below ~850 Hz
            intakeHigh += (intakeLow - intakeHigh) * 0.025f; // less below ~180 Hz
            y += (intakeLow - intakeHigh) * v.intake * load * (0.35f + 0.65f * env) * 0.9f;

            // Under load the exhaust note hardens.
            float driveAmount = 1f + v.drive * load * 1.5f;
            y = Tanh(y * driveAmount) / Mathf.Sqrt(driveAmount);
            return DcBlock(y) * v.level * 1.6f;
        }

        float Motor(Voice v, float dt)
        {
            // An electric motor: a whine rising with speed, a quieter inverter tone above it, a hint of hiss.
            float motorHz = Mathf.Lerp(30f, 800f * rpmScale, revs);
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
                float hz = (v.electric ? 2400f : 1600f) + 2000f * spool + 700f * revs;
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
