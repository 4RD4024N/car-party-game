using CarParty.Cars;
using UnityEngine;
using UnityEngine.Serialization;

namespace CarParty.Audio
{
    /// <summary>
    /// Engine (<see cref="EngineSynth"/>, driven by the gearbox's revs and the load on it), layered tyre noise
    /// (<see cref="TireSoundMixer"/>) and boost roar. The engine's character, rev range and loudness follow the car
    /// model (CarTuning). The tyres are
    /// heard from the tyre model where the car is simulated; a proxy has no tyre model, so there they're estimated
    /// from how the car is seen to move (its body sliding sideways, braking or pulling away harder than grip allows).
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        [SerializeField] float engineVolume = 0.35f;
        [FormerlySerializedAs("skidVolume")]
        [SerializeField] float tireVolume = 0.35f;
        [SerializeField] float boostVolume = 0.4f;

        CarController car;
        AudioSource boost;
        EngineSynth engine;
        TireSoundMixer tires;
        float rearAxleOffset = 1.2f;
        float lastYaw, trailingSpeed;
        float engineLoudness = 1f;
        float load;

        void Awake()
        {
            car = GetComponent<CarController>();
            var engineObject = new GameObject("Engine");
            engineObject.transform.SetParent(transform, false);
            SoundBank.Configure3D(engineObject.AddComponent<AudioSource>());
            engine = engineObject.AddComponent<EngineSynth>();
            boost = CreateLoop(SoundBank.Boost);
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
            engine.SetVoice(tuning.engineSound, tuning.maxPitch / TypicalMaxPitch(tuning.engineSound));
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

        AudioSource CreateLoop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(source);
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.time = Random.Range(0f, clip.length * 0.9f);
            source.Play();
            return source;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!car.IsInWorld)
            {
                engine.Drive(0f, 0f, 0f);
                boost.volume = 0f;
                tires.Silence();
                return;
            }

            UpdateEngine(dt);

            UpdateTires(dt);

            boost.volume = Mathf.Lerp(boost.volume, car.IsBoosting ? boostVolume : 0f, 12f * dt);
        }

        void UpdateEngine(float dt)
        {
            var gearbox = car.Gearbox;
            float throttle = car.Throttle;
            float speed = car.ForwardSpeed;
            // The engine works when it pulls the car (forward or in reverse), not when the pedal is the brake,
            // and not while the clutch is out: a shift is heard as the note going slack as the revs drop.
            bool braking = throttle * speed < 0f && Mathf.Abs(speed) > 1f;
            float pull = braking ? 0f : Mathf.Abs(throttle);
            if (car.IsBoosting) pull = 1f;
            load = Mathf.MoveTowards(load, pull * gearbox.DriveFactor, dt * 6f);
            float revs = Mathf.InverseLerp(0.12f, 1f, gearbox.Rpm);
            // On the limiter the gearbox's quick drive cuts are too short for the eased load: the voice gates itself.
            engine.Limiter = gearbox.Limiting;

            engine.Drive(revs, load, engineVolume * engineLoudness * 0.6f);
        }

        void UpdateTires(float dt)
        {
            if (dt <= 0f) return;
            bool heavy = car.Tuning != null && car.Tuning.massScale >= 1.3f;
            float volume = tireVolume * (car.IsBoosting ? 0.8f : 1f);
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
