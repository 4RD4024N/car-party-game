using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Raycast wheel ported from Muavin Sim's VehicleWheel: spring/damper suspension plus a Pacejka-shaped combined-slip tyre, substepped by SimCarPhysics. Keep the tyre maths as tuned, simplifying brings back judder and creep</summary>
    public class SimWheel
    {
        static readonly RaycastHit[] HitBuffer = new RaycastHit[8];

        const float BumpShare = 0.7f, ReboundShare = 1.35f; // damper share compressing / extending

        readonly Rigidbody body;
        readonly Vector3 localCenter;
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

        public Vector3 LocalCenter => localCenter;
        public Vector3 RestCenter => body.position + body.rotation * localCenter;
        public float SuspensionTravel => suspensionTravel;
        // 0 fully squeezed, 2 x travel fully extended
        public float SpringLength => springLength < 0f ? suspensionTravel : springLength;
        public bool IsGrounded { get; private set; }
        public float Compression { get; private set; }
        public Vector3 SuspensionAnchor { get; private set; }
        public Vector3 SuspensionForce { get; private set; }
        public DriveSurface Surface { get; private set; }
        public Vector3 SurfaceDragForce { get; private set; }
        public Vector3 SurfaceDragPoint { get; private set; }

        // travel is derived so the car rests exactly at the modelled ride height (static compression == travel)
        public void ConfigureSuspension(float supportedMass, float frequencyHz, float dampingRatio)
        {
            float omega = 2f * Mathf.PI * Mathf.Max(0.1f, frequencyHz);
            springStrength = supportedMass * omega * omega;
            damperStrength = 2f * dampingRatio * Mathf.Sqrt(springStrength * supportedMass);
            suspensionTravel = UnityEngine.Physics.gravity.magnitude / (omega * omega);
            if (springLength < 0f) springLength = suspensionTravel;
        }

        /// <summary>Normal of the ground under this wheel, from its last contact.</summary>
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        /// <summary>The road under the whole car: the wheels' normals together, a step old. Zero: none, the wheel's own counts.</summary>
        public Vector3 RoadNormal { get; set; }

        /// <summary>How many times its own weight the road presses the car with (a stunt loop), all of it carried at the usual ride height. 1 on every other road.</summary>
        public float Press { get; set; } = 1f;
        // the spring stiffens with it only so far (a soft one more times than a hard one), the rest is a steady push: at 50 steps a second
        // a stiffer one shakes the car from side to side, and a softer one lets it lean onto its bump stops
        const float StiffestRate = 730f; // (rad/s)²
        const float LeastStiffening = 3f;

        // m/s a slope under this wheel alone (a kerb's edge) may add to its damper's speed; the road's own slope counts in full
        const float KerbDamperSpeed = 0.5f;

        // how fast the spring shortens, from the hull's velocity against the road: no spike on landing, unlike differencing spring lengths.
        // never along the hull's own up: at speed half a degree of dive or squat then reads as travel, and the dampers suck the car down or throw it up
        float CompressionSpeed(Vector3 anchor, Vector3 hullUp, Vector3 normal)
        {
            Vector3 velocity = body.GetPointVelocity(anchor);
            float own = Rate(velocity, hullUp, normal);
            if (RoadNormal == Vector3.zero) return own;
            float road = Rate(velocity, hullUp, RoadNormal);
            return road + Mathf.Clamp(own - road, -KerbDamperSpeed, KerbDamperSpeed);
        }

        static float Rate(Vector3 velocity, Vector3 hullUp, Vector3 normal) =>
            -Vector3.Dot(velocity, normal) / Mathf.Max(0.3f, Vector3.Dot(hullUp, normal));

        Vector3 contactPoint;
        Vector3 contactForward;
        Vector3 contactRight;

        public float ForwardSpeed { get; private set; }

        // set per car from the profile every step
        public float PeakSlipRatio { get; set; } = 0.1f;
        public float PeakSlipAngleDeg { get; set; } = 7f;
        public float LoadSensitivity { get; set; } = 0.13f;
        public float RelaxationLength { get; set; } = 0.35f;
        public float BrakeFade { get; set; } = 1f;
        public float AntiLockSlip { get; set; } = 1.85f;
        public float DriveGrip { get; set; } = 1f;
        // slip over the peak at which traction control cuts the drive
        public float TractionSlip { get; set; } = 1.5f;
        public float Load { get; private set; }
        float nominalLoad;
        float tireFrictionNow;
        float lateralSlip; // tan of slip angle, relaxed toward the true one

        public void UpdateContact(Vector3 hullForward, Vector3 hullUp, float steerAngle, float tireFriction, float massShare)
        {
            float steer = IsSteerable ? steerAngle : 0f;
            Compression = 0f;
            Scraping = false;
            SuspensionForce = Vector3.zero;
            SurfaceDragForce = Vector3.zero;

            float maxSpring = suspensionTravel * 2f;
            Vector3 center = RestCenter;
            Vector3 anchor = center + hullUp * suspensionTravel;
            SuspensionAnchor = anchor;
            if (Source.lost)
            {
                Scrape(anchor, hullUp, hullForward, massShare);
                return;
            }

            IsGrounded = FindGround(anchor, -hullUp, maxSpring + Radius, out RaycastHit hit);
            if (!IsGrounded)
            {
                lateralSlip = 0f;
                Load = 0f;
                springLength = maxSpring;
                ForwardSpeed = Vector3.Dot(body.GetPointVelocity(center), hullForward);
                return;
            }

            // looks drive effects, handling (never a colour guess) drives grip and drag
            DriveSurfaces.Resolve(hit, out var looks, out var handling);
            Surface = looks;
            float strength = DriveSurfaceScene.PhysicsStrength;

            // small bumps (kerb stripes, gravel) lift the tyre as if the ground were higher
            float bump = handling.BumpAt(hit.point) * strength;
            springLength = Mathf.Clamp(hit.distance - Radius - bump, 0f, maxSpring);
            float compression = maxSpring - springLength;
            Compression = compression;
            float compressionSpeed = CompressionSpeed(anchor, hullUp, hit.normal);
            GroundNormal = hit.normal;
            float stiffer = Press <= 1f ? 1f : Mathf.Min(Press, Mathf.Max(LeastStiffening, StiffestRate * suspensionTravel / UnityEngine.Physics.gravity.magnitude));
            // soft compressing, firm rebounding so the body doesn't bob on
            float damping = damperStrength * (compressionSpeed > 0f ? BumpShare : ReboundShare) * Mathf.Sqrt(stiffer);
            float suspensionForce = springStrength * (stiffer * compression + (Press - stiffer) * suspensionTravel) + damping * compressionSpeed;
            suspensionForce = Mathf.Clamp(suspensionForce, 0f, massShare * UnityEngine.Physics.gravity.magnitude * 4.8f * Press);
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
            // loose ground: wider peak angle, longer slide before it bites
            PeakSlipAngleDeg *= Mathf.Lerp(1f, handling.slipAngleScale, strength);

            // soft ground drag acts at centre-of-mass height: half on grass pulls the car round without nose-diving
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

        // wheel-speed tyre model: motor and brake turn the wheel, the road pulls the tread toward ground speed.
        // slip ratio and angle go through one Magic-Formula curve (friction ellipse); peak = friction x load,
        // sideways slip builds over the relaxation length
        float LongitudinalSigma => Mathf.Max(0.03f, RelaxationLength * LongitudinalRelaxationShare);
        const float CurveShape = 1.4f;    // Pacejka C: sliding keeps sin(C·π/2) ≈ 81% of the peak
        static readonly float CurveStiffness = Mathf.Tan(Mathf.PI / (2f * CurveShape)); // Pacejka B for a peak at 1

        // slip ratio: positive spinning, negative locking
        public float SurfaceSpeed { get; private set; }
        public float Slip { get; private set; }
        const float HubShare = 0.4f;      // of the radius: what is left to stand on once the wheel is gone
        const float ScrapeGrip = 0.75f;   // friction of the hub on the road
        const float ScrapeStiffness = 6f; // 1/s: how fast the drag takes up a slide, per kg the corner carries

        /// <summary>True while a lost wheel's hub is down on the road.</summary>
        public bool Scraping { get; private set; }

        // a torn-off wheel: the corner stands on its hub, low, and drags on the road instead of rolling; no tyre forces
        void Scrape(Vector3 anchor, Vector3 hullUp, Vector3 hullForward, float massShare)
        {
            IsGrounded = false;
            Scraping = false;
            lateralSlip = 0f;
            Load = 0f;
            float maxSpring = suspensionTravel * 2f;
            springLength = maxSpring;
            ForwardSpeed = Vector3.Dot(body.GetPointVelocity(anchor), hullForward);
            float hub = Radius * HubShare;
            if (!FindGround(anchor, -hullUp, maxSpring + hub, out RaycastHit hit)) return;
            springLength = Mathf.Clamp(hit.distance - hub, 0f, maxSpring);
            float compression = maxSpring - springLength;
            Compression = compression;
            float compressionSpeed = CompressionSpeed(anchor, hullUp, hit.normal);
            float damping = damperStrength * (compressionSpeed > 0f ? BumpShare : ReboundShare);
            float support = Mathf.Clamp(springStrength * compression + damping * compressionSpeed, 0f, massShare * UnityEngine.Physics.gravity.magnitude * 4.8f);
            body.AddForceAtPosition(hullUp * support, anchor, ForceMode.Force);
            SuspensionForce = hullUp * support;

            Vector3 slide = Vector3.ProjectOnPlane(body.GetPointVelocity(hit.point), hit.normal);
            Vector3 drag = -slide * (massShare * ScrapeStiffness);
            float most = support * ScrapeGrip;
            if (drag.sqrMagnitude > most * most) drag = drag.normalized * most;
            body.AddForceAtPosition(drag, hit.point, ForceMode.Force);
            Scraping = true;
        }

        public float SlipAngle => Mathf.Atan(lateralSlip) * Mathf.Rad2Deg;
        bool surfaceKnown;

        public void ResetSpin()
        {
            surfaceKnown = false;
            RoadNormal = Vector3.zero;
            Press = 1f;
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

        // transient (relaxation-length) tyre both ways; along it the wheel speed is solved together with the tread
        // deflection each substep (tyre far stiffer than the wheel is heavy); near standstill both are damped springs so a parked car holds a slope
        const float LowSpeedDamping = 0.7f;
        const float LowSpeedFadeFrom = 1.5f, LowSpeedFadeTo = 5f;
        const float MaxDeflectionSlip = 1.5f;
        const float MaxDeflectionRatio = 3f;
        const float LongitudinalRelaxationShare = 0.5f;

        float longitudinalDeflection;
        bool stepGrounded, stepCut;
        float stepPeakX, stepPeakY, stepTanPeak, stepDampTime, stepDampTimeX, stepDrive, stepBrake, stepSpinMass;
        bool stepTractionControl, stepAntiLock;
        float tractionControlDriveShare, tractionControlCeiling;
        Vector3 stepLongitudinalPoint, stepLateralPoint;
        float stepGround, stepSide;
        public float LateralSlipSpeed => stepGrounded ? stepSide : 0f;

        // spinMass: turning inertia as a mass at the tread (kg); pitch/rollTransfer 1 = forces act at the ground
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
            stepPeakX = driveForce > 0f ? peak * DriveGrip : peak;
            // the cut always gets under what the tyre can carry, so the wheel comes back however far the motor (or boost) is over it;
            // a prepared launch's slipping rear keeps its wheelspin
            tractionControlCeiling = rearLaunchSlip > 0f ? float.MaxValue : stepPeakX * 0.8f;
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

        public void TireSubstep(Vector3 velocity, Vector3 angular, Vector3 centerOfMass, float h, out Vector3 force, out Vector3 torque)
        {
            force = Vector3.zero;
            torque = Vector3.zero;
            if (!stepGrounded)
            {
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

            // sideways deflection solved implicitly (stable at any speed), damped at a walk
            float sigma = Mathf.Max(0.05f, RelaxationLength);
            lateralSlip = (lateralSlip + h * side / sigma) / (1f + h * rolling / sigma);
            lateralSlip = Mathf.Clamp(lateralSlip, -MaxDeflectionSlip, MaxDeflectionSlip);
            float fade = 1f - Mathf.InverseLerp(LowSpeedFadeFrom, LowSpeedFadeTo, rolling);
            float slipY = (lateralSlip + side * stepDampTime * fade) / stepTanPeak;

            // along: implicit deflection makes slip ratio linear in tread speed, solved with the wheel speed
            float peakRatio = Mathf.Max(0.02f, PeakSlipRatio);
            float sigmaX = LongitudinalSigma;
            float letGo = 1f + h * rolling / sigmaX;
            float carried = (longitudinalDeflection - h * ground) / letGo;
            float along = h / letGo;
            float dampX = stepDampTimeX * fade;
            float tread = SurfaceSpeed;
            float RatioAt(float treadSpeed) => (carried + along * treadSpeed + dampX * (treadSpeed - ground)) / sigmaX;
            float ratio = RatioAt(tread);
            float drive = stepDrive;
            if (stepTractionControl && ratio * drive > 0f && Mathf.Abs(ratio) > peakRatio * TractionSlip)
            {
                drive = Mathf.Sign(drive) * Mathf.Min(Mathf.Abs(drive) * tractionControlDriveShare, tractionControlCeiling);
                stepCut = true;
            }
            float brake = stepBrake;
            if (stepAntiLock && ratio * ground < 0f && Mathf.Abs(ratio) > peakRatio * AntiLockSlip && rolling > 2f)
                brake *= 0.30f;
            bool brakingAtSpeed = stepBrake > 0.01f && rolling > 2.5f && (ratio * ground < 0f || Mathf.Abs(tread) < rolling * 0.85f);
            float activePeakX = brakingAtSpeed
                ? stepPeakX * (1f - BrakeFade * Mathf.Lerp(0.1f, 0.25f, Mathf.InverseLerp(10f, 38f, rolling)))
                : stepPeakX;
            float roadPull = LongitudinalForce(ratio / peakRatio, slipY, activePeakX);
            float combined = Mathf.Sqrt((ratio / peakRatio) * (ratio / peakRatio) + slipY * slipY);
            // road pull per extra m/s of tread, none past the peak
            float stiffness = combined <= 1f ? activePeakX * CurveShape * CurveStiffness / peakRatio * (along + dampX) / sigmaX : 0f;
            float inertia = stepSpinMass + h * stiffness;
            float next = tread + h * (drive - roadPull) / inertia;
            // brake can stop the tread, not reverse it
            float stopping = h * brake / inertia;
            next = Mathf.Abs(next) <= stopping ? 0f : next - Mathf.Sign(next) * stopping;
            SurfaceSpeed = next;
            longitudinalDeflection = Mathf.Clamp(carried + along * next, -MaxDeflectionRatio * sigmaX, MaxDeflectionRatio * sigmaX);
            Slip = Mathf.Clamp(RatioAt(next), -MaxDeflectionRatio, MaxDeflectionRatio);
            float slipX = Slip / peakRatio;

            // friction ellipse: Curve(s)/s, slope at 0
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

        // returns whether traction control cut the motor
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

        // 1 = the peak
        public float CombinedSlip { get; private set; }
        public float SlipSpeed { get; private set; }
        public float LoadShare { get; private set; }
        // 0 gripping, 1 sliding flat out
        public float Slide { get; private set; }

        /// <summary>Load now against its share of the car's weight, straight from this step's suspension.</summary>
        public float CarriedShare => nominalLoad > 1f ? Load / nominalLoad : 0f;

        /// <summary>1 while it grips sideways, down to 0 as it slides well past its peak.</summary>
        public float Bite
        {
            get
            {
                float slip = Mathf.Abs(SlipAngle) / Mathf.Max(1f, PeakSlipAngleDeg);
                return 1f - Mathf.InverseLerp(1.2f, 2.5f, slip);
            }
        }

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
                // another car is never ground: a wheel against its door in a side hit would spring this car up its flank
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
