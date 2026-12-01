using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Serialization;

namespace CarParty.Audio
{
    /// <summary>
    /// Engine (<see cref="EngineSynth"/>, driven by the gearbox's revs and the load on it), layered tyre noise
    /// (<see cref="TireSoundMixer"/>); the boost is heard as the engine's turbo. The engine's character, rev range and loudness follow the car
    /// model (CarTuning). The tyres are
    /// heard from the tyre model where the car is simulated; a proxy has no tyre model, so there they're estimated
    /// from how the car is seen to move (its body sliding sideways, braking or pulling away harder than grip allows).
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        [SerializeField] float engineVolume = 0.35f;
        /// <summary>The engine's share of its volume with the exhaust shut.</summary>
        const float MuffledEngine = 0.08f;
        [FormerlySerializedAs("skidVolume")]
        [SerializeField] float tireVolume = 0.35f;

        CarController car;
        EngineSynth engine;
        TireSoundMixer tires;
        float rearAxleOffset = 1.2f;
        float lastYaw, trailingSpeed;
        float engineLoudness = 1f;
        float load;
        // Held on the limiter: the voice pretends to shift up and climb again (see UpdateEngine).
        bool pretending;
        float pretendRevs, pretendShift;
        const float PretendDrop = 0.62f, PretendTop = 0.96f, PretendClimb = 0.075f, PretendShiftTime = 0.3f;
        // This machine's volume for this car: all cars, times this player's own (GameSettings), looked up now and then.
        float volumeScale = 1f, volumeCheck, settingsScale = 1f;
        NetworkPlayer player;

        /// <summary>The car's sounds' share of full volume on this machine (the horn uses it too).</summary>
        public float VolumeScale => volumeScale;

        // ---- Ducking (Impact.ImpactAudio): engines and tyres dip for a crash so it stands out ----
        static float duckDepth, duckStart = -10f, duckLength = 0.25f;

        /// <summary>
        /// Every car's engine and tyres on this machine dip by <paramref name="depth"/> (0..1) and come back over
        /// <paramref name="seconds"/>: a big crash of this machine's player heard over its own engine.
        /// </summary>
        public static void Duck(float depth, float seconds)
        {
            if (!float.IsFinite(depth) || !(seconds > 0f)) return;
            if (depth < 1f - DuckFactor) return; // a deeper dip is still on
            duckDepth = Mathf.Clamp01(depth);
            duckLength = seconds;
            duckStart = Time.unscaledTime;
        }

        /// <summary>What the ducking leaves of the cars' volume now (1: none).</summary>
        public static float DuckFactor
        {
            get
            {
                float t = (Time.unscaledTime - duckStart) / duckLength;
                if (t < 0f || t >= 1f) return 1f;
                // Down at once, back up smoothly.
                return 1f - duckDepth * (1f - t * t);
            }
        }

        // Revs and load held from outside (the dyno), instead of the gearbox's, until this time.
        float heldRevs, heldLoad, heldUntil = -1f;

        /// <summary>
        /// Sound these revs (0 idle .. 1 redline) and this load instead of the gearbox's - a car revving on the spot,
        /// run up on the dyno's rollers. Holds for a moment: call it every frame, stop and the gearbox has it again.
        /// </summary>
        public void HoldEngine(float revs01, float load01)
        {
            heldRevs = Mathf.Clamp01(revs01);
            heldLoad = Mathf.Clamp01(load01);
            heldUntil = Time.time + 0.25f;
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            var engineObject = new GameObject("Engine");
            engineObject.transform.SetParent(transform, false);
            engineSource = engineObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(engineSource);
            // Engines fall off like real sound (half as loud at twice the distance), not in a straight line to 90 m:
            // with eight cars on the grid, the linear fall-off kept every one of them about as loud as your own.
            engineSource.rolloffMode = AudioRolloffMode.Logarithmic;
            engineSource.maxDistance = 150f;
            engine = engineObject.AddComponent<EngineSynth>();
            // After the synth, so it filters the engine's note: far engines lose their top and sit behind yours.
            distanceFilter = engineObject.AddComponent<AudioLowPassFilter>();
            distanceFilter.cutoffFrequency = 22000f;
            tires = new TireSoundMixer(transform);
            roll = new SurfaceRollMixer(transform);
            lastYaw = transform.eulerAngles.y;
            car.TuningChanged += ApplyTuning;
            ApplyTuning();
        }

