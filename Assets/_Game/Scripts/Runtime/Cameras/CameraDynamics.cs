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

        public float Fov { get; private set; } = 60f;
        /// <summary>The player's chosen field of view at rest (the settings page; 60 is the game's own).</summary>
        public float RestFov => baseFov + (GraphicsOptions.FieldOfView.Value - 60f);
        public float Pushback { get; private set; }
        public Vector3 Kick { get; private set; }
        public float SpeedRatio { get; private set; }
        float fovVelocity, pushVelocity, acceleration, previousSpeed, impactCooldown, speedRatioVelocity;
        Vector3 previousVelocity, kickVelocity;
        bool wasBraking;

        public void Reset(Vector3 velocity, Quaternion heading)
        {
            previousVelocity = velocity;
            previousSpeed = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            SpeedRatio = Mathf.InverseLerp(10f, Mathf.Max(11f, fullFovSpeed), Mathf.Max(0f, Vector3.Dot(heading * Vector3.forward, velocity)));
            Fov = RestFov;
            Pushback = fovVelocity = pushVelocity = acceleration = impactCooldown = speedRatioVelocity = 0f;
            Kick = kickVelocity = Vector3.zero;
            wasBraking = false;
        }

        public void Step(Vector3 velocity, Quaternion heading, float throttle, bool handbrake, float dt)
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
            float desiredFov = Mathf.Lerp(RestFov, RestFov + (maxFov - baseFov), Mathf.SmoothStep(0f, 1f, SpeedRatio));
            Fov = Mathf.SmoothDamp(Fov, desiredFov, ref fovVelocity, fovSmoothTime, Mathf.Infinity, dt);

            float drive = Mathf.Clamp01(Mathf.Max(0f, acceleration) / 16f + Mathf.Max(0f, throttle) * 0.15f);
            float pull = braking || reversing ? -brakePull
                : acceleration < -1f ? -brakePull * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-acceleration / 12f))
                : maxPushback * Mathf.SmoothStep(0f, 1f, drive);
            Pushback = Mathf.SmoothDamp(Pushback, pull, ref pushVelocity, pushSmoothTime, Mathf.Infinity, dt);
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
            float strength = speedVibration * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, SpeedRatio));
            float t = time * 32f;
            return new Vector3(Mathf.PerlinNoise(t, 0.2f) - 0.5f,
                Mathf.PerlinNoise(0.8f, t) - 0.5f, Mathf.PerlinNoise(t, 0.9f) - 0.5f) * (2f * strength);
        }
    }
}
