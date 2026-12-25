using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>What something fixed to a car goes through (speed, push, turning), read from its own transform, so it works the same on
    /// remote cars and in the garage. Shared by the hat and the aerial.</summary>
    public struct RideFeel
    {
        public const float Gravity = 9.81f, MaxG = 6f;
        // remote cars move in network snapshot steps that would shake it
        const float Smoothing = 0.03f, TurnSmoothing = 0.05f;

        /// <summary>World velocity, smoothed acceleration, and how fast its turning about its own up axis changes (rad/s²).</summary>
        public Vector3 velocity, accel;
        public float yawAccel;

        Vector3 lastPosition, lastVelocity;
        Quaternion lastRotation;
        float yawRate;
        bool primed;

        /// <summary>False on the first frame, a teleport or a broken value: start from rest (a NaN vertex makes bloom flare over the screen).</summary>
        public bool Read(Transform at, float dt)
        {
            Vector3 position = at.position;
            Quaternion rotation = at.rotation;
            Vector3 now = (position - lastPosition) / dt;
            if (!primed || (position - lastPosition).sqrMagnitude > 25f || !Finite(now) || !Finite(accel) || !float.IsFinite(yawAccel))
            {
                primed = true;
                lastPosition = position;
                lastRotation = rotation;
                velocity = lastVelocity = accel = Vector3.zero;
                yawRate = yawAccel = 0f;
                return false;
            }
            Vector3 push = Vector3.ClampMagnitude((now - lastVelocity) / dt, MaxG * Gravity);
            accel = Vector3.Lerp(accel, push, 1f - Mathf.Exp(-dt / Smoothing));
            Vector3 ahead = Quaternion.Inverse(lastRotation) * (rotation * Vector3.forward);
            float share = 1f - Mathf.Exp(-dt / TurnSmoothing), before = yawRate;
            yawRate = Mathf.Lerp(yawRate, Mathf.Clamp(Mathf.Atan2(ahead.x, ahead.z) / dt, -12f, 12f), share);
            yawAccel = (yawRate - before) / dt;
            lastPosition = position;
            lastRotation = rotation;
            velocity = lastVelocity = now;
            return true;
        }

        /// <summary>-1..1, wandering at about the given pace (Hz).</summary>
        public static float Gust(float time, float pace, float seed) => Mathf.PerlinNoise(time * pace, seed) * 2f - 1f;

        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        public static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);
    }
}