        void Start()
        {
            // From the centre of mass back to the rear axle, for the proxy's estimate of the tail sliding out.
            float rear = 0f;
            int count = 0;
            foreach (var wheel in car.Wheels)
            {
                if (wheel.steers || !wheel.anchor) continue;
                rear += transform.InverseTransformPoint(wheel.anchor.position).z;
                count++;
            }
            if (count > 0) rearAxleOffset = Mathf.Max(0.5f, transform.InverseTransformPoint(car.Body.worldCenterOfMass).z - rear / count);
        }

        /// <summary>The tyre noise (levels for tests and tuning).</summary>
        public TireSoundMixer Tires => tires;
        /// <summary>The ground's own noise under the tyres: gravel, grass, a kerb (levels for tests and tuning).</summary>
        public SurfaceRollMixer Roll => roll;
        SurfaceRollMixer roll;
        /// <summary>The engine voice.</summary>
        public EngineSynth Engine => engine;

        void OnDestroy()
        {
            if (car) car.TuningChanged -= ApplyTuning;
        }

        // ================= The mix of all the engines (this machine) =================

        // The car the camera follows is heard up front; the others make room for it. Only the few closest others are
        // heard in full, and the more of them there are close by, the more each one is turned down, so a pack reads as
        // a crowd behind your engine, not a wall of notes in it.
        const float FocusMinDistance = 14f;   // the followed car: full out to past the chase camera
        const float OtherMinDistance = 4f;    // the others: half as loud at 8 m, a quarter at 16 m...
        const float OtherShare = 0.7f;        // the others' level beside the followed car's
        const int AudibleOthers = 4;          // more others than this: the furthest fade out
        const float NearFilter = 15f, FarFilter = 70f, FarCutoff = 1400f; // far engines muffled (m, m, Hz)

        static readonly System.Collections.Generic.List<CarAudio> Everyone = new();
        static readonly System.Collections.Generic.List<CarAudio> Ranked = new();
        static int mixedFrame = -1;
        static Transform listener;
        static Cameras.ChaseCamera chase;

        AudioSource engineSource;
        AudioLowPassFilter distanceFilter;
        float mixTarget = 1f, mixLevel = 1f;
        bool focused;

        void OnEnable() => Everyone.Add(this);
        void OnDisable() => Everyone.Remove(this);

        // Once a frame, for every car: is it the one followed, and how far down the others' ranking is it.
        static void Mix()
        {
            if (mixedFrame == Time.frameCount) return;
            mixedFrame = Time.frameCount;
            if (!listener)
            {
                var found = FindAnyObjectByType<AudioListener>();
                listener = found ? found.transform : null;
            }
            if (!chase) chase = FindAnyObjectByType<Cameras.ChaseCamera>();
            Transform followed = chase ? chase.Target : null;
            if (!followed && NetworkPlayer.Local) followed = NetworkPlayer.Local.transform;
            Vector3 ear = listener ? listener.position : Vector3.zero;

            Ranked.Clear();
            foreach (var a in Everyone)
            {
                if (!a || !a.car) continue;
                a.focused = followed && a.transform == followed;
                if (!a.focused && a.car.IsInWorld) Ranked.Add(a);
            }
            Ranked.Sort((x, y) => (x.transform.position - ear).sqrMagnitude.CompareTo((y.transform.position - ear).sqrMagnitude));
            // A crowd: each heard other a little quieter the more of them there are (four: each at 70%).
            int heard = Mathf.Min(Ranked.Count, AudibleOthers);
            float crowd = 1f / (1f + 0.15f * Mathf.Max(0, heard - 1));
            for (int i = 0; i < Ranked.Count; i++) Ranked[i].mixTarget = i < AudibleOthers ? OtherShare * crowd : 0f;
            foreach (var a in Everyone)
                if (a && a.focused) a.mixTarget = 1f;
        }

        // This car's share of the mix (eased, so a car dropping out of the closest few fades rather than cuts), and the
        // distance filter.
        float EngineMix(float dt)
        {
            Mix();
            mixLevel = Mathf.MoveTowards(mixLevel, mixTarget, dt * 1.5f);
            engineSource.minDistance = focused ? FocusMinDistance : OtherMinDistance;
            float distance = listener ? Vector3.Distance(listener.position, transform.position) : 0f;
            float far = focused ? 0f : Mathf.InverseLerp(NearFilter, FarFilter, distance);
            // Down in equal steps of pitch (octaves), not of Hz.
            distanceFilter.cutoffFrequency = 22000f * Mathf.Pow(FarCutoff / 22000f, far);
            return mixLevel;
        }

