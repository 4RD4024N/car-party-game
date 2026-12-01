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

        /// <summary>How far from <paramref name="from"/> along <paramref name="direction"/> the camera can sit, up to
        /// <paramref name="wanted"/>. Cars never block (they pass in front all the time); triggers neither.</summary>
        public static float ClearDistance(Vector3 from, Vector3 direction, float wanted, float minimum = 1.5f)
        {
            int count = Physics.SphereCastNonAlloc(from, Radius, direction, Hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            float clear = wanted;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.distance <= 0f) continue; // Started inside it (the car's own body): not a wall.
                var body = hit.collider.attachedRigidbody;
                if (body && body.GetComponent<CarController>()) continue;
                if (hit.collider.GetComponent<CameraPassThrough>()) continue; // unseen: nothing to keep the view clear of
                clear = Mathf.Min(clear, hit.distance - Radius);
            }
            return Mathf.Clamp(clear, Mathf.Min(minimum, wanted), wanted);
        }
    }

    [Serializable]
    public class CameraLook
    {
        public float sensitivity = 0.15f;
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
                idleTime = yawVelocity = pitchVelocity = 0f;
                // The player's sensitivity and up-down choice (the settings page).
                float turn = sensitivity * GraphicsOptions.LookSensitivity.Value;
                float vertical = GraphicsOptions.InvertLook.Value > 0f ? -1f : 1f;
                Yaw = Mathf.DeltaAngle(0f, Yaw + delta.x * turn);
                Pitch = Mathf.Clamp(Pitch - delta.y * turn * vertical, -30f, 55f);
                return;
            }
            idleTime += dt;
            float returnTime = Mathf.Min(dt, Mathf.Max(0f, idleTime - idleDelay));
            if (returnTime <= 0f) return;
            Yaw = Mathf.DeltaAngle(0f, Mathf.SmoothDampAngle(Yaw, 0f, ref yawVelocity, recenterSmoothTime, Mathf.Infinity, returnTime));
            Pitch = Mathf.SmoothDamp(Pitch, 0f, ref pitchVelocity, recenterSmoothTime, Mathf.Infinity, returnTime);
        }
    }

    /// <summary>Bounded, frame-rate independent driving feedback. Samples owner and proxy velocities alike.</summary>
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

        // ---- The hit pulse (Impact.ImpactFeel): a quick widening of the lens, shared by every car camera ----
        static float pulseDegrees, pulseStart = -10f, pulseLength = 0.1f;

        /// <summary>
        /// Widens the lens by <paramref name="degrees"/> for <paramref name="seconds"/> (in at once, out smoothly): the
        /// "moment" of a big crash. A stronger pulse replaces a weaker one still running.
        /// </summary>
        public static void Pulse(float degrees, float seconds)
        {
            if (!float.IsFinite(degrees) || !float.IsFinite(seconds) || seconds <= 0f) return;
            if (degrees < PulseFov) return;
            pulseDegrees = degrees;
            pulseLength = seconds;
            pulseStart = Time.unscaledTime;
        }

        /// <summary>Degrees the hit pulse adds to the lens now (0 when none).</summary>
        public static float PulseFov
        {
            get
            {
                float t = (Time.unscaledTime - pulseStart) / pulseLength;
                if (t < 0f || t >= 1f) return 0f;
                return pulseDegrees * (1f - t) * (1f - t);
            }
        }
        // ---- The landing dip (Fx.CarFx): the camera drops with the car as it lands, springs back with a small overshoot ----
        static float landDepth, landStart = -10f;
        const float LandDropTime = 0.08f, LandSettleTime = 0.38f;

        /// <summary>
        /// The watched car landed, <paramref name="hard"/> 0 (a hop) .. 1 (a big drop): the camera sinks with it and
        /// nods, then springs back. A harder landing still playing is not cut short by a softer one.
        /// </summary>
        public static void Land(float hard)
        {
            if (!float.IsFinite(hard) || hard <= 0f) return;
            float depth = Mathf.Lerp(0.05f, 0.34f, Mathf.Clamp01(hard));
            if (depth < LandDip) return;
            landDepth = depth;
            landStart = Time.unscaledTime;
        }

        /// <summary>How far (m) the landing dip has the camera sunk now: + down, a little - on the way back up.</summary>
        public static float LandDip
        {
            get
            {
                float x = Time.unscaledTime - landStart;
                if (x < 0f || x >= LandDropTime + LandSettleTime) return 0f;
                if (x < LandDropTime) return landDepth * Mathf.SmoothStep(0f, 1f, x / LandDropTime);
                float u = (x - LandDropTime) / LandSettleTime;
                return landDepth * Mathf.Cos(u * Mathf.PI * 1.25f) * (1f - u) * (1f - u);
            }
        }

        /// <summary>The player's chosen field of view at rest (the settings page; 60 is the game's own).</summary>
        public float RestFov => baseFov + (GraphicsOptions.FieldOfView.Value - 60f);
        public float Pushback { get; private set; }
        public Vector3 Kick { get; private set; }
        public float SpeedRatio { get; private set; }
        /// <summary>0 below ~68% of the car's top speed .. 1 near top speed, smoothed for high-speed sway.</summary>
        public float TopSpeedRatio { get; private set; }
        /// <summary>0 at rest or off the brakes .. 1 while actively braking from road speed.</summary>
        public float BrakeRatio { get; private set; }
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
            BrakeRatio = 0f;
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
            bool braking = speed > 2f && (handbrake || throttle * forwardSpeed < -0.5f);
            // Reverse motion never widens the lens or pushes the camera away.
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
            float pull = braking || reversing ? -brakePull
                : throttle <= 0.05f && acceleration < -1f ? -brakePull * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-acceleration / 12f))
                : maxPushback * Mathf.SmoothStep(0f, 1f, drive);
            Pushback = Mathf.SmoothDamp(Pushback, pull, ref pushVelocity, braking ? 0.26f : pushSmoothTime, Mathf.Infinity, dt);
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

        /// <summary>Progressive, non-repeating aerodynamic weave that builds as the car approaches its top speed.</summary>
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

        /// <summary>Progressive, non-repeating angular weave (degrees) that builds as the car approaches its top speed.</summary>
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

        /// <summary>Continuous camera shudder and weight-transfer weave while actively braking from road speed.</summary>
        public Vector3 BrakeSwayOffset(float time)
        {
            float b = Mathf.Clamp01(BrakeRatio);
            if (b <= 1e-3f) return Vector3.zero;
            float x = 0.55f * Mathf.Sin(time * 8.5f) + 0.45f * (Mathf.PerlinNoise(time * 5.5f, 0.31f) - 0.5f) * 2f;
            float y = 0.60f * Mathf.Sin(time * 11.8f + 0.8f) + 0.40f * (Mathf.PerlinNoise(0.73f, time * 7.2f) - 0.5f) * 2f;
            float z = 0.50f * Mathf.Sin(time * 14.2f + 0.3f);
            return new Vector3(x * 0.011f, y * 0.008f, z * 0.006f) * b;
        }

        /// <summary>Continuous forward nose-dive lean and subtle braking wobble (degrees) while braking continues.</summary>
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
