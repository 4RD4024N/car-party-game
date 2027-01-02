using System;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Tuning for <see cref="SimCarPhysics"/>, ported from Muavin Sim and scaled to a party car. Forces are per kilo so mass changes keep the handling.</summary>
    [Serializable]
    public class SimCarProfile
    {
        // set on the runtime copy by CarController
        [NonSerialized] public DrivingVersion drivingVersion;
        [NonSerialized] public DriftV2Settings driftV2 = new();

        [Header("Body")]
        public float mass = 1200f;
        [Tooltip("Centre of mass above the wheel centres (m).")]
        public float centerOfMassAboveAxles = 0.18f;
        [Tooltip("Where the wheel centre sits at rest, below its anchor (m). Keeps the arcade car's ride height.")]
        public float wheelCenterBelowAnchor = 0.29f;
        [Tooltip("Size of the solid box the inertia is worked out from; zero takes the car's BoxCollider.")]
        public Vector3 inertiaBox = Vector3.zero;
        public float linearDamping = 0.002f;
        public float angularDamping = 0.4f;
        [Tooltip("How fast physics pushes overlapping bodies apart. Low: a hard crash doesn't launch the car.")]
        public float maxDepenetrationVelocity = 1f;

        [Header("Suspension")]
        [Tooltip("Ride frequency (Hz): higher is stiffer.")]
        public float suspensionFrequency = 2f;
        [Range(0.05f, 1f)] public float suspensionDamping = 0.7f;
        [Tooltip("Anti-roll bar stiffness, as a share of the springs'.")]
        public float antiRollStiffness = 0.4f;
        [Tooltip("1: drive/brake forces act at the ground (full dive and squat); 0: at the centre of mass.")]
        [Range(0f, 1f)] public float pitchTransfer = 0.45f;
        [Tooltip("1: cornering forces act at the ground (full lean); 0: at the centre of mass.")]
        [Range(0f, 1f)] public float rollTransfer = 1f;

        [Header("Tyres")]
        public float tireFriction = 1.3f;
        [Tooltip("Extra grip on the steered wheels (less understeer).")]
        public float steeredWheelGrip = 1.05f;
        [Tooltip("Grip of the engine-driven tyres along their roll while they pull (wide driven tyres): launch traction, not cornering.")]
        public float driveGrip = 1f;
        [Tooltip("The same for the driven rear tyres alone, over driveGrip; not in drift handling.")]
        public float rearDriveTraction = 1.1f;
        public float peakSlipRatio = 0.1f;
        public float peakSlipAngleDeg = 7f;
        public float loadSensitivity = 0.13f;
        public float relaxationLength = 0.35f;
        [Tooltip("Turning inertia of one wheel with its tyre and brake (kg·m²).")]
        public float wheelInertia = 1.2f;
        [Tooltip("Motor and driveline inertia added to each driven wheel while on the throttle (kg·m²).")]
        public float drivelineInertia = 4f;

        [Header("Motor (single ratio)")]
        [Tooltip("Peak power at the wheels (W).")]
        public float power = 160000f;
        [Tooltip("Most pull at the wheels, per kilo of car (N/kg) - the launch.")]
        public float maxDrivePerKg = 10.5f;
        [Tooltip("Pull holding the car back off the throttle, per kilo (N/kg).")]
        public float engineBrakePerKg = 1.35f;
        [Tooltip("Seconds for the throttle (and engine braking) to come in or out fully. Never 0: the body bobs.")]
        public float throttleRampTime = 0.05f;
        [Tooltip("Engine rotational inertia (kg m²). Stored revs are spent through the clutch on launch.")]
        public float engineInertia = .16f;
        [Tooltip("Power / this speed limits low-speed wheel torque (m/s). Gives the same motor less acceleration in a heavier car.")]
        public float launchPowerSpeed = 15f;
        [Tooltip("Maximum road speed at which gas + service brake can prepare a launch (m/s).")]
        public float launchPrepareSpeed = 2f;
        [Tooltip("Share of the drive sent to the front axle when both axles are driven.")]
        [Range(0f, 1f)] public float frontDriveShare = 0.4f;
        [Tooltip("Limited-slip differential lock (0 open).")]
        public float lsdLock = 0.35f;
        public float dragArea = 3.25f;
        public float rollingResistance = 0.012f;
        public float downforceArea = 0.3f;

        [Header("Brakes")]
        [Tooltip("Service brake, all wheels together, per kilo (N/kg).")]
        public float brakePerKg = 15f;
        [Tooltip("Handbrake on the rear wheels (no ABS: they lock and slide), per kilo (N/kg).")]
        public float handbrakePerKg = 8f;
        [Tooltip("Share of the brake holding a stopped car with no pedal. Light, so a parked car can still be shoved.")]
        [Range(0f, 1f)] public float holdBrakeShare = 0.35f;
        public bool antiLock = true;
        public bool tractionControl = true;
        /// <summary>Slip over the tyre's peak at which the traction control cuts in.</summary>
        public const float TightTractionSlip = 1.5f;

        // a model's character (CarTuning), set on its copy
        [NonSerialized] public float wheelspin = 1f, turnHelp = 1f, rearGrip = 1f;
        /// <summary>The drift setup's burnoutGear: short enough for a one-gear electric car to break its tyres loose on the brake.</summary>
        public const float DriftBurnoutGear = 16f;
        /// <summary>A burnout is done in no longer a gear than this (its top speed, m/s).</summary>
        [NonSerialized] public float burnoutGear = float.MaxValue;
        [NonSerialized] public RoadCharacter road = new();
        /// <summary>Shares of axle grip lost in a bend: the front's on the gas, the rear's off it (<see cref="RoadCharacter"/>).</summary>
        [NonSerialized] public float gasPush, liftSlide;
        /// <summary>Downforce area (m²) felt by the tyres alone (<see cref="RoadCharacter.aero"/>).</summary>
        [NonSerialized] public float speedGrip;
        [NonSerialized] public float turnInHelp = 1f; // share of the yaw help that turns the nose in; what stops a spin stays whole
        [NonSerialized] public float throttleSoftness; // s for the gas to come in fully, when longer than throttleRampTime
        /// <summary>How much of its grip a braking tyre loses (1: a tenth at a walk, a quarter at speed; 0: none).</summary>
        [NonSerialized] public float brakeFade = 1f;
        /// <summary>Slip over the tyre's peak at which the ABS lets go: nearer 1 leaves more grip to steer with on the brake.</summary>
        [NonSerialized] public float antiLockSlip = 1.85f;

        [Header("Steering")]
        [Tooltip("Lock left at the car's top speed, as a share of the full lock.")]
        [Range(0.05f, 1f)] public float highSpeedSteerShare = 0.48f;
        [Tooltip("At speed a held key turns the wheels as far as a bend at this lateral acceleration takes (m/s²).")]
        public float steerLateralAccel = 21f;
        [Tooltip("How eagerly the steering closes on the key, per second of what is left to turn. The rates below only cap it; the first answer is steerRateRise.")]
        public float steerResponse = 8f;
        [Tooltip("Turning in / back out, in full locks per second.")]
        public float steerInRate = 9f;
        public float steerOutRate = 10f;
        [Tooltip("How quickly the turning rate builds up (per s²).")]
        public float steerRateRise = 45f;
        [Tooltip("Road wheels' angular speed limit (°/s) and smoothing time (s).")]
        public float steerSpeed = 260f;
        public float steerLag = 0.035f;

        [Header("Arcade handling 2.0")]
        [Tooltip("Target body turn at low and high road speeds (radians per second).")]
        public float yawRateLowSpeed = 1.55f;
        public float yawRateHighSpeed = 1.05f;
        [Tooltip("How quickly the body follows the requested turn; 0 disables the helper.")]
        public float yawAssist = 5f;
        [Tooltip("Maximum angular acceleration from turn assistance (radians per second squared).")]
        public float yawAssistLimit = 6f;
        [Tooltip("Share of lateral cornering acceleration added to help the car follow its line.")]
        [Range(0f, 1f)] public float corneringAssist = 0.45f;
        [Tooltip("Share of the turning helps left when the front tyres carry nothing or have let go (1: the helps ignore the tyres).")]
        [Range(0f, 1f)] public float looseFrontAssist = 0.35f;
        [Tooltip("Extra rear grip at road speed (0: none); handbrake turns this off.")]
        [Range(0f, 1f)] public float highSpeedRearGrip = 0f;
        [Tooltip("Rear grip reduction while accelerating out of a slow turn.")]
        [Range(0f, 0.65f)] public float throttleOversteer = 0.1f;

        [Header("Controlled handbrake drift")]
        [Range(0.4f, 1f)] public float driftRearGrip = 0.7f;
        [Tooltip("Seconds to restore rear grip after the handbrake is released.")]
        public float driftRecoveryTime = 0.65f;
        [Tooltip("Maximum drift angle before yaw assistance starts straightening the car (degrees).")]
        public float driftAngleLimit = 40f;
        public float driftYawAssist = 1.8f;
        [Tooltip("The most turning acceleration the drift's yaw help may use (rad/s²): how firmly the steering holds the angle.")]
        public float driftYawLimit = 2.5f;
        [Tooltip("Lateral slide correction outside handbrake drifts, from 6 degrees of slip (1/s; 0: none).")]
        public float sidewaysStability = 0.3f;
        [Tooltip("The same correction, added for rear-driven cars only and not in drift handling (1/s).")]
        public float rearDriveStability = 1f;
        [Tooltip("And for front-driven cars: without it a small one held on full lock goes right round.")]
        public float frontDriveStability = 1f;
        [Tooltip("A slide (from the handbrake, or a corner taken hard) held under throttle keeps this much of the drift's " +
                 "loose rear, until the throttle comes off or the car straightens (0: the handbrake alone drifts).")]
        [Range(0f, 1f)] public float powerDriftHold;
        [Tooltip("Arcade help in a slide on the throttle (m/s²): a push along the way the car is going, against the speed a " +
                 "sideways tyre scrubs off, so a held drift keeps going (0: none).")]
        public float driftMomentum;
        [Tooltip("Arcade help in a slide (m/s²): the travel bent toward where the nose points, so a drift carries the car " +
                 "round the bend instead of sliding wide (0: none).")]
        public float driftCarve;

        [Header("Stability control (ESP)")]
        public bool stabilityControl;
        [Tooltip("1/s: how hard it pulls a sliding car straight.")]
        public float espYawGain = 0.8f;
        [Range(0f, 1f)] public float espThrottleShare = 0.5f;
        [Range(0f, 1f)] public float espBrakeShare = 0.08f;

        /// <summary>The drive as the road modes have it (not drifting): a small share at the other axle is none, and two-wheel drives get their slide correction.</summary>
        public void SettleForRoad(bool planted = true)
        {
            if (frontDriveShare < .35f) frontDriveShare = 0f;
            else if (frontDriveShare > .65f) frontDriveShare = 1f;
            if (frontDriveShare <= 0f) sidewaysStability += rearDriveStability;
            else if (frontDriveShare >= 1f) sidewaysStability += frontDriveStability;
            if (planted) Plant();
        }

        /// <summary>
        /// The road setup's last step, for every mode but drift and football: the grip sits in the tyres, not in a push that lasts only while the
        /// steering is held, so a bend holds off the key and opposite lock catches a slide; brakes to match, and tyres that give way
        /// later. Over the car's own profile, which keeps its character. About the same speed through a bend as without it.
        /// </summary>
        public void Plant()
        {
            tireFriction *= 1.5f;
            // off the line as before: the strong rear-driven cars spin their tyres still, and gain nothing on the others
            // (front tyres steer too: cut as far they would only spin in a bend)
            driveGrip *= frontDriveShare >= 1f ? 0.86f : 0.69f;
            corneringAssist *= 0.1f;
            steerLateralAccel *= 0.92f;
            peakSlipAngleDeg *= 1.33f;
            // weak brakes come half of the way up to the usual ones
            brakePerKg = Mathf.Lerp(Mathf.Max(brakePerKg, 15f), brakePerKg, 0.5f) * 1.45f;
            brakeFade = 0.25f;
            antiLockSlip = 1.2f;
            // a heavy car answers later, not late
            steerRateRise = Mathf.Max(steerRateRise, 38f);
            steerResponse = Mathf.Max(steerResponse, 6.8f);
            // that much grip at the ground would roll the car over and bury its nose
            rollTransfer *= 0.55f;
            pitchTransfer *= 0.7f;
            highSpeedRearGrip += 0.08f;
            sidewaysStability += 0.7f;
            // fronts that bite harder would throw the rear right round on the handbrake
            driftRearGrip = Mathf.Lerp(driftRearGrip, 1f, 0.35f);
            Characterize(road);
        }

        // what tells the cars apart, over what they share
        void Characterize(RoadCharacter c)
        {
            tireFriction *= c.grip;
            steeredWheelGrip *= c.front;
            rearGrip *= c.rear;
            steerLateralAccel *= c.turn;
            yawRateLowSpeed *= c.turn;
            yawRateHighSpeed *= c.turn;
            turnInHelp *= c.help;
            sidewaysStability *= c.hold;
            steerRateRise *= c.quick;
            steerResponse *= c.quick;
            peakSlipAngleDeg *= c.edge;
            rollTransfer = Mathf.Min(1f, rollTransfer * c.weight);
            pitchTransfer = Mathf.Min(1f, pitchTransfer * c.weight);
            brakePerKg *= c.brake;
            speedGrip = c.aero;
            gasPush = c.gasPush;
            liftSlide = c.liftSlide;
        }

        public SimCarProfile Clone() => (SimCarProfile)MemberwiseClone();
    }
}
