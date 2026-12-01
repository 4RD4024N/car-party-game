using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The simulation-grade driving model ported from Muavin Sim's Vehicle physics step: raycast suspension with
    /// anti-roll bars, a single-ratio motor with an eased throttle, limited-slip differentials, ABS/ASR, and
    /// <see cref="SimWheel"/> tyres solved in substeps of the physics step. <see cref="CarController"/> keeps the
    /// party-game side (input, boost, bumps, auto-flip, networking) and calls <see cref="Step"/> where the car is
    /// simulated. The car's front is local +Z, its right local +X.
    /// </summary>
    public class SimCarPhysics
    {
        // About 1 ms per tyre substep whatever the physics rate (20 at the project's 50 Hz).
        const float TireSubstepTime = 0.001f;
        // Muavin's LSD was tuned at 100 Hz; its lock is per that step, so it stays the same at any rate.
        const float LsdReferenceStep = 0.01f;

        static PhysicsMaterial frictionless;

        readonly Transform transform;
        readonly Rigidbody body;
        SimCarProfile profile;
        readonly SimWheel[] wheels;
        readonly List<SimWheel[]> drivenAxles = new();
        readonly List<SimWheel[]> allAxles = new();
        readonly HashSet<SimWheel> drivenSet = new();
        readonly float[] driveShare;
        readonly SimEngine engine = new();
        float wheelbase = 2.4f;

        float steerSmoothed, steerTurnRate, steerVelocity;
        float easedThrottle, driftBlend;
        readonly DriftHandlingV2 driftV2 = new();
        bool UseV2 => profile.drivingVersion == DrivingVersion.V2;
        bool held = true;
        Vector3 stepForce, stepTorque, stepTurn;

        public IReadOnlyList<SimWheel> Wheels => wheels;
        public SimCarProfile Profile => profile;
        public float SteerAngle { get; private set; }
        public int GroundedCount { get; private set; }
        /// <summary>Signed throttle after easing (-1 reverse .. 1).</summary>
        public float EasedThrottle => easedThrottle;
        public float DriftBlend => driftBlend;
        public bool TractionControlActive { get; private set; }
        public bool StabilityControlActive { get; private set; }
        public SimEngine Engine => engine;
        public float ReleasedForce { get; private set; }
        // Independent of flywheel torque: a slipping rear tyre regains its lateral bite progressively.
        const float RearLaunchRecoverySeconds = 1.9f;
        public float RearLaunchSlip { get; private set; }
        public float LaunchBlend { get; private set; }
        public bool PreparingLaunch { get; private set; }
        public bool IsDriven(CarController.Wheel wheel) => wheel.driven &&
            (wheel.steers ? profile.frontDriveShare > 0f : profile.frontDriveShare < 1f);

        public SimCarPhysics(Transform transform, Rigidbody body, IReadOnlyList<CarController.Wheel> sourceWheels,
            float wheelRadius, LayerMask groundMask, SimCarProfile profile)
        {
            this.transform = transform;
            this.body = body;
            this.profile = profile;

            wheels = new SimWheel[sourceWheels.Count];
            driveShare = new float[wheels.Length];
            Quaternion toLocal = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < wheels.Length; i++)
            {
                var source = sourceWheels[i];
                Vector3 local = toLocal * (source.anchor.position - transform.position) - Vector3.up * profile.wheelCenterBelowAnchor;
                wheels[i] = new SimWheel(body, source, local, wheelRadius, groundMask);
            }
        }

        /// <summary>
        /// Body setup. Call before the car gathers its colliders: this adds a bump stop per wheel.
        /// </summary>
        public void Setup()
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // Pitch and roll free: the springs and bars hold the body level. Locking them makes it judder.
            body.constraints = RigidbodyConstraints.None;

            AddBumpStops();
            MakeCollidersFrictionless();
            BuildAxles();
            MeasureWheelbase();
            ApplyProfile();
        }

        /// <summary>Switches to another profile (a different car model): mass, balance and springs are set up again.</summary>
        public void Configure(SimCarProfile newProfile)
        {
            if (profile.drivingVersion != newProfile.drivingVersion) Reset();
            profile = newProfile;
            ApplyProfile();
        }

        void ApplyProfile()
        {
            body.mass = profile.mass;
            body.linearDamping = profile.linearDamping;
            body.angularDamping = profile.angularDamping;
            // A crash that pushes bodies into each other doesn't launch them apart.
            body.maxDepenetrationVelocity = profile.maxDepenetrationVelocity;
            PlaceCenterOfMass();
            SetSolidHullInertia();

            float massShare = body.mass / Mathf.Max(1, wheels.Length);
            foreach (var wheel in wheels) wheel.ConfigureSuspension(massShare, profile.suspensionFrequency, profile.suspensionDamping);
        }

        /// <summary>Forget wheel spin, steering and throttle state (teleport, ownership change).</summary>
        public void Reset()
        {
            steerSmoothed = steerTurnRate = steerVelocity = 0f;
            SteerAngle = 0f;
            driftV2.Reset();
            GroundedCount = 0;
            driftBlend = 0f;
            CancelLaunch();
            held = true;
            foreach (var wheel in wheels) wheel.ResetSpin();
        }

        public void CancelLaunch()
        {
            engine.Reset();
            ReleasedForce = LaunchBlend = RearLaunchSlip = 0f;
            easedThrottle = 0f;
            PreparingLaunch = false;
        }

        /// <summary>
        /// One physics step. throttle: W/S (-1..1; S brakes while rolling forward, then reverses);
        /// driveFactor: share of the motor's drive getting through (the gearbox dips it during a shift);
        /// boostDrive: extra pull at the driven wheels (N), already eased - through the tyres, so grip and ASR limit it.
        /// </summary>
        public void Step(float throttle, float steerInput, bool handbrake,
            float topSpeed, float topReverseSpeed, float dt, float driveFactor = 1f, float boostDrive = 0f,
            Vector3 stuntAcceleration = default, bool onStuntSurface = false, bool serviceBrake = false,
            float gearTopSpeed = 20f, bool allowPreparedLaunch = true)
        {
            stepForce = stuntAcceleration * body.mass;
            stepTorque = stepTurn = Vector3.zero;
            Vector3 hullUp = body.rotation * Vector3.up;
            Vector3 hullForward = body.rotation * Vector3.forward;
            float forwardSpeed = Vector3.Dot(body.linearVelocity, hullForward);
            bool wasPreparing = PreparingLaunch;
            PreparingLaunch = allowPreparedLaunch && !handbrake && serviceBrake && throttle > .05f && Mathf.Abs(forwardSpeed) < profile.launchPrepareSpeed
                && GroundedCount >= 2;
            LaunchBlend = PreparingLaunch ? 1f : !allowPreparedLaunch || throttle <= .05f || handbrake || serviceBrake || GroundedCount < 2
                ? 0f : Mathf.MoveTowards(LaunchBlend, 0f, dt / .65f);
            if (!allowPreparedLaunch || serviceBrake || handbrake || throttle <= .05f || GroundedCount < 2)
                RearLaunchSlip = 0f;
            else if (wasPreparing)
            {
                foreach (var wheel in wheels)
                    if (wheel.IsGrounded && !wheel.IsSteerable && IsDriven(wheel.Source))
                        RearLaunchSlip = Mathf.Max(RearLaunchSlip, Mathf.InverseLerp(.5f, 4f, wheel.SurfaceSpeed - wheel.ForwardSpeed));
            }
            else RearLaunchSlip = Mathf.MoveTowards(RearLaunchSlip, 0f, dt / RearLaunchRecoverySeconds);

            if (UseV2)
            {
                bool supported = GroundedCount >= 2 && (onStuntSurface || Vector3.Dot(hullUp, Vector3.up) > 0.6f);
                SteerAngle = driftV2.Step(profile.driftV2, Quaternion.Inverse(body.rotation) * body.linearVelocity,
                    steerInput, handbrake, supported, dt);
                driftBlend = Mathf.Clamp01((Mathf.Abs(driftV2.SlipAngle) - 5f) / 20f);
            }
            else
            {
                UpdateSteering(steerInput, forwardSpeed, topSpeed, dt);
                bool initiateDrift = handbrake && Mathf.Abs(forwardSpeed) > 5f && Mathf.Abs(steerInput) > 0.15f;
                bool powerHold = !initiateDrift && PowerSlideHeld(throttle, forwardSpeed, hullUp, hullForward);
                float driftTarget = initiateDrift ? 1f : powerHold ? profile.powerDriftHold : 0f;
                float driftTime = initiateDrift ? 0.12f : powerHold ? 0.2f : Mathf.Max(0.1f, profile.driftRecoveryTime);
                driftBlend = Mathf.MoveTowards(driftBlend, driftTarget, dt / driftTime);
            }

            // --- Pedals: gas against the way it's rolling brakes. With no pedal, once it's slowed to a crawl a
            // light hold brake keeps it standing (on a slope too) until a pedal is touched again. ---
            float brakeForce = profile.brakePerKg * body.mass;
            float brake = 0f;
            float accelerator = 0f;
            if (throttle > 0.05f)
            {
                if (forwardSpeed < -0.5f) brake = brakeForce * throttle;
                else accelerator = throttle;
            }
            else if (throttle < -0.05f)
            {
                if (forwardSpeed > 0.5f) brake = brakeForce * -throttle;
                else accelerator = throttle;
            }
            bool pedal = Mathf.Abs(throttle) > 0.05f;
            if (pedal || boostDrive > 0f) held = false; // boosting from a standstill lets the hold go too
            else if (Mathf.Abs(forwardSpeed) < 0.5f) held = true;
            if (held) brake = Mathf.Max(brake, brakeForce * profile.holdBrakeShare);
            if (serviceBrake)
            {
                brake = brakeForce;
                accelerator = PreparingLaunch ? Mathf.Max(0f, throttle) : 0f;
            }
            // No forward speed limit for now: power against aero drag sets the top speed. Reverse keeps a soft
            // limiter over the last 2 m/s: never cut in one step.
            if (accelerator < 0f)
                accelerator *= Mathf.Clamp01((topReverseSpeed + forwardSpeed) / 2f);

            // --- Motor: one ratio, power limited, eased in and out (snapping torque on or off bobs the body). ---
            easedThrottle = Mathf.MoveTowards(easedThrottle, accelerator, dt / Mathf.Max(0.01f, profile.throttleRampTime));
            float tread = DrivenTreadSpeed(forwardSpeed);
            float maxDrive = profile.maxDrivePerKg * body.mass;
            // Normal driving (including both drift presets) keeps its original arcade motor, with top-end breathing at road speed.
            float highSpeedPower = profile.power * (1f + 0.18f * Mathf.InverseLerp(14f, 28f, Mathf.Abs(tread)));
            float drive = Mathf.Min(maxDrive, highSpeedPower / Mathf.Max(Mathf.Abs(tread), 1f)) * easedThrottle * driveFactor;
            if (serviceBrake) drive = 0f;
            ReleasedForce = 0f;
            if (LaunchBlend > 0f)
            {
                float launchForce = Mathf.Min(maxDrive, profile.power / Mathf.Max(1f, profile.launchPowerSpeed));
                if (PreparingLaunch)
                    drive = engine.Prepare(easedThrottle, tread, gearTopSpeed, launchForce, profile.power,
                        profile.engineInertia, driveFactor, dt);
                else
                {
                    // The launch clutch still limits pull on a heavy car. Hand back to its
                    // usual arcade force continuously as the clutch finishes engaging.
                    float coupledDrive = Mathf.Min(launchForce, profile.power / Mathf.Max(Mathf.Abs(tread), 1f))
                        * easedThrottle * driveFactor;
                    drive = Mathf.Lerp(drive, coupledDrive, LaunchBlend);
                    ReleasedForce = engine.Release(easedThrottle, tread, gearTopSpeed, launchForce, profile.engineInertia,
                        driveFactor * LaunchBlend, dt);
                    drive += ReleasedForce;
                }
            }
            else engine.Reset();
            if (!serviceBrake) drive += boostDrive;
            // Off the throttle the motor holds it back, coming in as the throttle goes out (not with the clutch out).
            float brakeCut = 1f - Mathf.Clamp01(brake / Mathf.Max(1f, brakeForce));
            drive -= Mathf.Sign(forwardSpeed) * profile.engineBrakePerKg * body.mass
                     * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2f) * (1f - Mathf.Abs(easedThrottle)) * brakeCut * driveFactor;

            if (PreparingLaunch && wheels.Length > 0)
            {
                // Driveline reaction loads the suspension while the brakes oppose the motor.
                // Use delivered torque, so a disconnected clutch cannot rock the chassis.
                Vector3 reaction = Vector3.Cross(hullUp, hullForward) *
                    (drive * wheels[0].Radius * profile.pitchTransfer * (profile.frontDriveShare - .5f));
                body.AddTorque(reaction, ForceMode.Force);
                stepTorque += reaction;
            }

            ApplyDriveResistance(hullUp);

            // --- Suspension: every wheel finds the ground and pushes the hull up. ---
            float massShare = body.mass / Mathf.Max(1, wheels.Length);
            int grounded = 0;
            foreach (var wheel in wheels)
            {
                wheel.PeakSlipRatio = profile.peakSlipRatio;
                wheel.PeakSlipAngleDeg = profile.peakSlipAngleDeg;
                wheel.LoadSensitivity = profile.loadSensitivity;
                wheel.RelaxationLength = profile.relaxationLength;
                float friction = wheel.IsSteerable ? profile.tireFriction * profile.steeredWheelGrip
                    : profile.tireFriction * RearGripRatio(forwardSpeed, handbrake);
                // At high revs the brake-loaded drive axle breaks away more readily.
                // Leave the axle holding the car at its full static grip.
                if (PreparingLaunch && !IsHoldingAxle(wheel) && IsDriven(wheel.Source))
                    friction *= Mathf.Lerp(1f, .79f, Mathf.InverseLerp(.72f, .92f, engine.Rpm));
                wheel.UpdateContact(hullForward, hullUp, SteerAngle, friction, massShare);
                AddedForce(wheel.SuspensionForce, wheel.SuspensionAnchor);
                if (wheel.SurfaceDragForce != Vector3.zero) AddedForce(wheel.SurfaceDragForce, wheel.SurfaceDragPoint);
                if (wheel.IsGrounded) grounded++;
            }
            GroundedCount = grounded;

            ApplyAntiRollBars(massShare, hullUp);
            SplitDrive(drive, forwardSpeed, massShare);
            brake = Mathf.Max(brake, Stability(hullUp, hullForward, forwardSpeed, handbrake, grounded, brakeForce));

            // --- Tyres: the handbrake locks the rear wheels past the ABS, so they slide. ---
            int rearCount = 0;
            foreach (var wheel in wheels) if (!wheel.IsSteerable) rearCount++;
            float handbrakeForce = profile.handbrakePerKg * body.mass / Mathf.Max(1, rearCount);
            for (int i = 0; i < wheels.Length; i++)
            {
                var wheel = wheels[i];
                bool locked = (UseV2 ? driftV2.Handbrake > 0.01f : handbrake) && !wheel.IsSteerable;
                float wheelBrake = brake / wheels.Length + (locked ? handbrakeForce * (UseV2 ? driftV2.Handbrake : 1f) : 0f);
                bool driven = drivenSet.Contains(wheel) && (LaunchBlend == 0f || IsDriven(wheel.Source));
                if (PreparingLaunch)
                {
                    // Keep the opposite axle braked; AWD holds its front axle while the rear can slip.
                    // This is brake torque at the tyres, not a frozen body or a counteracting launch impulse.
                    // Regulate current creep only. Integrating unsigned speed used to
                    // leave brake pressure latched on the spinning axle after stopping.
                    float correction = Mathf.InverseLerp(.04f, .45f, Mathf.Abs(forwardSpeed));
                    wheelBrake = brake / wheels.Length * (IsHoldingAxle(wheel) ? 2f : .06f + 2f * correction);
                }
                wheel.BeginTireStep(hullUp, driveShare[i], wheelBrake, massShare, SpinMass(wheel, driven),
                    driven && profile.tractionControl && !PreparingLaunch, profile.antiLock && !locked, profile.pitchTransfer, profile.rollTransfer,
                    wheel.IsSteerable ? 0f : RearLaunchSlip);
            }
            TractionControlActive = SolveTires(dt);
            if (UseV2)
            {
                // Source's forward push, grounded only; no V1 yaw/carve forces fighting the counter-steer.
                if (!serviceBrake && grounded >= 2 && forwardSpeed >= 0f && easedThrottle > 0f
                    && (onStuntSurface || Vector3.Dot(hullUp, Vector3.up) > 0.6f))
                    body.AddForce(hullForward * profile.driftV2.forwardAcceleration * easedThrottle * driveFactor,
                        ForceMode.Acceleration);
            }
            else ApplyArcadeHandling(hullUp, hullForward, forwardSpeed, handbrake, grounded, onStuntSurface);
        }

        /// <summary>
        /// With <see cref="SimCarProfile.powerDriftHold"/>: the car is sliding (more than a corner's own slip angle;
        /// a little less keeps a slide that is already going) on the throttle, at speed. With the wheel straight the
        /// slide's yaw help brings the nose round until the slide closes and this lets go.
        /// </summary>
        bool PowerSlideHeld(float throttle, float forwardSpeed, Vector3 up, Vector3 forward)
        {
            if (profile.powerDriftHold <= 0f || throttle < 0.3f || forwardSpeed < 6f || GroundedCount < 2) return false;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float slip = Mathf.Atan2(Mathf.Abs(Vector3.Dot(body.linearVelocity, right)), forwardSpeed) * Mathf.Rad2Deg;
            return slip > (driftBlend > 0.3f ? 8f : 13f);
        }

        bool IsHoldingAxle(SimWheel wheel) => profile.frontDriveShare >= .65f ? !wheel.IsSteerable : wheel.IsSteerable;

        float RearGripRatio(float forwardSpeed, bool handbrake)
        {
            if (UseV2) return Mathf.Lerp(1f, profile.driftV2.handbrakeRearGrip, driftV2.Handbrake);
            if (handbrake) return Mathf.Lerp(1f, profile.driftRearGrip, driftBlend);
            float speed = Mathf.Abs(forwardSpeed);
            float roadHold = profile.highSpeedRearGrip * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 20f, speed));
            float launchSlide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 4f, speed))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 15f, speed)));
            float powerSlide = profile.throttleOversteer * Mathf.Max(0f, easedThrottle)
                * Mathf.Abs(steerSmoothed) * launchSlide;
            return Mathf.Max(0.5f, 1f + roadHold - powerSlide) * Mathf.Lerp(1f, profile.driftRearGrip, driftBlend);
        }

        void ApplyArcadeHandling(Vector3 up, Vector3 forward, float forwardSpeed, bool handbrake, int grounded, bool onStuntSurface)
        {
            if (grounded < 2 || (!onStuntSurface && Vector3.Dot(up, Vector3.up) < 0.6f)) return;
            bool frontGrounded = false, rearGrounded = false;
            foreach (var wheel in wheels)
            {
                if (wheel.IsSteerable) frontGrounded |= wheel.IsGrounded;
                else rearGrounded |= wheel.IsGrounded;
            }
            if (!frontGrounded || !rearGrounded) return;

            float speed = Mathf.Abs(forwardSpeed);
            if (speed < 2f) return;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float sideSpeed = Vector3.Dot(body.linearVelocity, right);
            float slip = Mathf.Atan2(Mathf.Abs(sideSpeed), speed) * Mathf.Rad2Deg;
            if (driftBlend > 0f)
            {
                // Let the tyres create real sideways travel; gently limit yaw before it becomes a spin.
                float driftYaw = steerSmoothed * Mathf.Sign(forwardSpeed) * profile.yawRateLowSpeed;
                // The wheel straight: turn the nose back into the way it is going, easing off as the slide closes so
                // it does not swing out the other side (holding a yaw rate of nought would freeze the slide's angle).
                float straight = 1f - Mathf.Clamp01(Mathf.Abs(steerSmoothed) / 0.15f);
                driftYaw = Mathf.Lerp(driftYaw, Mathf.Sign(sideSpeed) * Mathf.Clamp01(slip / 20f) * 2.6f, straight);
                float beyondLimit = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(profile.driftAngleLimit, profile.driftAngleLimit + 20f, slip));
                driftYaw = Mathf.Lerp(driftYaw, Mathf.Sign(sideSpeed) * 0.5f, beyondLimit);
                float error = driftYaw - Vector3.Dot(body.angularVelocity, up);
                body.AddTorque(up * Mathf.Clamp(error * profile.driftYawAssist, -profile.driftYawLimit, profile.driftYawLimit) * driftBlend,
                    ForceMode.Acceleration);
                // Arcade drift help (the drift setup): the slide keeps its speed on the throttle and carries round.
                float sliding = Mathf.Clamp01((slip - 6f) / 20f) * driftBlend;
                Vector3 slideTravel = Vector3.ProjectOnPlane(body.linearVelocity, up);
                if (sliding > 0f && slideTravel.sqrMagnitude > 9f)
                {
                    if (profile.driftMomentum > 0f && easedThrottle > 0.1f)
                        body.AddForce(slideTravel.normalized * profile.driftMomentum * easedThrottle * sliding, ForceMode.Acceleration);
                    if (profile.driftCarve > 0f)
                        body.AddForce(-right * Mathf.Sign(sideSpeed) * profile.driftCarve * sliding, ForceMode.Acceleration);
                }
            }
            if (handbrake) return;
            float stabilize = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 12f, slip)) * (1f - driftBlend);
            body.AddForce(-right * Mathf.Clamp(sideSpeed * profile.sidewaysStability, -5f, 5f) * stabilize * (1f - .7f * RearLaunchSlip),
                ForceMode.Acceleration);
            float roadBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 20f, speed));
            float rate = Mathf.Lerp(profile.yawRateLowSpeed, profile.yawRateHighSpeed,
                Mathf.Clamp01((speed - 11f) / 14f));
            float requestedYaw = steerSmoothed * Mathf.Sign(forwardSpeed) * rate * Mathf.Clamp01(speed / 4f);
            float boundedYaw = Mathf.Clamp(requestedYaw, -profile.steerLateralAccel / speed,
                profile.steerLateralAccel / speed);
            float desiredYaw = Mathf.Lerp(requestedYaw, boundedYaw, roadBlend);

            if (profile.yawAssist > 0f)
            {
                float slideFade = 1f - Mathf.Clamp01(slip / 18f) * 0.85f * (1f - roadBlend);
                float yawError = desiredYaw - Vector3.Dot(body.angularVelocity, up);
                float yawAcceleration = Mathf.Clamp(yawError * profile.yawAssist * slideFade * (1f - driftBlend) * (1f - .7f * RearLaunchSlip),
                    -profile.yawAssistLimit, profile.yawAssistLimit);
                body.AddTorque(up * yawAcceleration, ForceMode.Acceleration);
            }

            if (profile.corneringAssist <= 0f || speed < 7f) return;
            Vector3 travel = Vector3.ProjectOnPlane(body.linearVelocity, up);
            if (travel.sqrMagnitude < 1f) return;
            float slideBlend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 30f, slip));
            float acceleration = Mathf.Min(rate * speed, profile.steerLateralAccel)
                * profile.corneringAssist * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 20f, speed))
                * slideBlend * (1f - driftBlend);
            Vector3 inward = Vector3.Cross(up, travel.normalized) * (steerSmoothed * Mathf.Sign(forwardSpeed));
            body.AddForce(inward * acceleration, ForceMode.Acceleration);
        }

        // --- Steering: the input eased, the lock cut with speed, but never below what the tyres need to bite. ---
        void UpdateSteering(float steerInput, float forwardSpeed, float referenceSpeed, float dt)
        {
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(1f, referenceSpeed));
            bool turningIn = Mathf.Abs(steerInput) > Mathf.Abs(steerSmoothed) && steerInput * steerSmoothed >= 0f;
            float maxRate = turningIn ? profile.steerInRate : profile.steerOutRate;
            float wantedRate = Mathf.Clamp((steerInput - steerSmoothed) * 6f, -maxRate, maxRate);
            bool settling = Mathf.Abs(wantedRate) < Mathf.Abs(steerTurnRate) || wantedRate * steerTurnRate < 0f;
            steerTurnRate = Mathf.MoveTowards(steerTurnRate, wantedRate, profile.steerRateRise * (settling ? 3f : 1f) * dt);
            steerSmoothed = Mathf.Clamp(steerSmoothed + steerTurnRate * dt, -1f, 1f);

            float lockAngle = MaxSteerAngle * Mathf.Lerp(1f, profile.highSpeedSteerShare, speedFactor);
            // At speed a held key turns the wheels as far as a bend at steerLateralAccel takes: the path's own angle
            // plus the tyres' peak slip angle - without it the wheels stop at the bare geometric angle and the
            // tyres never reach their grip.
            float speedSquared = forwardSpeed * forwardSpeed;
            if (speedSquared > 1f)
                lockAngle = Mathf.Min(lockAngle, Mathf.Atan(wheelbase * profile.steerLateralAccel / speedSquared) * Mathf.Rad2Deg + profile.peakSlipAngleDeg);
            float targetSteer = steerSmoothed * lockAngle;
            float steerRate = profile.steerSpeed * Mathf.Lerp(1f, 0.45f, speedFactor);
            SteerAngle = Mathf.SmoothDamp(SteerAngle, targetSteer, ref steerVelocity, profile.steerLag, steerRate, dt);
        }

        /// <summary>Full lock of the road wheels (°); set by the car.</summary>
        public float MaxSteerAngle { get; set; } = 32f;

        // --- Differentials: drive split between the axles, and inside each a limited-slip one. ---
        void SplitDrive(float drive, float forwardSpeed, float massShare)
        {
            System.Array.Clear(driveShare, 0, driveShare.Length);
            int drivenCount = drivenSet.Count;
            if (drivenCount == 0) return;

            bool frontDriven = false, rearDriven = false;
            foreach (var axle in drivenAxles)
            {
                if (axle[0].IsSteerable) frontDriven = true;
                else rearDriven = true;
            }
            bool split = frontDriven && rearDriven;

            foreach (var axle in drivenAxles)
            {
                float perWheel = drive / drivenCount;
                if (split)
                {
                    bool front = axle[0].IsSteerable;
                    float axleShare = front ? profile.frontDriveShare : 1f - profile.frontDriveShare;
                    int axles = 0;
                    foreach (var other in drivenAxles)
                        if (other[0].IsSteerable == front) axles++;
                    perWheel = drive * axleShare / Mathf.Max(1, axles) / axle.Length;
                }

                if (axle.Length == 2)
                {
                    // Some of the torque from the faster wheel to the slower (a viscous lock, up to 3:1): the inside
                    // wheel doesn't just flare up out of a bend.
                    float faster = axle[0].SurfaceSpeedOr(forwardSpeed) - axle[1].SurfaceSpeedOr(forwardSpeed);
                    float transfer = Mathf.Clamp(profile.lsdLock * faster * massShare / LsdReferenceStep * 0.1f,
                        -Mathf.Abs(perWheel) * 0.5f, Mathf.Abs(perWheel) * 0.5f);
                    driveShare[IndexOf(axle[0])] = perWheel - transfer;
                    driveShare[IndexOf(axle[1])] = perWheel + transfer;
                }
                else
                {
                    driveShare[IndexOf(axle[0])] = perWheel;
                }
            }
        }

        int IndexOf(SimWheel wheel) => System.Array.IndexOf(wheels, wheel);

        // --- ESP: turning faster than the steering asks (or sliding) is pulled straight, the motor held back. ---
        float Stability(Vector3 hullUp, Vector3 hullForward, float forwardSpeed, bool handbrake, int grounded, float brakeForce)
        {
            StabilityControlActive = false;
            if (!profile.stabilityControl || handbrake || Mathf.Abs(forwardSpeed) < 5f || grounded < wheels.Length / 2)
                return 0f;
            Vector3 hullRight = Vector3.Cross(hullUp, hullForward);
            float sideways = Vector3.Dot(body.linearVelocity, hullRight);
            float yaw = Vector3.Dot(body.angularVelocity, hullUp);
            float wanted = forwardSpeed * Mathf.Tan(SteerAngle * Mathf.Deg2Rad) / Mathf.Max(2f, wheelbase);
            float most = profile.tireFriction * UnityEngine.Physics.gravity.magnitude * 0.55f / Mathf.Max(1f, Mathf.Abs(forwardSpeed));
            wanted = Mathf.Clamp(wanted, -most, most);
            float error = yaw - wanted;
            float slip = Mathf.Atan2(sideways, Mathf.Abs(forwardSpeed)) * Mathf.Rad2Deg;
            bool oversteer = Mathf.Abs(yaw) > Mathf.Abs(wanted) && Mathf.Abs(error) > 0.08f + 0.2f * Mathf.Abs(wanted);
            bool understeer = Mathf.Abs(wanted) > Mathf.Abs(yaw) + 0.1f + 0.3f * Mathf.Abs(yaw);
            bool sliding = Mathf.Abs(slip) > 6f;
            if (!oversteer && !understeer && !sliding) return 0f;

            StabilityControlActive = true;
            for (int i = 0; i < driveShare.Length; i++) driveShare[i] *= profile.espThrottleShare;
            if (!oversteer && !sliding) return 0f;
            Vector3 turn = hullUp * (-error * profile.espYawGain);
            body.AddTorque(turn, ForceMode.Acceleration);
            stepTurn += turn;
            return brakeForce * profile.espBrakeShare;
        }

        // --- The tyres, stepped finer than the physics ---
        // A tyre is far stiffer than anything else on the car: worked out once per physics step and held, its force
        // overshoots and the car shakes itself apart; capping it instead cuts the grip and lets a braked car creep.
        // So it's stepped at ~1 kHz, the hull's speed and turn carried on between substeps by the tyres' forces and
        // everything else pushing it this step (gravity, springs, bars, air - AddedForce), and the total handed to
        // the physics engine as one force and torque at the end.
        void AddedForce(Vector3 force, Vector3 point)
        {
            stepForce += force;
            stepTorque += Vector3.Cross(point - body.worldCenterOfMass, force);
        }

        bool SolveTires(float dt)
        {
            int substeps = Mathf.Clamp(Mathf.RoundToInt(dt / TireSubstepTime), 10, 40);
            float h = dt / substeps;
            float mass = body.mass;
            Vector3 centerOfMass = body.worldCenterOfMass;
            Quaternion inertiaFrame = body.rotation * body.inertiaTensorRotation;
            Quaternion toInertia = Quaternion.Inverse(inertiaFrame);
            Vector3 inertia = body.inertiaTensor;
            Vector3 TurnFrom(Vector3 torque)
            {
                Vector3 local = toInertia * torque;
                return inertiaFrame * new Vector3(local.x / inertia.x, local.y / inertia.y, local.z / inertia.z);
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 angular = body.angularVelocity;
            Vector3 acceleration = (body.useGravity ? UnityEngine.Physics.gravity : Vector3.zero) + stepForce / mass;
            Vector3 turning = TurnFrom(stepTorque) + stepTurn;
            Vector3 impulse = Vector3.zero, angularImpulse = Vector3.zero;
            for (int s = 0; s < substeps; s++)
            {
                Vector3 force = Vector3.zero, torque = Vector3.zero;
                foreach (var wheel in wheels)
                {
                    wheel.TireSubstep(velocity, angular, centerOfMass, h, out Vector3 wheelForce, out Vector3 wheelTorque);
                    force += wheelForce;
                    torque += wheelTorque;
                }
                velocity += (acceleration + force / mass) * h;
                angular += (turning + TurnFrom(torque)) * h;
                impulse += force * h;
                angularImpulse += torque * h;
            }
            body.AddForce(impulse / dt, ForceMode.Force);
            body.AddTorque(angularImpulse / dt, ForceMode.Force);

            bool cut = false;
            foreach (var wheel in wheels) cut |= wheel.EndTireStep();
            return cut;
        }

        // A wheel's turning inertia as a mass at its tread; a driven one on the throttle carries the driveline too.
        float SpinMass(SimWheel wheel, bool driven)
        {
            float r = Mathf.Max(0.1f, wheel.Radius);
            float inertia = profile.wheelInertia;
            if (driven && Mathf.Abs(easedThrottle) > 0.05f) inertia += profile.drivelineInertia;
            return inertia / (r * r);
        }

        float DrivenTreadSpeed(float ground)
        {
            float total = 0f;
            int count = 0;
            foreach (var wheel in drivenSet)
            {
                if (LaunchBlend > 0f && !IsDriven(wheel.Source)) continue;
                total += wheel.SurfaceSpeedOr(ground);
                count++;
            }
            return count > 0 ? total / count : ground;
        }

        // Air drag grows with speed squared, rolling resistance is constant: together they set how the car coasts.
        // The body also presses itself down with speed (more grip as the tyres carry the extra load).
        void ApplyDriveResistance(Vector3 hullUp)
        {
            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.01f) return;

            float aero = 0.5f * 1.225f * profile.dragArea * speed * speed;
            float rolling = profile.rollingResistance * body.mass * UnityEngine.Physics.gravity.magnitude * Mathf.Clamp01(speed / 0.5f);
            Vector3 resistance = -velocity / speed * (aero + rolling);
            body.AddForce(resistance);
            AddedForce(resistance, body.worldCenterOfMass);

            Vector3 down = -hullUp * (0.5f * 1.225f * profile.downforceArea * speed * speed);
            body.AddForce(down);
            AddedForce(down, body.worldCenterOfMass);
        }

        // Anti-roll bar per axle: one side squeezed more than the other pushes that side up and the other down.
        void ApplyAntiRollBars(float massShare, Vector3 hullUp)
        {
            float omega = 2f * Mathf.PI * Mathf.Max(0.1f, profile.suspensionFrequency);
            float barStiffness = massShare * omega * omega * profile.antiRollStiffness;
            foreach (var axle in allAxles)
            {
                if (axle.Length != 2) continue;
                SimWheel a = axle[0], b = axle[1];
                float barForce = (a.Compression - b.Compression) * barStiffness;
                if (a.IsGrounded)
                {
                    body.AddForceAtPosition(hullUp * barForce, a.SuspensionAnchor, ForceMode.Force);
                    AddedForce(hullUp * barForce, a.SuspensionAnchor);
                }
                if (b.IsGrounded)
                {
                    body.AddForceAtPosition(hullUp * -barForce, b.SuspensionAnchor, ForceMode.Force);
                    AddedForce(hullUp * -barForce, b.SuspensionAnchor);
                }
            }
        }

        // ================= Setup =================

        // A small capsule per wheel along its axle (55% of the tyre): clear of the ground while the springs hold the
        // car up, it only stops the hull dropping through. A tyre-sized collider would sit in the ground and launch it.
        void AddBumpStops()
        {
            foreach (var wheel in wheels)
            {
                var stop = new GameObject($"BumpStop_{wheel.Source.anchor.name}");
                stop.layer = transform.gameObject.layer;
                stop.transform.SetParent(transform, false);
                stop.transform.position = wheel.RestCenter;
                stop.transform.rotation = transform.rotation;
                var capsule = stop.AddComponent<CapsuleCollider>();
                float scale = Mathf.Max(0.0001f, stop.transform.lossyScale.x);
                float bumpRadius = wheel.Radius * 0.55f;
                capsule.direction = 0;
                capsule.radius = bumpRadius / scale;
                capsule.height = bumpRadius * 2f / scale;
            }
        }

        // All grip comes from the tyres. If the hull or a bump stop brushes the ground or a wall, friction there
        // would drag the car back or pull it to one side. (Car-on-car pushing doesn't need friction.)
        void MakeCollidersFrictionless()
        {
            if (!frictionless)
            {
                frictionless = new PhysicsMaterial("CarBodyFrictionless")
                {
                    staticFriction = 0f,
                    dynamicFriction = 0f,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                };
            }
            foreach (var c in transform.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger) c.sharedMaterial = frictionless;
        }

        // Exactly between the wheels (the springs hold it level), centerOfMassAboveAxles above them. Worked out in
        // the body's own frame (the car root is unscaled), so it's right even while the car is moving.
        void PlaceCenterOfMass()
        {
            if (wheels.Length == 0) return;
            Vector3 centroid = Vector3.zero;
            foreach (var wheel in wheels) centroid += wheel.LocalCenter;
            centroid /= wheels.Length;
            body.centerOfMass = centroid + Vector3.up * profile.centerOfMassAboveAxles;
        }

        // A solid box of the hull's size: inertia from the collider shapes (hull plus bump stops) turns and rolls wrong.
        void SetSolidHullInertia()
        {
            Vector3 size = profile.inertiaBox;
            if (size == Vector3.zero)
            {
                var box = transform.GetComponent<BoxCollider>();
                size = box ? Vector3.Scale(box.size, transform.lossyScale) : new Vector3(1.8f, 0.8f, 3.6f);
            }
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            float m = body.mass / 12f;
            body.inertiaTensor = new Vector3(
                m * (size.y * size.y + size.z * size.z),
                m * (size.x * size.x + size.z * size.z),
                m * (size.x * size.x + size.y * size.y));
            body.inertiaTensorRotation = Quaternion.identity;
        }

        void BuildAxles()
        {
            var driven = new List<SimWheel>();
            foreach (var wheel in wheels) if (wheel.Source.driven) driven.Add(wheel);
            PairIntoAxles(driven, drivenAxles);
            foreach (var axle in drivenAxles)
                foreach (var wheel in axle) drivenSet.Add(wheel);
            PairIntoAxles(new List<SimWheel>(wheels), allAxles);
        }

        // Pairs each wheel with the closest wheel on the other side, along the car (local Z along, local X across).
        void PairIntoAxles(List<SimWheel> list, List<SimWheel[]> axles)
        {
            axles.Clear();
            Vector3 center = Vector3.zero;
            foreach (var wheel in list) center += Local(wheel);
            center /= Mathf.Max(1, list.Count);

            var used = new HashSet<SimWheel>();
            foreach (var wheel in list)
            {
                if (!used.Add(wheel)) continue;
                Vector3 local = Local(wheel);
                bool isRight = local.x > center.x;
                SimWheel partner = null;
                float closestGap = float.MaxValue;
                foreach (var other in list)
                {
                    if (used.Contains(other)) continue;
                    Vector3 otherLocal = Local(other);
                    if ((otherLocal.x > center.x) == isRight) continue;
                    float gap = Mathf.Abs(otherLocal.z - local.z);
                    if (gap < closestGap)
                    {
                        closestGap = gap;
                        partner = other;
                    }
                }
                if (partner != null)
                {
                    used.Add(partner);
                    axles.Add(new[] { wheel, partner });
                }
                else
                {
                    axles.Add(new[] { wheel });
                }
            }
        }

        static Vector3 Local(SimWheel wheel) => wheel.LocalCenter;

        // Steered axle to the other one, along the car (for how far the steering turns at speed).
        void MeasureWheelbase()
        {
            float front = 0f, rear = 0f;
            int frontCount = 0, rearCount = 0;
            foreach (var wheel in wheels)
            {
                float z = Local(wheel).z;
                if (wheel.IsSteerable) { front += z; frontCount++; }
                else { rear += z; rearCount++; }
            }
            if (frontCount > 0 && rearCount > 0)
                wheelbase = Mathf.Max(1f, Mathf.Abs(front / frontCount - rear / rearCount));
        }
    }
}
