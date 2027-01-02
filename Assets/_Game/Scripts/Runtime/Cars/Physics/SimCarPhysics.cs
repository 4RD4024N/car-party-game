using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Driving model ported from Muavin Sim: raycast suspension, anti-roll, single-ratio motor, LSDs, ABS/ASR, SimWheel tyres in substeps; CarController calls Step. Front is local +Z, right +X</summary>
    public class SimCarPhysics
    {
        // ~1 ms per tyre substep at any physics rate (20 at 50 Hz)
        const float TireSubstepTime = 0.001f;
        // Muavin's LSD was tuned at 100 Hz and locks per step; scaling by this keeps it rate-independent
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
        float frontHold = 1f;
        readonly DriftHandlingV2 driftV2 = new();
        bool UseV2 => profile.drivingVersion == DrivingVersion.V2;
        bool held = true;
        Vector3 stepForce, stepTorque, stepTurn;

        public CarParty.Cars.ReadOnlyArray<SimWheel> Wheels => new(wheels);
        public SimCarProfile Profile => profile;
        public float SteerAngle { get; private set; }
        public int GroundedCount { get; private set; }
        public float EasedThrottle => easedThrottle;
        public float DriftBlend => driftBlend;
        public bool TractionControlActive { get; private set; }
        public bool StabilityControlActive { get; private set; }
        public SimEngine Engine => engine;
        public float ReleasedForce { get; private set; }
        // a slipping rear tyre regains lateral bite gradually, independent of flywheel torque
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

        // call before the car gathers its colliders (adds bump stops)
        public void Setup()
        {
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // pitch and roll stay free: locking them makes the body judder
            body.constraints = RigidbodyConstraints.None;

            AddBumpStops();
            MakeCollidersFrictionless();
            BuildAxles();
            MeasureWheelbase();
            ApplyProfile();
        }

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
            // keeps crashes from launching bodies apart
            body.maxDepenetrationVelocity = profile.maxDepenetrationVelocity;
            PlaceCenterOfMass();
            SetSolidHullInertia();

            float massShare = body.mass / Mathf.Max(1, wheels.Length);
            foreach (var wheel in wheels) wheel.ConfigureSuspension(massShare, profile.suspensionFrequency, profile.suspensionDamping);
        }

        public void Reset()
        {
            steerSmoothed = steerTurnRate = steerVelocity = 0f;
            SteerAngle = 0f;
            driftV2.Reset();
            GroundedCount = 0;
            driftBlend = 0f;
            stuntBend = 0f;
            frontHold = 1f;
            CancelLaunch();
            held = true;
            foreach (var wheel in wheels) wheel.ResetSpin();
        }

        /// <summary>After <see cref="Reset"/>, for a car taken over at speed: no standstill brake (wheels and steering find their own way within a step or two).</summary>
        public void StartRolling() => held = false;

        /// <summary>The engine's pull at its revs, as a share of its full one, and the revs (0..1); from the gearbox, before each step.</summary>
        public float EnginePull { get; set; } = 1f;
        public float EngineRevs { get; set; } = 0.5f;

        /// <summary>Speed (m/s) the engine-driven tyres' tread runs at: over the car's when they spin.</summary>
        public float DrivenTread(float ground)
        {
            float total = 0f;
            int count = 0;
            foreach (var wheel in drivenSet)
            {
                if (!IsDriven(wheel.Source)) continue;
                total += wheel.SurfaceSpeedOr(ground);
                count++;
            }
            return count > 0 ? total / count : ground;
        }

        /// <summary>Degrees between where the car points and where it goes (0 at a walk).</summary>
        public float SlideAngle
        {
            get
            {
                Vector3 local = Quaternion.Inverse(body.rotation) * body.linearVelocity;
                return new Vector2(local.x, local.z).sqrMagnitude < 9f ? 0f : Mathf.Atan2(Mathf.Abs(local.x), Mathf.Abs(local.z)) * Mathf.Rad2Deg;
            }
        }

        /// <summary>Share of the help that holds the car to its steering (yaw assist, sideways hold, ESP): less right after a crash (<see cref="CrashFeel"/>).</summary>
        public float AssistScale { get; set; } = 1f;

        public void CancelLaunch()
        {
            engine.Reset();
            ReleasedForce = LaunchBlend = RearLaunchSlip = 0f;
            easedThrottle = 0f;
            PreparingLaunch = false;
        }

        // throttle -1..1 (S brakes while rolling forward, then reverses); driveFactor dips in gear shifts;
        // boostDrive (N) is already eased and goes through the tyres, so grip and ASR limit it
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

            // gas against the rolling direction brakes; with no pedal, a light hold brake keeps it standing (slopes too)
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
            if (pedal || boostDrive > 0f) held = false;
            else if (Mathf.Abs(forwardSpeed) < 0.5f) held = true;
            if (held) brake = Mathf.Max(brake, brakeForce * profile.holdBrakeShare);
            if (serviceBrake)
            {
                brake = brakeForce;
                accelerator = PreparingLaunch ? Mathf.Max(0f, throttle) : 0f;
            }
            // no forward limit: power against drag sets top speed; reverse softly limits over the last 2 m/s
            if (accelerator < 0f)
                accelerator *= Mathf.Clamp01((topReverseSpeed + forwardSpeed) / 2f);

            // eased in and out: snapping torque bobs the body
            // a strong car's gas comes in over a moment, so its tail moves out instead of snapping; off it lets go at once
            float ramp = profile.throttleRampTime;
            if (Mathf.Abs(accelerator) > Mathf.Abs(easedThrottle)) ramp = Mathf.Max(ramp, profile.throttleSoftness);
            easedThrottle = Mathf.MoveTowards(easedThrottle, accelerator, dt / Mathf.Max(0.01f, ramp));
            float tread = DrivenTreadSpeed(forwardSpeed);
            float maxDrive = profile.maxDrivePerKg * body.mass;
            float highSpeedPower = profile.power * (1f + 0.18f * Mathf.InverseLerp(14f, 28f, Mathf.Abs(tread)));
            float drive = Mathf.Min(maxDrive, highSpeedPower / Mathf.Max(Mathf.Abs(tread), 1f)) * easedThrottle * driveFactor * EnginePull;
            if (serviceBrake) drive = 0f;
            ReleasedForce = 0f;
            if (LaunchBlend > 0f)
            {
                gearTopSpeed = Mathf.Min(gearTopSpeed, profile.burnoutGear);
                float launchForce = Mathf.Min(maxDrive, profile.power / Mathf.Max(1f, profile.launchPowerSpeed));
                if (PreparingLaunch)
                    drive = engine.Prepare(easedThrottle, tread, gearTopSpeed, launchForce, profile.power,
                        profile.engineInertia, driveFactor, dt);
                else
                {
                    // clutch still limits pull on a heavy car; blend back to arcade force as it engages
                    float coupledDrive = Mathf.Min(launchForce, profile.power / Mathf.Max(Mathf.Abs(tread), 1f))
                        * easedThrottle * driveFactor;
                    drive = Mathf.Lerp(drive, coupledDrive, LaunchBlend);
                    ReleasedForce = engine.Release(easedThrottle, tread, gearTopSpeed, launchForce, profile.engineInertia,
                        driveFactor * LaunchBlend, dt);
                    drive += ReleasedForce;
                }
            }
            else engine.Reset();
            // engine braking off the throttle, fading in as it lifts and out with the clutch
            float brakeCut = 1f - Mathf.Clamp01(brake / Mathf.Max(1f, brakeForce));
            // the higher it turns, the more it holds back: a low gear brakes the car
            drive -= Mathf.Sign(forwardSpeed) * profile.engineBrakePerKg * Mathf.Lerp(0.5f, 1.6f, EngineRevs) * body.mass
                     * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2f) * (1f - Mathf.Abs(easedThrottle)) * brakeCut * driveFactor;

            if (PreparingLaunch && wheels.Length > 0)
            {
                // driveline reaction loads the suspension; delivered torque only, so a disconnected clutch can't rock the chassis
                Vector3 reaction = Vector3.Cross(hullUp, hullForward) *
                    (drive * wheels[0].Radius * profile.pitchTransfer * (profile.frontDriveShare - .5f));
                body.AddTorque(reaction, ForceMode.Force);
                stepTorque += reaction;
            }

            ApplyDriveResistance(hullUp, onStuntSurface);

            float massShare = body.mass / Mathf.Max(1, wheels.Length);
            int grounded = 0;
            Vector3 road = Vector3.zero;
            float speedGrip = 1f + Mathf.Min(0.4f, profile.speedGrip * 0.6f * forwardSpeed * forwardSpeed / (body.mass * 9.81f));
            float press = StuntPress(hullUp, hullForward, forwardSpeed, stuntAcceleration, onStuntSurface, dt);
            foreach (var wheel in wheels)
            {
                wheel.PeakSlipRatio = profile.peakSlipRatio;
                wheel.PeakSlipAngleDeg = profile.peakSlipAngleDeg;
                wheel.LoadSensitivity = profile.loadSensitivity;
                wheel.RelaxationLength = profile.relaxationLength;
                wheel.BrakeFade = profile.brakeFade;
                wheel.AntiLockSlip = profile.antiLockSlip;
                wheel.TractionSlip = SimCarProfile.TightTractionSlip * profile.wheelspin;
                // held on the brake the driven tyres are plain rubber: the burnout breaks away as it always did
                wheel.DriveGrip = IsDriven(wheel.Source) && !PreparingLaunch ? profile.driveGrip * (wheel.IsSteerable ? 1f : profile.rearDriveTraction) : 1f;
                float friction = wheel.IsSteerable ? profile.tireFriction * profile.steeredWheelGrip * (1f - profile.gasPush * Mathf.Max(0f, easedThrottle) * InBend(forwardSpeed))
                    : profile.tireFriction * RearGripRatio(forwardSpeed, handbrake);
                // at high revs the brake-loaded drive axle breaks away sooner; the holding axle keeps full grip
                if (PreparingLaunch && !IsHoldingAxle(wheel) && IsDriven(wheel.Source))
                    friction *= Mathf.Lerp(1f, .79f, Mathf.InverseLerp(.72f, .92f, engine.Rpm));
                friction *= speedGrip;
                wheel.Press = press;
                wheel.UpdateContact(hullForward, hullUp, SteerAngle, friction, massShare);
                AddedForce(wheel.SuspensionForce, wheel.SuspensionAnchor);
                if (wheel.SurfaceDragForce != Vector3.zero) AddedForce(wheel.SurfaceDragForce, wheel.SurfaceDragPoint);
                if (!wheel.IsGrounded) continue;
                grounded++;
                road += wheel.GroundNormal;
            }
            GroundedCount = grounded;
            // a loop's road leans another way under each axle: there every wheel goes by its own
            road = onStuntSurface ? Vector3.zero : road.normalized;
            foreach (var wheel in wheels) wheel.RoadNormal = road;
            UpdateFrontHold(dt);

            ApplyAntiRollBars(massShare, hullUp);
            SplitDrive(drive, forwardSpeed, massShare);
            // boost pulls at all four tyres whatever the drive layout, so a two-wheel-drive car gets as much of it as a 4x4
            bool boosting = !serviceBrake && boostDrive > 0f;
            if (boosting)
                for (int i = 0; i < driveShare.Length; i++) driveShare[i] += boostDrive / driveShare.Length;
            brake = Mathf.Max(brake, Stability(hullUp, hullForward, forwardSpeed, handbrake, grounded, brakeForce));

            // handbrake locks the rear wheels past the ABS so they slide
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
                    // brake torque at the tyres on the holding axle (AWD: front); regulate current creep only,
                    // integrating unsigned speed once latched brake pressure on the spinning axle
                    float correction = Mathf.InverseLerp(.04f, .45f, Mathf.Abs(forwardSpeed));
                    wheelBrake = brake / wheels.Length * (IsHoldingAxle(wheel) ? 2f : .06f + 2f * correction);
                }
                wheel.BeginTireStep(hullUp, driveShare[i], wheelBrake, massShare, SpinMass(wheel, driven),
                    (driven || boosting) && profile.tractionControl && !PreparingLaunch, profile.antiLock && !locked, profile.pitchTransfer, profile.rollTransfer,
                    wheel.IsSteerable ? 0f : RearLaunchSlip);
            }
            TractionControlActive = SolveTires(dt);
            if (UseV2)
            {
                // source's forward push, grounded only; no V1 yaw/carve forces against the counter-steer
                if (!serviceBrake && grounded >= 2 && forwardSpeed >= 0f && easedThrottle > 0f
                    && (onStuntSurface || Vector3.Dot(hullUp, Vector3.up) > 0.6f))
                    body.AddForce(hullForward * profile.driftV2.forwardAcceleration * easedThrottle * driveFactor,
                        ForceMode.Acceleration);
            }
            else ApplyArcadeHandling(hullUp, hullForward, forwardSpeed, handbrake, grounded, onStuntSurface);
        }

        // for powerDriftHold: sliding past a corner's own slip angle (a bit less keeps a slide going) on throttle at speed
        bool PowerSlideHeld(float throttle, float forwardSpeed, Vector3 up, Vector3 forward)
        {
            if (profile.powerDriftHold <= 0f || throttle < 0.3f || forwardSpeed < 6f || GroundedCount < 2) return false;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float slip = Mathf.Atan2(Mathf.Abs(Vector3.Dot(body.linearVelocity, right)), forwardSpeed) * Mathf.Rad2Deg;
            return slip > (driftBlend > 0.3f ? 8f : 13f);
        }

        // 1 while the front tyres are loaded and bite, down to 0 as they go light (a crest, hard gas) or slide past their peak;
        // smoothed over a moment, or a bump under one tyre would twitch the helps
        void UpdateFrontHold(float dt)
        {
            float load = 0f, biting = 0f;
            int count = 0;
            foreach (var wheel in wheels)
            {
                if (!wheel.IsSteerable) continue;
                count++;
                if (!wheel.IsGrounded) continue;
                float carried = wheel.CarriedShare;
                load += carried;
                biting += carried * wheel.Bite;
            }
            // the axle's load as a whole: in a bend the outer tyre carries what the inner one loses
            float target = count == 0 ? 1f : load < 1e-3f ? 0f : Mathf.Clamp01(load / count) * (biting / load);
            frontHold = Mathf.Lerp(frontHold, target, 1f - Mathf.Exp(-dt / FrontHoldTime));
        }

        const float FrontHoldTime = 0.08f;

        bool IsHoldingAxle(SimWheel wheel) => profile.frontDriveShare >= .65f ? !wheel.IsSteerable : wheel.IsSteerable;

        // 0..1: how much of a bend it is in, by the steering; none at a walk, nor on a stunt road, where every car has to hold its line
        float InBend(float forwardSpeed) => stuntRoad ? 0f : Mathf.Abs(steerSmoothed) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 14f, forwardSpeed));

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
            float liftSlide = profile.liftSlide * (1f - Mathf.Clamp01(easedThrottle * 2f)) * InBend(forwardSpeed);
            return Mathf.Max(0.5f, 1f + roadHold - powerSlide - liftSlide) * profile.rearGrip * Mathf.Lerp(1f, profile.driftRearGrip, driftBlend);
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
                // let the tyres make real sideways travel; limit yaw before it becomes a spin
                float driftYaw = steerSmoothed * Mathf.Sign(forwardSpeed) * profile.yawRateLowSpeed;
                // wheel straight: turn the nose back into travel, easing off as the slide closes (zero yaw rate would freeze the angle)
                float straight = 1f - Mathf.Clamp01(Mathf.Abs(steerSmoothed) / 0.15f);
                driftYaw = Mathf.Lerp(driftYaw, Mathf.Sign(sideSpeed) * Mathf.Clamp01(slip / 20f) * 2.6f, straight);
                float beyondLimit = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(profile.driftAngleLimit, profile.driftAngleLimit + 20f, slip));
                driftYaw = Mathf.Lerp(driftYaw, Mathf.Sign(sideSpeed) * 0.5f, beyondLimit);
                float error = driftYaw - Vector3.Dot(body.angularVelocity, up);
                body.AddTorque(up * Mathf.Clamp(error * profile.driftYawAssist, -profile.driftYawLimit, profile.driftYawLimit) * driftBlend,
                    ForceMode.Acceleration);
                // arcade drift help: the slide keeps speed on the throttle and carries round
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
            float help = profile.turnHelp * AssistScale;
            float frontShare = Mathf.Lerp(profile.looseFrontAssist, 1f, frontHold);
            float stabilize = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 12f, slip)) * (1f - driftBlend);
            body.AddForce(-right * Mathf.Clamp(sideSpeed * profile.sidewaysStability, -5f, 5f) * help * stabilize * (1f - .7f * RearLaunchSlip),
                ForceMode.Acceleration);
            float roadBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 20f, speed));
            float rate = YawRateAt(speed, profile.yawRateLowSpeed, profile.yawRateHighSpeed);
            float desiredYaw = DesiredYawRate(steerSmoothed, forwardSpeed, profile.yawRateLowSpeed, profile.yawRateHighSpeed,
                profile.steerLateralAccel);

            if (profile.yawAssist > 0f)
            {
                float slideFade = 1f - Mathf.Clamp01(slip / 18f) * 0.85f * (1f - roadBlend);
                float yawError = desiredYaw - Vector3.Dot(body.angularVelocity, up);
                // only turning in needs the front tyres; the help that stops a spin stays whole
                bool turningIn = yawError * desiredYaw > 0f;
                float turnIn = turningIn ? frontShare * profile.turnInHelp : 1f;
                float limit = profile.yawAssistLimit * (turningIn ? Mathf.Min(1f, profile.turnInHelp) : 1f);
                float yawAcceleration = Mathf.Clamp(yawError * profile.yawAssist * help * turnIn * slideFade * (1f - driftBlend) * (1f - .7f * RearLaunchSlip),
                    -limit, limit);
                body.AddTorque(up * yawAcceleration, ForceMode.Acceleration);
            }

            if (profile.corneringAssist <= 0f || speed < 7f) return;
            Vector3 travel = Vector3.ProjectOnPlane(body.linearVelocity, up);
            if (travel.sqrMagnitude < 1f) return;
            float slideBlend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 30f, slip));
            float acceleration = Mathf.Min(rate * speed, profile.steerLateralAccel)
                * profile.corneringAssist * profile.turnHelp * frontShare * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 20f, speed))
                * slideBlend * (1f - driftBlend);
            Vector3 inward = Vector3.Cross(up, travel.normalized) * (steerSmoothed * Mathf.Sign(forwardSpeed));
            body.AddForce(inward * acceleration, ForceMode.Acceleration);
        }

        static float YawRateAt(float speed, float lowSpeedRate, float highSpeedRate) =>
            Mathf.Lerp(lowSpeedRate, highSpeedRate, Mathf.Clamp01((speed - 11f) / 14f));

        /// <summary>
        /// The yaw rate (rad/s, clockwise from above) the arcade handling holds a gripping car to for <paramref name="steer"/>
        /// at <paramref name="forwardSpeed"/>: the profile's rate for the speed, bounded at road speed by the lateral grip
        /// it allows. Proxies carry cars on by it too (CarController.ProxyDrive).
        /// </summary>
        public static float DesiredYawRate(float steer, float forwardSpeed, float lowSpeedRate, float highSpeedRate,
            float lateralAccel)
        {
            float speed = Mathf.Abs(forwardSpeed);
            if (speed < 1e-3f) return 0f;
            float roadBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 20f, speed));
            float requested = steer * Mathf.Sign(forwardSpeed) * YawRateAt(speed, lowSpeedRate, highSpeedRate)
                              * Mathf.Clamp01(speed / 4f);
            float bounded = Mathf.Clamp(requested, -lateralAccel / speed, lateralAccel / speed);
            return Mathf.Lerp(requested, bounded, roadBlend);
        }

        /// <summary>
        /// What a gripping car does with these controls, for a proxy: yaw rate (rad/s) and braking (m/s²). False where the
        /// arcade yaw model does not steer it (V2 drift handling, no yaw assist).
        /// </summary>
        public bool ProxyDrive(float steer, float throttle, float forwardSpeed, out float yawRate, out float deceleration)
        {
            yawRate = deceleration = 0f;
            if (UseV2 || profile.yawAssist <= 0f) return false;
            yawRate = DesiredYawRate(steer, forwardSpeed, profile.yawRateLowSpeed, profile.yawRateHighSpeed, profile.steerLateralAccel);
            // pedal against the rolling direction brakes (as Step); with it, the car reverses only once stopped
            if (Mathf.Abs(forwardSpeed) > 0.5f && throttle * Mathf.Sign(forwardSpeed) < -0.05f)
                deceleration = profile.brakePerKg * Mathf.Abs(throttle);
            return true;
        }

        // input eased, lock cut with speed but never below what the tyres need to bite
        void UpdateSteering(float steerInput, float forwardSpeed, float referenceSpeed, float dt)
        {
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(1f, referenceSpeed));
            bool turningIn = Mathf.Abs(steerInput) > Mathf.Abs(steerSmoothed) && steerInput * steerSmoothed >= 0f;
            float maxRate = turningIn ? profile.steerInRate : profile.steerOutRate;
            float wantedRate = Mathf.Clamp((steerInput - steerSmoothed) * profile.steerResponse, -maxRate, maxRate);
            bool settling = Mathf.Abs(wantedRate) < Mathf.Abs(steerTurnRate) || wantedRate * steerTurnRate < 0f;
            steerTurnRate = Mathf.MoveTowards(steerTurnRate, wantedRate, profile.steerRateRise * (settling ? 3f : 1f) * dt);
            steerSmoothed = Mathf.Clamp(steerSmoothed + steerTurnRate * dt, -1f, 1f);

            float lockAngle = MaxSteerAngle * Mathf.Lerp(1f, profile.highSpeedSteerShare, speedFactor);
            // at speed: path angle for steerLateralAccel plus the tyres' peak slip angle, else the tyres never reach their grip
            float speedSquared = forwardSpeed * forwardSpeed;
            if (speedSquared > 1f)
                lockAngle = Mathf.Min(lockAngle, Mathf.Atan(wheelbase * profile.steerLateralAccel / speedSquared) * Mathf.Rad2Deg + profile.peakSlipAngleDeg);
            float targetSteer = steerSmoothed * lockAngle;
            float steerRate = profile.steerSpeed * Mathf.Lerp(1f, 0.45f, speedFactor);
            SteerAngle = Mathf.SmoothDamp(SteerAngle, targetSteer, ref steerVelocity, profile.steerLag, steerRate, dt);
        }

        public float MaxSteerAngle { get; set; } = 32f;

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
                    // viscous lock (up to 3:1): torque moves from the faster wheel to the slower so the inside wheel doesn't flare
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

        // ESP: pulls yaw back when it exceeds the steering (or on sliding), holds drive back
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
            Vector3 turn = hullUp * (-error * profile.espYawGain * AssistScale);
            body.AddTorque(turn, ForceMode.Acceleration);
            stepTurn += turn;
            return brakeForce * profile.espBrakeShare * AssistScale;
        }

        // tyres are far stiffer than the rest: solved once per step the force overshoots and shakes the car apart,
        // capping it cuts grip and lets a braked car creep. So substep at ~1 kHz, carrying hull velocity between
        // substeps from tyre forces plus everything else (AddedForce), then hand one force and torque to the engine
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

        // wheel inertia as a mass at the tread; a driven wheel on throttle adds the driveline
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

        // m/s. On the road the air thins from 100 km/h up, so the cars top out near 200, and thickens past that:
        // nitro, a tow and a downhill go only a little over it.
        const float ThinAirFrom = 28f, ThinAirFull = 40f, WallFrom = 55f, WallFull = 64f;
        const float ThinAir = 0.57f, WallAir = 2.2f; // shares of dragArea
        // held down over crests at speed (m/s²), and in the air pulled down so a jump goes no further than one taken at JumpSpeed
        const float RoadHold = 4f, JumpSpeed = 48f, MaxJumpPull = 0.4f;
        bool stuntRoad; // the last road under the wheels was a stunt one: loops and their jumps keep the plain air

        /// <summary>Share of the drag area that meets a car on the road at <paramref name="speed"/> (m/s).</summary>
        public static float RoadAirShare(float speed) => speed < WallFrom
            ? Mathf.Lerp(1f, ThinAir, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ThinAirFrom, ThinAirFull, speed)))
            : Mathf.Lerp(ThinAir, WallAir, Mathf.InverseLerp(WallFrom, WallFull, speed));

        /// <summary>Extra fall (m/s²) of a car in the air at <paramref name="speed"/> (m/s, level).</summary>
        public static float JumpPull(float speed) =>
            Mathf.Clamp(speed * speed / (JumpSpeed * JumpSpeed) - 1f, 0f, MaxJumpPull) * UnityEngine.Physics.gravity.magnitude;

        const float StuntBendTime = 0.05f;  // s: the road's bend, read off the wheels' normals, is smoothed over its facets
        const float MostStuntPress = 16f;
        float stuntBend;                    // 1/m, hollow road positive

        // a loop presses the car down with many times its weight (its bend at speed, and the pull that holds the car on): more than springs made for a road
        // carry, and squeezed flat the body rides on the road and its nose digs in. So on a stunt road they get help with that load, and it sits as on the flat
        float StuntPress(Vector3 hullUp, Vector3 hullForward, float forwardSpeed, Vector3 stuntAcceleration, bool onStuntSurface, float dt)
        {
            if (!onStuntSurface)
            {
                stuntBend = 0f;
                return 1f;
            }
            Vector3 front = Vector3.zero, rear = Vector3.zero;
            foreach (var wheel in wheels)
            {
                if (!wheel.IsGrounded) continue;
                if (wheel.LocalCenter.z > body.centerOfMass.z) front += wheel.GroundNormal;
                else rear += wheel.GroundNormal;
            }
            float bend = front == Vector3.zero || rear == Vector3.zero ? 0f
                : Vector3.Dot(rear.normalized - front.normalized, hullForward) / Mathf.Max(1f, wheelbase);
            stuntBend = Mathf.Lerp(stuntBend, bend, 1f - Mathf.Exp(-dt / StuntBendTime));
            float gravity = UnityEngine.Physics.gravity.magnitude;
            float load = forwardSpeed * forwardSpeed * stuntBend - Vector3.Dot(stuntAcceleration + UnityEngine.Physics.gravity, hullUp);
            return Mathf.Clamp(load / gravity, 1f, MostStuntPress);
        }

        /// <summary>Top speed on the road as a share of the car's own (1: untouched): the air of a higher speed, so the pull away and the bends stay as they are.</summary>
        public float TopSpeedShare { get; set; } = 1f;

        /// <summary>The air's push against a car on the road (N) for its drag area. With power the same, drive and air meet at <paramref name="share"/> of the speed they met at.</summary>
        public static float RoadAir(float speed, float dragArea, float share)
        {
            float felt = speed / share;
            return 0.5f * 1.225f * dragArea * RoadAirShare(felt) * felt * felt / share;
        }

        // aero drag ~ speed squared, rolling resistance constant; downforce adds grip with speed
        void ApplyDriveResistance(Vector3 hullUp, bool onStuntSurface)
        {
            bool onRoad = GroundedCount >= 2;
            if (onRoad || onStuntSurface) stuntRoad = onStuntSurface;
            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.01f) return;

            float aero = onRoad && !stuntRoad ? RoadAir(speed, profile.dragArea, TopSpeedShare) : 0.5f * 1.225f * profile.dragArea * speed * speed;
            float rolling = profile.rollingResistance * body.mass * UnityEngine.Physics.gravity.magnitude * Mathf.Clamp01(speed / 0.5f);
            Vector3 resistance = -velocity / speed * (aero + rolling);
            body.AddForce(resistance);
            AddedForce(resistance, body.worldCenterOfMass);

            Vector3 down = -hullUp * (0.5f * 1.225f * profile.downforceArea * speed * speed);
            if (onRoad && !stuntRoad) down -= hullUp * (body.mass * RoadHold * Mathf.InverseLerp(ThinAirFull, WallFrom, speed));
            else if (GroundedCount == 0 && !stuntRoad)
                down += Vector3.down * (body.mass * JumpPull(Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude));
            body.AddForce(down);
            AddedForce(down, body.worldCenterOfMass);
        }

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

        // small capsule per wheel along its axle (55% of the tyre): clear of the ground on the springs, only stops
        // the hull dropping through; a tyre-sized one would sit in the ground and launch the car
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

        // all grip comes from the tyres; collider friction on ground or walls would drag or pull the car sideways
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

        // between the wheels, centerOfMassAboveAxles up; in the body's own frame (root unscaled) so it holds while moving
        void PlaceCenterOfMass()
        {
            if (wheels.Length == 0) return;
            Vector3 centroid = Vector3.zero;
            foreach (var wheel in wheels) centroid += wheel.LocalCenter;
            centroid /= wheels.Length;
            body.centerOfMass = centroid + Vector3.up * profile.centerOfMassAboveAxles;
        }

        // solid box inertia: collider shapes (hull plus bump stops) make it turn and roll wrong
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

        // pairs each wheel with the closest one on the other side along Z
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
