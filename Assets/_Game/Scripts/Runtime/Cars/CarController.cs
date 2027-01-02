using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>A mode's handling setup on top of the model's own (see CarController.SetHandling)</summary>
    public enum CarHandling : byte
    {
        Normal,
        /// <summary>The bomb carrier's help: more grip, a sharper and quicker turn, a little more pull.</summary>
        Agile,
        /// <summary>Drift king setup: rear-biased drive, locked diff, more power and lock, slide helpers turned down.</summary>
        Drift,
        /// <summary>Drift competition: permits the selected V1/V2 preset; other modes' drift mutator remains V1.</summary>
        DriftMode,
        /// <summary>Football: the agile turn and grip, and a much quicker pull off the line.</summary>
        Football,
    }

    /// <summary>Car on one Rigidbody with raycast suspension (SimCarPhysics, or arcade forces when useSimPhysics is off); the owner simulates, others get a kinematic proxy that only animates wheels</summary>
    [RequireComponent(typeof(Rigidbody))]
    public partial class CarController : MonoBehaviour
    {
        [Serializable]
        public class Wheel
        {
            public Transform anchor;
            public Transform visual;
            public bool steers;
            public bool driven = true;

            [NonSerialized] public bool grounded;
            [NonSerialized] public bool lost;                     // torn off in a crash (CarDamage): the hub drags on the road
            [NonSerialized] public float suspensionLength;
            [NonSerialized] public float spin;
            /// <summary>How fast the wheel is seen to turn (rad/s, signed), as the model is spun: a locked wheel is 0 at any car speed</summary>
            [NonSerialized] public float spinRate;
            [NonSerialized] public float rollingSpeed;
            [NonSerialized] public float slide;
            [NonSerialized] public float combinedSlip;            // slip over the tyre's peak, 1 = the peak
            [NonSerialized] public float slipSpeed;               // m/s the contact patch rubs the road
            [NonSerialized] public float loadShare;               // load over its share of the weight
            [NonSerialized] public float rub, heat;               // past its grip under load (m/s), and how hot that made it (TyreHeat)
            [NonSerialized] public Vector3 visualRestPosition;    // car space, at rest
            [NonSerialized] public Quaternion visualRestRotation;
            [NonSerialized] public float visualRadius;            // of the mesh, for its spin (0: wheelRadius)
            [NonSerialized] public float archGap;                 // m between the tyre's top and the body over it, at rest (MeasureArchGaps)
            /// <summary>The ground under it (Surfaces.DriveSurfaces) for smoke, marks, roll noise; null until first touch, read with grounded</summary>
            [NonSerialized] public Surfaces.DriveSurface surface;
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static readonly List<CarController> All = new();

        [Header("Physics model")]
        [Tooltip("Simulation tyres and suspension (SimCarPhysics). Off: the original arcade forces below.")]
        [SerializeField] bool useSimPhysics = true;
        [Tooltip("V1: original handling. V2: chillDrift counter-steering. Applies to simulation physics.")]
        [SerializeField] DrivingVersion drivingVersion = DrivingVersion.V1;
        [SerializeField] DriftV2Settings driftV2 = new();
        [SerializeField] SimCarProfile simProfile = new();
        // migrate saved profiles when handling defaults change, keeping their motor and tyre tuning
        const int SimProfileVersion = 16;
        [SerializeField, HideInInspector] int simProfileVersion;
        [Tooltip("Seconds for boost to build up and fade (simulation physics): a sudden push bobs the body.")]
        [SerializeField] float boostRampTime = 0.15f;

        [Header("Kerbs")]
        [Tooltip("Most upward speed (m/s) a knock from a kerb, a step or a low ledge may give the car: it rides up, never flies.")]
        [SerializeField] float kerbMaxLift = 1.6f;
        [Tooltip("Contacts this far above the bottom of the wheels (m) count as low (a kerb), not a wall or another car.")]
        [SerializeField] float kerbContactHeight = 0.55f;
        [Tooltip("The highest step (m above the bottom of the wheels) a car driving into it is set up onto, like a kerb, instead of stopping against it.")]
        [SerializeField] float kerbStepHeight = 0.42f;

        [Header("Stunt surfaces")]
        [Tooltip("Pull toward a stunt surface (loops, wall rides) in place of gravity, m/s².")]
        [SerializeField] float stuntGrip = 22f;
        [Tooltip("Speed below which a car on a wall or upside down starts to slide off (m/s).")]
        [SerializeField] float stuntMinSpeed = 9f;

        [Header("Wheels")]
        [SerializeField] Wheel[] wheels = Array.Empty<Wheel>();
        [SerializeField] float wheelRadius = 0.35f;
        [SerializeField] LayerMask groundMask = ~0;

        [Header("Suspension")]
        [SerializeField] float restLength = 0.45f;
        [SerializeField] float springStrength = 12000f;
        [SerializeField] float springDamper = 1300f;

        [Header("Engine")]
        [SerializeField] float acceleration = 18f;
        [SerializeField] float topSpeed = 29f;
        [SerializeField] float topReverseSpeed = 10f;
        [SerializeField] float brakeDeceleration = 15f;
        [SerializeField] float coastDrag = 0.3f;

        [Header("Steering & Grip")]
        [SerializeField] float maxSteerAngle = 32f;
        [SerializeField] float highSpeedSteerAngle = 12f;
        [SerializeField, Range(0f, 1f)] float frontGrip = 0.55f;
        [SerializeField, Range(0f, 1f)] float rearGrip = 0.45f;
        [SerializeField, Range(0f, 1f)] float handbrakeRearGrip = 0.06f;
        [SerializeField] float handbrakeDeceleration = 8f;
        [Tooltip("Max sideways acceleration tyres can produce. Lower = cars slide further when hit.")]
        [SerializeField] float maxGripAcceleration = 35f;

        [Header("Boost")]
        [SerializeField] float boostAcceleration = 18f;
        [SerializeField] float boostCapacity = 2f;
        [SerializeField] float boostRegenPerSecond = 0.35f;
        [Tooltip("Seconds after the last boost before the tank starts filling again (short taps too); run dry, the button must be let go, too.")]
        [SerializeField] float boostEmptyDelay = 10f;

        [Header("Stability")]
        [SerializeField] Vector3 centerOfMass = new(0f, 0.25f, 0f);
        [Tooltip("Seconds a car must lie on its roof or side before it is set back on its wheels (every mode).")]
        [SerializeField] float autoFlipDelay = 3f;
        [Tooltip("Friction of the roof and upper body against the ground once the car is over: it tumbles on, not slides.")]
        [SerializeField] float roofFriction = 0.7f;
        /// <summary>up·world-up at or under which the car counts as over for roof friction: about 66 degrees tipped.</summary>
        const float OverUpness = 0.4f;

        [Header("Bumping")]
        [SerializeField] float minBumpSpeed = 3f;
        const float MaxBumpImpact = 60f; // m/s: no real crash closes faster (a peer's bad numbers stop here)
        [Tooltip("Spin from an off-centre hit: yaw rate change (rad/s) per m/s of impact per metre of lever arm.")]
        [SerializeField] float bumpSpin = 0.08f;
        [Tooltip("Friction between two car bodies (Coulomb, from how hard they press): a hard side swipe drags this car " +
                 "along with the other one, a light brush hardly at all. Never more than it takes to stop the two sliding.")]
        [SerializeField] float carRubFriction = 0.3f;
        [Tooltip("Visual body kick from a hit (degrees per second into the body lean): the lightest hit and the hardest. " +
                 "The body dips, squats or rolls away from the blow and sways back. Looks only.")]
        [SerializeField] Vector2 impactLeanKick = new(26f, 130f);
        [Tooltip("Equivalent speed (m/s) into a wall or obstacle that counts as a hit (sound; sparks and a dent when harder). " +
                 "A loose prop counts by its mass: a light one hit fast is only a tap.")]
        [SerializeField] float minCrashSpeed = 3f;

        [Header("Visuals")]
        [SerializeField] Renderer[] tintRenderers = Array.Empty<Renderer>();
        [Tooltip("Body lean per g when no model tuning is set (degrees: roll out of bends, pitch under brakes).")]
        [SerializeField] float bodyRollPerG = 2.5f;
        [SerializeField] float bodyPitchPerG = 1.2f;
        [SerializeField] float maxBodyLean = 7f;
        [SerializeField] float arcadeBodyPitchScale = 1.8f;
        [SerializeField] float arcadeBodyRollScale = 1.25f;
        [Tooltip("Visual wheel spin multiplier; physics tyre speed remains unchanged.")]
        [SerializeField] float wheelSpinScale = 1.2f;
        [Tooltip("The point (car space) the body leans about: about the axles, so the wheels stay on the ground.")]
        [SerializeField] Vector3 bodyLeanPivot = new(0f, 0.15f, 0f);

        Rigidbody rb;
        SimCarPhysics sim;
        CarTuning tuning;
        readonly Gearbox gearbox = new();
        bool awake;
        float baseTopSpeed, baseTopReverseSpeed, baseBoostAcceleration;
        float boostShare;
        Collider[] colliders;
        MaterialPropertyBlock propertyBlock;

        float throttleInput;
        bool burnoutInput, launchBrakeHeld;
        CarDrivetrainState proxyDrivetrain;
        bool hasProxyDrivetrain;
        LaunchFeedback launchFeedback;
        public LaunchFeedback LaunchMotion => IsInWorld && InputEnabled ? launchFeedback : default;
        float proxyEngineRpm = SimEngine.Idle, proxyEngineLoad;
        float steerInput;
        bool handbrakeInput;
        bool boostInput;

        float steerAngle;
        float boostAmount;
        float boostEmptyUntil = float.NegativeInfinity;
        bool boostNeedsRelease;
        // the room's boost settings over the car's own (SetBoostRules); a negative wait keeps the car's
        float boostPowerScale = 1f, boostRefillScale = 1f, boostEmptyDelayRule = -1f;

        bool muffleAllowed, muffleInput, muffleNeedsRelease;
        float muffleSeconds = 10f, muffleRefillSeconds = 20f, muffleAmount = 10f;

        /// <summary>The fastest a car goes with its exhaust shut (m/s): 40 km/h.</summary>
        public const float MuffledTopSpeed = 40f / 3.6f;

        /// <summary>Exhaust shut: engine barely heard, held to MuffledTopSpeed, no boost. Proxies get it from the owner (SetProxyMuffled).</summary>
        public bool IsMuffled { get; private set; }

        /// <summary>Where simulated: the mode lets this car shut its exhaust now.</summary>
        public bool MuffleAllowed => muffleAllowed;

        /// <summary>Where simulated: the exhaust tank, 0 empty .. 1 full.</summary>
        public float MuffleNormalized => muffleSeconds > 0f ? muffleAmount / muffleSeconds : 0f;

        /// <summary>Where simulated: the tank ran dry with the exhaust held shut, the bang everyone hears.</summary>
        public event Action Backfired;
        float flipTimer;

        // air control: W/S pitch and A/D roll gently, enough to bring a car thrown onto its side back toward its wheels, not to spin it;
        // keys ease in over AirKeyEase and steer the turn rate toward AirTurnRate
        const float AirTurnRate = 1.5f;     // rad/s at a full key: about 85 degrees a second
        const float AirResponse = 2.2f;
        const float AirKeyEase = 0.35f;
        Vector2 airKeys;                    // x: pitch (W +), y: roll (D +), eased

        // ground recovery: lying on side or roof (body down, at most two wheels), A/D roll it so the driver can rock it back
        // ends within RecoverUntilUp of upright; never against a wall or on a car on its wheels
        const float RecoverTurnRate = 3f;     // rad/s at a full key: off the roof in ~2.5 s, off a side in under 1
        const float RecoverResponse = 8f;
        const float RecoverKeyEase = 0.25f;
        const float RecoverUntilUp = 0.75f;   // up·world-up: about 41 degrees off upright
        const float RecoverMaxSpeed = 7f;     // m/s: a car still tumbling is left to it
        float recoverKey, bodyOnGroundAt = float.NegativeInfinity;
        /// <summary>Where simulated: lying over and A/D may roll it back.</summary>
        public bool CanRecover { get; private set; }

        // clean landing: on its wheels after real air time (LandingJudge), seen on every machine (dust ring, CarFx);
        // the driver gets back up to CleanLandingSpeedBack of the speed the touchdown scrubbed, and a little boost
        LandingJudge landing;
        Quaternion landingRotation = Quaternion.identity;
        /// <summary>Share of the boost tank a clean landing tops up.</summary>
        public const float CleanLandingBoost = 0.12f;
        // most speed (m/s) a clean landing gives back, over CleanLandingHold s after it (tyres scrub the speed off just after all are down)
        const float CleanLandingSpeedBack = 3f, CleanLandingHold = 0.3f;
        float cleanHoldUntil, cleanHoldSpeed, cleanHoldBudget;
        Vector3 cleanHoldHeading;
        /// <summary>A clean landing after real air time (LandingJudge), with its size 0..1. Raised on every machine, proxies too.</summary>
        public event Action<CarController, float> CleanLanded;
        /// <summary>Clean and bad landings judged so far (tests, stats).</summary>
        public int CleanLandings { get; private set; }
        public int BadLandings { get; private set; }
        int drivenWheelCount;
        Vector3 lastVelocity;
        Vector3 lastAngularVelocity;
        Vector3 lastVisualPosition;
        float visualSpeed;
        Vector3 proxyVelocity;
        Transform leanBody;
        Vector3 leanBodyPosition;
        Quaternion leanBodyRotation;
        Vector3 leanBodyScale;
        Vector3 smoothedAcceleration;
        Vector2 lean;           // x pitch, y roll (degrees)
        Vector2 leanVelocity;
        Vector3 lastProxyPosition;
        bool simulate = true;

        public Rigidbody Body => rb;
        public SimCarPhysics Sim => sim;
        /// <summary>The base car every model's tuning is laid over; after a change (the drive lab) ApplyTuning takes it up.</summary>
        public SimCarProfile BaseProfile => simProfile;
        /// <summary>Automatic gearbox: gear and revs for sound.</summary>
        public Gearbox Gearbox => gearbox;
        public float EngineRpm => !simulate && hasProxyDrivetrain ? proxyEngineRpm : sim != null ? Mathf.Lerp(gearbox.Rpm, sim.Engine.Rpm, sim.LaunchBlend) : gearbox.Rpm;
        public float EngineLoad => !simulate && hasProxyDrivetrain ? proxyEngineLoad : sim != null ? Mathf.Lerp(Mathf.Abs(sim.EasedThrottle), sim.Engine.Load, sim.LaunchBlend) : Mathf.Abs(Throttle);
        public bool EngineLimiting => !simulate && hasProxyDrivetrain ? proxyDrivetrain.Limiting : sim != null && sim.LaunchBlend > 0f ? sim.Engine.Limiting : gearbox.Limiting;
        public bool UsesDriftHandling => Handling == CarHandling.Drift || Handling == CarHandling.DriftMode;
        public bool HasTireFeedback => simulate ? sim != null : hasProxyDrivetrain;

        public void SetProxyDrivetrain(CarDrivetrainState state)
        {
            if (simulate) return;
            proxyDrivetrain = state;
            hasProxyDrivetrain = true;
        }
        /// <summary>The chosen model's handling and sound (null: the base car).</summary>
        public CarTuning Tuning => tuning;
        public event Action TuningChanged;
        public ReadOnlyArray<Wheel> Wheels => new(wheels);
        public float WheelRadius => wheelRadius;
        /// <summary>The steered wheels' angle (deg, about the car's up), as they are shown - proxies too.</summary>
        public float SteerAngle => steerAngle;
        /// <summary>Tread speed (m/s) the wheels are seen to turn at while the car stands still on dyno rollers. Look only.</summary>
        public float StandInTreadSpeed { get; set; }
        /// <summary>Extra visual body pitch (x, deg) and roll (y, deg) while standing on dyno rollers.</summary>
        public Vector2 StandInBodyTilt { get; set; }
        public void KickBodyLean(float pitchImpulse, float rollImpulse = 0f) =>
            // a slower body would swing further from the same kick: scaled so it sways as far as the base car
            leanVelocity += new Vector2(pitchImpulse, rollImpulse) * (BodyRhythm.x / BaseSwayHz);

        /// <summary>On a hit (CarFx): body lags the blow (nose dips, rear squats, side rolls away), then sways back; looks only, none for weapon knocks</summary>
        public void KickFromImpact(in Impact.ImpactEvent e)
        {
            if (!leanBody || e.other == Impact.ImpactOther.Weapon) return;
            Vector3 push = e.normal;
            if (!(push.sqrMagnitude > 0.01f) || !float.IsFinite(push.x + push.y + push.z)) return;
            Vector3 local = transform.InverseTransformDirection(push);
            local.y = 0f;
            if (local.sqrMagnitude < 0.01f) return;
            local.Normalize();
            float kick = e.Tier == Impact.ImpactTier.Touch
                ? impactLeanKick.x * Mathf.Lerp(0.35f, 1f, e.equivalent / Impact.ImpactEvent.HitFrom)
                : Mathf.Lerp(impactLeanKick.x, impactLeanKick.y, e.Weight);
            // as under acceleration (UpdateBodyLean): pitch against the push along, roll with it across
            KickBodyLean(-local.z * kick, local.x * kick);
        }

        /// <summary>Looks only: the body pushed up (+) or down (-) on its springs, m/s.</summary>
        public void KickBodyHeave(float speed) => heaveVelocity += speed;

        /// <summary>Looks only: the whole car (body and wheels) shown this far from where it is, car space, and its body tilted
        /// (x pitch, y roll, degrees). Stays until set again.</summary>
        public Vector3 ShowOffset { get; set; }
        public Vector2 ShowTilt { get; set; }

        /// <summary>Looks only: the car comes down from this high (m) above where it is and sinks into its springs. With
        /// <paramref name="onceMoved"/> it waits for the jump to its new place, which may come a little later than the word of it.</summary>
        public void DropIn(float height, bool onceMoved = false)
        {
            if (onceMoved)
            {
                dropArmed = height;
                dropArmedUntil = Time.time + DropArmedFor;
                if (Time.time - jumpedAt > 0.15f) return;
            }
            dropArmed = 0f;
            dropHeight = Mathf.Max(0f, height);
            dropVelocity = heave = heaveVelocity = 0f;
        }

        /// <summary>Down from a <see cref="DropIn"/>: on its wheels again, with the speed it came down at (m/s).</summary>
        public event Action<CarController, float> DroppedIn;

        const float DropArmedFor = 0.6f, DropGravity = 15f, HeaveUp = 0.07f, HeaveDown = 0.06f;
        float heave, heaveVelocity, dropHeight, dropVelocity, dropArmed, dropArmedUntil, jumpedAt = float.NegativeInfinity;
        Vector3 shownAt;

        Vector3 WholeCarShown => ShowOffset + Vector3.up * dropHeight;

        void StepShow(float dt)
        {
            Vector3 at = transform.position;
            // further than any car drives in a frame
            if ((at - shownAt).magnitude > 0.4f + 80f * dt)
            {
                jumpedAt = Time.time;
                if (dropArmed > 0f) DropIn(dropArmed);
            }
            if (Time.time > dropArmedUntil) dropArmed = 0f;
            shownAt = at;

            if (dropHeight > 0f)
            {
                dropVelocity += DropGravity * dt;
                dropHeight -= dropVelocity * dt;
                if (dropHeight <= 0f)
                {
                    dropHeight = 0f;
                    heaveVelocity -= dropVelocity * 0.3f;
                    DroppedIn?.Invoke(this, dropVelocity);
                }
            }

            if (heave == 0f && heaveVelocity == 0f) return;
            // the same springs as the sway's, quicker and freer
            float omega = 2f * Mathf.PI * BodyRhythm.x * 1.5f, time = Mathf.Min(dt, 0.05f);
            int steps = Mathf.CeilToInt(time / 0.01f);
            float h = time / steps;
            for (int i = 0; i < steps; i++)
            {
                heaveVelocity += (-heave * omega * omega - heaveVelocity * 0.7f * omega) * h;
                heave += heaveVelocity * h;
            }
            float low = -HeaveRoom();
            if (heave < low || heave > HeaveUp)
            {
                heave = Mathf.Clamp(heave, low, HeaveUp);
                heaveVelocity *= 0.5f;
            }
            if (Mathf.Abs(heave) < 0.0005f && Mathf.Abs(heaveVelocity) < 0.005f) heave = heaveVelocity = 0f;
        }

        // how far the body may sink before an arch meets its tyre; a little always, or a low car would not move at all
        float HeaveRoom()
        {
            float room = HeaveDown;
            foreach (var wheel in wheels)
                if (wheel.visual) room = Mathf.Min(room, wheel.archGap - Mathf.Max(0f, WheelRise(wheel)));
            return Mathf.Max(0.015f, room);
        }

        float mineLandingAfter, mineLandingDeadline, mineSettleUntil;

        /// <summary>Lets the mine's first jump happen, then softens rocking after landing.</summary>
        public void SettleAfterMine()
        {
            if (!simulate) return;
            mineLandingAfter = Time.time + 0.35f;
            mineLandingDeadline = Time.time + 4f;
            mineSettleUntil = 0f;
        }

        void StepMineLanding(float dt)
        {
            if (mineLandingDeadline > 0f && Time.time >= mineLandingAfter)
            {
                if (GroundedWheelCount > 0)
                {
                    mineSettleUntil = Time.time + 1.15f;
                    mineLandingDeadline = 0f;
                }
                else if (Time.time >= mineLandingDeadline) mineLandingDeadline = 0f;
            }
            if (Time.time >= mineSettleUntil) return;
            Vector3 spin = rb.angularVelocity;
            float damping = Mathf.Exp(-4f * dt);
            rb.angularVelocity = new Vector3(spin.x * damping, spin.y, spin.z * damping);
            // once grounded, curb upward rebounds without changing the first airborne arc
            if (GroundedWheelCount > 0 && rb.linearVelocity.y > 0.5f)
            {
                Vector3 velocity = rb.linearVelocity;
                velocity.y = Mathf.Lerp(velocity.y, 0.5f, 1f - Mathf.Exp(-7f * dt));
                rb.linearVelocity = velocity;
            }
        }
        public float TopSpeed => topSpeed;
        public float Throttle => InputEnabled ? throttleInput : 0f;
        /// <summary>Opposing the direction of travel applies the service brake, not engine power.</summary>
        public static bool IsServiceBraking(float throttle, float forwardSpeed) =>
            (throttle < -0.05f && forwardSpeed > 0.5f) || (throttle > 0.05f && forwardSpeed < -0.5f);
        public bool Handbrake => InputEnabled && handbrakeInput;
        public bool BurnoutBraking => InputEnabled && (burnoutInput || launchBrakeHeld);
        public bool IsBurningOut => IsInWorld && Mathf.Abs(ForwardSpeed) < 3f && BurnoutIntensity > .12f;
        public float BurnoutIntensity
        {
            get
            {
                float slip = 0f;
                foreach (var wheel in wheels)
                    if (wheel.grounded && IsBurnoutWheel(wheel)) slip = Mathf.Max(slip, wheel.slide);
                return slip;
            }
        }
        public bool IsBurnoutWheel(Wheel wheel) => sim != null ? sim.IsDriven(wheel) : wheel.driven;

        /// <summary>True where this car's physics runs (its owner). False makes the body a kinematic proxy.</summary>
        public bool Simulate
        {
            get => simulate;
            set
            {
                EndLoose();
                simulate = value;
                rb.isKinematic = !value || !IsInWorld;
                sim?.Reset();
                ResetDrivetrainFeedback();
                boostShare = 0f;
                lastProxyPosition = lastVisualPosition = rb.position;
                proxyVelocity = Vector3.zero;
                visualSpeed = 0f;
            }
        }

        /// <summary>Online: a proxy's yaw rate (degrees/s) as its owner drives it.</summary>
        public Func<float> ProxyYawRate { get; set; }

        /// <summary>World velocity; estimated from movement on proxies, whose kinematic body reports none.</summary>
        public Vector3 Velocity => Physical ? (rb ? rb.linearVelocity : Vector3.zero) : proxyVelocity;

        bool inputEnabled = true;
        public bool InputEnabled
        {
            get => inputEnabled;
            set
            {
                if (inputEnabled == value) return;
                inputEnabled = value;
                if (!value)
                {
                    launchBrakeHeld = false;
                    sim?.CancelLaunch();
                }
            }
        }
        public bool IsInWorld { get; private set; } = true;
        public bool IsBoosting { get; private set; }
        public int GroundedWheelCount { get; private set; }
        public float ForwardSpeed => Vector3.Dot(transform.forward, Velocity);
        public float BoostNormalized => boostCapacity > 0f ? boostAmount / boostCapacity : 0f;
        /// <summary>Where simulated: seconds the boost tank waits after last use before it fills again (0: filling or full).</summary>
        public float BoostEmptyFor => Mathf.Max(0f, boostEmptyUntil - Time.time);
        public Color Color { get; private set; } = Color.white;

        /// <summary>Last car that bumped into this one; useful for knock-out credit.</summary>
        public CarController LastHitBy { get; private set; }
        public float LastHitTime { get; private set; } = float.NegativeInfinity;
        public Vector3 LastHitPoint { get; private set; }
        /// <summary>The last car-on-car hit: how fast the other car drove into this one, and this one into it (m/s).</summary>
        public float LastHitTheirSpeed { get; private set; }
        public float LastHitMySpeed { get; private set; }

        /// <summary>Raised where simulated when another car rams this one, or it crashes into the world; the impact is the closing speed in m/s.</summary>
        public event Action<CarController, float> Bumped;

        /// <summary>Raised where simulated for every hit with the full ImpactEvent: ram, world crash, light-prop touch (no Bumped); new code listens here</summary>
        public event Impact.ImpactHandler Impacted;

        /// <summary>Where simulated: a hit worked out elsewhere (a light prop knocked, see <see cref="Impact.LightProp"/>).</summary>
        public void RaiseImpact(in Impact.ImpactEvent e)
        {
            if (simulate) Impacted?.Invoke(in e);
        }

        /// <summary>Every collider of the car: the hull, its shape and the bump stops (null before it wakes).</summary>
        public IReadOnlyList<Collider> AllColliders => colliders;

        /// <summary>Proxies cannot see the boost tank; the network player tells them when to show boosting.</summary>
        public void SetProxyBoosting(bool boosting)
        {
            if (!simulate) IsBoosting = boosting;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            baseTopSpeed = topSpeed;
            baseTopReverseSpeed = topReverseSpeed;
            baseBoostAcceleration = boostAcceleration;
            gearbox.Configure(5, 0.25f, topSpeed);
            MigrateSimProfile();
            if (useSimPhysics)
            {
                // before the colliders are gathered: it adds a bump stop per wheel
                sim = new SimCarPhysics(transform, rb, wheels, wheelRadius, groundMask, simProfile) { MaxSteerAngle = maxSteerAngle };
                sim.Setup();
            }
            else
            {
                rb.centerOfMass = centerOfMass;
            }
            colliders = GetComponentsInChildren<Collider>();
            RefreshBody();
            propertyBlock = new MaterialPropertyBlock();
            boostAmount = boostCapacity;
            CaptureDefaultChassis();

            foreach (var wheel in wheels)
            {
                if (wheel.driven) drivenWheelCount++;
                wheel.suspensionLength = restLength;
                CaptureVisualRest(wheel);
            }

            awake = true;
            if (pendingChassis.HasValue) ApplyChassis(pendingChassis.Value);
            if (hullPoints != null) ApplyHullShape();
            if (tuning != null) ApplyTuning(tuning);
            else if (DrivingVersion == DrivingVersion.V2) ConfigureSim();
        }

        /// <summary>The car's physical shape: hull box, wheel anchors (car space, wheel order) and radius. A realistic model brings its own (CarModelLibrary.Entry.ownChassis).</summary>
        public struct Chassis
        {
            public Vector3 hullCenter;
            public Vector3 hullSize;
            public Vector3[] anchors;
            public float wheelRadius;
        }

        Chassis defaultChassis;
        Chassis currentChassis;
        Chassis? pendingChassis;

        public event Action ChassisChanged;

        void CaptureDefaultChassis()
        {
            var box = GetComponent<BoxCollider>();
            var anchors = new Vector3[wheels.Length];
            for (int i = 0; i < wheels.Length; i++) anchors[i] = wheels[i].anchor ? wheels[i].anchor.localPosition : Vector3.zero;
            defaultChassis = new Chassis
            {
                hullCenter = box ? box.center : Vector3.zero,
                hullSize = box ? box.size : Vector3.one,
                anchors = anchors,
                wheelRadius = wheelRadius,
            };
            currentChassis = defaultChassis;
        }

        /// <summary>Gives the car another physical shape (null: shared one): moves anchors, resizes hull, rebuilds tyre physics. Every machine does it so proxies collide like their owner.</summary>
        public void SetChassis(Chassis? chassis)
        {
            var target = chassis ?? defaultChassis;
            if (!awake)
            {
                pendingChassis = chassis.HasValue ? target : null;
                return;
            }
            ApplyChassis(target);
        }

        const string HullShapeName = "HullShape";
        Vector3[] hullPoints;
        Mesh hullMesh;

        /// <summary>Convex collider over the hull box from model points (roof, bonnet, screens), cut at the box's bottom for ground clearance; null: box alone</summary>
        public void SetHullShape(Vector3[] points)
        {
            hullPoints = points != null && points.Length >= 4 ? points : null;
            if (awake) ApplyHullShape();
        }

        void ApplyHullShape()
        {
            var shape = transform.Find(HullShapeName);
            if (hullPoints == null)
            {
                if (shape)
                {
                    shape.gameObject.SetActive(false);
                    Destroy(shape.gameObject);
                }
                RefreshColliders();
                return;
            }
            var box = GetComponent<BoxCollider>();
            float bottom = box ? box.center.y - box.size.y * 0.5f : 0.3f;
            var points = new Vector3[hullPoints.Length];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector3(hullPoints[i].x, Mathf.Max(hullPoints[i].y, bottom), hullPoints[i].z);
            if (!shape)
            {
                shape = new GameObject(HullShapeName).transform;
                shape.SetParent(transform, false);
                shape.gameObject.layer = gameObject.layer;
            }
            if (!shape.TryGetComponent(out MeshCollider collider)) collider = shape.gameObject.AddComponent<MeshCollider>();
            if (!hullMesh) hullMesh = new Mesh { name = HullShapeName };
            hullMesh.Clear();
            hullMesh.SetVertices(points);
            // any triangles: the convex shape is cooked from the points alone
            var triangles = new int[(points.Length - 2) * 3];
            for (int i = 0; i < points.Length - 2; i++)
            {
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            hullMesh.SetTriangles(triangles, 0);
            collider.sharedMesh = null;
            collider.convex = true;
            collider.sharedMesh = hullMesh;
            if (box) collider.sharedMaterial = box.sharedMaterial;
            RefreshColliders();
        }

        void OnDestroy()
        {
            if (hullMesh) Destroy(hullMesh);
        }

        // colliders again (a shape came or went), on or off with the car in the world
        void RefreshColliders()
        {
            colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => c.gameObject.activeSelf);
            foreach (var c in colliders) c.enabled = IsInWorld;
            RefreshBody();
        }

        readonly List<Collider> bodyColliders = new();
        Bounds bodyBounds = new(new Vector3(0f, 0.65f, 0f), new Vector3(1.8f, 0.7f, 4f));

        /// <summary>The colliders the body is made of (hull box and model shape), not the bump stops: what a mine, rocket, catch or ball meets.</summary>
        public ReadOnlyItems<Collider> BodyColliders => new(bodyColliders);

        /// <summary>The whole body in car space: the hull box and its shape together, roof and all.</summary>
        public Bounds BodyBounds => bodyBounds;

        /// <summary>m from the car's origin beyond which nothing of its body lies.</summary>
        public float BodyReach
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return (bodyBounds.center.magnitude + bodyBounds.extents.magnitude) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            }
        }

        void RefreshBody()
        {
            Impact.LightProp.IgnoreAll(this); // new colliders: light props still never meet them (they are knocked)
            bodyColliders.Clear();
            var box = GetComponent<BoxCollider>();
            if (box)
            {
                bodyColliders.Add(box);
                bodyBounds = new Bounds(box.center, box.size);
            }
            var shape = transform.Find(HullShapeName);
            if (shape && shape.gameObject.activeSelf && shape.TryGetComponent(out MeshCollider mesh) && mesh.sharedMesh)
            {
                bodyColliders.Add(mesh);
                if (box) bodyBounds.Encapsulate(mesh.sharedMesh.bounds);
                else bodyBounds = mesh.sharedMesh.bounds;
            }

            bodyPoints.Clear();
            bodyPointsAt = -1f;
            if (box)
                for (int i = 0; i < 8; i++)
                    bodyPoints.Add(box.center + Vector3.Scale(box.size * 0.5f,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
            if (bodyColliders.Count > (box ? 1 : 0) && hullMesh) bodyPoints.AddRange(hullMesh.vertices);
        }

        /// <summary>The body point nearest point (world; the point itself when inside). Out of the world: nearest point of BodyBounds.</summary>
        public Vector3 ClosestBodyPoint(Vector3 point)
        {
            Vector3 best = point;
            float bestDistance = float.MaxValue;
            foreach (var c in bodyColliders)
            {
                if (!c || !c.enabled) continue;
                Vector3 q = c.ClosestPoint(point);
                float d = (q - point).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = q;
            }
            if (bestDistance < float.MaxValue) return best;
            Vector3 local = transform.InverseTransformPoint(point);
            return transform.TransformPoint(Vector3.Max(bodyBounds.min, Vector3.Min(bodyBounds.max, local)));
        }

        /// <summary>How far <paramref name="point"/> is from the body's surface (0 inside it).</summary>
        public float BodyDistance(Vector3 point) => Vector3.Distance(point, ClosestBodyPoint(point));

        /// <summary>The body's box in the world, turned with the car and grown by margin, for overlap tests (a catch, a pass, a free reset spot).</summary>
        public (Vector3 center, Vector3 halfExtents, Quaternion rotation) BodyBox(float margin = 0f)
        {
            Vector3 scale = transform.lossyScale;
            return (transform.TransformPoint(bodyBounds.center),
                Vector3.Scale(bodyBounds.extents, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) + Vector3.one * margin,
                transform.rotation);
        }

        bool SameChassis(Chassis a, Chassis b)
        {
            if (a.anchors == null || b.anchors == null || a.anchors.Length != b.anchors.Length) return false;
            if ((a.hullCenter - b.hullCenter).sqrMagnitude > 1e-6f || (a.hullSize - b.hullSize).sqrMagnitude > 1e-6f) return false;
            if (Mathf.Abs(a.wheelRadius - b.wheelRadius) > 1e-4f) return false;
            for (int i = 0; i < a.anchors.Length; i++)
                if ((a.anchors[i] - b.anchors[i]).sqrMagnitude > 1e-6f) return false;
            return true;
        }

        void ApplyChassis(Chassis chassis)
        {
            pendingChassis = null;
            if (chassis.anchors == null || chassis.anchors.Length != wheels.Length || chassis.wheelRadius <= 0f) chassis = defaultChassis;
            if (SameChassis(chassis, currentChassis)) return;
            currentChassis = chassis;

            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i].anchor) wheels[i].anchor.localPosition = chassis.anchors[i];
            if (TryGetComponent(out BoxCollider box))
            {
                box.center = chassis.hullCenter;
                box.size = chassis.hullSize;
            }
            // cut at the hull's new bottom; made before the physics setup below (it gives body colliders the frictionless material)
            if (hullPoints != null) ApplyHullShape();
            wheelRadius = chassis.wheelRadius;

            if (useSimPhysics)
            {
                // bump stops sit under the old wheel spots: away (out of physics now, gone at the frame's end)
                foreach (Transform child in transform)
                    if (child.name.StartsWith("BumpStop_"))
                    {
                        child.gameObject.SetActive(false);
                        Destroy(child.gameObject);
                    }
                sim = new SimCarPhysics(transform, rb, wheels, wheelRadius, groundMask, simProfile) { MaxSteerAngle = maxSteerAngle };
                sim.Setup();
                ConfigureSim();
            }
            colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => c.gameObject.activeSelf);
            foreach (var c in colliders) c.enabled = IsInWorld;
            RefreshBody();
            foreach (var wheel in wheels) wheel.suspensionLength = restLength;
            ChassisChanged?.Invoke();
        }

        void OnValidate() => MigrateSimProfile();

        void MigrateSimProfile()
        {
            if (simProfileVersion >= SimProfileVersion) return;
            if (simProfileVersion < 3 || simProfile == null)
                simProfile = new SimCarProfile();
            else if (simProfileVersion < 4)
            {
                // preserve existing tyre, motor and suspension tuning in v3 prefabs
                var arcade = new SimCarProfile();
                if (Mathf.Approximately(simProfile.highSpeedSteerShare, 0.3f))
                    simProfile.highSpeedSteerShare = arcade.highSpeedSteerShare;
                if (Mathf.Approximately(simProfile.steerLateralAccel, 13f))
                    simProfile.steerLateralAccel = arcade.steerLateralAccel;
                if (Mathf.Approximately(simProfile.steerInRate, 3f))
                    simProfile.steerInRate = arcade.steerInRate;
                if (Mathf.Approximately(simProfile.steerOutRate, 4f))
                    simProfile.steerOutRate = arcade.steerOutRate;
                if (Mathf.Approximately(simProfile.steerRateRise, 12f))
                    simProfile.steerRateRise = arcade.steerRateRise;
                if (Mathf.Approximately(simProfile.steerLag, 0.06f))
                    simProfile.steerLag = arcade.steerLag;
                simProfile.yawRateLowSpeed = arcade.yawRateLowSpeed;
                simProfile.yawRateHighSpeed = arcade.yawRateHighSpeed;
                simProfile.yawAssist = arcade.yawAssist;
                simProfile.yawAssistLimit = arcade.yawAssistLimit;
                simProfile.corneringAssist = arcade.corneringAssist;
                simProfile.highSpeedRearGrip = arcade.highSpeedRearGrip;
                simProfile.throttleOversteer = arcade.throttleOversteer;
            }
            if (simProfileVersion >= 3 && simProfileVersion < 6)
            {
                // upgrade the previous defaults and set the new arcade drift settings
                var arcade = new SimCarProfile();
                simProfile.driftRearGrip = arcade.driftRearGrip;
                simProfile.driftRecoveryTime = arcade.driftRecoveryTime;
                simProfile.driftAngleLimit = arcade.driftAngleLimit;
                simProfile.driftYawAssist = arcade.driftYawAssist;
                simProfile.sidewaysStability = arcade.sidewaysStability;
                if (Mathf.Approximately(simProfile.pitchTransfer, 0.3f)) simProfile.pitchTransfer = arcade.pitchTransfer;
                if (Mathf.Approximately(simProfile.power, 170000f)) simProfile.power = arcade.power;
                if (Mathf.Approximately(simProfile.maxDrivePerKg, 7f)) simProfile.maxDrivePerKg = arcade.maxDrivePerKg;
                if (Mathf.Approximately(simProfile.throttleRampTime, 0.25f)) simProfile.throttleRampTime = arcade.throttleRampTime;
                if (Mathf.Approximately(simProfile.steerInRate, 4.5f)) simProfile.steerInRate = arcade.steerInRate;
                if (Mathf.Approximately(simProfile.steerOutRate, 5f)) simProfile.steerOutRate = arcade.steerOutRate;
                if (Mathf.Approximately(simProfile.steerRateRise, 18f)) simProfile.steerRateRise = arcade.steerRateRise;
                if (Mathf.Approximately(simProfile.steerSpeed, 160f)) simProfile.steerSpeed = arcade.steerSpeed;
                if (Mathf.Approximately(simProfile.steerLag, 0.05f)) simProfile.steerLag = arcade.steerLag;
            }
            if (simProfileVersion == 7)
            {
                // v7 was a first, sharper arcade pass: take this one's values over it
                var arcade = new SimCarProfile();
                simProfile.tireFriction = arcade.tireFriction;
                simProfile.steeredWheelGrip = arcade.steeredWheelGrip;
                simProfile.highSpeedSteerShare = arcade.highSpeedSteerShare;
                simProfile.steerLateralAccel = arcade.steerLateralAccel;
                simProfile.yawRateLowSpeed = arcade.yawRateLowSpeed;
                simProfile.yawAssist = arcade.yawAssist;
            }
            else if (simProfileVersion >= 3 && simProfileVersion < 7)
            {
                // more arcade: more grip, quicker sharper steering, holds its line
                var arcade = new SimCarProfile();
                Up(ref simProfile.tireFriction, 1.15f, arcade.tireFriction);
                Up(ref simProfile.steeredWheelGrip, 1.05f, arcade.steeredWheelGrip);
                Up(ref simProfile.highSpeedSteerShare, 0.38f, arcade.highSpeedSteerShare);
                Up(ref simProfile.steerLateralAccel, 17f, arcade.steerLateralAccel);
                Up(ref simProfile.steerInRate, 7f, arcade.steerInRate);
                Up(ref simProfile.steerOutRate, 8f, arcade.steerOutRate);
                Up(ref simProfile.yawRateLowSpeed, 1.4f, arcade.yawRateLowSpeed);
                Up(ref simProfile.yawRateHighSpeed, 0.85f, arcade.yawRateHighSpeed);
                Up(ref simProfile.yawAssist, 4f, arcade.yawAssist);
                Up(ref simProfile.yawAssistLimit, 4f, arcade.yawAssistLimit);
                Up(ref simProfile.corneringAssist, 0.3f, arcade.corneringAssist);
                Up(ref simProfile.highSpeedRearGrip, 0.18f, arcade.highSpeedRearGrip);
                Up(ref simProfile.sidewaysStability, 2.4f, arcade.sidewaysStability);
                Up(ref simProfile.maxDrivePerKg, 9f, arcade.maxDrivePerKg);
                Up(ref simProfile.throttleRampTime, 0.12f, arcade.throttleRampTime);
                Up(ref simProfile.brakePerKg, 13f, arcade.brakePerKg);
            }
            if (simProfileVersion < 9)
            {
                var arcade = new SimCarProfile();
                Up(ref simProfile.dragArea, 5.05f, arcade.dragArea);
                Up(ref topSpeed, 24f, 29f);
                Up(ref acceleration, 16f, 18f);
            }
            if (simProfileVersion < 10)
            {
                var arcade = new SimCarProfile();
                Up(ref simProfile.engineBrakePerKg, 2f, arcade.engineBrakePerKg);
                Up(ref brakeDeceleration, 25f, 15f);
                simProfile.antiLock = true;
            }
            if (simProfileVersion < 11)
            {
                var arcade = new SimCarProfile();
                Up(ref simProfile.maxDrivePerKg, 8.8f, arcade.maxDrivePerKg);
                Up(ref simProfile.throttleRampTime, 0.09f, arcade.throttleRampTime);
            }
            if (simProfileVersion < 12)
                Up(ref simProfile.steerRateRise, 32f, new SimCarProfile().steerRateRise); // a quicker first answer to the key
            if (simProfileVersion < 13)
                Up(ref simProfile.pitchTransfer, 0.25f, new SimCarProfile().pitchTransfer); // braking and gas move more weight
            if (simProfileVersion < 14)
                Up(ref simProfile.highSpeedRearGrip, 0.25f, new SimCarProfile().highSpeedRearGrip); // the tail may go at speed too
            if (simProfileVersion < 15)
                Up(ref simProfile.sidewaysStability, 3.2f, new SimCarProfile().sidewaysStability); // a slide is hardly pushed back
            if (simProfileVersion < 16)
            {
                var arcade = new SimCarProfile();
                if (simProfileVersion == 15) Up(ref simProfile.sidewaysStability, 0f, arcade.sidewaysStability);
                Up(ref simProfile.throttleOversteer, 0.16f, arcade.throttleOversteer); // full gas in a slow corner swings the tail less far
            }
            simProfileVersion = SimProfileVersion;
        }

        // a value still at the old default moves to the new one; a hand-tuned one stays
        static void Up(ref float value, float old, float now)
        {
            if (Mathf.Approximately(value, old)) value = now;
        }

        /// <summary>Makes the car drive like the chosen model (CarModelLibrary.Entry.tuning); only the simulating machine feels it, proxies carry the mass</summary>
        public void ApplyTuning(CarTuning value)
        {
            bool changed = tuning != value;
            tuning = value;
            if (!awake || value == null) return;
            topSpeed = baseTopSpeed * value.topSpeedScale;
            topReverseSpeed = baseTopReverseSpeed * Mathf.Min(1f, value.topSpeedScale);
            boostAcceleration = baseBoostAcceleration * value.boostScale;
            gearbox.Configure(value.gearCount, value.shiftTime, topSpeed * TwistTopSpeed, value.engineSound);
            ConfigureSim();
            if (changed) { sim?.Reset(); ResetDrivetrainFeedback(); }
            TuningChanged?.Invoke();
        }

        // times the car's own, where simulated: gravity, tyre grip, engine power (and some top speed)
        float twistGravity = 1f, twistGrip = 1f, twistEngine = 1f;

        /// <summary>Top speed the engine twist gives, part of the power's gain.</summary>
        float TwistTopSpeed => 1f + (twistEngine - 1f) * 0.6f;

        /// <summary>Gravity, tyre grip and engine power multipliers (1 each: none), set every frame from the replicated twist</summary>
        public void SetRoundTwist(float gravity, float grip, float engine)
        {
            gravity = float.IsFinite(gravity) ? Mathf.Clamp(gravity, 0.1f, 3f) : 1f;
            grip = float.IsFinite(grip) ? Mathf.Clamp(grip, 0.1f, 3f) : 1f;
            engine = float.IsFinite(engine) ? Mathf.Clamp(engine, 0.25f, 3f) : 1f;
            twistGravity = gravity;
            if (Mathf.Approximately(grip, twistGrip) && Mathf.Approximately(engine, twistEngine)) return;
            twistGrip = grip;
            twistEngine = engine;
            if (!awake) return;
            if (tuning != null) gearbox.Configure(tuning.gearCount, tuning.shiftTime, topSpeed * TwistTopSpeed, tuning.engineSound);
            else gearbox.Configure(5, 0.25f, topSpeed * TwistTopSpeed);
            ConfigureSim();
        }

        /// <summary>Replicated twist: car-on-car crashes bounce like bumper cars (the hit car leaves faster than the rammer); static so both cars agree</summary>
        public static bool BouncyCrashes { get; set; }
        const float BouncyRestitution = 1.25f;

        /// <summary>The mode's handling setup on this car (see <see cref="CarHandling"/>).</summary>
        public CarHandling Handling { get; private set; }

        /// <summary>A mode's handling help (the bomb carrier): more grip, a sharper and quicker turn, a little more pull.</summary>
        public bool HandlingBoost => Handling == CarHandling.Agile;

        public void SetHandlingBoost(bool value) => SetHandling(value ? CarHandling.Agile : CarHandling.Normal);

        public void SetHandling(CarHandling value)
        {
            if (Handling == value) return;
            Handling = value;
            if (awake) ConfigureSim();
        }

        /// <summary>The chosen drift preset; remembered even outside Drift mode.</summary>
        public DrivingVersion SelectedDriftVersion => SessionDrivingVersion ?? drivingVersion;

        /// <summary>All other modes retain their original handling.</summary>
        public DrivingVersion DrivingVersion => Handling == CarHandling.DriftMode ? SelectedDriftVersion : DrivingVersion.V1;

        /// <summary>The player's pick for the running game (kept in PlayerPrefs once made in the settings); scene/prefab defaults stay intact.</summary>
        public static DrivingVersion? SessionDrivingVersion { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDrivingSession() => SessionDrivingVersion =
            PlayerPrefs.HasKey(DriftVersionKey) ? (DrivingVersion)PlayerPrefs.GetInt(DriftVersionKey) : (DrivingVersion?)null;

        const string DriftVersionKey = "carparty.driftVersion";

        /// <summary>The settings' pick: for this game and the next ones; null forgets it.</summary>
        public static void ChooseDrivingVersion(DrivingVersion? version)
        {
            if (version.HasValue) PlayerPrefs.SetInt(DriftVersionKey, (int)version.Value);
            else PlayerPrefs.DeleteKey(DriftVersionKey);
            PlayerPrefs.Save();
            SetSessionDrivingVersion(version);
        }

        public static void SetSessionDrivingVersion(DrivingVersion? version)
        {
            if (SessionDrivingVersion == version) return;
            SessionDrivingVersion = version;
            foreach (var car in All)
                if (car && car.awake) car.ConfigureSim();
        }

        public void SetDrivingVersion(DrivingVersion version)
        {
            if (drivingVersion == version) return;
            drivingVersion = version;
            if (awake) ConfigureSim();
        }

        /// <summary>The drift setup's extra steering lock, for catching a slide with opposite lock.</summary>
        const float DriftSteerLockScale = 1.4f;

        void ConfigureSim()
        {
            if (sim == null) return;
            bool driftHandling = Handling == CarHandling.Drift || Handling == CarHandling.DriftMode;
            // the models' own helps are for the road: every car drifts by the same setup
            var profile = tuning != null ? tuning.Apply(simProfile, character: !driftHandling) : simProfile.Clone();
            // older garage presets give a small cross-axle assist: keep their ratios in drift; in road modes the FWD/RWD label drives the tyres
            if (!driftHandling && tuning != null) profile.SettleForRoad(Planted);
            else if (Planted) profile.Plant();
            if (driftHandling)
            {
                profile.rearDriveTraction = 1f;
                profile.burnoutGear = SimCarProfile.DriftBurnoutGear;
            }
            sim.MaxSteerAngle = driftHandling ? maxSteerAngle * DriftSteerLockScale : maxSteerAngle;
            if (driftHandling && DrivingVersion == DrivingVersion.V1)
            {
                // rear-biased drive (front-driven keeps a little front pull), near-locked diff, more power to hold a slide
                profile.frontDriveShare = Mathf.Min(profile.frontDriveShare, 0.15f);
                profile.lsdLock = Mathf.Max(profile.lsdLock, 0.85f);
                profile.power *= 1.3f;
                profile.maxDrivePerKg *= 1.15f;
                profile.tractionControl = false;
                profile.stabilityControl = false;
                // front bites, rear lets go under power with wheel turned, further on handbrake; some rear grip stays at speed to run straight
                profile.steeredWheelGrip *= 1.15f;
                profile.highSpeedRearGrip *= 0.4f;
                profile.throttleOversteer = Mathf.Max(profile.throttleOversteer, 0.35f);
                profile.driftRearGrip = Mathf.Min(profile.driftRearGrip, 0.66f);
                // out of a slide (wheel straightened or off throttle) grip is back in half a second
                profile.driftRecoveryTime = 0.5f;
                profile.powerDriftHold = 0.85f;
                // firm yaw help in the slide, straightening past 45 degrees so a held slide doesn't become a spin
                profile.driftAngleLimit = 45f;
                profile.driftYawAssist = Mathf.Max(profile.driftYawAssist, 6f);
                profile.driftYawLimit = 9f;
                // arcade help: a held slide keeps its speed and carries the car round
                profile.driftMomentum = 7f;
                profile.driftCarve = 4f;
                // helpers that pull a sliding car straight: turned down (they only act out of a slide), not off
                profile.sidewaysStability *= 0.6f;
                profile.yawAssist *= 0.8f;
                profile.corneringAssist *= 0.4f;
                profile.steerLateralAccel *= 1.3f;
                profile.highSpeedSteerShare = Mathf.Min(1f, profile.highSpeedSteerShare * 1.35f);
                profile.steerInRate *= 1.2f;
            }
            profile.drivingVersion = DrivingVersion;
            profile.driftV2 = driftV2 ?? new DriftV2Settings();
            if (DrivingVersion == DrivingVersion.V2)
            {
                // the original is rear driven: keep model power/mass, replace only handling helpers
                profile.frontDriveShare = 0f;
                profile.tractionControl = false;
                profile.stabilityControl = false;
            }
            if (Handling is CarHandling.Agile or CarHandling.Football)
            {
                profile.tireFriction *= 1.25f;
                profile.steeredWheelGrip *= 1.1f;
                profile.steerLateralAccel *= 1.4f;
                profile.highSpeedSteerShare = Mathf.Min(1f, profile.highSpeedSteerShare * 1.4f);
                profile.steerInRate *= 1.3f;
                profile.yawRateLowSpeed *= 1.3f;
                profile.yawRateHighSpeed *= 1.45f;
                profile.yawAssist *= 1.5f;
                profile.yawAssistLimit *= 1.6f;
                profile.corneringAssist = Mathf.Min(1f, profile.corneringAssist + 0.25f);
                profile.sidewaysStability *= 1.4f;
                profile.power *= 1.1f;
                profile.maxDrivePerKg *= 1.15f;
            }
            if (Handling == CarHandling.Football)
            {
                profile.power *= 1.25f;
                profile.maxDrivePerKg *= 1.35f;
                profile.yawRateLowSpeed *= 1.15f;
                profile.steerInRate *= 1.15f;
            }
            // the round's twist: ice under the tyres (less grip, and the straightening helpers with it), a stronger engine
            if (!Mathf.Approximately(twistGrip, 1f))
            {
                profile.tireFriction *= twistGrip;
                profile.sidewaysStability *= twistGrip;
                profile.corneringAssist *= twistGrip;
            }
            if (!Mathf.Approximately(twistEngine, 1f))
            {
                profile.power *= twistEngine;
                profile.maxDrivePerKg *= twistEngine;
            }
            sim.Configure(profile);
        }

        /// <summary>Per-vehicle hood camera mount point on the body mesh.</summary>
        public Transform HoodCameraAnchor { get; private set; }
        public Vector3 HoodCameraLocal { get; private set; } = new(0f, 1.05f, 1.15f);
        public float CameraHeightOffset => Mathf.Max(0f, HoodCameraLocal.y - 1.32f) * 1.15f;
        public float CameraDistanceOffset => Mathf.Max(0f, bodyBounds.size.z - 4.7f) * 0.7f + CameraHeightOffset * 0.8f;

        /// <summary>The body visual (model) and a count that goes up whenever another one is bound (ChaseCamera's CameraCarShell).</summary>
        public Transform BodyVisual => leanBody;
        public int BodyVersion { get; private set; }

        /// <summary>World to car space with the body's lean taken out, so CarDirt's grime stays stuck to the paint.</summary>
        public Matrix4x4 UnleanedBodyFrame()
        {
            if (!leanBody || !leanBody.parent) return transform.worldToLocalMatrix;
            var rest = Matrix4x4.TRS(leanBodyPosition, leanBodyRotation, leanBodyScale);
            return transform.worldToLocalMatrix * leanBody.parent.localToWorldMatrix * rest * leanBody.worldToLocalMatrix;
        }

        /// <summary>The body mesh (from CarVisuals) that leans with acceleration; its current pose is upright. Call before BindWheelVisuals.</summary>
        public void BindBody(Transform body)
        {
            leanBody = body;
            BodyVersion++;
            HoodCameraAnchor = body ? FindChildDeep(body, CarVisuals.HoodCameraName) : null;
            steeringWheel = body ? SteeringWheelVisual.Find(body, transform) : null;
            if (!body) return;
            leanBodyPosition = body.localPosition;
            leanBodyRotation = body.localRotation;
            leanBodyScale = body.localScale;
            lean = leanVelocity = Vector2.zero;
            if (HoodCameraAnchor) HoodCameraLocal = transform.InverseTransformPoint(HoodCameraAnchor.position);
        }

        static Transform FindChildDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindChildDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        // arch gaps of a body once measured, by what it is made of (CarVisuals): the search reads every vertex of the car
        static readonly Dictionary<object, float[]> ArchGaps = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetArchGaps() => ArchGaps.Clear();

        /// <param name="sameBody">Equal for bodies built alike (model, parts, wheels): they share one measuring. Null: measured each time.</param>
        public void BindWheelVisuals(IReadOnlyList<Transform> visuals, object sameBody = null)
        {
            for (int i = 0; i < wheels.Length && i < visuals.Count; i++)
            {
                wheels[i].visual = visuals[i];
                CaptureVisualRest(wheels[i]);
            }
            archTask = null;
            if (sameBody != null && ArchGaps.TryGetValue(sameBody, out var known) && known.Length == wheels.Length)
            {
                for (int i = 0; i < wheels.Length; i++) wheels[i].archGap = known[i];
                return;
            }
            archBody = sameBody;
            MeasureArchGaps(wait: !Application.isPlaying);
        }

        // the gaps being measured, and for which body
        System.Threading.Tasks.Task<float[]> archTask;
        object archBody;

        void TakeArchGaps()
        {
            if (archTask == null || !archTask.IsCompleted) return;
            var gaps = archTask.Result;
            archTask = null;
            for (int i = 0; i < wheels.Length && i < gaps.Length; i++) wheels[i].archGap = gaps[i];
            if (archBody != null && Application.isPlaying) ArchGaps[archBody] = gaps;
        }

        // arch room when a model's body can't be read: about what the kit's cars leave over their tyres
        const float DefaultArchGap = 0.05f;

        // how far each tyre can rise into its arch before the body's own mesh covers it: the lowest body vertex over the
        // tread, less the tyre's height under it; the body's lean and the wheel's rise share this room (UpdateBodyLean)
        static readonly Unity.Profiling.ProfilerMarker ArchMarker = new("Car build: arches");

        void MeasureArchGaps(bool wait)
        {
            using var _ = ArchMarker.Auto();
            foreach (var wheel in wheels) wheel.archGap = DefaultArchGap;
            if (!leanBody) return;
            var arches = new List<(Vector3 centre, float radius, float halfWidth)>();
            foreach (var wheel in wheels)
                arches.Add(wheel.visual ? (wheel.visualRestPosition, wheel.visualRadius > 0.05f ? wheel.visualRadius : wheelRadius, Mathf.Max(0.08f, WheelHalfWidth(wheel)))
                    : (Vector3.zero, 0f, 0f));
            var shapes = new List<(Vector3[] points, Matrix4x4 toCar)>();
            var toCar = transform.worldToLocalMatrix;
            foreach (var filter in leanBody.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || OnAWheel(filter.transform)) continue;
                shapes.Add((CarDamage.StockPoints(mesh), toCar * filter.transform.localToWorldMatrix));
            }
            archTask = System.Threading.Tasks.Task.Run(() => GapsOver(arches, shapes));
            if (!wait) return;
            archTask.Wait();
            TakeArchGaps();
        }

        // any thread
        static float[] GapsOver(List<(Vector3 centre, float radius, float halfWidth)> arches, List<(Vector3[] points, Matrix4x4 toCar)> shapes)
        {
            var gaps = new float[arches.Count];
            for (int i = 0; i < gaps.Length; i++) gaps[i] = float.PositiveInfinity;
            foreach (var (vertices, m) in shapes)
                for (int i = 0; i < gaps.Length; i++)
                {
                    var (c, r, halfWidth) = arches[i];
                    if (r <= 0f) continue;
                    foreach (var v in vertices)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v);
                        float dz = p.z - c.z;
                        if (Mathf.Abs(p.x - c.x) > halfWidth || Mathf.Abs(dz) > r * 0.8f || p.y < c.y) continue;
                        float gap = p.y - c.y - Mathf.Sqrt(r * r - dz * dz);
                        // inside the tyre: a liner or caliper, not the arch
                        if (gap > 0.005f && gap < gaps[i]) gaps[i] = gap;
                    }
                }
            for (int i = 0; i < gaps.Length; i++) gaps[i] = float.IsPositiveInfinity(gaps[i]) ? DefaultArchGap : Mathf.Clamp(gaps[i], 0.01f, 0.2f);
            return gaps;
        }

        bool OnAWheel(Transform t)
        {
            foreach (var wheel in wheels)
                if (wheel.visual && t.IsChildOf(wheel.visual)) return true;
            return false;
        }

        static float WheelHalfWidth(Wheel wheel)
        {
            var filter = wheel.visual.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh) return 0f;
            return Mathf.Abs(Vector3.Scale(filter.sharedMesh.bounds.extents, filter.transform.lossyScale).x);
        }

        // m the wheel's visual sits above where it rests (into the arch), held to its arch room
        float WheelRise(Wheel wheel) => Mathf.Min(VisualRestSuspension - wheel.suspensionLength, wheel.archGap);

        // suspension length the models are fitted at (car standing); the arcade forces' wheel hangs at restLength
        float VisualRestSuspension => sim != null ? sim.Profile.wheelCenterBelowAnchor : restLength;

        void CaptureVisualRest(Wheel wheel)
        {
            if (!wheel.visual) return;
            wheel.visualRestPosition = transform.InverseTransformPoint(wheel.visual.position);
            wheel.visualRestRotation = Quaternion.Inverse(transform.rotation) * wheel.visual.rotation;
            // the tyre's own size (axle along X): a smaller modelled wheel spins faster at the same speed
            var filter = wheel.visual.GetComponentInChildren<MeshFilter>();
            if (filter && filter.sharedMesh)
            {
                Vector3 extents = Vector3.Scale(filter.sharedMesh.bounds.extents, filter.transform.lossyScale);
                wheel.visualRadius = Mathf.Max(Mathf.Abs(extents.y), Mathf.Abs(extents.z));
            }
        }

        void OnEnable()
        {
            All.Add(this);
            Impact.LightProp.IgnoreAll(this);
            if (awake && SessionDrivingVersion.HasValue) ConfigureSim();
        }
        void OnDisable() => All.Remove(this);

        public void SetInput(float throttle, float steer, bool handbrake, bool boost, bool burnout = false)
        {
            if (burnoutInput && !burnout && throttle < -.05f) launchBrakeHeld = true;
            if (throttle >= -.05f) launchBrakeHeld = false;
            burnoutInput = burnout;
            // legacy callers pass the cancelled W+S axis; analog pedals pass positive gas
            if (burnout && throttle == 0f) throttle = 1f;
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            steerInput = Mathf.Clamp(steer, -1f, 1f);
            handbrakeInput = handbrake;
            boostInput = boost;
        }

        public void SetColor(Color color)
        {
            Color = color;
            foreach (var r in tintRenderers)
            {
                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, color);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        /// <summary>Moves the car, still. Boost refills unless an empty tank is waiting out its delay; freshStart (new round) always refills</summary>
        public void Teleport(Vector3 position, Quaternion rotation, bool freshStart = false)
        {
            EndLoose();
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.position = position;
            rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            lastVelocity = Vector3.zero;
            lastProxyPosition = position;
            proxyVelocity = Vector3.zero;
            flipTimer = 0f;
            landing = default;
            landingRotation = rotation;
            cleanHoldUntil = 0f;
            settling = freshStart;
            if (freshStart || BoostEmptyFor <= 0f) RefillBoost();
            boostShare = 0f;
            Draft = 0f;
            sim?.Reset();
            airSteady.Reset();
            gearbox.Reset();
            ResetDrivetrainFeedback();
            smoothedAcceleration = Vector3.zero;
            lean = leanVelocity = Vector2.zero;
            heave = heaveVelocity = dropHeight = 0f;
            LastHitBy = null;
            crashHardness = 0f;
            gapTrails.Clear();
        }

        /// <summary>The races: thrown off the ground the car flies lower, lands on its wheels more often and rolls back onto them by itself
        /// (<see cref="AirSteady"/>); a blast moves a heavy car less.</summary>
        public bool SteadyInAir { get; set; }
        readonly AirSteady airSteady = new();

        /// <summary>Where simulated: a knock from outside (rocket, mine, shove): keeps keepSpeed of the speed, then a velocity change and yaw spin (rad/s).</summary>
        public void ApplyKnock(Vector3 velocityChange, float yawChange, float keepSpeed = 1f)
        {
            if (!simulate || rb.isKinematic) return;
            rb.linearVelocity *= Mathf.Clamp01(keepSpeed);
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
            if (velocityChange.y > 6f) airSteady.Float();
            if (Mathf.Abs(yawChange) > 0f) rb.AddTorque(transform.up * yawChange, ForceMode.VelocityChange);
        }

        /// <summary>Where simulated: a blast at hull point localPoint (car space): velocity change plus the spin a push that far off the centre of mass gives.</summary>
        public void ApplyBlast(Vector3 localPoint, Vector3 velocityChange, float keepSpeed = 1f)
        {
            if (!simulate || rb.isKinematic) return;
            if (SteadyInAir) velocityChange *= AirSteady.MassShare(rb.mass);
            rb.linearVelocity *= Mathf.Clamp01(keepSpeed);
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
            Vector3 arm = transform.TransformPoint(localPoint) - rb.worldCenterOfMass;
            Vector3 spin = Vector3.ClampMagnitude(Vector3.Cross(arm, velocityChange) * BlastSpinPerArm, MaxBlastSpin);
            // tipping (pitch and roll) is what leaves a car on its roof; the spin about its own up is all show
            Vector3 yaw = transform.up * Vector3.Dot(spin, transform.up);
            spin = yaw + Vector3.ClampMagnitude(spin - yaw, MaxBlastTip);
            rb.AddTorque(spin, ForceMode.VelocityChange);
        }

        // blast spin (rad/s) per metre of lever arm and m/s of push, and its cap: the car's own inertia would hardly turn it
        // with no air levelling the tip is held to MaxBlastTip: uncapped, 44% of blasted cars landed on roof or side; at 1.4 one in six (CarRecoveryTests)
        const float BlastSpinPerArm = 0.12f, MaxBlastSpin = 4f, MaxBlastTip = 1.4f;

        /// <summary>Where simulated: the room's boost settings: push and refill (times the car's own), seconds an emptied tank waits (negative: boostEmptyDelay).</summary>
        public void SetBoostRules(float power, float refill, float emptyDelay)
        {
            boostPowerScale = float.IsFinite(power) ? Mathf.Clamp(power, 0.1f, 5f) : 1f;
            boostRefillScale = float.IsFinite(refill) ? Mathf.Clamp(refill, 0.1f, 5f) : 1f;
            boostEmptyDelayRule = float.IsFinite(emptyDelay) ? Mathf.Min(emptyDelay, 60f) : -1f;
        }

        float EmptyDelay => boostEmptyDelayRule >= 0f ? boostEmptyDelayRule : boostEmptyDelay;

        /// <summary>Where simulated: whether a mode lets the exhaust be shut, seconds it holds, seconds an empty one takes to refill. Not allowed: open and full.</summary>
        public void SetMuffleRules(bool allowed, float seconds, float refillSeconds)
        {
            muffleAllowed = allowed;
            muffleSeconds = float.IsFinite(seconds) ? Mathf.Clamp(seconds, 0.5f, 120f) : 10f;
            muffleRefillSeconds = float.IsFinite(refillSeconds) ? Mathf.Clamp(refillSeconds, 0.5f, 600f) : 20f;
            if (!allowed)
            {
                muffleAmount = muffleSeconds;
                muffleNeedsRelease = false;
            }
            else muffleAmount = Mathf.Min(muffleAmount, muffleSeconds);
        }

        /// <summary>Where simulated: the driver holds the exhaust shut (the Muffle key, left Ctrl by default).</summary>
        public void SetMuffleInput(bool held) => muffleInput = held;

        /// <summary>Proxies cannot see the tank; the network player tells them when the exhaust is shut.</summary>
        public void SetProxyMuffled(bool muffled)
        {
            if (!simulate) IsMuffled = muffled;
        }

        // exhaust tank per step, like the boost's: drains while shut; held past empty it bangs (Backfired) and stays open until the key is let go
        // open, it refills from empty in muffleRefillSeconds
        void StepMuffle(float dt)
        {
            if (!muffleInput) muffleNeedsRelease = false;
            if (!muffleAllowed || !IsInWorld)
            {
                IsMuffled = false;
                if (!muffleAllowed) muffleAmount = muffleSeconds;
                return;
            }
            IsMuffled = muffleInput && !muffleNeedsRelease && muffleAmount > 0f;
            if (IsMuffled)
            {
                muffleAmount = Mathf.Max(0f, muffleAmount - dt);
                if (muffleAmount <= 0f)
                {
                    IsMuffled = false;
                    muffleNeedsRelease = true;
                    Backfired?.Invoke();
                }
            }
            else muffleAmount = Mathf.Min(muffleSeconds, muffleAmount + muffleSeconds / muffleRefillSeconds * dt);
        }

        // top speed now: shut exhaust holds it down, another car's slipstream lets it pass a little, a battered engine (Wear) holds it lower
        float SpeedLimit => (IsMuffled ? Mathf.Min(topSpeed, MuffledTopSpeed) : topSpeed * TwistTopSpeed * (1f + DraftTopSpeed * Draft)) * WearTopSpeed;

        const float TopSpeedEase = 0.05f; // share a second: felt as thicker or thinner air, not as a brake or a push
        float topSpeedShare = 1f;

        /// <summary>A mode's say in the top speed as a share of the car's own (1: none), per frame; it comes and goes gently.</summary>
        public void EaseTopSpeed(float share, float dt)
        {
            share = float.IsFinite(share) ? Mathf.Clamp(share, 0.5f, 1.5f) : 1f;
            topSpeedShare = Mathf.MoveTowards(topSpeedShare, share, TopSpeedEase * dt);
            if (sim != null) sim.TopSpeedShare = topSpeedShare;
        }

        /// <summary>Crash damage by zone, 0..1: x front (the engine), y rear, z left, w right. Zero except in the derby (SetWear).</summary>
        public Vector4 Wear { get; private set; }

        /// <summary>On fire (a mode's say, e.g. the minefield's battered cars): flames and black smoke, the driving untouched.</summary>
        public bool Burning { get; set; }

        /// <summary>Where simulated: drives as battered as it is: smashed front, less power and top speed; rear, less power; a smashed side pulls the car toward it.</summary>
        public void SetWear(float front, float rear, float left, float right)
        {
            static float Clean(float v) => float.IsFinite(v) ? Mathf.Clamp01(v) : 0f;
            Wear = new Vector4(Clean(front), Clean(rear), Clean(left), Clean(right));
        }

        float WearPower => Mathf.Clamp(1f - 0.55f * Wear.x - 0.35f * Wear.y, 0.15f, 1f);
        float WearTopSpeed => Mathf.Clamp(1f - 0.35f * Wear.x - 0.15f * Wear.y, 0.4f, 1f);
        // steering pull (right +), from the side hurt more, growing with speed up to 50 km/h
        float WearPull => (Wear.w - Wear.z) * 0.28f * Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / 14f);

        // close behind another car going the same way, fast: its air tows this one (builds over a moment, fades slower),
        // lets it pass top speed and fills boost quicker
        const float DraftMinSpeed = 14f;     // m/s (50 km/h), both cars
        const float DraftReach = 28f;        // m behind the other at most
        const float DraftNear = 3.5f;        // m: closer than this is bumping, not drafting
        const float DraftHalfWidth = 2.6f;   // m sideways from its line
        const float DraftTopSpeed = 0.1f;    // share past the top speed at full tow
        const float DraftPull = 3f;          // m/s² at full tow
        const float DraftRefill = 2.5f;      // extra boost refill (times the usual) at full tow

        /// <summary>Where simulated: how much of another car's slipstream this one is in (0 none .. 1 right behind).</summary>
        public float Draft { get; private set; }

        void StepDraft(float dt)
        {
            float want = 0f;
            float speed = ForwardSpeed;
            if (speed > DraftMinSpeed && GroundedWheelCount > 0 && !IsMuffled)
            {
                Vector3 heading = Velocity.normalized;
                foreach (var other in All)
                {
                    if (!other || other == this || !other.IsInWorld) continue;
                    Vector3 otherVelocity = other.Velocity;
                    if (otherVelocity.magnitude < DraftMinSpeed || Vector3.Dot(otherVelocity.normalized, heading) < 0.85f) continue;
                    Vector3 local = transform.InverseTransformPoint(other.transform.position);
                    if (local.z < DraftNear || local.z > DraftReach || Mathf.Abs(local.x) > DraftHalfWidth || Mathf.Abs(local.y) > 3f) continue;
                    float along = 1f - Mathf.InverseLerp(8f, DraftReach, local.z);
                    float across = 1f - Mathf.Abs(local.x) / DraftHalfWidth;
                    want = Mathf.Max(want, along * across * across);
                }
            }
            Draft = Mathf.MoveTowards(Draft, want, dt * (want > Draft ? 0.8f : 1.4f));
            if (Draft > 0.01f && GroundedWheelCount > 0 && throttleInput > 0.1f && InputEnabled)
                rb.AddForce(transform.forward * (DraftPull * Draft), ForceMode.Acceleration);
        }

        // over the muffled limit (it was faster when the exhaust shut): eased down, not stopped dead
        void HoldToMuffledSpeed(float dt)
        {
            if (!IsMuffled) return;
            float over = Mathf.Abs(ForwardSpeed) - MuffledTopSpeed;
            if (over <= 0f) return;
            rb.AddForce(-transform.forward * (Mathf.Sign(ForwardSpeed) * Mathf.Min(over * 3f, 8f)), ForceMode.Acceleration);
        }

        /// <summary>Where simulated: boost added to the tank (share of a full one; below 0 taken, the boost thief). Added, an empty tank's wait ends; taken, none starts.</summary>
        public void AddBoost(float share)
        {
            if (!float.IsFinite(share)) return;
            boostAmount = Mathf.Clamp(boostAmount + share * boostCapacity, 0f, boostCapacity);
            if (share > 0f) boostEmptyUntil = float.NegativeInfinity;
        }

        /// <summary>Where simulated: a full boost tank (the nitro power-up).</summary>
        public void RefillBoost()
        {
            boostAmount = boostCapacity;
            boostEmptyUntil = float.NegativeInfinity;
        }

        // grip from the tyres and strong brakes (SimCarProfile.Plant): every car but in the drift setups and football, which have their own
        bool Planted => Handling is CarHandling.Normal or CarHandling.Agile;

        // the brake pedal while rolling forward: planted, it beats the boost, which pulls harder than any brake holds
        bool Braking => throttleInput < -0.05f && ForwardSpeed > 0.5f;

        // per step: every use restarts the boostEmptyDelay wait; short taps used to let it fill (endless boost)
        // what is left can be used while waiting; run dry, the button must be let go
        void StepBoostTank(float dt)
        {
            if (!boostInput) boostNeedsRelease = false;
            IsBoosting = InputEnabled && boostInput && !boostNeedsRelease && boostAmount > 0f && !IsMuffled && !BurnoutBraking
                         && !(Planted && Braking);
            if (IsBoosting)
            {
                boostAmount = Mathf.Max(0f, boostAmount - dt);
                boostEmptyUntil = Time.time + EmptyDelay;
                if (boostAmount <= 0f) boostNeedsRelease = true;
            }
            else if (Time.time >= boostEmptyUntil)
            {
                boostAmount = Mathf.Min(boostCapacity, boostAmount + boostRegenPerSecond * boostRefillScale * (1f + DraftRefill * Draft) * dt);
            }
        }

        /// <summary>Hides the car and removes it from physics (e.g. when eliminated).</summary>
        public void SetInWorld(bool inWorld)
        {
            if (IsInWorld == inWorld) return;
            EndLoose();
            IsInWorld = inWorld;
            landing = default;

            if (!inWorld)
            {
                sim?.Reset();
                ResetDrivetrainFeedback();
                // another player's car is kinematic here: it has no speed to stop, and Unity warns
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            if (simulate) rb.isKinematic = !inWorld;
            foreach (var c in colliders) c.enabled = inWorld;
            // looked up each time: the body can be swapped at runtime (CarVisuals)
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = inWorld;
        }

        const float ProxyJump = 10f;        // m in one physics step: a teleport (respawn, reset), not a speed
        const float MaxProxySpeed = 120f;   // m/s: what the owner's movement may claim at most

        /// <summary>A proxy's velocity from how far the owner moved it; a jump (respawn) restarts the estimates, otherwise capped, non-numbers ignored</summary>
        void EstimateProxyVelocity(Vector3 position)
        {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)) return;
            Vector3 step = position - lastProxyPosition;
            if (step.sqrMagnitude > ProxyJump * ProxyJump)
            {
                proxyVelocity = lastVelocity = Vector3.zero;
                lastVisualPosition = position;
                visualSpeed = 0f;
                gearbox.Reset();
                ResetDrivetrainFeedback();
            }
            else if (loose) proxyVelocity = rb.linearVelocity;
            else if (ProxyPathVelocity != null)
            {
                Vector3 path = ProxyPathVelocity();
                proxyVelocity = Vector3.ClampMagnitude(float.IsFinite(path.x) && float.IsFinite(path.y) && float.IsFinite(path.z)
                    ? path : Vector3.zero, MaxProxySpeed);
            }
            else
            {
                proxyVelocity = Vector3.ClampMagnitude(Vector3.Lerp(proxyVelocity, step / Time.fixedDeltaTime, 0.5f), MaxProxySpeed);
            }
            lastProxyPosition = position;
        }

        /// <summary>Online: a proxy's velocity as its owner drives it (network states plus pushes felt here). Unset: from the movement.</summary>
        public Func<Vector3> ProxyPathVelocity { get; set; }

        /// <summary>For a proxy: yaw rate (deg/s, clockwise from above) and braking (m/s²) a gripping car gets at <paramref name="forwardSpeed"/>; false if not modelled</summary>
        public bool ProxyDrive(float steer, float throttle, float forwardSpeed, out float yawRate, out float deceleration)
        {
            yawRate = deceleration = 0f;
            if (sim == null || !sim.ProxyDrive(steer, throttle, forwardSpeed, out float radians, out deceleration)) return false;
            yawRate = radians * Mathf.Rad2Deg;
            return float.IsFinite(yawRate) && float.IsFinite(deceleration);
        }

        void FixedUpdate()
        {
            if (!simulate) EstimateProxyVelocity(rb.position);
            Impact.LightProp.Sweep(this, Time.fixedDeltaTime);
            if (ghosts.Count > 0) ReleaseGhosts();
            Vector3 measured = Vector3.ClampMagnitude((Velocity - lastVelocity) / Time.fixedDeltaTime, 50f);
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, measured, 1f - Mathf.Exp(-Time.fixedDeltaTime / 0.12f));
            lastVelocity = Velocity;
            if (sim != null) sim.AssistScale = CrashFeel.Assist(crashHardness, Time.time - crashedAt);
            lastAngularVelocity = Physical ? rb.angularVelocity : Vector3.zero;
            if (loose) LooseStep(Time.fixedDeltaTime);
            if (!simulate || !IsInWorld) return;
            TrackGaps();
            StuntSurfaceStep();
            // twist: moon gravity (part of the world's taken back off the car)
            if (!Mathf.Approximately(twistGravity, 1f)) rb.AddForce(Physics.gravity * (twistGravity - 1f), ForceMode.Acceleration);

            float dt = Time.fixedDeltaTime;
            StepMineLanding(dt);
            StepMuffle(dt);
            HoldToMuffledSpeed(dt);
            StepDraft(dt);
            float throttle = InputEnabled ? throttleInput : 0f;
            if (BurnoutBraking && sim == null) throttle = Mathf.Abs(ForwardSpeed) > .5f ? -Mathf.Sign(ForwardSpeed) : 0f;
            float steer = InputEnabled ? steerInput : 0f;
            if (Wear != Vector4.zero)
            {
                throttle *= WearPower;
                steer = Mathf.Clamp(steer + WearPull, -1f, 1f);
            }
            bool handbrake = InputEnabled && handbrakeInput;
            if (sim != null) gearbox.Step(ForwardSpeed, throttle, dt, sim.DrivenTread(ForwardSpeed), sim.SlideAngle > GearHoldSlide);
            else gearbox.Step(ForwardSpeed, throttle, dt);

            if (sim != null)
            {
                SimulateStep(throttle, steer, handbrake, dt);
                return;
            }

            Vector3 up = transform.up;
            float speed = ForwardSpeed;
            float speedRatio = Mathf.Clamp01(Mathf.Abs(speed) / topSpeed);
            steerAngle = steer * Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, speedRatio);

            float massPerWheel = rb.mass / Mathf.Max(1, wheels.Length);
            float driveShare = drivenWheelCount > 0 ? (float)wheels.Length / drivenWheelCount : 0f;
            int grounded = 0;

            foreach (var wheel in wheels)
            {
                Vector3 origin = wheel.anchor.position;
                Vector3 wheelForward = wheel.steers
                    ? Quaternion.AngleAxis(steerAngle, up) * transform.forward
                    : transform.forward;
                Vector3 wheelRight = Vector3.Cross(up, wheelForward);

                wheel.grounded = Physics.Raycast(origin, -up, out RaycastHit hit, restLength + wheelRadius,
                    groundMask, QueryTriggerInteraction.Ignore);
                if (!wheel.grounded)
                {
                    wheel.suspensionLength = restLength;
                    continue;
                }
                grounded++;
                Surfaces.DriveSurfaces.Resolve(hit, out wheel.surface, out var handling);
                float surfaceStrength = Surfaces.DriveSurfaceScene.PhysicsStrength;

                Vector3 pointVelocity = rb.GetPointVelocity(origin);

                wheel.suspensionLength = hit.distance - wheelRadius;
                float compression = restLength - wheel.suspensionLength;
                float springVelocity = Vector3.Dot(up, pointVelocity);
                float springForce = Mathf.Max(0f, compression * springStrength - springVelocity * springDamper);
                rb.AddForceAtPosition(up * springForce, origin);

                // lateral grip, saturated so big hits still make the car slide
                float grip = wheel.steers ? frontGrip : (handbrake ? handbrakeRearGrip : rearGrip);
                grip *= Mathf.Lerp(1f, handling.grip, surfaceStrength);
                float sideVelocity = Vector3.Dot(wheelRight, pointVelocity);
                float gripAcceleration = Mathf.Clamp(-sideVelocity * grip / dt, -maxGripAcceleration, maxGripAcceleration);
                rb.AddForceAtPosition(wheelRight * (gripAcceleration * massPerWheel), origin);

                float wheelForwardSpeed = Vector3.Dot(wheelForward, pointVelocity);
                float surfaceDrag = handling.rollingDrag * surfaceStrength;
                if (surfaceDrag > 0f) rb.AddForce(-wheelForward * (wheelForwardSpeed * surfaceDrag * massPerWheel));

                if (handbrake && !wheel.steers)
                {
                    float brake = -Mathf.Sign(wheelForwardSpeed) * Mathf.Min(Mathf.Abs(wheelForwardSpeed) / dt, handbrakeDeceleration);
                    rb.AddForceAtPosition(wheelForward * (brake * massPerWheel), origin);
                }

                if (!wheel.driven) continue;

                float driveAcceleration;
                if (Mathf.Abs(throttle) > 0.01f)
                {
                    bool braking = throttle * speed < 0f && Mathf.Abs(speed) > 1f;
                    if (braking)
                    {
                        driveAcceleration = Mathf.Sign(throttle) * brakeDeceleration * Mathf.Abs(throttle);
                    }
                    else
                    {
                        float limit = throttle > 0f ? SpeedLimit : Mathf.Min(topReverseSpeed, SpeedLimit);
                        float ratio = Mathf.Clamp01(Mathf.Abs(speed) / limit);
                        driveAcceleration = throttle * acceleration * (1f - ratio * ratio) * gearbox.DriveFactor;
                    }
                }
                else
                {
                    driveAcceleration = -wheelForwardSpeed * coastDrag;
                }
                rb.AddForceAtPosition(wheelForward * (driveAcceleration * massPerWheel * driveShare), origin);
            }

            GroundedWheelCount = grounded;

            UpdateBoost(dt);
            UpdateAirControl(dt, grounded);
            UpdateGroundRecovery(dt, grounded);
            UpdateAutoFlip(dt);
            StepLanding(dt, transform.InverseTransformDirection(rb.angularVelocity));
        }

        static readonly RaycastHit[] StuntHits = new RaycastHit[4];

        /// <summary>On a stunt surface (<see cref="StuntSurface"/>: loops, wall rides, banked turns).</summary>
        public bool OnStuntSurface { get; private set; }
        Vector3 stuntAcceleration;

        // on a StuntSurface gravity pulls toward the track instead of down, so a fast enough car rides a wall or loop;
        // below stuntMinSpeed on a wall or ceiling real gravity creeps back and it peels off
        void StuntSurfaceStep()
        {
            OnStuntSurface = false;
            stuntAcceleration = Vector3.zero;
            if (StuntSurface.Count == 0) return;
            Vector3 up = transform.up;
            int count = Physics.RaycastNonAlloc(rb.worldCenterOfMass, -up, StuntHits, 2.2f, groundMask, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = StuntHits[i];
                if (hit.collider.attachedRigidbody == rb || hit.distance >= bestDistance) continue;
                best = hit;
                bestDistance = hit.distance;
            }
            if (bestDistance == float.MaxValue || !best.collider.GetComponentInParent<StuntSurface>()) return;
            OnStuntSurface = true;
            // only where the track is steeper than a road: on the flat plain gravity does the job
            if (Vector3.Dot(best.normal, Vector3.up) > 0.85f) return;

            float speed = rb.linearVelocity.magnitude;
            float hold = Mathf.Clamp01(Mathf.InverseLerp(stuntMinSpeed * 0.6f, stuntMinSpeed, speed));
            // take gravity back out (by how well it holds) and pull into the track
            stuntAcceleration = (-Physics.gravity - best.normal * stuntGrip) * hold;
            rb.AddForce(stuntAcceleration, ForceMode.Acceleration);
        }

        const float GearHoldSlide = 14f;    // degrees sideways: the gearbox keeps its gear

        void SimulateStep(float throttle, float steer, bool handbrake, float dt)
        {
            sim.EnginePull = gearbox.Pull;
            sim.EngineRevs = gearbox.Rpm;
            // boost is extra pull at the driven wheels, eased like the throttle: it goes through the tyres, so it spins them past their grip
            // (traction control holds it back) and does nothing in the air
            StepBoostTank(dt);
            boostShare = Mathf.MoveTowards(boostShare, IsBoosting ? 1f : 0f, dt / Mathf.Max(0.01f, boostRampTime));

            // the boost goes through the drivetrain too: nothing reaches the wheels with the clutch out
            sim.Step(throttle, steer, handbrake, SpeedLimit, Mathf.Min(topReverseSpeed, SpeedLimit), dt, gearbox.DriveFactor,
                boostAcceleration * boostPowerScale * rb.mass * boostShare * gearbox.DriveFactor, stuntAcceleration, OnStuntSurface,
                BurnoutBraking, gearbox.CurrentGearTopSpeed);
            steerAngle = sim.SteerAngle;

            int grounded = 0;
            foreach (var simWheel in sim.Wheels)
            {
                var wheel = simWheel.Source;
                wheel.grounded = simWheel.IsGrounded;
                // anchor to wheel centre, as visuals and effects read it
                wheel.suspensionLength = sim.Profile.wheelCenterBelowAnchor - simWheel.SuspensionTravel + simWheel.SpringLength;
                wheel.rollingSpeed = simWheel.SurfaceSpeedOr(ForwardSpeed);
                wheel.slide = simWheel.Slide;
                wheel.combinedSlip = simWheel.CombinedSlip;
                wheel.slipSpeed = simWheel.SlipSpeed;
                wheel.loadShare = simWheel.LoadShare;
                if (simWheel.IsGrounded) wheel.surface = simWheel.Surface;
                if (wheel.grounded) grounded++;
            }
            GroundedWheelCount = grounded;
            launchFeedback = LaunchFeedback.Step(launchFeedback, sim, dt);

            HoldOnGrid();
            // no levelling in the air but in the races (SteadyInAir): a car a blast throws onto its side lands as thrown unless its driver steers it
            UpdateAirControl(dt, grounded);
            if (SteadyInAir && !OnStuntSurface && !rb.isKinematic && !settling)
                airSteady.Step(rb, grounded, Mathf.Max(Mathf.Abs(airKeys.x), Mathf.Abs(airKeys.y)), twistGravity, groundMask, dt);
            else airSteady.Reset();
            if (!airSteady.Righting) UpdateGroundRecovery(dt, grounded);
            UpdateAutoFlip(dt);
            StepLanding(dt, transform.InverseTransformDirection(rb.angularVelocity));
        }

        // until its driver may drive, a car put on the grid may drop but not jump: a body changed there (another car's wheels and hull)
        // or a neighbour too close would throw it into the air
        const float GridRise = 0.4f;
        bool settling;

        void HoldOnGrid()
        {
            if (!settling) return;
            if (InputEnabled)
            {
                settling = false;
                return;
            }
            if (rb.isKinematic) return;
            Vector3 velocity = rb.linearVelocity;
            if (velocity.y <= GridRise) return;
            velocity.y = GridRise;
            rb.linearVelocity = velocity;
        }

        void UpdateBoost(float dt)
        {
            StepBoostTank(dt);
            if (IsBoosting) rb.AddForce(transform.forward * (boostAcceleration * boostPowerScale), ForceMode.Acceleration);
        }

        void UpdateAirControl(float dt, int grounded)
        {
            bool air = grounded == 0 && !OnStuntSurface && InputEnabled && !rb.isKinematic;
            Vector2 target = air ? new Vector2(throttleInput, steerInput) : Vector2.zero;
            airKeys = Vector2.MoveTowards(airKeys, target, dt / AirKeyEase);
            if (!air || airKeys.sqrMagnitude < 1e-4f) return;
            // car space: a turn about +x tips the nose down, one about -z rolls right
            Vector3 spin = transform.InverseTransformDirection(rb.angularVelocity);
            float pitch = (airKeys.x * AirTurnRate - spin.x) * AirResponse * Mathf.Abs(airKeys.x);
            float roll = (-airKeys.y * AirTurnRate - spin.z) * AirResponse * Mathf.Abs(airKeys.y);
            rb.AddTorque(transform.TransformDirection(new Vector3(pitch, 0f, roll)), ForceMode.Acceleration);
        }

        // body touching ground (a floor, not a wall: contact faces up or down) while the car is tipped well over
        void NoteBodyOnGround(Collision collision)
        {
            if (Vector3.Dot(transform.up, Vector3.up) >= RecoverUntilUp) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (Mathf.Abs(collision.GetContact(i).normal.y) < 0.6f) continue;
                bodyOnGroundAt = Time.time;
                return;
            }
        }

        // lying on side or roof, slow, body on the ground: A/D roll it (D right), eased in, steering the roll rate toward RecoverTurnRate
        // pushing into the ground does nothing; rocking it, or one firm push, gets it past the tipping point and weight does the rest
        void UpdateGroundRecovery(float dt, int grounded)
        {
            float upness = Vector3.Dot(transform.up, Vector3.up);
            CanRecover = grounded <= 2 && upness < RecoverUntilUp && Time.time - bodyOnGroundAt < 0.15f
                         && !OnStuntSurface && InputEnabled && !rb.isKinematic
                         && rb.linearVelocity.sqrMagnitude < RecoverMaxSpeed * RecoverMaxSpeed;
            recoverKey = Mathf.MoveTowards(recoverKey, CanRecover ? steerInput : 0f, dt / RecoverKeyEase);
            if (!CanRecover || Mathf.Abs(recoverKey) < 0.01f) return;
            float roll = (-recoverKey * RecoverTurnRate - transform.InverseTransformDirection(rb.angularVelocity).z)
                         * RecoverResponse * Mathf.Abs(recoverKey);
            rb.AddTorque(transform.forward * roll, ForceMode.Acceleration);
        }

        // every machine judges touchdowns (LandingJudge); a clean one gives back the speed touching down scrubbed (where simulated), tops up boost, raises CleanLanded
        void StepLanding(float dt, Vector3 localSpin)
        {
            if (!IsInWorld || dt <= 0f)
            {
                landing = default;
                return;
            }
            var verdict = landing.Step(dt, GroundedWheelCount, wheels.Length, transform.up, Velocity, localSpin, out float strength);
            if (simulate && Time.time < cleanHoldUntil) HoldLandingSpeed();
            if (verdict == LandingJudge.Verdict.None) return;
            if (verdict == LandingJudge.Verdict.Bad)
            {
                BadLandings++;
                return;
            }
            CleanLandings++;
            if (simulate && !rb.isKinematic) RewardCleanLanding();
            CleanLanded?.Invoke(this, strength);
        }

        void RewardCleanLanding()
        {
            // not AddBoost: a landing must not cut short the wait an emptied tank serves (BoostEmptyFor)
            boostAmount = Mathf.Min(boostCapacity, boostAmount + CleanLandingBoost * boostCapacity);
            Vector3 before = landing.AirVelocity;
            before.y = 0f;
            if (before.sqrMagnitude < 1f) return;
            cleanHoldUntil = Time.time + CleanLandingHold;
            cleanHoldSpeed = before.magnitude;
            cleanHoldHeading = before / cleanHoldSpeed;
            cleanHoldBudget = CleanLandingSpeedBack;
            HoldLandingSpeed();
        }

        // just after a clean landing: no slower than it flew while it still heads the way it flew (out of the budget)
        void HoldLandingSpeed()
        {
            if (rb.isKinematic) return;
            Vector3 velocity = rb.linearVelocity;
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            float kept = flat.magnitude;
            if (kept >= cleanHoldSpeed || kept < 1f || cleanHoldBudget <= 0f || Vector3.Dot(flat / kept, cleanHoldHeading) < 0.9f) return;
            float speed = Mathf.Min(cleanHoldSpeed, kept + cleanHoldBudget);
            cleanHoldBudget -= speed - kept;
            rb.linearVelocity = flat * (speed / kept) + Vector3.up * velocity.y;
        }

        // a proxy's spin in car space from how it turned since last frame (its rigidbody is kinematic)
        Vector3 ProxyLocalSpin(float dt)
        {
            Quaternion rotation = transform.rotation;
            Quaternion delta = rotation * Quaternion.Inverse(landingRotation);
            landingRotation = rotation;
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (!float.IsFinite(axis.x) || Mathf.Abs(angle) < 0.001f) return Vector3.zero;
            return transform.InverseTransformDirection(axis * (angle * Mathf.Deg2Rad / dt));
        }

        // on its roof or side for autoFlipDelay seconds: set back on its wheels where it lies; a car still tumbling comes upright now and then
        // (restarting the count), one falling or flying fast is left alone
        void UpdateAutoFlip(float dt)
        {
            bool over = Vector3.Dot(transform.up, Vector3.up) < 0.3f && rb.linearVelocity.sqrMagnitude < 36f && !OnStuntSurface;
            flipTimer = over ? flipTimer + dt : 0f;
            if (flipTimer < autoFlipDelay) return;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            // righting is not a respawn: boost and who hit it last (sumo credit) stay
            float boost = boostAmount;
            var hitBy = LastHitBy;
            Teleport(rb.position + Vector3.up * 1.5f, Quaternion.LookRotation(forward.normalized, Vector3.up));
            boostAmount = boost;
            LastHitBy = hitBy;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            TakeArchGaps();
            if (dt <= 0f) return;

            float speed;
            if (simulate)
            {
                speed = ForwardSpeed;
            }
            else
            {
                // proxy: derive speed from movement and probe the ground for wheel height
                Vector3 position = transform.position;
                float rawSpeed = Vector3.Dot(transform.forward, position - lastVisualPosition) / dt;
                visualSpeed = Mathf.Lerp(visualSpeed, rawSpeed, 10f * dt);
                lastVisualPosition = position;
                speed = visualSpeed;
                if (hasProxyDrivetrain)
                {
                    float blend = 1f - Mathf.Exp(-dt / .06f);
                    proxyEngineRpm = Mathf.Lerp(proxyEngineRpm, proxyDrivetrain.Rpm, blend);
                    launchFeedback = LaunchFeedback.Lerp(launchFeedback, proxyDrivetrain.Launch, blend);
                    proxyEngineLoad = Mathf.Lerp(proxyEngineLoad, proxyDrivetrain.Load, blend);
                    gearbox.ApplyRemote(proxyDrivetrain.Gear, proxyEngineRpm, proxyDrivetrain.Drive, proxyDrivetrain.Limiting, dt);
                    for (int i = 0; i < wheels.Length; i++) proxyDrivetrain.Wheel(i).Apply(wheels[i], blend);
                }
                else gearbox.Step(speed, Throttle, dt);
                steerAngle = Mathf.Lerp(steerAngle, steerInput * maxSteerAngle, 10f * dt);
                int grounded = 0;
                foreach (var wheel in wheels)
                {
                    bool found = GroundBelow(wheel.anchor.position, restLength + wheelRadius, out float distance, out wheel.surface);
                    if (!hasProxyDrivetrain) wheel.grounded = found;
                    wheel.suspensionLength = found ? distance - wheelRadius : restLength;
                    if (wheel.grounded) grounded++;
                }
                GroundedWheelCount = grounded;
                StepLanding(dt, ProxyLocalSpin(dt));
            }

            StepShow(dt);
            UpdateBodyLean(dt);

            foreach (var wheel in wheels)
            {
                wheel.rub = wheel.grounded ? TyreHeat.Rub(wheel.combinedSlip, wheel.slipSpeed, wheel.loadShare) : 0f;
                wheel.heat = TyreHeat.Step(wheel.heat, wheel.rub, dt);
                if (!wheel.visual) continue;
                float rolling = (HasTireFeedback ? wheel.rollingSpeed : speed) + StandInTreadSpeed;
                float radius = wheel.visualRadius > 0.05f ? wheel.visualRadius : wheelRadius;
                wheel.spinRate = rolling / radius * (UsesDriftHandling || !HasTireFeedback ? wheelSpinScale : 1f);
                wheel.spin = Mathf.Repeat(wheel.spin + wheel.spinRate * Mathf.Rad2Deg * dt, 360f);
                wheel.visual.position = transform.TransformPoint(
                    wheel.visualRestPosition + Vector3.up * WheelRise(wheel) + WholeCarShown);
                wheel.visual.rotation = transform.rotation * Quaternion.Euler(0f, wheel.steers ? steerAngle : 0f, 0f)
                                        * Quaternion.Euler(wheel.spin, 0f, 0f) * wheel.visualRestRotation;
            }
            steeringWheel?.Apply(steerAngle);
        }

        SteeringWheelVisual steeringWheel;

        /// <summary>How far the steering wheel is turned (degrees, clockwise as the driver sees it), for the driver's hands.</summary>
        public float SteeringWheelTurned => steeringWheel?.Turned ?? 0f;

        void ResetDrivetrainFeedback()
        {
            launchBrakeHeld = false;
            launchFeedback = default;
            hasProxyDrivetrain = false;
            proxyDrivetrain = default;
            proxyEngineRpm = SimEngine.Idle;
            proxyEngineLoad = 0f;
            foreach (var wheel in wheels)
            {
                wheel.rollingSpeed = wheel.slide = wheel.combinedSlip = wheel.slipSpeed = wheel.loadShare = wheel.rub = wheel.heat = 0f;
                wheel.grounded = false;
            }
        }

        static readonly RaycastHit[] WheelHits = new RaycastHit[8];

        // a proxy's wheel probe: nearest ground straight below, never this car's own colliders (bump stops would lift every wheel half a metre)
        bool GroundBelow(Vector3 origin, float length, out float distance, out Surfaces.DriveSurface surface)
        {
            distance = float.MaxValue;
            int count = Physics.RaycastNonAlloc(origin, -transform.up, WheelHits, length, groundMask, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                var hit = WheelHits[i];
                if (hit.collider.attachedRigidbody == rb || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < distance)
                {
                    distance = hit.distance;
                    nearest = i;
                }
            }
            // the ground it stands on, for effects and sounds (a proxy's handling is the owner's business)
            surface = nearest >= 0 ? Surfaces.DriveSurfaces.Of(WheelHits[nearest]) : null;
            return nearest >= 0;
        }

        // body leans out of bends and dives under braking by the model's character (CarTuning); visual only; wheels are placed afterwards in car space so they stay on the ground
        void UpdateBodyLean(float dt)
        {
            if (!leanBody) return;
            float rollPerG = tuning != null ? tuning.bodyRollPerG : bodyRollPerG;
            float pitchPerG = tuning != null ? tuning.bodyPitchPerG : bodyPitchPerG;
            Vector3 local = transform.InverseTransformDirection(smoothedAcceleration) / 9.81f;
            Vector2 target = GroundedWheelCount > 0
                ? new Vector2(-local.z * pitchPerG * arcadeBodyPitchScale, local.x * rollPerG * arcadeBodyRollScale)
                : Vector2.zero;
            var launch = LaunchMotion;
            // a stiff, flat car (the Formula) barely squats on a launch; the soft ones rock as before
            float launchLean = Mathf.Clamp(pitchPerG / 1.2f, 0.15f, 1f);
            target += StandInBodyTilt + launch.BodyLean * launchLean;
            target = Vector2.ClampMagnitude(target, maxBodyLean);
            // under-damped spring at the model's own rhythm; in short steps, as a stiff one blows up at a low frame rate
            Vector2 rhythm = BodyRhythm;
            float omega = 2f * Mathf.PI * rhythm.x;
            float time = Mathf.Min(dt, 0.05f);
            int steps = Mathf.CeilToInt(time / 0.01f);
            float h = time / steps;
            for (int i = 0; i < steps; i++)
            {
                leanVelocity += ((target - lean) * omega * omega - leanVelocity * (2f * rhythm.y * omega)) * h;
                lean += leanVelocity * h;
            }

            float shudder = launch.Shudder(Time.time) * launchLean;
            Quaternion tilt = Quaternion.Euler(lean.x + .65f * shudder, -2.6f * launch.tail, lean.y + .85f * shudder);
            float fit = tuning != null && tuning.freeBodyLean ? 1f : ArchFit(tilt);
            if (fit < 1f) tilt = Quaternion.Euler(fit * (lean.x + .65f * shudder), -2.6f * launch.tail, fit * (lean.y + .85f * shudder));
            // not held back by the arches: it is small, or soon over
            if (ShowTilt != Vector2.zero) tilt = Quaternion.Euler(ShowTilt.x, 0f, ShowTilt.y) * tilt;
            leanBody.localRotation = tilt * leanBodyRotation;
            leanBody.localPosition = bodyLeanPivot + tilt * (leanBodyPosition - bodyLeanPivot) + WholeCarShown + Vector3.up * heave;
        }

        const float BaseSwayHz = 2f;

        // how the body sways: x its frequency (Hz), y its damping. Heavy and soft: slow, swings back once (Van ~1.2 Hz);
        // light and stiff: quick, sits at once (Formula ~3.5 Hz)
        Vector2 BodyRhythm
        {
            get
            {
                if (tuning == null) return new Vector2(BaseSwayHz, SwayDamping(BaseSwayHz));
                float hz = BaseSwayHz * Mathf.Pow(Mathf.Max(0.1f, tuning.suspensionScale), 1.4f) / Mathf.Sqrt(Mathf.Max(0.1f, tuning.massScale));
                hz = Mathf.Clamp(hz, 1.1f, 3.6f);
                return new Vector2(hz, SwayDamping(hz));
            }
        }

        static float SwayDamping(float hz) => Mathf.Lerp(0.5f, 0.95f, Mathf.InverseLerp(1.2f, 3.5f, hz));

        // share of the body's lean that still leaves every tyre under its arch: the lean lowers the body over a wheel
        // that may already have risen into it (braking, a bend's outside), and together they get the arch's room
        float ArchFit(Quaternion tilt)
        {
            Transform parent = leanBody.parent;
            float fit = 1f;
            foreach (var wheel in wheels)
            {
                if (!wheel.visual) continue;
                float r = wheel.visualRadius > 0.05f ? wheel.visualRadius : wheelRadius;
                Vector3 top = transform.TransformPoint(wheel.visualRestPosition + Vector3.up * r);
                Vector3 q = parent ? parent.InverseTransformPoint(top) : top;
                float drop = q.y - (bodyLeanPivot + tilt * (q - bodyLeanPivot)).y;
                if (drop <= 0.001f) continue;
                float room = Mathf.Max(0f, wheel.archGap - Mathf.Max(0f, WheelRise(wheel)));
                fit = Mathf.Min(fit, room / drop);
            }
            return Mathf.Clamp01(fit);
        }

        void OnDrawGizmosSelected()
        {
            if (wheels == null) return;
            Gizmos.color = Color.yellow;
            foreach (var wheel in wheels)
            {
                if (!wheel.anchor) continue;
                Vector3 p = wheel.anchor.position;
                Gizmos.DrawLine(p, p - transform.up * (restLength + wheelRadius));
            }
        }
    }
}
