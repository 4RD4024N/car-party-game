using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>A mode's handling setup for a car this round, on top of its model's own (see <see cref="CarController.SetHandling"/>).</summary>
    public enum CarHandling : byte
    {
        /// <summary>The model as it drives.</summary>
        Normal,
        /// <summary>The bomb carrier's help: more grip, a sharper and quicker turn, a little more pull.</summary>
        Agile,
        /// <summary>
        /// The drift king's setup: rear-biased drive, a locked differential, more power and steering lock, the
        /// helpers that pull a slide straight turned down, and a power slide that holds while the throttle is in.
        /// </summary>
        Drift,
        /// <summary>Drift competition: permits the selected V1/V2 preset; other modes' drift mutator remains V1.</summary>
        DriftMode,
    }

    /// <summary>
    /// Car built on a single Rigidbody with raycast suspension. By default it drives on <see cref="SimCarPhysics"/>
    /// (slip-based tyres solved in substeps, eased single-ratio motor, differentials, ABS/ASR); with
    /// <c>useSimPhysics</c> off it falls back to the original arcade forces, where each wheel applies spring,
    /// lateral grip and drive forces at its anchor.
    /// In multiplayer each car is simulated by its owner (<see cref="Simulate"/>); other machines get a
    /// kinematic proxy moved by NetworkTransform (through the Rigidbody, so pushes still carry speed)
    /// that only animates the wheels.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Serializable]
        public class Wheel
        {
            public Transform anchor;
            public Transform visual;
            public bool steers;
            public bool driven = true;

            [NonSerialized] public bool grounded;
            [NonSerialized] public float suspensionLength;
            [NonSerialized] public float spin;
            [NonSerialized] public float rollingSpeed;            // tread speed (simulation physics)
            [NonSerialized] public float slide;                   // 0 gripping .. 1 sliding (simulation physics)
            [NonSerialized] public float combinedSlip;            // slip over the tyre's peak, 1 = the peak (simulation physics)
            [NonSerialized] public float slipSpeed;               // m/s the contact patch rubs the road (simulation physics)
            [NonSerialized] public float loadShare;               // load over its share of the weight (simulation physics)
            [NonSerialized] public Vector3 visualRestPosition;    // in car space, the car standing at rest
            [NonSerialized] public Quaternion visualRestRotation; // relative to the car
            [NonSerialized] public float visualRadius;            // of the mesh, for its spin (0: wheelRadius)
            /// <summary>The ground under it as it looks and sounds (Surfaces.DriveSurfaces): its smoke, marks and roll noise.
            /// Null before it ever touched (and on a proxy, while in the air): read it with the grounded flag.</summary>
            [NonSerialized] public Surfaces.DriveSurface surface;
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Every enabled car in the scene (used by the camera and game modes).</summary>
        public static readonly List<CarController> All = new();

        [Header("Physics model")]
        [Tooltip("Simulation tyres and suspension (SimCarPhysics). Off: the original arcade forces below.")]
        [SerializeField] bool useSimPhysics = true;
        [Tooltip("V1: original handling. V2: chillDrift counter-steering. Applies to simulation physics.")]
        [SerializeField] DrivingVersion drivingVersion = DrivingVersion.V1;
        [SerializeField] DriftV2Settings driftV2 = new();
        [SerializeField] SimCarProfile simProfile = new();
        // Migrate saved profiles when handling defaults change, retaining their motor and tyre tuning.
        const int SimProfileVersion = 11;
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
        [SerializeField] Vector2 impactLeanKick = new(10f, 75f);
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
        public LaunchFeedback LaunchMotion => IsInWorld && InputEnabled && !UsesDriftHandling ? launchFeedback : default;
        float proxyEngineRpm = SimEngine.Idle, proxyEngineLoad;
        float steerInput;
        bool handbrakeInput;
        bool boostInput;

        float steerAngle;
        float boostAmount;
        float boostEmptyUntil = float.NegativeInfinity;
        bool boostNeedsRelease;
        // The room's boost settings over the car's own (see SetBoostRules); a negative wait keeps the car's.
        float boostPowerScale = 1f, boostRefillScale = 1f, boostEmptyDelayRule = -1f;

        // The shut exhaust (SetMuffleRules): allowed by the mode, seconds it holds, seconds an empty one takes to fill.
        bool muffleAllowed, muffleInput, muffleNeedsRelease;
        float muffleSeconds = 10f, muffleRefillSeconds = 20f, muffleAmount = 10f;

        /// <summary>The fastest a car goes with its exhaust shut (m/s): 40 km/h.</summary>
        public const float MuffledTopSpeed = 40f / 3.6f;

        /// <summary>
        /// The exhaust is shut: the engine barely heard, the car held to <see cref="MuffledTopSpeed"/> and no boost. Where
        /// simulated from the tank; on proxies as the owner sends it (<see cref="SetProxyMuffled"/>).
        /// </summary>
        public bool IsMuffled { get; private set; }

        /// <summary>Where simulated: the mode lets this car shut its exhaust now (its tank is worth showing).</summary>
        public bool MuffleAllowed => muffleAllowed;

        /// <summary>Where simulated: the exhaust's tank, 0 empty .. 1 full (how long it can stay shut).</summary>
        public float MuffleNormalized => muffleSeconds > 0f ? muffleAmount / muffleSeconds : 0f;

        /// <summary>Where simulated: the tank ran dry with the exhaust held shut - the bang everyone hears (and sees, in some modes).</summary>
        public event Action Backfired;
        float flipTimer;

        // Air control: in the air W/S tip the nose down/up and A/D roll the car, gently - enough to bring a car thrown
        // onto its side back towards its wheels, not to spin it about. The keys ease in and out (AirKeyEase seconds to
        // full) and steer the turn rate towards AirTurnRate, never past it.
        const float AirTurnRate = 1.5f;     // rad/s at a full key: about 85 degrees a second
        const float AirResponse = 2.2f;     // 1/s: how quickly the rate is reached
        const float AirKeyEase = 0.35f;
        Vector2 airKeys;                    // x: pitch (W +), y: roll (D +), eased

        // Ground recovery: lying on its side or roof (the body on the ground, at most two wheels down), A/D roll the car
        // the same way they do in the air, gently, so the driver can rock it back onto its wheels. The push ends once
        // the car is within RecoverUntilUp of upright (past the tipping point: its weight brings it down on the wheels),
        // and never acts against a wall (only ground under the body counts) or on a car standing on its wheels.
        const float RecoverTurnRate = 3f;     // rad/s at a full key: off the roof in about 2.5 s, off a side in under 1
        const float RecoverResponse = 8f;     // 1/s
        const float RecoverKeyEase = 0.25f;
        const float RecoverUntilUp = 0.75f;   // up·world-up: about 41 degrees off upright
        const float RecoverMaxSpeed = 7f;     // m/s: a car still tumbling along is left to it
        float recoverKey, bodyOnGroundAt = float.NegativeInfinity;
        /// <summary>Where simulated: lying over and the driver's A/D may roll it back (ground recovery).</summary>
        public bool CanRecover { get; private set; }

        // Clean landing: after real air time, down on its wheels (LandingJudge). Seen on every machine (the dust ring,
        // CarFx); the driver keeps the speed the touchdown scrubbed off (at most CleanLandingSpeedBack) and a little boost.
        LandingJudge landing;
        Quaternion landingRotation = Quaternion.identity;
        /// <summary>Share of the boost tank a clean landing tops up.</summary>
        public const float CleanLandingBoost = 0.12f;
        /// <summary>Most speed (m/s) a clean landing gives back of what touching down took, over the
        /// CleanLandingHold seconds after it (the tyres scrub the speed off just after they are all down).</summary>
        const float CleanLandingSpeedBack = 3f, CleanLandingHold = 0.3f;
        float cleanHoldUntil, cleanHoldSpeed, cleanHoldBudget;
        Vector3 cleanHoldHeading;
        /// <summary>A clean landing after real air time (see <see cref="LandingJudge"/>), with how big it was (0..1).
        /// Raised on every machine, proxies too.</summary>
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
        Vector3 smoothedAcceleration;
        Vector2 lean;           // x pitch, y roll (degrees)
        Vector2 leanVelocity;
        Vector3 lastProxyPosition;
        bool simulate = true;

        public Rigidbody Body => rb;
        /// <summary>The simulation model, or null when the car drives on the arcade forces.</summary>
        public SimCarPhysics Sim => sim;
        /// <summary>Automatic gearbox: gear and revs for sound (and the drive's dip while shifting).</summary>
        public Gearbox Gearbox => gearbox;
        public float EngineRpm => !simulate && hasProxyDrivetrain ? proxyEngineRpm : sim != null ? Mathf.Lerp(gearbox.Rpm, sim.Engine.Rpm, sim.LaunchBlend) : gearbox.Rpm;
        public float EngineLoad => !simulate && hasProxyDrivetrain ? proxyEngineLoad : sim != null ? Mathf.Lerp(Mathf.Abs(Throttle), sim.Engine.Load, sim.LaunchBlend) : Mathf.Abs(Throttle);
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
        /// <summary>Raised when <see cref="ApplyTuning"/> changes the car (e.g. its sound follows).</summary>
        public event Action TuningChanged;
        public IReadOnlyList<Wheel> Wheels => wheels;
        public float WheelRadius => wheelRadius;
        /// <summary>The steered wheels' angle (deg, about the car's up), as they are shown - proxies too.</summary>
        public float SteerAngle => steerAngle;
        /// <summary>
        /// Tread speed (m/s) the wheels are seen to turn at on top of their own, the car standing still - run up on
        /// the dyno's rollers. Only the look: the physics knows nothing of it. 0 elsewhere.
        /// </summary>
        public float StandInTreadSpeed { get; set; }
        /// <summary>Extra visual body pitch (x, deg) and roll (y, deg) while standing on dyno rollers.</summary>
        public Vector2 StandInBodyTilt { get; set; }
        public void KickBodyLean(float pitchImpulse, float rollImpulse = 0f) => leanVelocity += new Vector2(pitchImpulse, rollImpulse);

        /// <summary>
        /// Every machine, as a hit on this car plays (CarFx): the body lags the blow as it would a sudden
        /// acceleration - a hit on the nose dips it, one from behind squats it, one on the side rolls it away - then
        /// sways back on the lean spring. Looks only; a weapon's knock (no direction) gives none.
        /// </summary>
        public void KickFromImpact(in Impact.ImpactEvent e)
        {
            if (!leanBody || e.other == Impact.ImpactOther.Weapon) return;
            Vector3 push = e.normal;
            if (!(push.sqrMagnitude > 0.01f) || !float.IsFinite(push.x + push.y + push.z)) return;
            Vector3 local = transform.InverseTransformDirection(push);
            local.y = 0f;
            if (local.sqrMagnitude < 0.01f) return; // straight down onto the roof or up from under: no lean
            local.Normalize();
            float kick = e.Tier == Impact.ImpactTier.Touch
                ? impactLeanKick.x * 0.4f
                : Mathf.Lerp(impactLeanKick.x, impactLeanKick.y, e.Weight);
            // As the lean under acceleration (UpdateBodyLean): pitch against the push along, roll with the push across.
            KickBodyLean(-local.z * kick, local.x * kick);
        }

        float mineLandingAfter, mineLandingDeadline, mineSettleUntil;

        /// <summary>Let the mine's first jump happen, then soften the rocking and bouncing after landing.</summary>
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
            // Preserve steering yaw, but damp pitch and roll that make the car rock repeatedly.
            Vector3 spin = rb.angularVelocity;
            float damping = Mathf.Exp(-4f * dt);
            rb.angularVelocity = new Vector3(spin.x * damping, spin.y, spin.z * damping);
            // Once grounded, curb further upward rebounds without changing the first airborne arc.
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
        /// <summary>Actual driven tyre slip, including after brake release.</summary>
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

        /// <summary>World velocity; estimated from movement on proxies, whose kinematic body reports none.</summary>
        public Vector3 Velocity => simulate ? (rb ? rb.linearVelocity : Vector3.zero) : proxyVelocity;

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
        /// <summary>Where simulated: seconds the boost tank still waits since it was last used before it fills again (0: filling or full).</summary>
        public float BoostEmptyFor => Mathf.Max(0f, boostEmptyUntil - Time.time);
        public Color Color { get; private set; } = Color.white;

        /// <summary>Last car that bumped into this one; useful for knock-out credit.</summary>
        public CarController LastHitBy { get; private set; }
        public float LastHitTime { get; private set; } = float.NegativeInfinity;
        public Vector3 LastHitPoint { get; private set; }
        /// <summary>The last car-on-car hit: how fast the other car drove into this one, and this one into it (m/s).</summary>
        public float LastHitTheirSpeed { get; private set; }
        public float LastHitMySpeed { get; private set; }

        /// <summary>Raised where this car is simulated when another car rams it, or (with no other car) when it crashes
        /// into the world; the impact is the closing speed in m/s (see <see cref="LastHitPoint"/>).</summary>
        public event Action<CarController, float> Bumped;

        /// <summary>
        /// Raised where this car is simulated for every hit on it, with all that is known about it (see
        /// <see cref="Impact.ImpactEvent"/>): another car's ram, a crash into the world, a touch on a light prop (which
        /// raises no <see cref="Bumped"/>). New code listens here; <see cref="Bumped"/> stays for the modes and the network.
        /// </summary>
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
                // Before the colliders are gathered: it adds a bump stop per wheel.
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

        // ================= Chassis (per model) =================

        /// <summary>
        /// The car's physical shape: the hull box, where the four wheels hang (car space, CarController wheel order) and
        /// how big they are. A realistic model brings its own (<see cref="CarModelLibrary.Entry.ownChassis"/>); the
        /// others drive on the shared one this car was built with.
        /// </summary>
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

        /// <summary>Raised after the hull, wheels and their colliders were rebuilt for a new chassis.</summary>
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

        /// <summary>
        /// Gives the car another physical shape (null: back to the shared one). Moves the wheel anchors, resizes the hull
        /// and builds the tyre physics again (with new bump stops); the visual wheels are bound afterwards as usual.
        /// Every machine does it, so a car's proxy collides with the same shape its owner drives.
        /// </summary>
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

        // ================= Body shape (per model) =================

        const string HullShapeName = "HullShape";
        Vector3[] hullPoints;
        Mesh hullMesh;

        /// <summary>
        /// The car's rough shape over the hull box - its roof, bonnet and the slope of its screens, so a tall van is tall
        /// to hit too: a convex collider round <paramref name="points"/> (car space: the body's outline, see CarVisuals),
        /// cut off at the hull box's bottom so the ground clearance stays the box's. Null: the box alone. Every machine
        /// sets the same from the same model, so a proxy collides with the shape its owner drives.
        /// </summary>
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
            // Any triangles: the convex shape is cooked from the points alone.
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

        // The body's colliders again (a shape came or went), on or off with the car in the world.
        void RefreshColliders()
        {
            colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => c.gameObject.activeSelf);
            foreach (var c in colliders) c.enabled = IsInWorld;
            RefreshBody();
        }

        // ================= The body, for everything that asks where the car is =================

        readonly List<Collider> bodyColliders = new();
        Bounds bodyBounds = new(new Vector3(0f, 0.65f, 0f), new Vector3(1.8f, 0.7f, 4f));

        /// <summary>
        /// The colliders the body is made of - the hull box and the shape round the model (<see cref="SetHullShape"/>),
        /// not the bump stops under the wheels: what a mine, a rocket, a catch or the ball meets.
        /// </summary>
        public IReadOnlyList<Collider> BodyColliders => bodyColliders;

        /// <summary>The whole body in car space: the hull box and its shape together, roof and all.</summary>
        public Bounds BodyBounds => bodyBounds;

        void RefreshBody()
        {
            Impact.LightProp.IgnoreAll(this); // new colliders: the light props still never meet them (they are knocked)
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
        }

        /// <summary>
        /// The point of the body nearest <paramref name="point"/> (world space; the point itself when it is inside): where
        /// a blast meets the car, how far a mine or a rocket is from it. Out of the world: the nearest point of
        /// <see cref="BodyBounds"/>.
        /// </summary>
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

        /// <summary>
        /// The body's box in the world, turned with the car and grown by <paramref name="margin"/> on every side: for the
        /// overlap tests (a catch, a pass, a free spot for a reset), roof included.
        /// </summary>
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
            // The body's shape is cut off at the hull's new bottom (and made before the physics setup below, which gives
            // every body collider the frictionless material).
            if (hullPoints != null) ApplyHullShape();
            wheelRadius = chassis.wheelRadius;

            if (useSimPhysics)
            {
                // The bump stops sit under the old wheel spots: away (out of physics now, gone at the frame's end).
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
                // Preserve existing tyre, motor and suspension tuning in v3 prefabs.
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
                // Upgrade the previous defaults and initialise the new arcade drift settings.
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
                // v7 was a first, sharper pass at the arcade handling: take this one's values over it.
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
                // More arcade: more grip, quicker and sharper steering, a car that holds its line and turns on a dime.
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
            simProfileVersion = SimProfileVersion;
        }

        // A value still at the old default moves to the new one; a hand-tuned value stays.
        static void Up(ref float value, float old, float now)
        {
            if (Mathf.Approximately(value, old)) value = now;
        }

        /// <summary>
        /// Makes the car drive like the chosen model (<see cref="CarModelLibrary.Entry.tuning"/>). Every machine
        /// applies it; only the one simulating the car feels it, proxies just carry the mass for collisions.
        /// </summary>
        public void ApplyTuning(CarTuning value)
        {
            bool changed = tuning != value;
            tuning = value;
            if (!awake || value == null) return;
            topSpeed = baseTopSpeed * value.topSpeedScale;
            topReverseSpeed = baseTopReverseSpeed * Mathf.Min(1f, value.topSpeedScale);
            boostAcceleration = baseBoostAcceleration * value.boostScale;
            gearbox.Configure(value.gearCount, value.shiftTime, topSpeed * TwistTopSpeed);
            ConfigureSim();
            if (changed) { sim?.Reset(); ResetDrivetrainFeedback(); }
            TuningChanged?.Invoke();
        }

        // ================= The round's twist (Core.RoundMutator) =================

        // Times the car's own, where it is simulated: gravity, the tyres' grip, the engine's power (and with it some
        // top speed).
        float twistGravity = 1f, twistGrip = 1f, twistEngine = 1f;

        /// <summary>The top speed the round's engine twist gives, times the car's own: part of the power's gain.</summary>
        float TwistTopSpeed => 1f + (twistEngine - 1f) * 0.6f;

        /// <summary>
        /// The round's twist on this car (1 each: none): <paramref name="gravity"/> pulling it down, the tyres'
        /// <paramref name="grip"/> and the <paramref name="engine"/>'s power, each times its own. The machine simulating
        /// the car sets it every frame from the replicated twist.
        /// </summary>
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
            if (tuning != null) gearbox.Configure(tuning.gearCount, tuning.shiftTime, topSpeed * TwistTopSpeed);
            else gearbox.Configure(5, 0.25f, topSpeed * TwistTopSpeed);
            ConfigureSim();
        }

        /// <summary>
        /// Every machine, from the replicated twist (the GameManager): car-on-car crashes bounce like bumper cars - the
        /// one hit leaves with more than the rammer's speed. Static, so both cars of a crash work it out alike.
        /// </summary>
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

        /// <summary>Temporary selection for this running game; saved scene/prefab defaults stay intact.</summary>
        public static DrivingVersion? SessionDrivingVersion { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDrivingSession() => SessionDrivingVersion = null;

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
            var profile = tuning != null ? tuning.Apply(simProfile) : simProfile.Clone();
            bool driftHandling = Handling == CarHandling.Drift || Handling == CarHandling.DriftMode;
            // Older garage presets specify a small cross-axle assist. Keep those exact
            // ratios in drift; in road modes the labelled FWD/RWD axle drives the tyres.
            if (!driftHandling && tuning != null)
            {
                if (profile.frontDriveShare < .35f) profile.frontDriveShare = 0f;
                else if (profile.frontDriveShare > .65f) profile.frontDriveShare = 1f;
            }
            sim.MaxSteerAngle = driftHandling ? maxSteerAngle * DriftSteerLockScale : maxSteerAngle;
            if (driftHandling && DrivingVersion == DrivingVersion.V1)
            {
                // Rear-biased (a front-driven car keeps a little pull at the front so it still goes), a near-locked
                // differential so both rear tyres spin up together, more power to hold a slide.
                profile.frontDriveShare = Mathf.Min(profile.frontDriveShare, 0.15f);
                profile.lsdLock = Mathf.Max(profile.lsdLock, 0.85f);
                profile.power *= 1.3f;
                profile.maxDrivePerKg *= 1.15f;
                profile.tractionControl = false;
                profile.stabilityControl = false;
                // The front bites, the rear lets go: under power with the wheel turned, and further on the handbrake.
                // A little of the rear's grip at speed stays, so it runs straight on a straight.
                profile.steeredWheelGrip *= 1.15f;
                profile.highSpeedRearGrip *= 0.4f;
                profile.throttleOversteer = Mathf.Max(profile.throttleOversteer, 0.35f);
                profile.driftRearGrip = Mathf.Min(profile.driftRearGrip, 0.66f);
                // Out of a slide (the wheel straightened, or off the throttle) the grip is back in half a second.
                profile.driftRecoveryTime = 0.5f;
                profile.powerDriftHold = 0.85f;
                // The steering holds the angle: a firm yaw help in the slide (the wheel sets how fast the car turns,
                // the wheel straight brings the nose back round), straightening it past 45° so a held slide does not
                // become a spin.
                profile.driftAngleLimit = 45f;
                profile.driftYawAssist = Mathf.Max(profile.driftYawAssist, 6f);
                profile.driftYawLimit = 9f;
                // Arcade help: a held slide keeps its speed and carries the car round instead of scrubbing to a stop.
                profile.driftMomentum = 7f;
                profile.driftCarve = 4f;
                // The helpers that pull a sliding car straight: turned down (they only act out of a slide), not off.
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
                // The original is rear driven. Keep model power/mass, replace only handling helpers.
                profile.frontDriveShare = 0f;
                profile.tractionControl = false;
                profile.stabilityControl = false;
            }
            if (Handling == CarHandling.Agile)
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
            // The round's twist: ice under the tyres (less grip, and the helpers that hold the car straight with it),
            // a stronger engine.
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

        /// <summary>
        /// Points the wheels at new visual meshes (e.g. after a body swap). Each visual's current pose is taken as
        /// its pose with the suspension fully extended; suspension, steering and spin are applied on top of it.
        /// </summary>
        /// <summary>Per-vehicle hood camera mount point on the body mesh.</summary>
        public Transform HoodCameraAnchor { get; private set; }
        public Vector3 HoodCameraLocal { get; private set; } = new(0f, 1.05f, 1.15f);
        public float CameraHeightOffset => Mathf.Max(0f, HoodCameraLocal.y - 1.32f) * 1.15f;
        public float CameraDistanceOffset => Mathf.Max(0f, bodyBounds.size.z - 4.7f) * 0.7f + CameraHeightOffset * 0.8f;

        /// <summary>
        /// The body mesh (from <see cref="CarVisuals"/>) to lean with the car's acceleration; its current local pose is
        /// taken as upright. Call before <see cref="BindWheelVisuals"/>.
        /// </summary>
        /// <summary>
        /// World space to car space with the body's lean taken out: a point on the leaning body maps to where it sits
        /// with the body upright, so whatever is drawn with it (CarDirt's grime) stays stuck to the paint.
        /// </summary>
        public Matrix4x4 UnleanedBodyFrame()
        {
            if (!leanBody || !leanBody.parent) return transform.worldToLocalMatrix;
            var rest = Matrix4x4.TRS(leanBodyPosition, leanBodyRotation, leanBody.localScale);
            return transform.worldToLocalMatrix * leanBody.parent.localToWorldMatrix * rest * leanBody.worldToLocalMatrix;
        }

        public void BindBody(Transform body)
        {
            leanBody = body;
            HoodCameraAnchor = body ? FindChildDeep(body, CarVisuals.HoodCameraName) : null;
            steeringWheel = body ? SteeringWheelVisual.Find(body, transform) : null;
            if (!body) return;
            leanBodyPosition = body.localPosition;
            leanBodyRotation = body.localRotation;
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

        public void BindWheelVisuals(IReadOnlyList<Transform> visuals)
        {
            for (int i = 0; i < wheels.Length && i < visuals.Count; i++)
            {
                wheels[i].visual = visuals[i];
                CaptureVisualRest(wheels[i]);
            }
        }

        /// <summary>
        /// The suspension length the models are fitted at (the car standing): the wheels show as modelled there and
        /// move up and down from it. The arcade forces' wheel hangs at restLength.
        /// </summary>
        float VisualRestSuspension => sim != null ? sim.Profile.wheelCenterBelowAnchor : restLength;

        void CaptureVisualRest(Wheel wheel)
        {
            if (!wheel.visual) return;
            wheel.visualRestPosition = transform.InverseTransformPoint(wheel.visual.position);
            wheel.visualRestRotation = Quaternion.Inverse(transform.rotation) * wheel.visual.rotation;
            // The tyre's own size (the axle is along X): a smaller modelled wheel spins faster at the same speed.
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
            // Legacy callers pass the cancelled W+S axis; analog pedals pass positive gas.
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

        /// <summary>
        /// Moves the car, still. The boost tank is filled, unless it is waiting out its empty time
        /// (<see cref="BoostEmptyFor"/>): a reset is no way round it. A <paramref name="freshStart"/> (a new round)
        /// fills it all the same.
        /// </summary>
        public void Teleport(Vector3 position, Quaternion rotation, bool freshStart = false)
        {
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
            if (freshStart || BoostEmptyFor <= 0f) RefillBoost();
            boostShare = 0f;
            Draft = 0f;
            sim?.Reset();
            gearbox.Reset();
            ResetDrivetrainFeedback();
            smoothedAcceleration = Vector3.zero;
            lean = leanVelocity = Vector2.zero;
            LastHitBy = null;
        }

        /// <summary>
        /// Where simulated: a knock from outside (a rocket, a mine, a shove): what is left of the speed
        /// (<paramref name="keepSpeed"/>, 1 = all), then a velocity change and a yaw spin (rad/s).
        /// </summary>
        public void ApplyKnock(Vector3 velocityChange, float yawChange, float keepSpeed = 1f)
        {
            if (!simulate || rb.isKinematic) return;
            rb.linearVelocity *= Mathf.Clamp01(keepSpeed);
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
            if (Mathf.Abs(yawChange) > 0f) rb.AddTorque(transform.up * yawChange, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Where simulated: a blast striking the hull at <paramref name="localPoint"/> (this car's own space): what is left
        /// of the speed, the velocity change, and the spin a push that far from the centre of mass gives - a hit low at
        /// the nose lifts the nose, one at a rear corner swings the tail, one on a flank rolls the car away from it.
        /// </summary>
        public void ApplyBlast(Vector3 localPoint, Vector3 velocityChange, float keepSpeed = 1f)
        {
            if (!simulate || rb.isKinematic) return;
            rb.linearVelocity *= Mathf.Clamp01(keepSpeed);
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
            Vector3 arm = transform.TransformPoint(localPoint) - rb.worldCenterOfMass;
            Vector3 spin = Vector3.ClampMagnitude(Vector3.Cross(arm, velocityChange) * BlastSpinPerArm, MaxBlastSpin);
            // Tipping (pitch and roll) is what leaves a car on its roof; the spin about its own up is all show.
            Vector3 yaw = transform.up * Vector3.Dot(spin, transform.up);
            spin = yaw + Vector3.ClampMagnitude(spin - yaw, MaxBlastTip);
            rb.AddTorque(spin, ForceMode.VelocityChange);
        }

        // A blast's spin (rad/s) per metre of lever arm and m/s of push, and the most one gives: the car's own inertia
        // (rails on the wheels, a heavy floor) would make it hardly turn, so the game sets how lively it is. With no
        // levelling in the air, the tipping part (pitch and roll) is held to MaxBlastTip: uncapped, 44% of blasted cars
        // came down on their roof or side (mostly flipped end over end by a mine under the nose); at 1.4 one in six
        // do, and A/D rocks those back (CarRecoveryTests). The yaw spin stays as it was.
        const float BlastSpinPerArm = 0.12f, MaxBlastSpin = 4f, MaxBlastTip = 1.4f;

        /// <summary>Where simulated: a full boost tank (the nitro power-up).</summary>
        /// <summary>
        /// Where simulated: the room's boost settings - the push (times the car's own), how fast the tank fills (the
        /// same) and the seconds an emptied tank waits (negative: the car's own <see cref="boostEmptyDelay"/>).
        /// </summary>
        public void SetBoostRules(float power, float refill, float emptyDelay)
        {
            boostPowerScale = float.IsFinite(power) ? Mathf.Clamp(power, 0.1f, 5f) : 1f;
            boostRefillScale = float.IsFinite(refill) ? Mathf.Clamp(refill, 0.1f, 5f) : 1f;
            boostEmptyDelayRule = float.IsFinite(emptyDelay) ? Mathf.Min(emptyDelay, 60f) : -1f;
        }

        float EmptyDelay => boostEmptyDelayRule >= 0f ? boostEmptyDelayRule : boostEmptyDelay;

        /// <summary>
        /// Where simulated: whether the exhaust may be shut now (a mode allows it), how many seconds it holds and how
        /// many an empty one takes to fill again. Not allowed, it is open and full.
        /// </summary>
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

        /// <summary>
        /// The exhaust's tank for one step, as the boost's: it drains while shut. Held past empty, the exhaust bangs
        /// (<see cref="Backfired"/>) and stays open until the key is let go. Open, it fills from empty in
        /// <see cref="muffleRefillSeconds"/>.
        /// </summary>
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

        // Top speed now: the shut exhaust holds the car down; another car's slipstream lets it run a little past it; a
        // battered engine (Wear) holds it lower.
        float SpeedLimit => (IsMuffled ? Mathf.Min(topSpeed, MuffledTopSpeed) : topSpeed * TwistTopSpeed * (1f + DraftTopSpeed * Draft)) * WearTopSpeed;

        // ================= Wear (crash damage by zone: the demolition derby) =================

        /// <summary>
        /// The car's crash damage by zone, 0 .. 1 each: x the front (the engine), y the rear, z the left, w the right.
        /// Zero everywhere but the derby (see <see cref="SetWear"/>).
        /// </summary>
        public Vector4 Wear { get; private set; }

        /// <summary>
        /// Where simulated, the car drives as battered as it is: a smashed front (the engine) has less power and a lower
        /// top speed, a smashed rear (the drive behind it) less power, a smashed side pulls the car toward it (a bent
        /// axle) the faster it goes.
        /// </summary>
        public void SetWear(float front, float rear, float left, float right)
        {
            static float Clean(float v) => float.IsFinite(v) ? Mathf.Clamp01(v) : 0f;
            Wear = new Vector4(Clean(front), Clean(rear), Clean(left), Clean(right));
        }

        float WearPower => Mathf.Clamp(1f - 0.55f * Wear.x - 0.35f * Wear.y, 0.15f, 1f);
        float WearTopSpeed => Mathf.Clamp(1f - 0.35f * Wear.x - 0.15f * Wear.y, 0.4f, 1f);
        // The steering pull (right +), from the side hurt more, growing with speed up to 50 km/h.
        float WearPull => (Wear.w - Wear.z) * 0.28f * Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / 14f);

        // ================= Slipstream =================

        // Close behind another car going the same way, fast: the air it pushes aside pulls this one along. The tow builds
        // up over a moment (and fades slower than it came), lets the car run past its top speed, pulls it on, and fills
        // the boost tank quicker - the way to catch up and slingshot past.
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
                    // Strongest a few lengths behind it, fading out with the distance and off its line.
                    float along = 1f - Mathf.InverseLerp(8f, DraftReach, local.z);
                    float across = 1f - Mathf.Abs(local.x) / DraftHalfWidth;
                    want = Mathf.Max(want, along * across * across);
                }
            }
            Draft = Mathf.MoveTowards(Draft, want, dt * (want > Draft ? 0.8f : 1.4f));
            if (Draft > 0.01f && GroundedWheelCount > 0 && throttleInput > 0.1f && InputEnabled)
                rb.AddForce(transform.forward * (DraftPull * Draft), ForceMode.Acceleration);
        }

        // Over the muffled limit (it was faster when the exhaust shut): eased down to it, not stopped dead.
        void HoldToMuffledSpeed(float dt)
        {
            if (!IsMuffled) return;
            float over = Mathf.Abs(ForwardSpeed) - MuffledTopSpeed;
            if (over <= 0f) return;
            rb.AddForce(-transform.forward * (Mathf.Sign(ForwardSpeed) * Mathf.Min(over * 3f, 8f)), ForceMode.Acceleration);
        }

        /// <summary>
        /// Where simulated: boost added to the tank (a share of a full one; below 0 taken away, the combat race's boost
        /// thief). Added, an empty tank's wait is over at once; taken, the tank is just lower (no wait starts).
        /// </summary>
        public void AddBoost(float share)
        {
            if (!float.IsFinite(share)) return;
            boostAmount = Mathf.Clamp(boostAmount + share * boostCapacity, 0f, boostCapacity);
            if (share > 0f) boostEmptyUntil = float.NegativeInfinity;
        }

        public void RefillBoost()
        {
            boostAmount = boostCapacity;
            boostEmptyUntil = float.NegativeInfinity;
        }

        /// <summary>
        /// The boost tank for one step: it drains while boosting, and every use starts the
        /// <see cref="boostEmptyDelay"/> wait over - the tank fills only once that long has gone by without boosting.
        /// Short taps are no way round it (they used to let the tank fill between them: endless boost). What is left
        /// in the tank can be used while waiting; run dry, the button has to be let go before it boosts again.
        /// </summary>
        void StepBoostTank(float dt)
        {
            if (!boostInput) boostNeedsRelease = false;
            // A shut exhaust is a quiet car: no boost.
            IsBoosting = InputEnabled && boostInput && !boostNeedsRelease && boostAmount > 0f && !IsMuffled && !BurnoutBraking;
            if (IsBoosting)
            {
                boostAmount = Mathf.Max(0f, boostAmount - dt);
                boostEmptyUntil = Time.time + EmptyDelay; // counted from the last moment of boost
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
            IsInWorld = inWorld;
            landing = default;

            if (!inWorld)
            {
                sim?.Reset();
                ResetDrivetrainFeedback();
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (simulate) rb.isKinematic = !inWorld;
            foreach (var c in colliders) c.enabled = inWorld;
            // Looked up each time: the body can be swapped at runtime (CarVisuals).
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = inWorld;
        }

        const float ProxyJump = 10f;        // m in one physics step: a teleport (respawn, reset), not a speed
        const float MaxProxySpeed = 120f;   // m/s: what the owner's movement may claim at most

        /// <summary>
        /// A proxy's velocity, from how far the owner moved it. A jump (a respawn) is not a speed: the estimates start
        /// over instead of reading thousands of m/s for a moment - which would rev the engine, smoke the tyres and give
        /// whoever touched the car a monster shove. Anything else is capped; positions that are not numbers are ignored.
        /// </summary>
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

        /// <summary>
        /// Online: a proxy's velocity as its owner drives it (from the network states, with the pushes felt here),
        /// instead of from how far it was moved here. Unset: from the movement.
        /// </summary>
        public Func<Vector3> ProxyPathVelocity { get; set; }

        void FixedUpdate()
        {
            if (!simulate) EstimateProxyVelocity(rb.position);
            Impact.LightProp.Sweep(this, Time.fixedDeltaTime); // cones and tyres, knocked flying (proxies too)
            if (ghosts.Count > 0) ReleaseGhosts();
            // Smoothed acceleration for the body lean (works on proxies too, from their estimated velocity).
            Vector3 measured = Vector3.ClampMagnitude((Velocity - lastVelocity) / Time.fixedDeltaTime, 50f); // capped: a crash
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, measured, 1f - Mathf.Exp(-Time.fixedDeltaTime / 0.12f));
            lastVelocity = Velocity;
            lastAngularVelocity = simulate ? rb.angularVelocity : Vector3.zero;
            if (!simulate || !IsInWorld) return;
            StuntSurfaceStep();
            // The round's twist: the moon's gravity (part of the world's taken back off the car).
            if (!Mathf.Approximately(twistGravity, 1f)) rb.AddForce(Physics.gravity * (twistGravity - 1f), ForceMode.Acceleration);

            float dt = Time.fixedDeltaTime;
            StepMineLanding(dt);
            StepMuffle(dt);
            HoldToMuffledSpeed(dt);
            StepDraft(dt);
            float throttle = InputEnabled ? throttleInput : 0f;
            if (BurnoutBraking && (sim == null || UsesDriftHandling)) throttle = Mathf.Abs(ForwardSpeed) > .5f ? -Mathf.Sign(ForwardSpeed) : 0f;
            float steer = InputEnabled ? steerInput : 0f;
            // Crash damage (the derby's wear): a weaker engine, a steering pull.
            if (Wear != Vector4.zero)
            {
                throttle *= WearPower;
                steer = Mathf.Clamp(steer + WearPull, -1f, 1f);
            }
            bool handbrake = InputEnabled && handbrakeInput;
            gearbox.Step(ForwardSpeed, throttle, dt);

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

                // Suspension spring.
                wheel.suspensionLength = hit.distance - wheelRadius;
                float compression = restLength - wheel.suspensionLength;
                float springVelocity = Vector3.Dot(up, pointVelocity);
                float springForce = Mathf.Max(0f, compression * springStrength - springVelocity * springDamper);
                rb.AddForceAtPosition(up * springForce, origin);

                // Lateral grip, saturated so big hits still make the car slide.
                float grip = wheel.steers ? frontGrip : (handbrake ? handbrakeRearGrip : rearGrip);
                grip *= Mathf.Lerp(1f, handling.grip, surfaceStrength);
                float sideVelocity = Vector3.Dot(wheelRight, pointVelocity);
                float gripAcceleration = Mathf.Clamp(-sideVelocity * grip / dt, -maxGripAcceleration, maxGripAcceleration);
                rb.AddForceAtPosition(wheelRight * (gripAcceleration * massPerWheel), origin);

                float wheelForwardSpeed = Vector3.Dot(wheelForward, pointVelocity);
                // Soft ground (grass, sand) holds the car back.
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

        /// <summary>
        /// Stunt tracks: on a <see cref="StuntSurface"/> gravity pulls toward the track instead of down, so a car fast
        /// enough rides a wall or round a loop. Slower than <see cref="stuntMinSpeed"/> on a wall or the ceiling,
        /// real gravity creeps back in and it peels off.
        /// </summary>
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
            // Only where the track is steeper than a road: on the flat, plain gravity does the job.
            if (Vector3.Dot(best.normal, Vector3.up) > 0.85f) return;

            float speed = rb.linearVelocity.magnitude;
            float hold = Mathf.Clamp01(Mathf.InverseLerp(stuntMinSpeed * 0.6f, stuntMinSpeed, speed));
            // Take gravity back out (by how well it holds) and pull into the track instead.
            stuntAcceleration = (-Physics.gravity - best.normal * stuntGrip) * hold;
            rb.AddForce(stuntAcceleration, ForceMode.Acceleration);
        }

        void SimulateStep(float throttle, float steer, bool handbrake, float dt)
        {
            // Boost is extra pull at the driven wheels, eased in and out like the throttle: it goes through the tyres,
            // so it spins them past their grip (and the traction control holds it back) and does nothing in the air.
            StepBoostTank(dt);
            boostShare = Mathf.MoveTowards(boostShare, IsBoosting ? 1f : 0f, dt / Mathf.Max(0.01f, boostRampTime));

            // The boost goes through the drivetrain too: nothing reaches the wheels with the clutch out.
            sim.Step(throttle, steer, handbrake, SpeedLimit, Mathf.Min(topReverseSpeed, SpeedLimit), dt, gearbox.DriveFactor,
                boostAcceleration * boostPowerScale * rb.mass * boostShare * gearbox.DriveFactor, stuntAcceleration, OnStuntSurface,
                BurnoutBraking && !UsesDriftHandling, gearbox.CurrentGearTopSpeed, !UsesDriftHandling);
            steerAngle = sim.SteerAngle;

            int grounded = 0;
            foreach (var simWheel in sim.Wheels)
            {
                var wheel = simWheel.Source;
                wheel.grounded = simWheel.IsGrounded;
                // Distance from the anchor down to the wheel centre, as the visuals and effects read it.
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

            // No levelling in the air: a car a blast throws onto its side comes down as it was thrown - unless its
            // driver steers it (UpdateAirControl).
            UpdateAirControl(dt, grounded);
            UpdateGroundRecovery(dt, grounded);
            UpdateAutoFlip(dt);
            StepLanding(dt, transform.InverseTransformDirection(rb.angularVelocity));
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
            // Car space: a turn about +x tips the nose down, one about -z rolls to the right.
            Vector3 spin = transform.InverseTransformDirection(rb.angularVelocity);
            float pitch = (airKeys.x * AirTurnRate - spin.x) * AirResponse * Mathf.Abs(airKeys.x);
            float roll = (-airKeys.y * AirTurnRate - spin.z) * AirResponse * Mathf.Abs(airKeys.y);
            rb.AddTorque(transform.TransformDirection(new Vector3(pitch, 0f, roll)), ForceMode.Acceleration);
        }

        // The body touching ground (a floor, not a wall: its contact faces up or down) while the car is tipped well over.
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

        // Lying on its side or roof, slow, the body on the ground: A/D roll it (D to the right, as in the air), eased in
        // and steering the roll rate towards RecoverTurnRate. Pushing it into the ground does nothing; rocking it back
        // and forth, or one firm push the right way, brings it over the tipping point and its weight does the rest.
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

        // Every machine: judge touchdowns (LandingJudge). Where simulated a clean one gives back the speed touching down
        // scrubbed off and tops up the boost; everywhere it raises CleanLanded (the dust ring).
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
            // Not AddBoost: a landing must not cut short the wait an emptied tank serves (BoostEmptyFor).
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

        // Just after a clean landing: no slower than it flew, while it still heads the way it flew (out of the budget).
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

        // A proxy's spin in car space, from how it turned since the last frame (its rigidbody is kinematic).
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

        // On its roof or side for autoFlipDelay seconds in a row: set it back on its wheels where it lies. A car still
        // tumbling comes upright now and then (restarting the count); one falling or flying fast is left alone.
        void UpdateAutoFlip(float dt)
        {
            bool over = Vector3.Dot(transform.up, Vector3.up) < 0.3f && rb.linearVelocity.sqrMagnitude < 36f && !OnStuntSurface;
            flipTimer = over ? flipTimer + dt : 0f;
            if (flipTimer < autoFlipDelay) return;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            // Righting is not a respawn: the boost and who hit it last (sumo credit) stay as they were.
            float boost = boostAmount;
            var hitBy = LastHitBy;
            Teleport(rb.position + Vector3.up * 1.5f, Quaternion.LookRotation(forward.normalized, Vector3.up));
            boostAmount = boost;
            LastHitBy = hitBy;
        }

        // The body colliders are frictionless (all grip comes from the tyres, and a hull brushing a kerb or a wall must
        // not drag). Once the car is on its side or roof that would leave it skating along on its roof, so contacts
        // above the centre of mass get friction here: the roof grips, the car keeps rolling over instead of sliding.
        Impact.CarScrape scrape;
        /// <summary>This car's scrape state and effects (added on first use).</summary>
        public Impact.CarScrape Scrape => scrape ? scrape : scrape = Impact.CarScrape.On(this);

        void OnCollisionStay(Collision collision)
        {
            if (simulate) Scrape.Report(collision);
            if (simulate && collision.rigidbody && collision.rigidbody.TryGetComponent(out CarController car) && car != this)
            {
                lastTouch[car] = Time.time;
                if (!car.simulate) PushProxy(collision, car);
                RubAgainst(collision, car);
                LimitCrashHop(); // pressed together after the hit, the solver keeps pushing the bodies apart, up too
            }
            if (simulate && (!collision.rigidbody || !collision.rigidbody.GetComponent<CarController>()))
            {
                NoteBodyOnGround(collision);
                LimitKerbLaunch(collision);
                StepUpKerb(collision);
            }
            if (!simulate || roofFriction <= 0f) return;
            if (Vector3.Dot(transform.up, Vector3.up) > 0.2f) return; // upright (or nearly): wheels only
            if (collision.rigidbody && collision.rigidbody.GetComponent<CarController>()) return;

            Vector3 com = rb.worldCenterOfMass;
            Vector3 up = transform.up;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            int roof = 0;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                if (Vector3.Dot(contact.point - com, up) < 0.15f) continue; // not the upper body
                point += contact.point;
                normal += contact.normal;
                roof++;
            }
            if (roof == 0 || normal.sqrMagnitude < 0.0001f) return;
            point /= roof;
            normal.Normalize();

            // Contacts are frictionless, so the collision's impulse is the push of the ground: Coulomb friction from it,
            // against the sliding at the contact, never more than it takes to stop that sliding.
            Vector3 slip = rb.GetPointVelocity(point);
            if (collision.rigidbody) slip -= collision.rigidbody.GetPointVelocity(point);
            slip -= normal * Vector3.Dot(slip, normal);
            float speed = slip.magnitude;
            if (speed < 0.05f) return;
            float push = Mathf.Abs(Vector3.Dot(collision.impulse, normal)) * roof / Mathf.Max(1, collision.contactCount);
            float impulse = Mathf.Min(roofFriction * push, rb.mass * speed * 0.5f);
            rb.AddForceAtPosition(-slip / speed * impulse, point, ForceMode.Impulse);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed;
            if (simulate)
            {
                speed = ForwardSpeed;
            }
            else
            {
                // Proxy: derive speed from movement and probe the ground for wheel height.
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
                    gearbox.ApplyRemote(proxyDrivetrain.Gear, proxyEngineRpm, proxyDrivetrain.Drive, proxyDrivetrain.Limiting);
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

            UpdateBodyLean(dt);

            foreach (var wheel in wheels)
            {
                if (!wheel.visual) continue;
                float rolling = (HasTireFeedback ? wheel.rollingSpeed : speed) + StandInTreadSpeed;
                float radius = wheel.visualRadius > 0.05f ? wheel.visualRadius : wheelRadius;
                wheel.spin = Mathf.Repeat(wheel.spin + rolling / radius * Mathf.Rad2Deg * dt * (UsesDriftHandling || !HasTireFeedback ? wheelSpinScale : 1f), 360f);
                wheel.visual.position = transform.TransformPoint(
                    wheel.visualRestPosition + Vector3.up * (VisualRestSuspension - wheel.suspensionLength));
                wheel.visual.rotation = transform.rotation * Quaternion.Euler(0f, wheel.steers ? steerAngle : 0f, 0f)
                                        * Quaternion.Euler(wheel.spin, 0f, 0f) * wheel.visualRestRotation;
            }
            // The steering wheel in the cabin turns with the front wheels, whatever the camera.
            steeringWheel?.Apply(steerAngle);
        }

        // The cabin's steering wheel of the bound body (null: the model has none).
        SteeringWheelVisual steeringWheel;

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
                wheel.rollingSpeed = wheel.slide = wheel.combinedSlip = wheel.slipSpeed = wheel.loadShare = 0f;
                wheel.grounded = false;
            }
        }

        static readonly RaycastHit[] WheelHits = new RaycastHit[8];

        /// <summary>
        /// A proxy's wheel probe: the nearest ground straight below, never this car's own colliders (the bump stops sit
        /// right under the wheel anchors; hitting them would lift every wheel half a metre into the body).
        /// </summary>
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
            // The ground it stands on, for the effects and sounds (a proxy's handling is the owner's business).
            surface = nearest >= 0 ? Surfaces.DriveSurfaces.Of(WheelHits[nearest]) : null;
            return nearest >= 0;
        }

        // The body leans out of bends and dives under braking, by the model's character (CarTuning). Purely visual,
        // on top of what the springs do; the wheels are placed afterwards in car space, so they stay on the ground.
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
            target += StandInBodyTilt + launch.BodyLean;
            target = Vector2.ClampMagnitude(target, maxBodyLean);
            // A lightly under-damped spring: the body settles with a hint of sway.
            float omega = 2f * Mathf.PI * 2f;
            leanVelocity += ((target - lean) * omega * omega - leanVelocity * (2f * 0.8f * omega)) * Mathf.Min(dt, 0.05f);
            lean += leanVelocity * Mathf.Min(dt, 0.05f);

            float shudder = launch.Shudder(Time.time);
            Quaternion tilt = Quaternion.Euler(lean.x + .65f * shudder, -2.6f * launch.tail, lean.y + .85f * shudder);
            leanBody.localRotation = tilt * leanBodyRotation;
            leanBody.localPosition = bodyLeanPivot + tilt * (leanBodyPosition - bodyLeanPivot);
        }

        float lastCrashTime = -1f;

        void OnCollisionEnter(Collision collision)
        {
            // Only the machine simulating this car reacts; proxies just mirror the result.
            if (!simulate) return;
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent(out CarController other))
            {
                LimitKerbLaunch(collision);
                StepUpKerb(collision);
                Crash(collision);
                return;
            }

            lastTouch[other] = Time.time;
            Vector3 centres = transform.position - other.transform.position;
            centres.y = 0f;
            if (!ContactOf(collision, centres, out Vector3 point, out Vector3 normal)) return;
            normal = CarContactNormal(other, normal);

            if (!other.simulate)
            {
                float now = Time.time;
                // This crash already came in from the other car's machine (ApplyRemoteShove), and here is the proxy,
                // shown a little in the past, only now reaching the spot: an echo. Felt once already, so the solver's
                // answer is undone and the two pass through each other until they are apart.
                if (lastRemoteShoveFrom.TryGetValue(other, out float felt) && now - felt < HitEchoWindow)
                {
                    UndoContact(normal);
                    Ghost(other);
                    return;
                }
                // A second contact right after a crash (a bounce back into it): its machine would drop a second crash
                // report, so this one is a push between two masses only, as a lasting contact is (PushProxy).
                if (lastShoveFrom.TryGetValue(other, out float shoved) && now - shoved < HitEchoWindow)
                {
                    PushProxy(normal, other);
                    return;
                }
                // Online the other car is a kinematic proxy: the solver stops this car on it as on a wall (or a proxy
                // driving fast hurls this one off as a moving wall would). This car leaves as two real masses would.
                ShareMomentum(other, normal);
                // The proxy is shown a little in the past: its own machine may never see this contact. Its shove as
                // this machine saw the hit, the share of momentum included, goes to its owner (who drops it if it felt
                // the same hit itself).
                if (other.ShoveFrom(this, point, -normal, out Shove theirs))
                {
                    theirs.Push += -normal * (other.NormalSpeedAfter(this, -normal) - Vector3.Dot(other.lastVelocity, -normal));
                    RemoteBumped?.Invoke(other, theirs, point);
                }
            }

            else
            {
                // Both cars simulated here: each leaves the crash as two real cars do (momentum kept, most of the energy
                // lost to the crumple), worked out by each from the speeds before the step, so the two agree.
                ShareMomentum(other, normal);
            }
            LimitCrashHop();

            if (!ShoveFrom(other, point, normal, out Shove mine)) return;
            ApplyShove(other, mine, point);
        }

        /// <summary>A car-on-car shove, as one car feels it (see <see cref="ShoveFrom"/>).</summary>
        public struct Shove
        {
            /// <summary>Velocity change (m/s) and yaw spin (rad/s) the car gets.</summary>
            public Vector3 Push;
            public float Yaw;
            /// <summary>Closing speed across the contact; how fast the other car drove into this one and this one into it.</summary>
            public float Impact, IntoMe, IntoThem;
        }

        /// <summary>
        /// Where simulated, a car this car's proxy hit on another machine (<see cref="Shove"/>, raised there): this
        /// car's shove from that machine's view. Its owner applies it with <see cref="ApplyRemoteShove"/>.
        /// </summary>
        public event Action<CarController, Shove, Vector3> RemoteBumped;

        /// <summary>
        /// Both machines may see the same crash (one directly, the other through a report a round trip later): the
        /// first shove from a given car counts, another from it within this many seconds is the same crash. Online the
        /// network player sets it from the connection's lag.
        /// </summary>
        public float HitEchoWindow { get; set; } = 0.4f;

        readonly Dictionary<CarController, float> lastShoveFrom = new();
        // When a shove from that car last came in from its machine (see the echo in OnCollisionEnter).
        readonly Dictionary<CarController, float> lastRemoteShoveFrom = new();

        // Proxies this car passes through for now (an echo), from when; see ReleaseGhosts.
        readonly Dictionary<CarController, float> ghosts = new();
        static readonly List<CarController> releasedGhosts = new();
        const float MinGhostTime = 0.1f;
        const float MaxGhostTime = 3f;

        // The contact undone along its normal: this car keeps the speed it had there before the step, and its spin.
        void UndoContact(Vector3 normal)
        {
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = velocity + normal * (Vector3.Dot(lastVelocity, normal) - Vector3.Dot(velocity, normal));
            rb.angularVelocity = lastAngularVelocity;
        }

        void Ghost(CarController other)
        {
            SetCollisionWith(other, false);
            ghosts[other] = Time.time;
        }

        void SetCollisionWith(CarController other, bool collide)
        {
            foreach (var mine in colliders)
            foreach (var theirs in other.colliders)
                if (mine && theirs) Physics.IgnoreCollision(mine, theirs, !collide);
        }

        // A ghosted proxy collides again once the two are apart (never re-enabled while overlapping: the solver would
        // throw them apart), or after MaxGhostTime whatever happens.
        void ReleaseGhosts()
        {
            float now = Time.time;
            releasedGhosts.Clear();
            foreach (var pair in ghosts)
            {
                var other = pair.Key;
                float since = now - pair.Value;
                if (other && (since < MinGhostTime || (since < MaxGhostTime && Overlaps(other)))) continue;
                releasedGhosts.Add(other);
            }
            foreach (var other in releasedGhosts)
            {
                if (other) SetCollisionWith(other, true);
                ghosts.Remove(other);
            }
        }

        bool Overlaps(CarController other)
        {
            foreach (var mine in colliders)
            {
                if (!mine || !mine.enabled) continue;
                Bounds bounds = mine.bounds;
                bounds.Expand(0.3f);
                foreach (var theirs in other.colliders)
                    if (theirs && theirs.enabled && bounds.Intersects(theirs.bounds)) return true;
            }
            return false;
        }

        /// <summary>
        /// This car's shove from <paramref name="other"/> across a contact at <paramref name="point"/>, with
        /// <paramref name="normal"/> flat and pointing into this car. Velocities are the ones from before the physics
        /// step resolved the contact. False when the cars were barely closing.
        /// </summary>
        bool ShoveFrom(CarController other, Vector3 point, Vector3 normal, out Shove shove)
        {
            shove = default;
            // How fast the two were closing across the contact: a crash at all (a gentle nudge between two cars racing
            // side by side is none), and who drove into whom (the crash credit, the damage).
            Vector3 closing = other.lastVelocity - lastVelocity;
            closing.y = 0f;
            float impact = Vector3.Dot(closing, normal);
            if (!float.IsFinite(impact) || impact < minBumpSpeed) return false;
            impact = Mathf.Min(impact, MaxBumpImpact);

            float intoMe = Mathf.Max(0f, Vector3.Dot(other.lastVelocity, normal));
            float intoThem = Mathf.Max(0f, -Vector3.Dot(lastVelocity, normal));

            // Along the contact the car leaves as two real cars do (ShareMomentum, from momentum and the crash's
            // restitution): not the rammer's whole energy handed on. This is the speed that gave it along the contact,
            // the spin of an off-centre hit follows from it.
            float gained = Mathf.Max(0f, NormalSpeedAfter(other, normal) - Vector3.Dot(lastVelocity, normal));

            // The rub along the contact drags this car the other car's way: friction from how hard the blow pressed
            // them together (Coulomb), never more than this car's share of evening out their sliding.
            Vector3 rub = RubFrom(closing - normal * impact, gained, other);

            // Hit off-centre (a nose or a tail clipped), the car spins about its centre of mass - capped, so a tap
            // on the bumper turns it rather than sending it into a top.
            Vector3 lever = point - rb.worldCenterOfMass;
            lever.y = 0f;
            float yaw = Vector3.Cross(lever, normal * gained + rub).y * bumpSpin;

            shove = new Shove
            {
                // The momentum along the contact is not in here: ShareMomentum sets it where the car is simulated, and
                // a report to another machine adds it (OnCollisionEnter).
                // No lift: a car hit hops off the ground instead of being shoved along it.
                Push = rub,
                Yaw = Mathf.Clamp(yaw, -3f, 3f),
                Impact = impact,
                IntoMe = intoMe,
                IntoThem = intoThem,
            };
            return true;
        }

        /// <summary>Two cars this close to the same heading (cosine) meet face to face: see <see cref="CarContactNormal"/>.</summary>
        const float AlignedCars = 0.85f;
        /// <summary>Weight of the line between the centres against the contacts' normal, for cars not on one heading.</summary>
        const float CentresWeight = 0.6f;

        /// <summary>
        /// The direction a car-on-car crash pushes this car (flat, into it), from the contacts' <paramref name="contactNormal"/>.
        /// The bodies are rounded hulls: a bumper's corner reports a slanted normal, and a straight rear-end sends the car
        /// ahead off sideways. Cars on about the same heading (a race: a rear-end, a side swipe) meet face to face as
        /// boxes do - straight along their shared heading, or straight across it, by which way the two boxes overlap.
        /// Others lean to the line between the centres. Both cars work it out alike (opposite ways), so the momentum
        /// they share still balances.
        /// </summary>
        Vector3 CarContactNormal(CarController other, Vector3 contactNormal)
        {
            Vector3 centres = transform.position - other.transform.position;
            Vector3 mine = transform.forward, theirs = other.transform.forward;
            centres.y = mine.y = theirs.y = 0f;
            if (centres.sqrMagnitude < 1e-4f || mine.sqrMagnitude < 0.01f || theirs.sqrMagnitude < 0.01f) return contactNormal;
            mine.Normalize();
            theirs.Normalize();
            float aligned = Vector3.Dot(mine, theirs);
            if (Mathf.Abs(aligned) >= AlignedCars)
            {
                Vector3 heading = (mine + (aligned > 0f ? theirs : -theirs)).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, heading);
                Vector3 half = BodyBox().halfExtents, theirHalf = other.BodyBox().halfExtents;
                float along = Vector3.Dot(centres, heading) / Mathf.Max(0.1f, half.z + theirHalf.z);
                float side = Vector3.Dot(centres, across) / Mathf.Max(0.1f, half.x + theirHalf.x);
                return Mathf.Abs(along) >= Mathf.Abs(side) ? heading * Mathf.Sign(along) : across * Mathf.Sign(side);
            }
            Vector3 blended = Vector3.Lerp(contactNormal, centres.normalized, CentresWeight);
            blended.y = 0f;
            return blended.sqrMagnitude > 1e-4f ? blended.normalized : contactNormal;
        }

        /// <summary>
        /// The velocity change friction between the two bodies gives this car: <paramref name="slide"/> is the other
        /// car's speed past this one along the contact (flat), <paramref name="pressed"/> the speed change the push
        /// across the contact gave this car. Coulomb (<see cref="carRubFriction"/> times the push), capped at this
        /// car's share (by mass) of what would stop the two sliding past each other.
        /// </summary>
        Vector3 RubFrom(Vector3 slide, float pressed, CarController other)
        {
            slide.y = 0f;
            float speed = slide.magnitude;
            if (!(speed > 0.05f) || !(pressed > 0f) || carRubFriction <= 0f) return Vector3.zero;
            float mine = Mathf.Max(1f, rb.mass), theirs = Mathf.Max(1f, other.rb.mass);
            float change = Mathf.Min(carRubFriction * pressed, speed * theirs / (mine + theirs));
            return float.IsFinite(change) ? slide / speed * change : Vector3.zero;
        }

        /// <summary>
        /// Where simulated, two cars leaning or sliding on each other (OnCollisionStay): the bodies are frictionless, so
        /// a side-by-side rub would let them skate past like ice. Friction from how hard they press this step.
        /// </summary>
        void RubAgainst(Collision collision, CarController other)
        {
            if (carRubFriction <= 0f) return;
            Vector3 centres = transform.position - other.transform.position;
            centres.y = 0f;
            if (!ContactOf(collision, centres, out _, out Vector3 normal)) return;
            normal = CarContactNormal(other, normal);
            // How hard they press: the solver's push on this car this step (against a proxy it is a wall's push, more
            // than two masses would share: halved by the mass share, as ShareMomentum would).
            float pressed = Mathf.Abs(Vector3.Dot(collision.impulse, normal)) / Mathf.Max(1f, rb.mass);
            if (!other.simulate)
                pressed *= Mathf.Max(1f, other.rb.mass) / (Mathf.Max(1f, rb.mass) + Mathf.Max(1f, other.rb.mass));
            Vector3 slide = other.lastVelocity - lastVelocity;
            slide -= normal * Vector3.Dot(slide, normal);
            Vector3 rub = RubFrom(slide, pressed, other);
            if (rub.sqrMagnitude > 1e-6f) rb.AddForce(rub, ForceMode.VelocityChange);
        }

        /// <summary>
        /// Where simulated, while this car keeps pushing another player's proxy (or is pushed by it): the velocity
        /// change that car gets from it this physics step. Its owner applies it with <see cref="ApplyRemotePush"/>.
        /// </summary>
        public event Action<CarController, Vector3> RemotePushed;

        // Cars this one touched here lately: while it touches a car, this machine's own contact pushes the two apart,
        // and the other machine's reports of the same push are dropped.
        const float TouchMemory = 0.15f;
        readonly Dictionary<CarController, float> lastTouch = new();

        /// <summary>
        /// A slow, lasting push against a kinematic proxy (a sumo shove, two cars leaning on each other): the solver
        /// holds this car as a wall would. The two share their speed along the contact as two real masses would, and
        /// the other car's share goes to its owner.
        /// </summary>
        void PushProxy(Collision collision, CarController other)
        {
            Vector3 centres = transform.position - other.transform.position;
            centres.y = 0f;
            if (ContactOf(collision, centres, out _, out Vector3 normal)) PushProxy(CarContactNormal(other, normal), other);
        }

        void PushProxy(Vector3 normal, CarController other)
        {
            if (Vector3.Dot(other.lastVelocity - lastVelocity, normal) < 0.05f) return; // not pressing
            ShareMomentum(other, normal);
            Vector3 theirs = -normal;
            float change = other.NormalSpeedAfter(this, theirs) - Vector3.Dot(other.lastVelocity, theirs);
            if (float.IsFinite(change) && change > 0f) RemotePushed?.Invoke(other, theirs * change);
        }

        /// <summary>
        /// Where simulated: <paramref name="other"/> pushed this car on another machine (see <see cref="RemotePushed"/>).
        /// Dropped while the two touch here: this machine's contact already pushes them.
        /// </summary>
        public void ApplyRemotePush(CarController other, Vector3 velocityChange)
        {
            if (!simulate || rb.isKinematic || !IsInWorld || !other || other == this) return;
            if (lastTouch.TryGetValue(other, out float touched) && Time.time - touched < TouchMemory) return;
            velocityChange.y = 0f;
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
        }

        /// <summary>
        /// How much of their closing speed two cars bounce apart with (the coefficient of restitution), by that speed.
        /// Crash tests put it near 0.5 for a parking-speed bump and about 0.1 by 40 km/h; the game keeps a little more
        /// bounce than that at parking speeds, then follows them down: about 0.24 at 5 m/s, 0.15 at 10, 0.09 at 15 and
        /// never under <see cref="MinCrashRestitution"/>. The rest of the energy goes into crumpled metal, heat and noise.
        /// </summary>
        public static float CrashRestitution(float closingSpeed) =>
            BouncyCrashes ? BouncyRestitution : Mathf.Clamp(0.4f * Mathf.Exp(-closingSpeed / 10f), MinCrashRestitution, 0.4f);

        /// <summary>The least bounce of a car-on-car crash, however hard. A constant: both cars of a crash, on every
        /// machine, must work it out alike.</summary>
        const float MinCrashRestitution = 0.08f;

        /// <summary>
        /// This car's speed along <paramref name="normal"/> (flat, pointing into this car) after a collision between
        /// the two real masses, from the velocities before the physics step: momentum kept, the bounce
        /// <see cref="CrashRestitution"/>.
        /// </summary>
        float NormalSpeedAfter(CarController other, Vector3 normal)
        {
            float mine = rb.mass, theirs = Mathf.Max(1f, other.rb.mass);
            float v1 = Vector3.Dot(lastVelocity, normal), v2 = Vector3.Dot(other.lastVelocity, normal);
            float closingSpeed = v2 - v1;
            if (closingSpeed <= 0f) return v1; // not closing: no exchange
            return (mine * v1 + theirs * v2 + theirs * CrashRestitution(closingSpeed) * closingSpeed) / (mine + theirs);
        }

        // Replaces what the solver left along the contact (it treated the proxy as an immovable body). Not added on
        // top of anything: it is worked out from the velocities before the step, so a second contact cannot double it.
        void ShareMomentum(CarController other, Vector3 normal)
        {
            float after = NormalSpeedAfter(other, normal);
            if (!float.IsFinite(after)) return;
            Vector3 velocity = rb.linearVelocity;
            rb.linearVelocity = velocity + normal * (after - Vector3.Dot(velocity, normal));
        }

        bool ApplyShove(CarController other, Shove shove, Vector3 point)
        {
            float now = Time.time;
            // Only another machine's car can come twice (directly and as a report); two cars simulated here never do.
            if (!other.simulate)
            {
                if (lastShoveFrom.TryGetValue(other, out float last) && now - last < HitEchoWindow) return false;
                lastShoveFrom[other] = now;
            }

            rb.AddForce(shove.Push, ForceMode.VelocityChange);
            rb.AddTorque(Vector3.up * shove.Yaw, ForceMode.VelocityChange);

            LastHitBy = other;
            LastHitTime = now;
            LastHitPoint = point;
            LastHitTheirSpeed = shove.IntoMe;
            LastHitMySpeed = shove.IntoThem;
            Bumped?.Invoke(other, shove.Impact);
            if (Impacted != null) RaiseCarImpact(other, shove, point);
            return true;
        }

        void RaiseCarImpact(CarController other, Shove shove, Vector3 point)
        {
            // Into this car: away from the other one (the shove's push is only the rub along the contact, sideways to
            // the blow), else the way that rub pushes it.
            Vector3 normal = transform.position - other.transform.position;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) normal = shove.Push;
            normal.y = 0f;
            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.zero;
            var visuals = other.GetComponent<CarVisuals>();
            var e = new Impact.ImpactEvent
            {
                point = point,
                normal = normal,
                speed = shove.Impact,
                slide = Impact.ImpactEvent.SlideOf(other.Velocity - Velocity, normal),
                // Sized by its energy, as a crash into the world is: two equal cars closing at v hit like one car into
                // a wall at v/√2. Bumped (the modes, the HUD) keeps the closing speed.
                equivalent = Impact.ImpactEvent.EquivalentSpeed(shove.Impact, rb.mass, other.rb ? other.rb.mass : rb.mass),
                surface = Impact.ImpactSurface.MetalCar,
                other = Impact.ImpactOther.Car,
                zone = Impact.ImpactEvent.ZoneOf(this, point, normal),
                otherColor = visuals ? visuals.Color : Color.clear,
                otherCar = other,
            };
            Impacted?.Invoke(in e);
        }

        /// <summary>
        /// Where simulated: <paramref name="other"/> crashed into this car on another machine (see
        /// <see cref="RemoteBumped"/>). Applied like a crash felt here, unless this car already felt that one.
        /// </summary>
        public void ApplyRemoteShove(CarController other, Shove shove, Vector3 point)
        {
            if (!simulate || rb.isKinematic || !IsInWorld || !other || other == this) return;
            if (ApplyShove(other, shove, point)) lastRemoteShoveFrom[other] = Time.time;
        }

        /// <summary>Upward speed (m/s) a car-on-car crash may add, beyond what the car already had.</summary>
        const float CrashMaxLift = 0.4f;
        /// <summary>Seconds a crash's lift cap holds while the cars stay in contact.</summary>
        const float CrashLiftHold = 0.5f;
        float crashLiftCap, crashLiftSince = float.NegativeInfinity;

        /// <summary>
        /// A crash between two cars pushes this one along the ground, not up: the solver meets slanted body faces (a
        /// bonnet, a sloping bumper) and throws the car up off them - a hop with every hit. An upright car keeps at most
        /// <see cref="CrashMaxLift"/> more upward speed than it had, and no sudden new pitch or roll (a big hit can still roll it, over more than one contact).
        /// </summary>
        void LimitCrashHop()
        {
            if (Vector3.Dot(transform.up, Vector3.up) < 0.6f) return; // tumbling already: leave it to physics
            // The cap is set by the crash's first moment and holds while the cars stay in contact (OnCollisionStay):
            // step by step against the last step's speed it would let the car climb a little more each time.
            if (Time.time - crashLiftSince > CrashLiftHold) crashLiftCap = Mathf.Max(lastVelocity.y, 0f) + CrashMaxLift;
            crashLiftSince = Time.time;
            Vector3 velocity = rb.linearVelocity;
            float allowed = crashLiftCap;
            if (velocity.y > allowed)
            {
                velocity.y = allowed;
                rb.linearVelocity = velocity;
            }
            Vector3 local = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 before = transform.InverseTransformDirection(lastAngularVelocity);
            local.x = Mathf.Clamp(local.x, -Mathf.Abs(before.x) - 1f, Mathf.Abs(before.x) + 1f);
            local.z = Mathf.Clamp(local.z, -Mathf.Abs(before.z) - 1f, Mathf.Abs(before.z) + 1f);
            rb.angularVelocity = transform.TransformDirection(local);
        }

        /// <summary>
        /// A kerb, a step or the lip of a ledge hit at speed: the hull and the bump stops strike its edge, and the
        /// solver pushes the car out along the edge's slanted normal - up. At 30 m/s that is a launch. An upright car
        /// struck low (near the bottom of the wheels) by something static keeps at most <see cref="kerbMaxLift"/> of
        /// upward speed and no new pitch or roll from it: it rides up onto the kerb instead of flying.
        /// </summary>
        void LimitKerbLaunch(Collision collision)
        {
            if (kerbMaxLift <= 0f || collision.contactCount == 0) return;
            if (collision.rigidbody && !collision.rigidbody.isKinematic) return; // loose props move out of the way
            if (Vector3.Dot(transform.up, Vector3.up) < 0.6f) return;            // tumbling: leave it to physics

            float bottom = transform.position.y - 0.05f;
            foreach (var wheel in wheels)
                if (wheel.anchor) bottom = Mathf.Min(bottom, wheel.anchor.position.y - restLength - wheelRadius);
            bool low = false;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                // A floor under the car is not a kerb; a slanted edge or a low face is.
                if (contact.normal.y > 0.92f) continue;
                if (contact.point.y - bottom > kerbContactHeight) continue;
                low = true;
                break;
            }
            if (!low) return;

            Vector3 velocity = rb.linearVelocity;
            float allowed = Mathf.Max(lastVelocity.y, 0f) + kerbMaxLift;
            if (velocity.y > allowed)
            {
                velocity.y = allowed;
                rb.linearVelocity = velocity;
            }
            // No flip from it either: keep the yaw, hold the pitch and roll rates near what they were.
            Vector3 local = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 before = transform.InverseTransformDirection(lastAngularVelocity);
            local.x = Mathf.Clamp(local.x, -Mathf.Abs(before.x) - 0.5f, Mathf.Abs(before.x) + 0.5f);
            local.z = Mathf.Clamp(local.z, -Mathf.Abs(before.z) - 0.5f, Mathf.Abs(before.z) + 0.5f);
            rb.angularVelocity = transform.TransformDirection(local);
        }

        /// <summary>
        /// A kerb the body runs into instead of over: a low edge of something fixed, met head on (or at an angle) while
        /// the car drives into it, with a drivable top no higher than <see cref="kerbStepHeight"/> above the bottom of the
        /// wheels and room above it. The car is set up onto it (the step's height, at once) and keeps the speed the edge
        /// took from it, as a wheel would have rolled up it - instead of stopping against it like a wall. The kerb ramps
        /// laid on the maps cover most kerbs; this is for the ones they miss (sloped streets, odd steps), on every map.
        /// </summary>
        void StepUpKerb(Collision collision)
        {
            if (kerbStepHeight <= 0f || collision.contactCount == 0 || Time.time - lastStepUp < 0.15f) return;
            if (collision.rigidbody && !collision.rigidbody.isKinematic) return; // loose props move out of the way
            // A stunt road is one smooth sweep, no kerbs on it: what the body brushes there (a bend's rail, a crest)
            // is never something to be lifted onto.
            if (collision.collider && collision.collider.GetComponentInParent<StuntSurface>()) return;
            if (Vector3.Dot(transform.up, Vector3.up) < 0.8f || GroundedWheelCount < 2) return;
            Vector3 flatVelocity = new(lastVelocity.x, 0f, lastVelocity.z);
            float throttle = Throttle; // none while the input is off (a countdown): a held key climbs nothing
            if (flatVelocity.magnitude < 1.5f && Mathf.Abs(throttle) < 0.2f) return;

            // The bottom of the wheels now (where they touch the road).
            float bottom = float.MaxValue;
            foreach (var wheel in wheels)
                if (wheel.anchor) bottom = Mathf.Min(bottom, wheel.anchor.position.y - wheel.suspensionLength - wheelRadius);
            if (bottom == float.MaxValue) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                Vector3 normal = contact.normal;
                if (normal.y > 0.5f) continue;                           // a floor or a slope it can drive, not an edge
                if (contact.point.y - bottom > kerbStepHeight) continue; // too high up the car: a wall
                Vector3 into = -new Vector3(normal.x, 0f, normal.z);
                if (into.sqrMagnitude < 0.01f) continue;
                into.Normalize();
                // Driving into it (or pressing on it with the throttle).
                Vector3 drive = flatVelocity.sqrMagnitude > 0.25f ? flatVelocity.normalized : Vector3.ProjectOnPlane(transform.forward * Mathf.Sign(throttle), Vector3.up).normalized;
                if (Vector3.Dot(drive, into) < 0.35f) continue;

                // Its top, a little past the edge: drivable, low enough, and nothing over it the car would hit.
                Vector3 probe = contact.point + into * 0.3f;
                probe.y = bottom + kerbStepHeight + 0.3f;
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, kerbStepHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (top.rigidbody || top.normal.y < 0.8f) continue;
                float step = top.point.y - bottom;
                if (step < 0.03f || step > kerbStepHeight) continue;
                // A kerb has a pavement behind it: the same height a car's length in. A rail, a low wall or a border
                // that is only an edge (ground lower again past it) is not climbed.
                Vector3 further = probe + into * 1.2f;
                if (!Physics.Raycast(further, Vector3.down, out RaycastHit beyond, kerbStepHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore)
                    || beyond.rigidbody || beyond.normal.y < 0.8f || Mathf.Abs(beyond.point.y - top.point.y) > 0.1f) continue;
                if (Physics.Raycast(top.point + Vector3.up * 0.05f, Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;

                lastStepUp = Time.time;
                rb.position += Vector3.up * (step + 0.03f);
                // The speed the edge took, given back (most of it), along the way it was going.
                Vector3 keep = flatVelocity * 0.9f;
                rb.linearVelocity = new Vector3(keep.x, Mathf.Max(rb.linearVelocity.y, 0f), keep.z);
                return;
            }
        }

        float lastStepUp = -10f;

        /// <summary>
        /// Into a wall, a barrier, a building, a loose prop: no shove (the physics does that), but a hit like any other
        /// for the sparks, the sound and the dent (Bumped with no other car). Landing on the wheels is not a crash;
        /// landing on the roof is.
        /// The hit is sized by its energy, not the speed alone: against a loose body of mass m the closing speed counts
        /// as <c>v · √(m / (m + m_car))</c> (the reduced mass; a fixed wall counts in full). A cone hit at 20 m/s is a
        /// 1 m/s nudge - no thump, no dent, no shake, only a light tap heard here (the prop's own sounds come later,
        /// see docs/IMPACT_TASKS.md CS-02).
        /// </summary>
        void Crash(Collision collision)
        {
            int count = collision.contactCount;
            if (count == 0 || Time.time - lastCrashTime < 0.3f) return;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                point += contact.point;
                normal += contact.normal;
            }
            point /= count;
            if (normal.sqrMagnitude < 1e-6f) return;
            normal.Normalize();
            if (Vector3.Dot(normal, Vector3.up) > 0.7f && Vector3.Dot(transform.up, Vector3.up) > 0.5f) return;

            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            if (!float.IsFinite(speed) || speed < minCrashSpeed) return;
            speed = Mathf.Min(speed, MaxBumpImpact);
            var body = collision.rigidbody;
            float impact = Impact.ImpactEvent.EquivalentSpeed(speed, rb.mass, body);
            lastCrashTime = Time.time;
            // The face really hit (the contact normal of a fast hit is often the car's own): for the direction, the
            // slide and the side only - the speed above stays as it always was.
            Vector3 face = Impact.ImpactEvent.SurfaceNormal(collision.collider, point, normal);
            var e = new Impact.ImpactEvent
            {
                point = point,
                normal = face,
                speed = speed,
                slide = Impact.ImpactEvent.SlideOf(collision.relativeVelocity, face),
                equivalent = impact,
                surface = Impact.ImpactSurfaces.Of(collision),
                other = body && !body.isKinematic ? Impact.ImpactOther.Prop : Impact.ImpactOther.World,
                zone = Impact.ImpactEvent.ZoneOf(this, point, face),
            };
            // A light prop (a cone hit fast) is only a touch: no Bumped (no crash for the modes), but an impact all the same.
            if (impact >= minCrashSpeed)
            {
                LastHitPoint = point;
                Bumped?.Invoke(null, impact);
            }
            Impacted?.Invoke(in e);
        }

        /// <summary>
        /// The average contact point and the flat contact normal pointing into this car (away from the other).
        /// Falls back to the line between the centres when the contacts give no usable direction.
        /// </summary>
        static bool ContactOf(Collision collision, Vector3 centres, out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero;
            normal = Vector3.zero;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                point += contact.point;
                normal += contact.normal;
            }
            if (count > 0) point /= count;
            else point = collision.transform.position;
            normal.y = 0f;
            // Unity's normal points towards this body; check against the centres in case a contact says otherwise.
            if (normal.sqrMagnitude < 0.01f || Vector3.Dot(normal, centres) < 0f) normal = centres;
            if (normal.sqrMagnitude < 0.0001f) return false;
            normal.Normalize();
            return true;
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