        void ApplyTuning()
        {
            var tuning = car.Tuning;
            if (tuning == null) return;
            engineLoudness = tuning.engineVolume;
            // A model revving higher (or lower) than its engine type's usual pitch revs that much further.
            engine.SetVoice(tuning.engineSound, tuning.maxPitch / TypicalMaxPitch(tuning.engineSound), tuning.engineDepth);
        }

        static float TypicalMaxPitch(EngineSound sound) => sound switch
        {
            EngineSound.Sport => 2.6f,
            EngineSound.Buzzy => 2.7f,
            EngineSound.V10 => 3f,
            EngineSound.Electric => 2.4f,
            EngineSound.V8 => 1.9f,
            EngineSound.Diesel => 1.8f,
            _ => 2.3f,
        };

        void Update()
        {
            float dt = Time.deltaTime;
            volumeCheck -= dt;
            if (volumeCheck <= 0f)
            {
                volumeCheck = 0.5f;
                if (!player) player = GetComponent<NetworkPlayer>();
                settingsScale = GameSettings.CarVolume * GameSettings.PlayerCarVolume(player ? player.SettingsKey : null);
            }
            volumeScale = settingsScale * DuckFactor;
            if (!car.IsInWorld)
            {
                engine.Drive(0f, 0f, 0f);
                engine.Boosting = false;
                tires.Silence();
                roll.Silence();
                return;
            }

            UpdateEngine(dt);

            UpdateTires(dt);
        }


        void UpdateEngine(float dt)
        {
            float mix = EngineMix(dt);
            if (Time.time < heldUntil)
            {
                load = Mathf.MoveTowards(load, heldLoad, dt * 6f);
                engine.Limiter = false;
                engine.Boosting = false;
                engine.Drive(heldRevs, load, engineVolume * engineLoudness * 0.6f * volumeScale * mix);
                return;
            }
            var gearbox = car.Gearbox;
            float throttle = car.Throttle;
            float speed = car.ForwardSpeed;
            // The engine works when it pulls the car (forward or in reverse), not when the pedal is the brake,
            // and not while the clutch is out: a shift is heard as the note going slack as the revs drop.
            bool braking = throttle * speed < 0f && Mathf.Abs(speed) > 1f;
            float pull = braking ? 0f : Mathf.Abs(throttle);
            if (car.IsBoosting) pull = 1f;
            float revs = Mathf.InverseLerp(SimEngine.Idle, 1f, car.EngineRpm);
            if (car.HasTireFeedback && !car.UsesDriftHandling && !braking && !car.IsBoosting) pull = car.EngineLoad;
            float drive = gearbox.DriveFactor;

            // Bouncing off the limiter in the last gear is a drone nobody wants to hear for long. The car stays held
            // there (no more speed), but the voice pretends: it shifts up, the revs drop and climb slowly again, and at
            // the top it shifts once more - like a gearbox that never runs out of gears.
            if (car.EngineLimiting && !car.BurnoutBraking && speed > 5f && gearbox.Gear == gearbox.GearCount
                && pull > 0.5f && GameSettings.Limiter == LimiterSound.EndlessShift)
            {
                if (!pretending)
                {
                    pretending = true;
                    pretendRevs = revs;
                    pretendShift = PretendShiftTime;
                }
                if (pretendShift > 0f)
                {
                    pretendShift -= dt;
                    pretendRevs = Mathf.MoveTowards(pretendRevs, PretendDrop, dt * 2.5f);
                    drive = 0f; // the clutch is out, as in a real shift
                }
                else
                {
                    pretendRevs += dt * PretendClimb;
                    drive = 1f; // the real limiter's cuts are not heard
                    if (pretendRevs >= PretendTop) pretendShift = PretendShiftTime;
                }
                revs = pretendRevs;
            }
            else if (pretending)
            {
                // Off the limiter: glide back to the real revs.
                pretendRevs = Mathf.MoveTowards(pretendRevs, revs, dt * 1.5f);
                revs = pretendRevs;
                if (Mathf.Abs(pretendRevs - Mathf.InverseLerp(SimEngine.Idle, 1f, car.EngineRpm)) < 0.01f) pretending = false;
            }

            load = Mathf.MoveTowards(load, pull * drive, dt * 6f);
            // The limiter's own stutter, for those who chose to hear it.
            engine.Limiter = car.EngineLimiting && GameSettings.Limiter == LimiterSound.Limiter;
            engine.Boosting = car.IsBoosting;

            // A shut exhaust (the night hunt's Alt): the engine a murmur, on every machine alike.
            float muffle = car.IsMuffled ? MuffledEngine : 1f;
            engine.Drive(revs, load, engineVolume * engineLoudness * 0.6f * volumeScale * muffle * mix);
        }

