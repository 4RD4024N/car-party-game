using System;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>Keeps a camera in front of terrain and buildings between it and what it looks at.</summary>
    public static class CameraOcclusion
    {
        const float Radius = 0.4f;
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>How far along direction the camera can sit, up to wanted. Cars and triggers never block.</summary>
        public static float ClearDistance(Vector3 from, Vector3 direction, float wanted, float minimum = 1.5f)
        {
            int count = Physics.SphereCastNonAlloc(from, Radius, direction, Hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            float clear = wanted;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.distance <= 0f) continue; // started inside it (own body)
                var body = hit.collider.attachedRigidbody;
                if (body && body.GetComponent<CarController>()) continue;
                if (hit.collider.GetComponent<CameraPassThrough>()) continue;
                clear = Mathf.Min(clear, hit.distance - Radius);
            }
            return Mathf.Clamp(clear, Mathf.Min(minimum, wanted), wanted);
        }
    }

    /// <summary>
    /// Keeps a following camera from falling far behind as the car speeds up. The smoothing that steadies it leaves it behind by
    /// about speed times its time: 3 m at 165 km/h, a third of the whole distance. Most of that is given back here.
    /// </summary>
    public struct ChaseTrail
    {
        /// <summary>Share of the camera's own distance it falls behind at most.</summary>
        const float Room = 0.07f;
        // eased: in a crash the camera carries on a little past the car's stop instead of stopping dead with it
        const float EaseTime = 0.06f;

        float lead, leadVelocity;

        /// <summary>How much of a lag (m, minus: reversing) stays: about all of it at a crawl, then less and less, never past Room.</summary>
        public static float Kept(float lag, float distance)
        {
            float room = Mathf.Max(0.01f, distance * Room);
            return lag * room / (Mathf.Abs(lag) + room);
        }

        /// <summary>How far (m) to move the view up after the car this frame.</summary>
        public float Step(float lag, float distance, float dt)
        {
            if (dt > 0f) lead = Mathf.SmoothDamp(lead, lag - Kept(lag, distance), ref leadVelocity, EaseTime, Mathf.Infinity, dt);
            return lead;
        }
    }

    [Serializable]
    public class CameraLook
    {
        public float sensitivity = 0.15f;
        [Tooltip("Degrees per second with the pad's right stick pushed all the way: sideways, up and down.")]
        public Vector2 stickSpeed = new(170f, 90f);
        public float idleDelay = 1.5f;
        public float recenterSmoothTime = 0.6f;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        float idleTime, yawVelocity, pitchVelocity;

        public void Reset() { Yaw = Pitch = idleTime = yawVelocity = pitchVelocity = 0f; }

        public void Step(Vector2 delta, float dt)
        {
            if (delta.sqrMagnitude > 0.01f)
            {
                Turn(delta * sensitivity);
                return;
            }
            idleTime += dt;
            float returnTime = Mathf.Min(dt, Mathf.Max(0f, idleTime - idleDelay));
            if (returnTime <= 0f) return;
            Yaw = Mathf.DeltaAngle(0f, Mathf.SmoothDampAngle(Yaw, 0f, ref yawVelocity, recenterSmoothTime, Mathf.Infinity, returnTime));
            Pitch = Mathf.SmoothDamp(Pitch, 0f, ref pitchVelocity, recenterSmoothTime, Mathf.Infinity, returnTime);
        }

        /// <summary>The pad's right stick: how far it is pushed is how fast the view turns, finer near the middle.</summary>
        public void StepStick(Vector2 stick, float dt) => Turn(Vector2.Scale(stick * stick.magnitude, stickSpeed) * dt);

        void Turn(Vector2 degrees)
        {
            idleTime = yawVelocity = pitchVelocity = 0f;
            degrees *= GraphicsOptions.LookSensitivity.Value;
            float vertical = GraphicsOptions.InvertLook.Value > 0f ? -1f : 1f;
            Yaw = Mathf.DeltaAngle(0f, Yaw + degrees.x);
            Pitch = Mathf.Clamp(Pitch - degrees.y * vertical, -30f, 55f);
        }
    }

    /// <summary>Bounded, frame-rate independent driving feedback; samples owner and proxy velocities alike.</summary>
    [Serializable]
    public class DrivingCameraMotion
    {
        public float baseFov = 60f;
        public float maxFov = 68f;
        [Tooltip("Speed in metres per second at maximum FOV (65 = 234 km/h).")]
        public float fullFovSpeed = 65f;
        public float fovSmoothTime = 0.8f;
        public float maxPushback = 0.65f;
        public float brakePull = 0.3f;
        public float pushSmoothTime = 0.6f;
        public float speedVibration = 0.012f;
        [Tooltip("Subtle low-frequency camera weave (metres and roll degrees) when the car approaches its top speed.")]
        public float highSpeedSway = 0.062f;
        public float highSpeedSwayRoll = 0.68f;

        public float Fov { get; private set; } = 60f;

        // hit pulse (Impact.ImpactFeel), shared by every car camera
        static float pulseDegrees, pulseStart = -10f, pulseLength = 0.1f;

        /// <summary>Widens the lens by degrees for seconds; a stronger pulse replaces a weaker one still running.</summary>
        public static void Pulse(float degrees, float seconds)
        {
            if (!float.IsFinite(degrees) || !float.IsFinite(seconds) || seconds <= 0f) return;
            if (degrees < PulseFov) return;
            pulseDegrees = degrees;
            pulseLength = seconds;
            pulseStart = FilmClock.Now;
        }

        public static float PulseFov
        {
            get
            {
                float t = (FilmClock.Now - pulseStart) / pulseLength;
                if (t < 0f || t >= 1f) return 0f;
                return pulseDegrees * (1f - t) * (1f - t);
            }
        }
        // landing dip (Fx.CarFx): camera drops with the car, springs back with a small overshoot
        static float landDepth, landStart = -10f;
        const float LandDropTime = 0.08f, LandSettleTime = 0.38f;

        /// <summary>The watched car landed, hard 0 (hop) to 1 (big drop): camera sinks, nods, springs back.</summary>
        public static void Land(float hard)
        {
            if (!float.IsFinite(hard) || hard <= 0f) return;
            float depth = Mathf.Lerp(0.05f, 0.34f, Mathf.Clamp01(hard));
            if (depth < LandDip) return;
            landDepth = depth;
            landStart = FilmClock.Now;
        }

        /// <summary>How far (m) the landing dip has the camera sunk now: + down, a little - on the way back up.</summary>
        public static float LandDip
        {
            get
            {
                float x = FilmClock.Now - landStart;
                if (x < 0f || x >= LandDropTime + LandSettleTime) return 0f;
                if (x < LandDropTime) return landDepth * Mathf.SmoothStep(0f, 1f, x / LandDropTime);
                float u = (x - LandDropTime) / LandSettleTime;
                return landDepth * Mathf.Cos(u * Mathf.PI * 1.25f) * (1f - u) * (1f - u);
            }
        }

        /// <summary>The player's chosen resting FOV; 60 is the game's own.</summary>
        public float RestFov => baseFov + (GraphicsOptions.FieldOfView.Value - 60f);
        public float Pushback { get; private set; }
        public Vector3 Kick { get; private set; }
        public float SpeedRatio { get; private set; }
        /// <summary>0 below ~68% of the car's top speed .. 1 near top speed, smoothed for high-speed sway.</summary>
        public float TopSpeedRatio { get; private set; }
        /// <summary>0 at rest or off the brakes .. 1 while actively braking from road speed.</summary>
        public float BrakeRatio { get; private set; }
        /// <summary>0 .. 1: pulling away hard from low speed. Quick to come, slow to go, gone by itself as the car gets going.</summary>
        public float Surge { get; private set; }
        const float SurgeFrom = 2f, SurgeFull = 7.5f;           // m/s² of pull
        const float SurgeSlow = 9f, SurgeOver = 27f;            // m/s: whole up to the first, none past the second
        float surgeVelocity, pull;
        float fovVelocity, pushVelocity, acceleration, previousSpeed, impactCooldown, speedRatioVelocity, topSpeedRatioVelocity, brakeRatioVelocity;
        Vector3 previousVelocity, kickVelocity;
        bool wasBraking;

        public void Reset(Vector3 velocity, Quaternion heading, float carTopSpeed = 0f)
        {
            previousVelocity = velocity;
            previousSpeed = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            float forwardSpeed = Mathf.Max(0f, Vector3.Dot(heading * Vector3.forward, velocity));
            SpeedRatio = Mathf.InverseLerp(10f, Mathf.Max(11f, fullFovSpeed), forwardSpeed);
            float topRef = carTopSpeed > 1f ? carTopSpeed : fullFovSpeed;
            float swayStart = carTopSpeed > 32f ? 25f : topRef * 0.62f;
            TopSpeedRatio = Mathf.InverseLerp(swayStart, Mathf.Max(swayStart + 1f, topRef * 0.96f), forwardSpeed);
            BrakeRatio = Surge = surgeVelocity = pull = 0f;
            Fov = RestFov;
            Pushback = fovVelocity = pushVelocity = acceleration = impactCooldown = speedRatioVelocity = topSpeedRatioVelocity = brakeRatioVelocity = 0f;
            Kick = kickVelocity = Vector3.zero;
            wasBraking = false;
        }

        public void Step(Vector3 velocity, Quaternion heading, float throttle, bool handbrake, float dt, float carTopSpeed = 0f)
        {
            if (dt <= 0f) return;
            float speed = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            float forwardSpeed = Vector3.Dot(heading * Vector3.forward, velocity);
            float measuredAcceleration = Mathf.Clamp((speed - previousSpeed) / dt, -40f, 25f);
            acceleration = Mathf.Lerp(acceleration, measuredAcceleration, 1f - Mathf.Exp(-dt / 0.4f));
            pull = Mathf.Lerp(pull, measuredAcceleration, 1f - Mathf.Exp(-dt / 0.1f));
            float surge = throttle > 0.3f && forwardSpeed > 0.2f
                ? Mathf.InverseLerp(SurgeFrom, SurgeFull, pull) * Mathf.InverseLerp(SurgeOver, SurgeSlow, forwardSpeed) : 0f;
            Surge = Mathf.SmoothDamp(Surge, surge, ref surgeVelocity, surge > Surge ? 0.13f : 0.45f, Mathf.Infinity, dt);
            bool braking = speed > 2f && (handbrake || throttle * forwardSpeed < -0.5f);
            bool reversing = forwardSpeed < -0.4f || (throttle < -0.05f && forwardSpeed < 0.5f);
            float desiredSpeedRatio = Mathf.InverseLerp(10f, Mathf.Max(11f, fullFovSpeed), Mathf.Max(0f, forwardSpeed));
            SpeedRatio = Mathf.SmoothDamp(SpeedRatio, desiredSpeedRatio, ref speedRatioVelocity, 0.45f, Mathf.Infinity, dt);
            float topRef = carTopSpeed > 1f ? carTopSpeed : fullFovSpeed;
            float swayStart = carTopSpeed > 32f ? 25f : topRef * 0.62f;
            float desiredTopRatio = reversing ? 0f : Mathf.InverseLerp(swayStart, Mathf.Max(swayStart + 1f, topRef * 0.96f), Mathf.Max(0f, forwardSpeed));
            TopSpeedRatio = Mathf.SmoothDamp(TopSpeedRatio, desiredTopRatio, ref topSpeedRatioVelocity, 0.24f, Mathf.Infinity, dt);
            float desiredBrakeRatio = braking ? Mathf.Clamp01(Mathf.InverseLerp(2.5f, 26f, speed)) : 0f;
            BrakeRatio = Mathf.SmoothDamp(BrakeRatio, desiredBrakeRatio, ref brakeRatioVelocity,
                desiredBrakeRatio > BrakeRatio ? 0.18f : 0.28f, Mathf.Infinity, dt);
            float desiredFov = Mathf.Lerp(RestFov, RestFov + (maxFov - baseFov), Mathf.SmoothStep(0f, 1f, SpeedRatio));
            Fov = Mathf.SmoothDamp(Fov, desiredFov, ref fovVelocity, fovSmoothTime, Mathf.Infinity, dt);

            float drive = Mathf.Clamp01(Mathf.Max(0f, acceleration) / 16f + Mathf.Max(0f, throttle) * 0.15f);
            float wanted = braking || reversing ? -brakePull
                : throttle <= 0.05f && acceleration < -1f ? -brakePull * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-acceleration / 12f))
                : maxPushback * Mathf.SmoothStep(0f, 1f, drive);
            Pushback = Mathf.SmoothDamp(Pushback, wanted, ref pushVelocity, braking ? 0.26f : pushSmoothTime, Mathf.Infinity, dt);
            impactCooldown = Mathf.Max(0f, impactCooldown - dt);
            Vector3 delta = Vector3.ProjectOnPlane(velocity - previousVelocity, Vector3.up);
            if (delta.magnitude > 3f && delta.magnitude / dt > 35f && impactCooldown <= 0f)
            {
                Kick = Vector3.ClampMagnitude(Kick - Quaternion.Inverse(heading) * delta * 0.015f, 0.2f);
                impactCooldown = 0.18f;
            }
            if (braking && !wasBraking)
                Kick = Vector3.ClampMagnitude(Kick + new Vector3(0f, -0.015f, 0.045f) * Mathf.Clamp01(speed / 15f), 0.2f);
            Kick = Vector3.SmoothDamp(Kick, Vector3.zero, ref kickVelocity, 0.22f, Mathf.Infinity, dt);
            previousVelocity = velocity;
            previousSpeed = speed;
            wasBraking = braking;
        }

        public Vector3 Vibration(float time)
        {
            float ratio = Mathf.Max(Mathf.InverseLerp(0.70f, 1f, SpeedRatio), TopSpeedRatio * 0.85f);
            float strength = speedVibration * Mathf.SmoothStep(0f, 1f, ratio);
            float t = time * 32f;
            return new Vector3(Mathf.PerlinNoise(t, 0.2f) - 0.5f,
                Mathf.PerlinNoise(0.8f, t) - 0.5f, Mathf.PerlinNoise(t, 0.9f) - 0.5f) * (2f * strength);
        }

        /// <summary>Non-repeating aero weave that builds toward top speed.</summary>
        public Vector3 SwayOffset(float time)
        {
            float r = Mathf.Clamp01(TopSpeedRatio);
            float blend = r * (0.38f + 0.62f * r);
            if (blend <= 1e-4f) return Vector3.zero;
            float t = time * 1.25f;
            float noiseX = (Mathf.PerlinNoise(t * 1.45f, 0.17f) - 0.5f) * 1.35f;
            float noiseY = (Mathf.PerlinNoise(0.43f, t * 1.85f) - 0.5f) * 1.35f;
            float waveX = 0.55f * Mathf.Sin(t * 5.1f + Mathf.Sin(t * 1.4f) * 0.9f)
                        + 0.34f * Mathf.Sin(t * 11.9f + 0.9f);
            float waveY = 0.55f * Mathf.Sin(t * 6.5f + 1.4f)
                        + 0.34f * Mathf.Cos(t * 14.1f + Mathf.Sin(t * 2.1f) * 0.7f);
            float x = Mathf.Clamp(noiseX * 0.65f + waveX * 0.78f, -1f, 1f);
            float y = Mathf.Clamp(noiseY * 0.60f + waveY * 0.78f, -1f, 1f);
            float z = 0.32f * Mathf.Sin(t * 9.3f + 0.4f) * (Mathf.PerlinNoise(t * 2.3f, 0.7f) - 0.5f);
            return new Vector3(x * highSpeedSway, y * (highSpeedSway * 0.60f), z * (highSpeedSway * 0.38f)) * blend;
        }

        /// <summary>Angular version of the weave (degrees).</summary>
        public Vector3 SwayAngles(float time)
        {
            float r = Mathf.Clamp01(TopSpeedRatio);
            float blend = r * (0.38f + 0.62f * r);
            if (blend <= 1e-4f) return Vector3.zero;
            float t = time * 1.25f;
            float noiseRoll = (Mathf.PerlinNoise(t * 1.55f, 0.61f) - 0.5f) * 1.35f;
            float noisePitch = (Mathf.PerlinNoise(0.29f, t * 1.95f) - 0.5f) * 1.35f;
            float wave = 0.55f * Mathf.Sin(t * 5.1f + Mathf.Sin(t * 1.4f) * 0.9f)
                       + 0.34f * Mathf.Sin(t * 11.9f + 0.9f);
            float pitchWave = 0.55f * Mathf.Sin(t * 6.5f + 0.6f)
                            + 0.34f * Mathf.Cos(t * 13.3f + Mathf.Sin(t * 1.8f) * 0.65f);
            float roll = Mathf.Clamp(noiseRoll * 0.65f + wave * 0.78f, -1f, 1f);
            float pitch = Mathf.Clamp(noisePitch * 0.60f + pitchWave * 0.78f, -1f, 1f);
            return new Vector3(pitch * (highSpeedSwayRoll * 0.38f), roll * (highSpeedSwayRoll * 0.42f), -roll * highSpeedSwayRoll) * blend;
        }

        /// <summary>Shudder and weight-transfer weave while braking from road speed.</summary>
        public Vector3 BrakeSwayOffset(float time)
        {
            float b = Mathf.Clamp01(BrakeRatio);
            if (b <= 1e-3f) return Vector3.zero;
            float x = 0.55f * Mathf.Sin(time * 8.5f) + 0.45f * (Mathf.PerlinNoise(time * 5.5f, 0.31f) - 0.5f) * 2f;
            float y = 0.60f * Mathf.Sin(time * 11.8f + 0.8f) + 0.40f * (Mathf.PerlinNoise(0.73f, time * 7.2f) - 0.5f) * 2f;
            float z = 0.50f * Mathf.Sin(time * 14.2f + 0.3f);
            return new Vector3(x * 0.011f, y * 0.008f, z * 0.006f) * b;
        }

        /// <summary>Nose-dive lean and braking wobble (degrees).</summary>
        public Vector3 BrakeSwayAngles(float time)
        {
            float b = Mathf.Clamp01(BrakeRatio);
            if (b <= 1e-3f) return Vector3.zero;
            float pitch = 0.58f + 0.16f * Mathf.Sin(time * 9.8f) + 0.12f * (Mathf.PerlinNoise(time * 5.2f, 0.52f) - 0.5f) * 2f;
            float yaw = 0.12f * Mathf.Sin(time * 7.6f + 0.6f);
            float roll = 0.20f * Mathf.Sin(time * 8.5f + 1.1f) + 0.14f * (Mathf.PerlinNoise(0.19f, time * 5.8f) - 0.5f) * 2f;
            return new Vector3(pitch, yaw, roll) * b;
        }
    }
}
