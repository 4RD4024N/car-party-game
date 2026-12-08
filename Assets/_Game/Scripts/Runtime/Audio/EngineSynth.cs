using CarParty.Cars;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Engine synthesised on the audio thread: firing pulses through exhaust resonance, with limiter and turbo</summary>
    [RequireComponent(typeof(AudioSource))]
    [ExecuteAlways]
    public class EngineSynth : MonoBehaviour
    {
        public sealed class Voice
        {
            public int cylinders;
            public float idleRpm, redlineRpm;
            public float bodyHz;        // exhaust resonance at idle (rises a little with the revs)
            public float bodyQ;
            public float brightness;    // how far the low-pass opens on full load (Hz)
            public float roughness;
            public float uneven;        // cross-plane V8 lope: every other pair of firings weaker
            public float combustion;    // share of each pulse that is noise (rasp, diesel clatter)
            public float drive;
            public float level;
            public float revRange = 1f; // share of the redline actually reached (tuned by ear in the Engine Sound Lab)
            public bool electric;
            public float sub;           // the low thump under the note: the firings' fundamental, low-passed
            public float imbalance;     // how much the cylinders differ from each other (strength and timing)
            public float jitter;
            public float wander;
            public float misfire;
            public float pipeMs;        // the exhaust pipe: a firing's wave comes back from its open end this late (ms)
            public float intake;
        }

        // high voices taken 20% lower, they were shrill
        const float HighVoiceDepth = 0.8f;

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
            EngineSound.Sport => new Voice { cylinders = 6, idleRpm = 750f, redlineRpm = 6500f, bodyHz = 88f, bodyQ = 2.2f,
                brightness = 1900f, roughness = 0.1f, combustion = 0.08f, drive = 0.7f, level = 0.85f, revRange = 0.82f,
                sub = 0.5f, imbalance = 0.1f, jitter = 0.025f, wander = 0.015f, pipeMs = 4.5f, intake = 0.25f },
            EngineSound.Buzzy => Deepened(HighVoiceDepth, new Voice { cylinders = 4, idleRpm = 900f, redlineRpm = 6800f, bodyHz = 150f, bodyQ = 1.6f,
                brightness = 2900f, roughness = 0.22f, combustion = 0.25f, drive = 0.6f, level = 1.1f, revRange = 0.9f,
                sub = 0.35f, imbalance = 0.22f, jitter = 0.05f, wander = 0.03f, misfire = 0.02f, pipeMs = 3.5f, intake = 0.3f }),
            EngineSound.V10 => Deepened(HighVoiceDepth, new Voice { cylinders = 10, idleRpm = 1600f, redlineRpm = 12000f, bodyHz = 220f, bodyQ = 2.6f,
                brightness = 4200f, roughness = 0.06f, combustion = 0.06f, drive = 1.3f, level = 1.1f, revRange = 0.52f,
                sub = 0.3f, imbalance = 0.06f, jitter = 0.015f, wander = 0.01f, pipeMs = 3f, intake = 0.2f }),
            EngineSound.Electric => Deepened(HighVoiceDepth, new Voice { electric = true, idleRpm = 0f, redlineRpm = 16000f, brightness = 3000f, level = 0.9f, revRange = 0.5f }),
            // cross-plane V8: uneven firings give the lope
            EngineSound.V8 => new Voice { cylinders = 8, idleRpm = 650f, redlineRpm = 6200f, bodyHz = 78f, bodyQ = 2.4f,
                brightness = 2000f, roughness = 0.14f, uneven = 0.4f, combustion = 0.1f, drive = 1.2f, level = 1.05f, revRange = 0.72f,
                sub = 0.8f, imbalance = 0.2f, jitter = 0.04f, wander = 0.03f, misfire = 0.015f, pipeMs = 6f, intake = 0.2f },
            EngineSound.Diesel => new Voice { cylinders = 6, idleRpm = 600f, redlineRpm = 4000f, bodyHz = 100f, bodyQ = 1.4f,
                brightness = 1700f, roughness = 0.16f, combustion = 0.4f, drive = 0.35f, level = 1.1f, revRange = 0.5f,
                sub = 0.6f, imbalance = 0.15f, jitter = 0.035f, wander = 0.02f, pipeMs = 7f, intake = 0.15f },
            _ => new Voice { cylinders = 4, idleRpm = 750f, redlineRpm = 5800f, bodyHz = 75f, bodyQ = 1.8f,
                brightness = 1500f, roughness = 0.16f, combustion = 0.12f, drive = 0.5f, level = 0.85f, revRange = 0.9f,
                sub = 0.55f, imbalance = 0.18f, jitter = 0.04f, wander = 0.025f, misfire = 0.01f, pipeMs = 5f, intake = 0.2f },
        };

        // main thread writes, audio thread reads (plain floats, no torn reads)
        Voice voice = For(EngineSound.Standard);
        float targetRevs = 0.1f, targetLoad, targetGain;
        float rpmScale = 1f;
        public const float MinRevRange = 0.3f, MaxRevRange = 1.6f;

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
        const int MaxCylinders = 12;
        readonly float[] cylinderAmp = new float[MaxCylinders], cylinderTiming = new float[MaxCylinders];
        float nextFire = 1f;
        float wander, wanderTarget, wanderTimer;
        double cyclePhase;
        float sub1, sub2;
        // firings delayed, sized for the longest pipe at 96 kHz
        readonly float[] pipe = new float[1024];
        int pipeWrite;
        float intakeLow, intakeHigh;
        float growlLow, growlBand, boomLow, boomBand;
        // what keeps it from sounding like a tone generator: revs that never hold quite still, the machine's own noise
        // (valve gear ticking with each firing, belts and fan whirring), two resonances that stay put while the note
        // climbs (the car's body and pipes do not change size with the revs), and the sound coming back off the road
        float flutter, flutterTarget, flutterTimer;
        float tickAge = 1f, tickAmp, mechLow, mechBand, whirrLow, whirrSlow;
        float boxLow, boxBand, honkLow, honkBand;
        float whistleDrift;
        readonly float[] room = new float[8192];
        int roomWrite, roomTap1 = 1, roomTap2 = 1, roomTap3 = 1;
        float roomLow, roomA = 0.3f, mechA = 0.2f, mechB = 0.5f, whirrA = 0.1f;

        public EngineSound Sound { get; private set; } = EngineSound.Standard;
        public bool Limiter { get; set; }
        public bool Boosting { get; set; }

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            rng ^= (uint)GetEntityId().GetHashCode() * 2654435761u;
            Shape(voice);
            var source = GetComponent<AudioSource>();
            source.clip = UnitClip;
            source.loop = true;
            source.dopplerLevel = 0f;
            source.Play();
        }

        public void SetVoice(EngineSound sound, float revRange = 1f, float depth = 1f)
        {
            Sound = sound;
            var next = Deepened(Mathf.Clamp(depth, 0.6f, 1.4f), For(sound));
            Shape(next);
            voice = next;
            rpmScale = Mathf.Clamp(voice.revRange * revRange, MinRevRange, MaxRevRange);
        }

        // seeded per entity so a car sounds the same each time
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
            if (wasBoosting && !boosting && spool > 0.35f) blowOff = spool;
            wasBoosting = boosting;
            // glide across the buffer, no zipper noise
            float revsStep = (targetRevs - revs) / frames;
            float loadStep = (Mathf.MoveTowards(load, targetLoad, frames / sampleRate * 8f) - load) / frames;
            float gainStep = (targetGain - gain) / frames;
            float dt = 1f / sampleRate;
            // off the road under the car, then off whatever is near: three quiet, duller copies a few milliseconds late
            roomTap1 = Mathf.Clamp((int)(0.0061f * sampleRate), 1, room.Length - 1);
            roomTap2 = Mathf.Clamp((int)(0.0137f * sampleRate), 1, room.Length - 1);
            roomTap3 = Mathf.Clamp((int)(0.0263f * sampleRate), 1, room.Length - 1);
            roomA = 1f - Mathf.Exp(-2f * Mathf.PI * 2600f / sampleRate);
            mechA = 1f - Mathf.Exp(-2f * Mathf.PI * 1700f / sampleRate);
            mechB = 1f - Mathf.Exp(-2f * Mathf.PI * 5200f / sampleRate);
            whirrA = 1f - Mathf.Exp(-2f * Mathf.PI * 850f / sampleRate);

            for (int i = 0; i < frames; i++)
            {
                revs += revsStep;
                load += loadStep;
                gain += gainStep;
                float s = (v.electric ? Motor(v, dt) : Combustion(v, limiter, dt)) + Turbo(v, boosting, dt);
                roomLow += (s - roomLow) * roomA;
                room[roomWrite] = roomLow;
                s += 0.17f * room[(roomWrite - roomTap1 + room.Length) % room.Length]
                     - 0.11f * room[(roomWrite - roomTap2 + room.Length) % room.Length]
                     + 0.07f * room[(roomWrite - roomTap3 + room.Length) % room.Length];
                roomWrite = (roomWrite + 1) % room.Length;
                int o = i * channels;
                for (int c = 0; c < channels; c++) data[o + c] *= s * gain;
            }
        }

        float Combustion(Voice v, bool limiter, float dt)
        {
            // limiter: ~14 cuts a second, each skipping 40% of it
            bool fuelCut = false;
            if (limiter)
            {
                limiterPhase += 14.0 * dt;
                if (limiterPhase >= 1.0) limiterPhase -= 1.0;
                fuelCut = limiterPhase < 0.4;
            }
            else limiterPhase = 0.5;

            // idle hunting: revs drift to a new random point every 0.1-0.4 s, mostly at idle
            wanderTimer -= dt;
            if (wanderTimer <= 0f)
            {
                wanderTarget = Noise();
                wanderTimer = 0.1f + 0.3f * Random01();
            }
            wander += (wanderTarget - wander) * Mathf.Min(1f, dt * 5f);
            float drift = v.wander * wander * (1f - 0.7f * revs) * (1f - 0.5f * load);
            // and all the way up the revs never sit dead still: the driveline winds and unwinds a few times a second
            flutterTimer -= dt;
            if (flutterTimer <= 0f)
            {
                flutterTarget = Noise();
                flutterTimer = 0.06f + 0.2f * Random01();
            }
            flutter += (flutterTarget - flutter) * Mathf.Min(1f, dt * 14f);
            drift += 0.0045f * flutter * (0.35f + 0.65f * load);

            float rpm = Mathf.Lerp(v.idleRpm, v.redlineRpm * rpmScale, revs) * (1f + drift);
            float fireHz = rpm / 60f * v.cylinders * 0.5f;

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
                // no two burns are the same length
                pulseTau = Mathf.Clamp(0.35f / fireHz, 0.0006f, 0.012f) * (1f + 0.18f * Noise());
                pulseAge = 0f;
                tickAge = 0f;
                tickAmp = fuelCut ? 0.3f : 0.55f + 0.45f * Random01();
            }
            pulseAge += dt;
            tickAge += dt;
            // rounded attack, the click turned buzzy high up; 1.45 offsets the lower peak
            float env = 1.45f * Mathf.Exp(-pulseAge / pulseTau) * (1f - Mathf.Exp(-pulseAge / (pulseTau * 0.2f)));
            float x = pulseAmp * env * (1f - v.combustion + v.combustion * Noise() * 1.6f);

            // pipe echo: the wave returns inverted from the open end, a comb of notches
            int delay = Mathf.Clamp((int)(v.pipeMs * 0.001f * sampleRate), 1, pipe.Length - 1);
            pipe[pipeWrite] = x;
            x -= 0.45f * pipe[(pipeWrite - delay + pipe.Length) % pipe.Length];
            pipeWrite = (pipeWrite + 1) % pipe.Length;

            // crank and full-cycle lump, strongest at low revs
            crankPhase += rpm / 60f * dt;
            if (crankPhase >= 1.0) crankPhase -= 1.0;
            cyclePhase += rpm / 120f * dt;
            if (cyclePhase >= 1.0) cyclePhase -= 1.0;
            float lowWeight = 1f - 0.7f * revs;
            // quieter than it was and never steady: a pure tone held under the note is what a synthesiser sounds like
            float crank = (Mathf.Sin((float)(crankPhase * 2.0 * Mathf.PI)) * 0.13f
                           + Mathf.Sin((float)(cyclePhase * 2.0 * Mathf.PI)) * (0.04f + 0.5f * v.imbalance))
                          * lowWeight * (0.75f + 0.25f * wander + 0.2f * flutter);

            float subA = 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Clamp(fireHz * 1.2f, 30f, 220f) / sampleRate);
            sub1 += (x - sub1) * subA;
            sub2 += (sub1 - sub2) * subA;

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

            // muffler resonance at ~2.7x the first, the growl under load
            float growlHz = Mathf.Min(v.bodyHz * 2.7f * (0.8f + 0.6f * revs) * (1f + drift), sampleRate * 0.15f);
            float gf = 2f * Mathf.Sin(Mathf.PI * growlHz / sampleRate);
            growlLow += gf * growlBand;
            float growlHigh = x - growlLow - 0.33f * growlBand;
            growlBand += gf * growlHigh;

            // body boom at half the exhaust note, swells when the firing rate passes it
            float boomHz = v.bodyHz * 0.55f;
            float bf = 2f * Mathf.Sin(Mathf.PI * boomHz / sampleRate);
            boomLow += bf * boomBand;
            float boomHigh = sub2 - boomLow - 0.22f * boomBand;
            boomBand += bf * boomHigh;

            // the car itself: a boxy resonance and a nasal one that do not move with the revs, so the note climbs
            // through them instead of carrying its whole colour up with it
            float boxF = 2f * Mathf.Sin(Mathf.PI * Mathf.Clamp(v.bodyHz * 3.4f, 240f, 520f) / sampleRate);
            boxLow += boxF * boxBand;
            boxBand += boxF * (x - boxLow - 0.3f * boxBand);
            float honkF = 2f * Mathf.Sin(Mathf.PI * Mathf.Clamp(v.bodyHz * 9f, 700f, 1500f) / sampleRate);
            honkLow += honkF * honkBand;
            honkBand += honkF * (x - honkLow - 0.4f * honkBand);

            float y = lp2 * 1.1f + bodyBand * 0.9f + crank + sub2 * v.sub * 3f
                      + growlBand * 0.15f * (0.25f + 0.75f * load)
                      + boomBand * 0.25f * v.sub * lowWeight
                      + boxBand * 0.11f * (0.45f + 0.55f * load)
                      + honkBand * 0.05f * (0.3f + 0.7f * load);

            float n = Noise();
            intakeLow += (n - intakeLow) * 0.11f;
            intakeHigh += (intakeLow - intakeHigh) * 0.025f;
            y += (intakeLow - intakeHigh) * v.intake * load * (0.35f + 0.65f * env) * 0.9f;

            float driveAmount = 1f + v.drive * load * 1.5f;
            y = Tanh(y * driveAmount) / Mathf.Sqrt(driveAmount);

            // the machine under the exhaust note: a tick of valve gear and injectors with every firing, and the steady
            // whirr of belts and fan, both rising with the revs. Quiet, and after the drive so it is not crushed into the note
            float hiss = Noise();
            mechLow += (hiss - mechLow) * mechA;
            mechBand += (hiss - mechLow - mechBand) * mechB;
            float tick = tickAmp * Mathf.Exp(-tickAge / 0.0011f);
            whirrLow += (hiss - whirrLow) * whirrA;
            whirrSlow += (whirrLow - whirrSlow) * 0.004f;
            float machine = mechBand * tick * (0.035f + 0.11f * v.combustion) * (0.2f + 0.8f * revs)
                            + (whirrLow - whirrSlow) * 0.11f * (0.15f + 0.85f * revs);
            return (DcBlock(y) + machine) * v.level * 1.6f;
        }

        float Motor(Voice v, float dt)
        {
            float motorHz = Mathf.Lerp(30f, 800f * rpmScale, revs);
            motorPhase += motorHz * dt;
            if (motorPhase >= 1.0) motorPhase -= 1.0;
            inverterPhase += (motorHz * 3.5f + 900f) * dt;
            if (inverterPhase >= 1.0) inverterPhase -= 1.0;
            float w = (float)(motorPhase * 2.0 * Mathf.PI);
            // the gears' teeth are not perfect: the whine wavers a little, has an off-pitch partial from the reduction
            // gear, and the air and tyres hiss under it
            float hiss = Noise();
            whirrLow += (hiss - whirrLow) * whirrA;
            whirrSlow += (whirrLow - whirrSlow) * 0.004f;
            float rough = whirrLow - whirrSlow;
            float whine = Mathf.Sin(w + rough * 0.5f) * 0.5f + Mathf.Sin(2f * w) * 0.18f + Mathf.Sin(3f * w + rough) * 0.07f
                          + Mathf.Sin(7.31f * w) * 0.035f * (0.3f + 0.7f * load);
            float inverter = Mathf.Sin((float)(inverterPhase * 2.0 * Mathf.PI)) * 0.06f * (0.3f + load);
            float level = 0.35f + 0.65f * Mathf.Max(load, revs * 0.6f);
            return DcBlock((whine * (1f + 0.5f * rough) + inverter) * level + hiss * 0.012f + rough * 0.06f * (0.2f + 0.8f * revs)) * v.level;
        }

        float Turbo(Voice v, bool boosting, float dt)
        {
            // ~0.4 s up, a little quicker down
            spool += ((boosting ? 1f : 0f) - spool) * dt / (boosting ? 0.4f : 0.3f);
            float sound = 0f;
            if (spool > 0.002f)
            {
                float n = Noise();
                // the whistle wavers and breathes: a held pure tone is a test signal, not a compressor
                whistleDrift += (n - whistleDrift) * 0.0015f;
                float hz = ((v.electric ? 2400f : 1600f) + 2000f * spool + 700f * revs) * (1f + 0.5f * whistleDrift);
                turboPhase += hz * dt;
                if (turboPhase >= 1.0) turboPhase -= 1.0;
                float whistle = Mathf.Sin((float)(turboPhase * 2.0 * Mathf.PI)) * 0.075f * spool * spool * (1f + 8f * whistleDrift);
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * (700f + 1400f * spool) / sampleRate);
                whooshLow += (n - whooshLow) * a;
                whooshBand += (whooshLow - whooshBand) * 0.02f;
                float whoosh = (whooshLow - whooshBand) * 0.5f * spool;
                sound = whistle + whoosh;
            }
            if (blowOff > 0.002f)
            {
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

        // constant 1 for the filter to multiply, so 3D panning and fall-off still apply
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