        void UpdateTires(float dt)
        {
            if (dt <= 0f) return;
            bool heavy = car.Tuning != null && car.Tuning.massScale >= 1.3f;
            float volume = tireVolume * (car.IsBoosting ? 0.8f : 1f) * volumeScale;
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad / dt;
            lastYaw = yaw;

            var road = Surfaces.DriveSurfaces.Default;
            float carSpeed = car.Velocity.magnitude;
            roll.Begin(carSpeed);
            if (car.GroundedWheelCount == 0)
            {
                tires.Update(0f, 0f, 1f, 0, heavy, volume, dt);
                roll.End(volume, dt);
                return;
            }

            if (car.HasTireFeedback)
            {
                // The tyre model: the wheel working hardest past its grip is the one heard, from where it is.
                float slip = 0f, rubSpeed = 0f, load = 1f, loudest = -1f;
                int sliding = 0;
                Vector3 where = Vector3.zero;
                var loudGround = road;
                foreach (var wheel in car.Wheels)
                {
                    roll.CountWheel();
                    if (!wheel.grounded) continue;
                    var ground = wheel.surface ? wheel.surface : road;
                    roll.Add(ground, Mathf.Max(Mathf.Abs(wheel.rollingSpeed), carSpeed), wheel.combinedSlip);
                    if (wheel.combinedSlip > 1f) sliding++;
                    float worked = wheel.combinedSlip * (0.3f + wheel.slipSpeed);
                    if (worked <= loudest) continue;
                    loudest = worked;
                    slip = wheel.combinedSlip;
                    rubSpeed = wheel.slipSpeed;
                    load = wheel.loadShare;
                    loudGround = ground;
                    where = transform.InverseTransformPoint(wheel.anchor.position)
                            - Vector3.up * (wheel.suspensionLength + car.WheelRadius);
                }
                tires.Place(where, dt);
                tires.SurfaceScale = loudGround.tireSqueal;
                tires.Update(slip, rubSpeed, load, sliding, heavy, volume, dt);
                roll.End(volume, dt);
                return;
            }

            // A proxy: estimated from its movement. The rear axle's sideways slide (the body's, plus the turn's).
            Vector3 v = car.Velocity;
            float forward = Vector3.Dot(v, transform.forward);
            float side = Vector3.Dot(v, transform.right) - yawRate * rearAxleOffset;
            float peakSlipAngle = car.Sim != null ? car.Sim.Profile.peakSlipAngleDeg : 7f;
            float slipAngle = Mathf.Atan2(Mathf.Abs(side), Mathf.Max(Mathf.Abs(forward), 2f)) * Mathf.Rad2Deg;
            float lateralSlip = slipAngle / peakSlipAngle;

            // Braking or pulling away near the grip: the speed followed 0.25 s behind (a proxy's comes in steps).
            trailingSpeed = Mathf.Lerp(trailingSpeed, forward, 1f - Mathf.Exp(-dt / 0.25f));
            float longAccel = Mathf.Abs(forward - trailingSpeed) / 0.25f;
            float grip = (car.Sim != null ? car.Sim.Profile.tireFriction : 1.15f) * 9.81f;
            float longSlip = longAccel > 0.6f * grip ? 0.8f + 0.5f * Mathf.InverseLerp(0.6f * grip, grip, longAccel) : 0f;

            float estimate = Mathf.Max(lateralSlip, longSlip);
            float rub = Mathf.Abs(side) + (longSlip > 0f ? 1.5f : 0f);
            int wheelsSliding = estimate > 1f ? Mathf.Clamp(car.GroundedWheelCount / 2, 1, 4) : 0;
            // Each wheel's ground, at the estimated slip; the squeal by the grounds the wheels are on.
            float squeal = 0f;
            int onGround = 0;
            foreach (var wheel in car.Wheels)
            {
                roll.CountWheel();
                if (!wheel.grounded) continue;
                var ground = wheel.surface ? wheel.surface : road;
                roll.Add(ground, carSpeed, estimate);
                squeal += ground.tireSqueal;
                onGround++;
            }
            tires.SurfaceScale = onGround > 0 ? squeal / onGround : 1f;
            tires.Place(new Vector3(0f, 0f, lateralSlip >= longSlip ? -rearAxleOffset : 0f), dt);
            tires.Update(estimate, rub, 1f, wheelsSliding, heavy, volume, dt);
            roll.End(volume, dt);
        }
    }
}
