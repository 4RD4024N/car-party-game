using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Raycast wheel ported from Muavin Sim's VehicleWheel (wheel-speed tyre model only). Finds the ground with a
    /// ray down from its suspension anchor, pushes the hull up with a spring/damper, and - stepped finer than
    /// the physics by <see cref="SimCarPhysics"/> - turns at its own speed and pushes the hull through a
    /// Pacejka-shaped combined-slip tyre. All driving grip comes from the wheels touching the ground.
    /// The tyre maths is kept as tuned in Muavin: "simplifying" it brings back judder and creep.
    /// </summary>
    public class SimWheel
    {
        static readonly RaycastHit[] HitBuffer = new RaycastHit[8];

        const float BumpShare = 0.7f, ReboundShare = 1.35f; // of the damper, compressing / extending

        readonly Rigidbody body;
        readonly Vector3 localCenter; // rest centre of the wheel in the body's (unscaled) frame
        readonly LayerMask groundMask;

        public CarController.Wheel Source { get; }
        public bool IsSteerable { get; }
        public float Radius { get; }

        float suspensionTravel = 0.06f;
        float springStrength;
        float damperStrength;
        float springLength = -1f;

        public SimWheel(Rigidbody body, CarController.Wheel source, Vector3 localCenter, float radius, LayerMask groundMask)
        {
            this.body = body;
            Source = source;
            IsSteerable = source.steers;
            this.localCenter = localCenter;
            Radius = radius;
            this.groundMask = groundMask;
        }

        /// <summary>Wheel centre at rest, in the body's frame.</summary>
        public Vector3 LocalCenter => localCenter;
        /// <summary>Wheel centre at rest (static compression), in world space.</summary>
        public Vector3 RestCenter => body.position + body.rotation * localCenter;
        public float SuspensionTravel => suspensionTravel;
        /// <summary>Spring length now: 0 fully squeezed, 2 × travel hanging fully extended.</summary>
        public float SpringLength => springLength < 0f ? suspensionTravel : springLength;
        public bool IsGrounded { get; private set; }
        public float Compression { get; private set; }
        public Vector3 SuspensionAnchor { get; private set; }
        /// <summary>What the spring and damper pushed the hull with this step, at <see cref="SuspensionAnchor"/>.</summary>
        public Vector3 SuspensionForce { get; private set; }
        /// <summary>The ground under the tyre as it looks and sounds (null until it first touches one).</summary>
        public DriveSurface Surface { get; private set; }
        /// <summary>This step's drag from the ground (grass, sand) and where it pushes: for the step's own force sums.</summary>
        public Vector3 SurfaceDragForce { get; private set; }
        public Vector3 SurfaceDragPoint { get; private set; }

        /// <summary>
        /// Spring from a ride frequency (Hz) and damping ratio. Travel is derived so the car still rests exactly at
        /// the modelled ride height (static compression == travel).
        /// </summary>
        public void ConfigureSuspension(float supportedMass, float frequencyHz, float dampingRatio)
        {
            float omega = 2f * Mathf.PI * Mathf.Max(0.1f, frequencyHz);
            springStrength = supportedMass * omega * omega;
            damperStrength = 2f * dampingRatio * Mathf.Sqrt(springStrength * supportedMass);
            suspensionTravel = UnityEngine.Physics.gravity.magnitude / (omega * omega);
            if (springLength < 0f) springLength = suspensionTravel;
        }

        Vector3 contactPoint;
        Vector3 contactForward;
        Vector3 contactRight;

        /// <summary>Speed of the ground under this tyre along its rolling direction.</summary>
        public float ForwardSpeed { get; private set; }

        // The tyre's character (set per car from the profile every step).
        public float PeakSlipRatio { get; set; } = 0.1f;
        public float PeakSlipAngleDeg { get; set; } = 7f;
        public float LoadSensitivity { get; set; } = 0.13f;
        public float RelaxationLength { get; set; } = 0.35f;
        public float Load { get; private set; }
        float nominalLoad;
        float tireFrictionNow;
        float lateralSlip; // tan of the slip angle, relaxed toward the true one as it rolls

        /// <summary>
        /// Finds the ground and applies the suspension. The tyre's forces come later, from the substeps.
        /// </summary>
        public void UpdateContact(Vector3 hullForward, Vector3 hullUp, float steerAngle, float tireFriction, float massShare)
        {
            float steer = IsSteerable ? steerAngle : 0f;
            Compression = 0f;
            SuspensionForce = Vector3.zero;
            SurfaceDragForce = Vector3.zero;

            float maxSpring = suspensionTravel * 2f;
            Vector3 center = RestCenter;
            Vector3 anchor = center + hullUp * suspensionTravel;
            SuspensionAnchor = anchor;

            IsGrounded = FindGround(anchor, -hullUp, maxSpring + Radius, out RaycastHit hit);
            if (!IsGrounded)
            {
                lateralSlip = 0f;
                Load = 0f;
                springLength = maxSpring;
                ForwardSpeed = Vector3.Dot(body.GetPointVelocity(center), hullForward);
                return;
            }

            // The ground: its looks for the effects, its handling (never a mere colour guess) for the grip and drag.
            DriveSurfaces.Resolve(hit, out var looks, out var handling);
            Surface = looks;
            float strength = DriveSurfaceScene.PhysicsStrength;

            // Its small bumps (a kerb's stripes, rough gravel) lift the tyre as if the ground were that much higher.
            float bump = handling.BumpAt(hit.point) * strength;
            springLength = Mathf.Clamp(hit.distance - Radius - bump, 0f, maxSpring);
            float compression = maxSpring - springLength;
            Compression = compression;
            // Compression rate straight from the hull's velocity at the anchor - no spikes when a wheel lands
            // after being airborne, unlike differencing spring lengths frame to frame.
            float compressionSpeed = -Vector3.Dot(body.GetPointVelocity(anchor), hullUp);
            // Soft as it's pushed in, firm as it comes back out (the body doesn't bob on after it).
            float damping = damperStrength * (compressionSpeed > 0f ? BumpShare : ReboundShare);
            float suspensionForce = springStrength * compression + damping * compressionSpeed;
            suspensionForce = Mathf.Clamp(suspensionForce, 0f, massShare * UnityEngine.Physics.gravity.magnitude * 6f);
            body.AddForceAtPosition(hullUp * suspensionForce, anchor, ForceMode.Force);
            SuspensionForce = hullUp * suspensionForce;

            Vector3 wheelForward = Quaternion.AngleAxis(steer, hullUp) * hullForward;
            wheelForward = Vector3.ProjectOnPlane(wheelForward, hit.normal).normalized;
            Vector3 wheelRight = Vector3.Cross(hit.normal, wheelForward).normalized;

            ForwardSpeed = Vector3.Dot(body.GetPointVelocity(hit.point), wheelForward);
            Load = suspensionForce;
            nominalLoad = massShare * UnityEngine.Physics.gravity.magnitude;
            var surface = hit.collider.GetComponentInParent<TireSurface>();
            tireFrictionNow = tireFriction * (surface ? surface.Grip : 1f) * Mathf.Lerp(1f, handling.grip, strength);
            // Loose ground lets go gradually: the tyre peaks at a wider angle and slides on longer before it bites.
            PeakSlipAngleDeg *= Mathf.Lerp(1f, handling.slipAngleScale, strength);

            // Soft ground holds the car back (by the tyre's speed and how hard it's pressed), pushing at the height of
            // the centre of mass: a car half on the grass is pulled round toward it, but doesn't nose-dive.
            float drag = handling.rollingDrag * strength;
            if (drag > 0f && nominalLoad > 0f)
            {
                float pressed = Mathf.Clamp(suspensionForce / nominalLoad, 0f, 2f);
                Vector3 force = -wheelForward * (ForwardSpeed * drag * massShare * pressed);
                Vector3 point = hit.point + hullUp * Vector3.Dot(body.worldCenterOfMass - hit.point, hullUp);
                body.AddForceAtPosition(force, point, ForceMode.Force);
                SurfaceDragForce = force;
                SurfaceDragPoint = point;
            }

            contactPoint = hit.point;
            contactForward = wheelForward;
            contactRight = wheelRight;
        }

        // --- The wheel-speed tyre model ---
        // Each wheel turns at its own speed: the motor and the brake turn it, the road pulls its tread toward
        // the ground's speed. Forces come from slip ratio and slip angle together (a friction ellipse) through a
        // Magic-Formula-shaped curve; the peak is friction × load, friction easing off with load; sideways slip
        // builds over the relaxation length. Stepped inside the physics step (SimCarPhysics.SolveTires).
        float LongitudinalSigma => Mathf.Max(0.03f, RelaxationLength * LongitudinalRelaxationShare);
        const float CurveShape = 1.4f;    // Pacejka C: sliding keeps sin(C·π/2) ≈ 81% of the peak
        static readonly float CurveStiffness = Mathf.Tan(Mathf.PI / (2f * CurveShape)); // Pacejka B for a peak at 1

        /// <summary>The tread's speed (m/s, + forward) and its slip ratio against the ground (+ spinning, - locking).</summary>
        public float SurfaceSpeed { get; private set; }
        public float Slip { get; private set; }
        public float SlipAngle => Mathf.Atan(lateralSlip) * Mathf.Rad2Deg;
        bool surfaceKnown;

        /// <summary>Starts again rolling with the ground (a teleport, a new owner).</summary>
        public void ResetSpin()
        {
            surfaceKnown = false;
            SurfaceSpeed = Slip = Slide = CombinedSlip = SlipSpeed = LoadShare = 0f;
            IsGrounded = false;
            lateralSlip = 0f;
            longitudinalDeflection = 0f;
            springLength = suspensionTravel;
        }

        public float SurfaceSpeedOr(float ground) => surfaceKnown ? SurfaceSpeed : ground;

        static float Curve(float s) => Mathf.Sin(CurveShape * Mathf.Atan(CurveStiffness * s));

        float PeakForce()
        {
            float load = Mathf.Max(0f, Load);
            float over = nominalLoad > 1f ? load / nominalLoad - 1f : 0f;
            float friction = tireFrictionNow * Mathf.Clamp(1f - LoadSensitivity * over, 0.55f, 1.25f);
            return friction * load;
        }

        // Sideways the tyre is Pacejka's transient (relaxation-length) tyre; along it's the same, with the
        // wheel's own speed solved together with the tread's deflection each substep - the tyre is far stiffer
        // than the wheel is heavy. Near standstill both are damped springs: a parked car holds on a slope.
        const float LowSpeedDamping = 0.7f;
        const float LowSpeedFadeFrom = 1.5f, LowSpeedFadeTo = 5f;
        const float MaxDeflectionSlip = 1.5f;
        const float MaxDeflectionRatio = 3f;
        const float LongitudinalRelaxationShare = 0.5f;

        float longitudinalDeflection;
        bool stepGrounded, stepCut;
        float stepPeakX, stepPeakY, stepTanPeak, stepDampTime, stepDampTimeX, stepDrive, stepBrake, stepSpinMass;
        bool stepTractionControl, stepAntiLock;
        float tractionControlDriveShare;
        Vector3 stepLongitudinalPoint, stepLateralPoint;
        float stepGround, stepSide;
        public float LateralSlipSpeed => stepGrounded ? stepSide : 0f;

        /// <summary>
        /// Before the substeps. driveForce: what its differential hands it; brakeForce: its own brake; spinMass: its
        /// turning inertia as a mass at the tread (kg). pitch/rollTransfer: 1 = forces act at the ground.
        /// </summary>
        public void BeginTireStep(Vector3 hullUp, float driveForce, float brakeForce, float massShare, float spinMass,
            bool tractionControl, bool antiLock, float pitchTransfer, float rollTransfer, float rearLaunchSlip = 0f)
        {
            stepCut = false;
            stepGrounded = IsGrounded;
            stepSpinMass = Mathf.Max(10f, spinMass);
            stepDrive = driveForce;
            stepBrake = brakeForce;
            stepTractionControl = tractionControl;
            tractionControlDriveShare = Mathf.Lerp(.3f, .78f, rearLaunchSlip);
            stepAntiLock = antiLock;
            if (!surfaceKnown)
            {
                SurfaceSpeed = ForwardSpeed;
                longitudinalDeflection = 0f;
                surfaceKnown = true;
            }
            if (!stepGrounded)
            {
                lateralSlip = 0f;
                longitudinalDeflection = 0f;
                Slip = 0f;
                return;
            }
            float peak = PeakForce();
            stepPeakX = peak;
            stepPeakY = peak * (1f - .54f * rearLaunchSlip);
            stepTanPeak = Mathf.Tan(Mathf.Max(1f, PeakSlipAngleDeg) * Mathf.Deg2Rad);
            float cornering = Mathf.Max(1f, stepPeakY) * CurveShape * CurveStiffness / stepTanPeak;
            stepDampTime = 2f * LowSpeedDamping * Mathf.Sqrt(Mathf.Max(1f, massShare) / (cornering * Mathf.Max(0.05f, RelaxationLength)));
            float traction = Mathf.Max(1f, stepPeakX) * CurveShape * CurveStiffness / Mathf.Max(0.02f, PeakSlipRatio);
            stepDampTimeX = 2f * LowSpeedDamping * Mathf.Sqrt(Mathf.Max(1f, massShare) * LongitudinalSigma / traction);
            float heightToCenterOfMass = Vector3.Dot(body.worldCenterOfMass - contactPoint, hullUp);
            stepLongitudinalPoint = contactPoint + hullUp * heightToCenterOfMass * (1f - Mathf.Clamp01(pitchTransfer));
            stepLateralPoint = contactPoint + hullUp * heightToCenterOfMass * (1f - Mathf.Clamp01(rollTransfer));
        }

        /// <summary>
        /// One substep of h seconds with the hull moving at velocity and turning at angular: the tyre's force on the
        /// hull and its torque about the centre of mass.
        /// </summary>
        public void TireSubstep(Vector3 velocity, Vector3 angular, Vector3 centerOfMass, float h, out Vector3 force, out Vector3 torque)
        {
            force = Vector3.zero;
            torque = Vector3.zero;
            if (!stepGrounded)
            {
                // In the air: the motor spins it, the brake stops it.
                SurfaceSpeed += stepDrive / stepSpinMass * h;
                SurfaceSpeed = Mathf.MoveTowards(SurfaceSpeed, 0f, stepBrake / stepSpinMass * h);
                return;
            }

            Vector3 contactVelocity = velocity + Vector3.Cross(angular, contactPoint - centerOfMass);
            float ground = Vector3.Dot(contactVelocity, contactForward);
            float side = Vector3.Dot(contactVelocity, contactRight);
            stepGround = ground;
            stepSide = side;
            float rolling = Mathf.Abs(ground);

            // Sideways: the deflection, solved implicitly (stable at any speed), damped at a walk.
            float sigma = Mathf.Max(0.05f, RelaxationLength);
            lateralSlip = (lateralSlip + h * side / sigma) / (1f + h * rolling / sigma);
            lateralSlip = Mathf.Clamp(lateralSlip, -MaxDeflectionSlip, MaxDeflectionSlip);
            float fade = 1f - Mathf.InverseLerp(LowSpeedFadeFrom, LowSpeedFadeTo, rolling);
            float slipY = (lateralSlip + side * stepDampTime * fade) / stepTanPeak;

            // Along: the deflection after this substep is 'carried' + 'along' × the tread's speed (implicit), so the
            // slip ratio is a straight line in the tread's speed - and the wheel's speed is solved with it.
            float peakRatio = Mathf.Max(0.02f, PeakSlipRatio);
            float sigmaX = LongitudinalSigma;
            float letGo = 1f + h * rolling / sigmaX;
            float carried = (longitudinalDeflection - h * ground) / letGo;
            float along = h / letGo;
            float dampX = stepDampTimeX * fade;
            float tread = SurfaceSpeed;
            float RatioAt(float treadSpeed) => (carried + along * treadSpeed + dampX * (treadSpeed - ground)) / sigmaX;
            float ratio = RatioAt(tread);
            // Traction control: a driven wheel spinning past the peak gets less from the motor.
            float drive = stepDrive;
            if (stepTractionControl && ratio * drive > 0f && Mathf.Abs(ratio) > peakRatio * 1.5f)
            {
                drive *= tractionControlDriveShare;
                stepCut = true;
            }
            // Anti-lock: a braked wheel locking up has its brake let off for a moment.
            float brake = stepBrake;
            if (stepAntiLock && ratio * ground < 0f && Mathf.Abs(ratio) > peakRatio * 1.85f && rolling > 2f)
                brake *= 0.30f;
            bool brakingAtSpeed = stepBrake > 0.01f && rolling > 2.5f && (ratio * ground < 0f || Mathf.Abs(tread) < rolling * 0.85f);
            float activePeakX = brakingAtSpeed
                ? stepPeakX * Mathf.Lerp(0.9f, 0.75f, Mathf.InverseLerp(10f, 38f, rolling))
                : stepPeakX;
            float roadPull = LongitudinalForce(ratio / peakRatio, slipY, activePeakX);
            float combined = Mathf.Sqrt((ratio / peakRatio) * (ratio / peakRatio) + slipY * slipY);
            // How much harder the road pulls per m/s more of tread (none past the peak).
            float stiffness = combined <= 1f ? activePeakX * CurveShape * CurveStiffness / peakRatio * (along + dampX) / sigmaX : 0f;
            float inertia = stepSpinMass + h * stiffness;
            float next = tread + h * (drive - roadPull) / inertia;
            // The brake turns against the tread: it can stop it, not turn it back.
            float stopping = h * brake / inertia;
            next = Mathf.Abs(next) <= stopping ? 0f : next - Mathf.Sign(next) * stopping;
            SurfaceSpeed = next;
            longitudinalDeflection = Mathf.Clamp(carried + along * next, -MaxDeflectionRatio * sigmaX, MaxDeflectionRatio * sigmaX);
            Slip = Mathf.Clamp(RatioAt(next), -MaxDeflectionRatio, MaxDeflectionRatio);
            float slipX = Slip / peakRatio;

            // Both through the curve together (the friction ellipse): Curve(s)/s, its slope at 0.
            float total = Mathf.Sqrt(slipX * slipX + slipY * slipY);
            float share = total > 1e-5f ? Curve(total) / total : CurveShape * CurveStiffness;
            float latSlipX = brakingAtSpeed ? Mathf.Clamp(slipX, -1.6f, 1.6f) : slipX;
            float latTotal = Mathf.Sqrt(latSlipX * latSlipX + slipY * slipY);
            float latShare = latTotal > 1e-5f ? Curve(latTotal) / latTotal : CurveShape * CurveStiffness;
            Vector3 longitudinal = contactForward * (activePeakX * share * slipX);
            Vector3 lateral = contactRight * (-stepPeakY * latShare * slipY);
            force = longitudinal + lateral;
            torque = Vector3.Cross(stepLongitudinalPoint - centerOfMass, longitudinal) + Vector3.Cross(stepLateralPoint - centerOfMass, lateral);
        }

        /// <summary>After the substeps: slide amounts for sound and effects. Returns whether traction control cut the motor.</summary>
        public bool EndTireStep()
        {
            float along = Mathf.InverseLerp(PeakSlipRatio * 1.2f, PeakSlipRatio * 3.5f, Mathf.Abs(Slip))
                * Mathf.InverseLerp(0.8f, 4f, Mathf.Max(Mathf.Abs(SurfaceSpeed), Mathf.Abs(stepGround)));
            float across = Mathf.InverseLerp(PeakSlipAngleDeg * 0.75f, PeakSlipAngleDeg * 2f, Mathf.Abs(SlipAngle))
                * Mathf.InverseLerp(2f, 6f, Mathf.Abs(stepGround) + Mathf.Abs(stepSide));
            Slide = stepGrounded ? Mathf.Max(along, across) : 0f;
            if (stepGrounded)
            {
                float slipX = Slip / Mathf.Max(0.02f, PeakSlipRatio);
                float slipY = lateralSlip / Mathf.Max(0.02f, stepTanPeak);
                CombinedSlip = Mathf.Sqrt(slipX * slipX + slipY * slipY);
                float rub = SurfaceSpeed - stepGround;
                SlipSpeed = Mathf.Sqrt(rub * rub + stepSide * stepSide);
                LoadShare = nominalLoad > 1f ? Load / nominalLoad : 1f;
            }
            else
            {
                CombinedSlip = SlipSpeed = LoadShare = 0f;
            }
            return stepCut;
        }

        /// <summary>How far past its grip the tyre is working (slip ratio and angle together, 1 = the peak).</summary>
        public float CombinedSlip { get; private set; }
        /// <summary>How fast the contact patch rubs over the road (m/s).</summary>
        public float SlipSpeed { get; private set; }
        /// <summary>How hard it's pressed down against its share of the weight (1: its share).</summary>
        public float LoadShare { get; private set; }
        /// <summary>0 gripping, 1 sliding flat out (skid sound and marks).</summary>
        public float Slide { get; private set; }

        static float LongitudinalForce(float slipX, float slipY, float peak)
        {
            float total = Mathf.Sqrt(slipX * slipX + slipY * slipY);
            return total > 1e-4f ? peak * Curve(total) * slipX / total : 0f;
        }

        static bool IsCar(Rigidbody other) =>
            other && (other.TryGetComponent(out CarController _) || other.TryGetComponent(out Modes.TrafficCar _));

        bool FindGround(Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
        {
            int count = UnityEngine.Physics.RaycastNonAlloc(origin, direction, HitBuffer, distance, groundMask, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = HitBuffer[i].collider;
                if (hitCollider.attachedRigidbody == body || hitCollider.transform.IsChildOf(body.transform)) continue;
                // Another car is never ground: a wheel pressed against its door in a side hit would spring this car up
                // its flank (the bodies collide as they should; the wheels only stand on the road and what lies on it).
                if (IsCar(hitCollider.attachedRigidbody)) continue;
                if (HitBuffer[i].distance < bestDistance)
                {
                    bestDistance = HitBuffer[i].distance;
                    best = HitBuffer[i];
                    found = true;
                }
            }
            return found;
        }
    }
}
