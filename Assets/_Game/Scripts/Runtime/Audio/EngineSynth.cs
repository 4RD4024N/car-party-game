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
        // turbo: boost pressure, the turbine's own spin (runs on after the pressure is dumped), the blow-off's hiss
        float spool, turbine, turboRevs, whooshLow, whooshBand, blowOff, blowLow, blowBand;
        bool dumped;
        double twinPhase;
        float flutterPhase;
        TurboShape turboShape = TurboShape.Generic;

        // one turbo's character: where boost comes in, how slow it builds, how the wheel whistles and how the valve dumps
        struct TurboShape
        {
            public float onLo, onHi;       // revs where pressure starts and is full
            public float lagLow, lagHigh;  // seconds to build at low and high revs
            public float hzBase, hzRange;  // whistle pitch idle wheel .. full speed
            public float whistle, twin;    // whistle level; twin > 0 a second wheel this much higher
            public float whoosh;           // intake rush under boost
            public float bov, bovHz, bovTau; // valve level, band (low: vented back inside, muffled), length
            public float flutter;          // compressor flutter on lift (a soft valve lets some through)

            public static readonly TurboShape Generic = new TurboShape
            { onLo = 0.18f, onHi = 0.62f, lagLow = 1.1f, lagHigh = 0.35f, hzBase = 1500f, hzRange = 4200f, whistle = 0.05f,
              whoosh = 0.3f, bov = 0.45f, bovHz = 2200f, bovTau = 0.22f };

            public static TurboShape For(TurboVoice voice)
            {
                var t = Generic;
                switch (voice)
                {
                    case TurboVoice.BigSingle: // Garrett T3 on a 2.0 16v: nothing low, then it hits; deep loud wheel, sharp dump
                        t.onLo = 0.3f; t.onHi = 0.72f; t.lagLow = 1.6f; t.lagHigh = 0.5f; t.hzBase = 1150f; t.hzRange = 3500f;
                        t.whistle = 0.065f; t.whoosh = 0.34f; t.bov = 0.5f; t.bovHz = 1900f; t.bovTau = 0.27f; break;
                    case TurboVoice.SmallSingle: // SR20DET's T25: quick and high-pitched, loud open valve "pssh"
                        t.onLo = 0.22f; t.onHi = 0.6f; t.lagLow = 0.95f; t.lagHigh = 0.3f; t.hzBase = 1750f; t.hzRange = 4600f;
                        t.whistle = 0.055f; t.whoosh = 0.27f; t.bov = 0.62f; t.bovHz = 2700f; t.bovTau = 0.19f; break;
                    case TurboVoice.TwinModern: // twin VTG on a flat six: almost no lag, faint twin whine, valve vents inside
                        t.onLo = 0.08f; t.onHi = 0.4f; t.lagLow = 0.45f; t.lagHigh = 0.2f; t.hzBase = 2100f; t.hzRange = 3800f;
                        t.whistle = 0.022f; t.twin = 0.07f; t.whoosh = 0.2f; t.bov = 0.14f; t.bovHz = 850f; t.bovTau = 0.15f; break;
                    case TurboVoice.SmallModern: // K03 on a 2.0 TFSI: early boost, thin quiet whistle, soft diverter with a flutter
                        t.onLo = 0.12f; t.onHi = 0.45f; t.lagLow = 0.55f; t.lagHigh = 0.22f; t.hzBase = 2400f; t.hzRange = 4400f;
                        t.whistle = 0.022f; t.whoosh = 0.18f; t.bov = 0.12f; t.bovHz = 1000f; t.bovTau = 0.13f; t.flutter = 0.45f; break;
                    case TurboVoice.Rally: // big rally turbo on a boxer four: late and heavy, loud low whistle, long dump
                        t.onLo = 0.25f; t.onHi = 0.66f; t.lagLow = 1.25f; t.lagHigh = 0.4f; t.hzBase = 1300f; t.hzRange = 3800f;
                        t.whistle = 0.07f; t.whoosh = 0.38f; t.bov = 0.55f; t.bovHz = 1800f; t.bovTau = 0.32f; break;
                    case TurboVoice.Open: // the garage's: a big wheel out in the air, valve open to the sky, chopped as it closes
                        t.onLo = 0.16f; t.onHi = 0.56f; t.lagLow = 0.95f; t.lagHigh = 0.32f; t.hzBase = 1150f; t.hzRange = 3500f;
                        t.whistle = 0.085f; t.whoosh = 0.42f; t.bov = 0.7f; t.bovHz = 2100f; t.bovTau = 0.36f; t.flutter = 0.4f; break;
                }
                return t;
            }
        }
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
        // anti tone-generator state: drifting revs, mechanical noise, fixed body resonances, road bounce
        float flutter, flutterTarget, flutterTimer;
        float tickAge = 1f, tickAmp, mechLow, mechBand, whirrLow, whirrSlow;
        float boxLow, boxBand, honkLow, honkBand;
        float whistleDrift;
        readonly float[] room = new float[8192];
        int roomWrite, roomTap1 = 1, roomTap2 = 1, roomTap3 = 1;
        float presenceA = 0.15f;
        float roomLow, roomA = 0.3f, mechA = 0.2f, mechB = 0.5f, whirrA = 0.1f;

        // recorded loops under the synth (null: synth alone, e.g. electric)
        EngineRecording.Player recording;
        float revRatio = 1f, recordPitch = 1f, lastDrift;
        float fireLevel = 1f, fireTarget = 1f, fireRate = 30f;
        // this car's own colour over its type's recording (SetCharacter)
        float idleRatio = 1f, roughness = 1f, presence = 1.2f, bodyHz = 400f, bodyAmount = 0.5f, bodyQ = 0.35f;
        float presenceLow, bodyLowRec, bodyBandRec;
        public static float RecordingMix = 0.85f, SynthMix = 0f;

        public EngineSound Sound { get; private set; } = EngineSound.Standard;
        public bool Limiter { get; set; }
        /// <summary>A turbo engine: boost builds with throttle and revs, whistles, and blows off when the throttle is let go
        /// (shifts included). Nothing to do with the boost button.</summary>
        public bool Turbocharged { get; set; }

        /// <summary>A belt-driven blower: its gears whine with the revs and at once, louder with the throttle open; no lag, no valve.</summary>
        public bool Supercharged { get; set; }
        double blowerPhase, lobePhase;
        float blowerDrift, blowerLow, blowerBand;

        /// <summary>Which turbo, after the real engine's: lag, whistle and blow-off (TurboVoice).</summary>
        public void SetTurbo(TurboVoice voice) => turboShape = TurboShape.For(voice);

        /// <summary>Air rushing past the car you drive (0 still .. 1 flat out); CarAudio sets it for the followed car only.</summary>
        public float Wind { get; set; }
        /// <summary>Pitch from the car closing on or leaving the ear (1: neither); the synth is made here, so the
        /// AudioSource's own Doppler never reaches it.</summary>
        public float Doppler { get; set; } = 1f;
        float wind, doppler = 1f, windLow, windBand, gust, gustTarget, gustTimer;

        /// <summary>Backing up: 0 still .. 1 at top reverse speed. Reverse is straight-cut, its gears whine with the speed.</summary>
        public float Reverse { get; set; }
        float reverse, reverseDrift;
        double reversePhase;

        // a shift: the main thread raises the count, the audio thread plays one thunk per new count
        volatile int shiftCount;
        int shiftsHeard;
        float shiftStrength, shiftAmp, shiftAge = 1f, shiftLow;
        double shiftPhase;

        /// <summary>A gear goes in (0..1, how hard): a short low thunk through the body, no crack or pop</summary>
        public void Shift(float strength)
        {
            shiftStrength = Mathf.Clamp01(Finite(strength, 0f));
            shiftCount++;
        }

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            rng ^= (uint)GetEntityId().GetHashCode() * 2654435761u;
            Shape(voice);
            source = GetComponent<AudioSource>();
            source.clip = UnitClip;
            source.loop = true;
            source.dopplerLevel = 0f;
            source.Play();
        }

        AudioSource source;
        // set on the audio thread when a sample came out NaN or wild: the filters are cleared on the next buffer
        volatile bool broken;

        // a device reset (alt-tab, headphones in or out, another app taking the device) stops every source and may change
        // the rate: start this one again, or the engine and the boost are gone until the car is rebuilt
        void Update()
        {
            if (!source || !source.enabled || source.isPlaying) return;
            sampleRate = AudioSettings.outputSampleRate;
            source.Play();
        }

        // everything that carries a sample from one to the next back to rest, so one NaN cannot silence the car for good
        void Settle()
        {
            revs = targetRevs;
            load = targetLoad;
            gain = targetGain;
            wind = 0f;
            doppler = 1f;
            pulseAmp = 0f;
            pulseAge = tickAge = 1f;
            fireLevel = fireTarget = 1f;
            bodyLow = bodyBand = lp1 = lp2 = dcIn = dcOut = 0f;
            spool = turbine = turboRevs = whooshLow = whooshBand = blowOff = blowLow = blowBand = 0f;
            blowerDrift = blowerLow = blowerBand = 0f;
            dumped = false;
            sub1 = sub2 = intakeLow = intakeHigh = growlLow = growlBand = boomLow = boomBand = 0f;
            wander = flutter = mechLow = mechBand = whirrLow = whirrSlow = 0f;
            boxLow = boxBand = honkLow = honkBand = 0f;
            presenceLow = bodyLowRec = bodyBandRec = roomLow = windLow = windBand = gust = 0f;
            reverse = reverseDrift = shiftAmp = shiftLow = 0f;
            shiftAge = 1f;
            reversePhase = shiftPhase = 0.0;
            firePhase = crankPhase = motorPhase = inverterPhase = limiterPhase = turboPhase = cyclePhase = 0.0;
            System.Array.Clear(pipe, 0, pipe.Length);
            System.Array.Clear(room, 0, room.Length);
            recording?.Reset();
        }

        static float Finite(float value, float fallback) => float.IsFinite(value) ? value : fallback;

        /// <param name="folder">The car's own recording folder (CarTuning.engineRecording); empty: its type's.</param>
        public void SetVoice(EngineSound sound, float revRange = 1f, float depth = 1f, string folder = null)
        {
            Sound = sound;
            var next = Deepened(Mathf.Clamp(depth, 0.6f, 1.4f), For(sound));
            Shape(next);
            voice = next;
            rpmScale = Mathf.Clamp(voice.revRange * revRange, MinRevRange, MaxRevRange);
            revRatio = rpmScale / voice.revRange;
            recordPitch = Mathf.Clamp(depth, 0.6f, 1.4f);
            var bank = EngineRecording.For(sound, folder);
            if (recording?.bank != bank) recording = bank != null ? new EngineRecording.Player(bank) : null;
        }

        /// <summary>
        /// Sets the car's own sound over its engine type: the same id always sounds the same. idleRatio: how fast it idles
        /// against the type (the tuning's idle pitch), the rest is drawn from the id: exhaust colour, brightness, roughness.
        /// </summary>
        public void SetCharacter(string id, float idleRatio = 1f)
        {
            this.idleRatio = Mathf.Clamp(idleRatio, 0.75f, 1.35f);
            var random = new System.Random(StableHash(id));
            float Next(float lo, float hi) => lo + (hi - lo) * (float)random.NextDouble();
            presence = Next(0.7f, 1.3f);
            // broad and low: a narrow or high one rang on as a steady whistle, heard as a turbo
            bodyHz = Mathf.Exp(Next(Mathf.Log(140f), Mathf.Log(420f)));
            bodyAmount = Next(0.3f, 0.8f);
            bodyQ = Next(1f, 1.6f);
            roughness = Next(0.6f, 1.6f);
            recordPitch *= Next(0.95f, 1.05f);
        }

        static int StableHash(string text)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in text ?? "") h = (h ^ c) * 16777619;
                return h;
            }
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
            // a NaN from a car mid-teleport (or a bad physics step) must not reach the audio thread: it stayed there
            targetRevs = Mathf.Clamp01(Finite(revs01, targetRevs));
            targetLoad = Mathf.Clamp01(Finite(load01, targetLoad));
            targetGain = Mathf.Max(0f, Finite(level, 0f));
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            // anything thrown here used to happen again every buffer and the car stayed silent for good: silence this
            // buffer, set everything back and carry on
            try
            {
                Fill(data, channels);
            }
            catch (System.Exception)
            {
                System.Array.Clear(data, 0, data.Length);
                broken = true;
            }
        }

        void Fill(float[] data, int channels)
        {
            int frames = data.Length / channels;
            if (frames == 0) return;
            if (broken)
            {
                broken = false;
                Settle();
            }
            var v = voice;
            var rec = recording;
            float synthMix = rec != null ? SynthMix : 1f;
            bool limiter = Limiter;
            // the throttle let go with boost built: the valve dumps it (a shift's lift does too, as on the real car)
            if (Turbocharged && !dumped && spool > 0.4f && targetLoad < 0.2f)
            {
                blowOff = spool;
                dumped = true;
            }
            else if (targetLoad > 0.5f) dumped = false;
            // glide across the buffer, no zipper noise
            float revsStep = (targetRevs - revs) / frames;
            float loadStep = (Mathf.MoveTowards(load, targetLoad, frames / sampleRate * 8f) - load) / frames;
            float gainStep = (targetGain - gain) / frames;
            float windStep = (Mathf.Clamp01(Finite(Wind, 0f)) - wind) / frames;
            float dopplerStep = (Mathf.Clamp(Finite(Doppler, 1f), 0.7f, 1.4f) - doppler) / frames;
            float reverseStep = (Mathf.Clamp01(Finite(Reverse, 0f)) - reverse) / frames;
            int shifts = shiftCount;
            if (shifts != shiftsHeard)
            {
                shiftsHeard = shifts;
                if (!v.electric)
                {
                    shiftAmp = shiftStrength;
                    shiftAge = 0f;
                    shiftPhase = 0.0;
                }
            }
            float dt = 1f / sampleRate;
            // off the road under the car, then off whatever is near: three quiet, duller copies a few milliseconds late
            roomTap1 = Mathf.Clamp((int)(0.0061f * sampleRate), 1, room.Length - 1);
            roomTap2 = Mathf.Clamp((int)(0.0137f * sampleRate), 1, room.Length - 1);
            roomTap3 = Mathf.Clamp((int)(0.0263f * sampleRate), 1, room.Length - 1);
            roomA = 1f - Mathf.Exp(-2f * Mathf.PI * 2600f / sampleRate);
            mechA = 1f - Mathf.Exp(-2f * Mathf.PI * 1700f / sampleRate);
            mechB = 1f - Mathf.Exp(-2f * Mathf.PI * 5200f / sampleRate);
            whirrA = 1f - Mathf.Exp(-2f * Mathf.PI * 850f / sampleRate);
            presenceA = 1f - Mathf.Exp(-2f * Mathf.PI * 1300f / sampleRate);

            for (int i = 0; i < frames; i++)
            {
                revs += revsStep;
                load += loadStep;
                gain += gainStep;
                wind += windStep;
                doppler += dopplerStep;
                reverse += reverseStep;
                float s = (v.electric ? Motor(v, dt) : Combustion(v, rec, limiter, dt)) * synthMix;
                if (rec != null) s += Recorded(rec) * RecordingMix;
                if (!v.electric) s += Gears(dt);
                if (Turbocharged) s += Turbo(dt);
                if (Supercharged) s += Blower(dt);
                s += Rush(dt);
                roomLow += (s - roomLow) * roomA;
                room[roomWrite] = roomLow;
                s += 0.17f * room[(roomWrite - roomTap1 + room.Length) % room.Length]
                     - 0.11f * room[(roomWrite - roomTap2 + room.Length) % room.Length]
                     + 0.07f * room[(roomWrite - roomTap3 + room.Length) % room.Length];
                roomWrite = (roomWrite + 1) % room.Length;
                // NaN fails both tests
                if (!(s > -16f && s < 16f))
                {
                    s = 0f;
                    broken = true;
                }
                int o = i * channels;
                for (int c = 0; c < channels; c++) data[o + c] *= s * gain;
            }
        }

        float Combustion(Voice v, EngineRecording.Player rec, bool limiter, float dt)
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
            // revs never sit dead still: driveline winds and unwinds a few times a second
            flutterTimer -= dt;
            if (flutterTimer <= 0f)
            {
                flutterTarget = Noise();
                flutterTimer = 0.06f + 0.2f * Random01();
            }
            flutter += (flutterTarget - flutter) * Mathf.Min(1f, dt * 14f);
            drift += 0.0045f * flutter * (0.35f + 0.65f * load);

            lastDrift = drift;
            // with a recording under it the synth runs at the recording's revs and cylinders, or two engines are heard
            int cylinders = rec != null ? rec.bank.cylinders : v.cylinders;
            float rpm = (rec != null ? RecordRpm(rec.bank) * recordPitch : Mathf.Lerp(v.idleRpm, v.redlineRpm * rpmScale, revs)) * (1f + drift) * doppler;
            float fireHz = rpm / 60f * cylinders * 0.5f;
            fireRate = fireHz;

            firePhase += fireHz * dt;
            if (firePhase >= nextFire)
            {
                firePhase -= nextFire;
                firingIndex = (firingIndex + 1) % Mathf.Clamp(cylinders, 1, MaxCylinders);
                nextFire = Mathf.Max(0.5f, 1f + cylinderTiming[firingIndex] + v.jitter * Noise());
                float lope = v.uneven > 0f && (firingIndex & 2) != 0 ? 1f - v.uneven : 1f;
                bool misfire = Random01() < v.misfire * (1f - load) * (1f - revs);
                pulseAmp = fuelCut ? 0.08f
                    : lope * cylinderAmp[firingIndex] * (1f + v.roughness * Noise()) * (0.55f + 0.45f * load) * (misfire ? 0.2f : 1f);
                // no two burns are the same length
                fireTarget = pulseAmp / (0.55f + 0.45f * load);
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
            // kept quiet and unsteady, a held pure tone sounds synthetic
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

            // boxy and nasal resonances that stay put while the note climbs through them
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

            // valve tick per firing plus belt and fan whirr, after the drive so it isn't crushed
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

        // the synth's drift rides on the recording too, so the two stay together and the loops don't sit dead still
        float Recorded(EngineRecording.Player rec)
        {
            float rpm = RecordRpm(rec.bank) * (1f + lastDrift);
            // at idle the on-throttle row comes in half way, under the shut-throttle idle take
            float idleBody = 0.5f * (1f - Mathf.Clamp01(revs / 0.25f));
            float x = rec.Sample(rpm, Mathf.Max(load, idleBody), recordPitch * doppler, sampleRate);
            // simulation is too even: firings take the synth's strength, eased over a firing so it lumps, not clicks
            fireLevel += (fireTarget - fireLevel) * Mathf.Min(1f, fireRate * 1.5f / sampleRate);
            // uneven, but no hiccup dips: a misfire only dents the note
            float lumps = Mathf.Clamp(1f + (fireLevel - 1f) * 0.9f * roughness, 0.55f, 1.5f) * (1f + 0.1f * wander * roughness);
            // exhaust-only takes are dull: lift everything over ~1.3 kHz, more with the throttle open
            presenceLow += (x - presenceLow) * presenceA;
            x += (x - presenceLow) * presence * (0.7f + 0.6f * load);
            // the car's own pipe: a broad hump of body somewhere between a drone and a boom
            float bf = 2f * Mathf.Sin(Mathf.PI * bodyHz / sampleRate);
            bodyLowRec += bf * bodyBandRec;
            bodyBandRec += bf * (x - bodyLowRec - bodyQ * bodyBandRec);
            x += bodyBandRec * bodyAmount * bodyQ;
            // and a little grit, more with the throttle open
            float grit = 1.3f + 1.4f * load;
            x = Tanh(x * grit) / Mathf.Sqrt(grit);
            // loops are levelled one by one: idle and coasting are put back under full load here
            float level = Mathf.Lerp(0.45f, 1f, revs) * Mathf.Lerp(0.5f, 1f, load);
            return x * level * lumps;
        }

        float RecordRpm(EngineRecording bank) => Mathf.Lerp(bank.idleRpm * idleRatio, bank.redlineRpm * 0.95f * revRatio, revs);

        float Motor(Voice v, float dt)
        {
            // no idle: the whine only exists while the motor turns, and nothing low and lumpy that reads as cylinders
            float motorHz = Mathf.Lerp(60f, 900f * rpmScale, revs) * doppler;
            motorPhase += motorHz * dt;
            if (motorPhase >= 1.0) motorPhase -= 1.0;
            inverterPhase += (motorHz * 3.5f + 1400f) * dt;
            if (inverterPhase >= 1.0) inverterPhase -= 1.0;
            float w = (float)(motorPhase * 2.0 * Mathf.PI);
            float hiss = Noise();
            whirrLow += (hiss - whirrLow) * whirrA;
            whirrSlow += (whirrLow - whirrSlow) * 0.004f;
            float rough = whirrLow - whirrSlow;
            float turning = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, revs));
            // reduction-gear partial off the motor's pitch, a smooth whine otherwise
            float whine = Mathf.Sin(w + rough * 0.15f) * 0.45f + Mathf.Sin(2f * w) * 0.2f + Mathf.Sin(3f * w) * 0.06f
                          + Mathf.Sin(7.31f * w) * 0.035f * (0.3f + 0.7f * load);
            float inverter = Mathf.Sin((float)(inverterPhase * 2.0 * Mathf.PI)) * 0.05f * (0.25f + load) * (0.3f + 0.7f * turning);
            float level = turning * (0.35f + 0.65f * Mathf.Max(load, revs * 0.6f));
            return DcBlock(whine * level + inverter + hiss * 0.015f * revs) * v.level;
        }

        // a real turbo on the throttle: pressure builds only with the gas down and the revs up, late low in the range (lag) and
        // quick near the top; the whistle is the turbine's own speed: the exhaust of the revs drives it, so it sags when
        // a shift up drops them and climbs again; let go and the blow-off valve hisses the pressure out while the wheel winds down
        float Turbo(float dt)
        {
            var t = turboShape;
            float wanted = load * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(t.onLo, t.onHi, revs));
            float up = Mathf.Lerp(t.lagLow, t.lagHigh, revs);
            float down = blowOff > 0.05f ? 0.07f : 0.45f;
            spool += (wanted - spool) * dt / (wanted > spool ? up : down);
            // the limiter's stutter is not in the whistle
            turboRevs += (revs - turboRevs) * Mathf.Min(1f, dt / 0.05f);
            // the wheel lags the pressure both ways: pressure dumped against it brakes it, else it coasts a while
            float driven = spool * (0.65f + 0.35f * turboRevs);
            turbine += (driven - turbine) * dt / (driven > turbine ? 0.25f : blowOff > 0.05f ? 0.45f : 0.8f);
            float sound = 0f;
            if (turbine > 0.003f)
            {
                float n = Noise();
                // whistle wavers, a held pure tone sounds like a test signal
                whistleDrift += (n - whistleDrift) * 0.0015f;
                float hz = (t.hzBase + t.hzRange * turbine + 500f * turboRevs) * (1f + 0.4f * whistleDrift) * doppler;
                turboPhase += hz * dt;
                if (turboPhase >= 1.0) turboPhase -= 1.0;
                float phase = (float)(turboPhase * 2.0 * Mathf.PI);
                // a little of the blade-pass partial above it, so it reads as a spinning wheel and not a sine
                float tone = Mathf.Sin(phase) + (0.12f + 0.2f * spool) * Mathf.Sin(2f * phase + 0.6f);
                if (t.twin > 0f)
                {
                    // the second turbo never spins quite with the first: a slow beat between the two wheels
                    twinPhase += hz * (1f + t.twin) * dt;
                    if (twinPhase >= 1.0) twinPhase -= 1.0;
                    tone = 0.6f * tone + 0.6f * Mathf.Sin((float)(twinPhase * 2.0 * Mathf.PI));
                }
                float push = 0.35f + 0.65f * spool;
                float whistle = tone * t.whistle * turbine * turbine * push * (1f + 6f * whistleDrift);
                // intake air under boost: a breathy band that opens with the pressure
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * (900f + 1600f * spool) / sampleRate);
                whooshLow += (n - whooshLow) * a;
                whooshBand += (whooshLow - whooshBand) * 0.02f;
                float whoosh = (whooshLow - whooshBand) * t.whoosh * spool * spool * (0.6f + 0.4f * turboRevs);
                sound = whistle + whoosh;
            }
            if (blowOff > 0.002f)
            {
                // the valve: bright hiss, fast attack, a quarter second out, its band sliding down as the pressure falls
                float n = Noise();
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * (t.bovHz * (1f + 1.2f * blowOff)) / sampleRate);
                blowLow += (n - blowLow) * a;
                blowBand += (blowLow - blowBand) * 0.06f;
                float chop = 1f;
                if (t.flutter > 0f)
                {
                    // the compressor stalls against the closed throttle a few times a beat, quicker as pressure is high
                    flutterPhase += (11f + 14f * blowOff) * dt;
                    if (flutterPhase >= 1f) flutterPhase -= 1f;
                    chop = 1f - t.flutter * (0.5f + 0.5f * Mathf.Sin(flutterPhase * 2f * Mathf.PI));
                }
                sound += (blowLow - blowBand) * blowOff * t.bov * chop;
                blowOff *= Mathf.Exp(-dt / t.bovTau);
            }
            return sound;
        }

        // a roots blower: geared to the crank, so its note is the engine's own, higher: it climbs and falls with the revs and never lags.
        // the gears whine, the lobes beat under them, and with the throttle open the air roars through the scoop
        const float BlowerHz = 1900f, BlowerIdle = 0.14f;

        float Blower(float dt)
        {
            float n = Noise();
            float turning = BlowerIdle + (1f - BlowerIdle) * Mathf.Clamp01(revs);
            blowerDrift += (n - blowerDrift) * 0.0015f;
            // the phase runs at half the gear note: the lower partial keeps it a growl and not a dentist's drill
            float hz = 0.5f * BlowerHz * turning * (1f + lastDrift + 0.25f * blowerDrift) * doppler;
            blowerPhase += hz * dt;
            if (blowerPhase >= 1.0) blowerPhase -= 1.0;
            lobePhase += hz * 0.125f * dt;
            if (lobePhase >= 1.0) lobePhase -= 1.0;
            float p = (float)(blowerPhase * 2.0 * Mathf.PI), lobe = Mathf.Sin((float)(lobePhase * 2.0 * Mathf.PI));
            float tone = 0.55f * Mathf.Sin(p) + Mathf.Sin(2f * p) + 0.38f * Mathf.Sin(3f * p + 0.5f) + 0.2f * Mathf.Sin(4f * p + 1.1f);
            float whine = tone * 0.06f * (0.25f + 0.75f * turning) * (0.3f + 0.7f * load) * (1f + 0.16f * lobe + 5f * blowerDrift);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * (500f + 1300f * turning) / sampleRate);
            blowerLow += (n - blowerLow) * a;
            blowerBand += (blowerLow - blowerBand) * 0.02f;
            float roar = (blowerLow - blowerBand) * 0.3f * load * turning * (1f + 0.35f * lobe);
            return whine + roar;
        }

        // the gearbox: reverse's whine, and a thunk when a gear goes in
        float Gears(float dt)
        {
            float sound = 0f;
            if (reverse > 0.002f)
            {
                // the whine wavers a little and leans on the load, a steady pure tone sounds like a test signal
                reverseDrift += (Noise() - reverseDrift) * 0.002f;
                float hz = (260f + 820f * reverse) * (1f + 0.25f * reverseDrift) * doppler;
                reversePhase += hz * dt;
                if (reversePhase >= 1.0) reversePhase -= 1.0;
                float w = (float)(reversePhase * 2.0 * Mathf.PI);
                float whine = Mathf.Sin(w) + 0.3f * Mathf.Sin(2f * w + 0.6f) + 0.08f * Mathf.Sin(3f * w + 1.7f);
                float rising = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, reverse));
                sound += whine * 0.055f * rising * (0.45f + 0.55f * load);
            }
            if (shiftAmp > 0.001f)
            {
                // a low body knock that falls in pitch, and a dull click of the dogs meeting on top
                shiftAge += dt;
                shiftPhase += (62f + 40f * Mathf.Exp(-shiftAge / 0.015f)) * dt;
                float knock = Mathf.Sin((float)(shiftPhase * 2.0 * Mathf.PI)) * Mathf.Exp(-shiftAge / 0.035f)
                              * (1f - Mathf.Exp(-shiftAge / 0.002f));
                shiftLow += (Noise() - shiftLow) * 0.08f;
                float click = shiftLow * Mathf.Exp(-shiftAge / 0.006f);
                sound += (knock * 0.22f + click * 0.5f) * shiftAmp;
                if (shiftAge > 0.25f) shiftAmp = 0f;
            }
            return sound;
        }

        // wind past the body: soft noise whose band climbs with speed, in slow gusts; nothing under ~30 km/h
        float Rush(float dt)
        {
            if (wind <= 0.002f) return 0f;
            gustTimer -= dt;
            if (gustTimer <= 0f)
            {
                gustTarget = Random01();
                gustTimer = 0.4f + 1.2f * Random01();
            }
            gust += (gustTarget - gust) * Mathf.Min(1f, dt * 1.5f);
            float n = Noise();
            float centre = 260f + 900f * wind + 180f * gust;
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(centre, sampleRate * 0.2f) / sampleRate);
            windLow += f * windBand;
            windBand += f * (n - windLow - 0.9f * windBand);
            return windBand * wind * wind * (0.75f + 0.35f * gust) * 0.22f;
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
