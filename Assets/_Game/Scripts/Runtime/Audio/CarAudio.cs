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
        float volumeScale = 1f, volumeCheck;
        NetworkPlayer player;

        /// <summary>The car's sounds' share of full volume on this machine (the horn uses it too).</summary>
        public float VolumeScale => volumeScale;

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
            SoundBank.Configure3D(engineObject.AddComponent<AudioSource>());
            engine = engineObject.AddComponent<EngineSynth>();
            tires = new TireSoundMixer(transform);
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
        /// <summary>The engine voice.</summary>
        public EngineSynth Engine => engine;

        void OnDestroy()
        {
            if (car) car.TuningChanged -= ApplyTuning;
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
                volumeScale = GameSettings.CarVolume * GameSettings.PlayerCarVolume(player ? player.SettingsKey : null);
            }
            if (!car.IsInWorld)
            {
                engine.Drive(0f, 0f, 0f);
                engine.Boosting = false;
                tires.Silence();
                return;
            }

            UpdateEngine(dt);

            UpdateTires(dt);
        }

        void UpdateEngine(float dt)
        {
            if (Time.time < heldUntil)
            {
                load = Mathf.MoveTowards(load, heldLoad, dt * 6f);
                engine.Limiter = false;
                engine.Boosting = false;
                engine.Drive(heldRevs, load, engineVolume * engineLoudness * 0.6f * volumeScale);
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
            float revs = Mathf.InverseLerp(0.12f, 1f, gearbox.Rpm);
            float drive = gearbox.DriveFactor;

            // Bouncing off the limiter in the last gear is a drone nobody wants to hear for long. The car stays held
            // there (no more speed), but the voice pretends: it shifts up, the revs drop and climb slowly again, and at
            // the top it shifts once more - like a gearbox that never runs out of gears.
            if (gearbox.Limiting && pull > 0.5f && GameSettings.Limiter == LimiterSound.EndlessShift)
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
                if (Mathf.Abs(pretendRevs - Mathf.InverseLerp(0.12f, 1f, gearbox.Rpm)) < 0.01f) pretending = false;
            }

            load = Mathf.MoveTowards(load, pull * drive, dt * 6f);
            // The limiter's own stutter, for those who chose to hear it.
            engine.Limiter = gearbox.Limiting && GameSettings.Limiter == LimiterSound.Limiter;
            engine.Boosting = car.IsBoosting;

            // A shut exhaust (the night hunt's Alt): the engine a murmur, on every machine alike.
            float muffle = car.IsMuffled ? MuffledEngine : 1f;
            engine.Drive(revs, load, engineVolume * engineLoudness * 0.6f * volumeScale * muffle);
        }

        void UpdateTires(float dt)
        {
            if (dt <= 0f) return;
            bool heavy = car.Tuning != null && car.Tuning.massScale >= 1.3f;
            float volume = tireVolume * (car.IsBoosting ? 0.8f : 1f) * volumeScale;
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad / dt;
            lastYaw = yaw;

            if (car.GroundedWheelCount == 0)
            {
                tires.Update(0f, 0f, 1f, 0, heavy, volume, dt);
                return;
            }

            if (car.Simulate && car.Sim != null)
            {
                // The tyre model: the wheel working hardest past its grip is the one heard, from where it is.
                float slip = 0f, rubSpeed = 0f, load = 1f, loudest = -1f;
                int sliding = 0;
                Vector3 where = Vector3.zero;
                foreach (var wheel in car.Wheels)
                {
                    if (wheel.combinedSlip > 1f) sliding++;
                    float worked = wheel.combinedSlip * (0.3f + wheel.slipSpeed);
                    if (worked <= loudest) continue;
                    loudest = worked;
                    slip = wheel.combinedSlip;
                    rubSpeed = wheel.slipSpeed;
                    load = wheel.loadShare;
                    where = transform.InverseTransformPoint(wheel.anchor.position)
                            - Vector3.up * (wheel.suspensionLength + car.WheelRadius);
                }
                tires.Place(where, dt);
                tires.Update(slip, rubSpeed, load, sliding, heavy, volume, dt);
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
            tires.Place(new Vector3(0f, 0f, lateralSlip >= longSlip ? -rearAxleOffset : 0f), dt);
            tires.Update(estimate, rub, 1f, wheelsSliding, heavy, volume, dt);
        }
    }
}
