using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Carries a proxy on from its owner's newest state: a car turning at its yaw rate travels on an arc, not along the line
    /// it had at the state (that put it wide of every corner and side-on). Optionally its yaw rate moves toward what the
    /// owner's steering asks for and its speed falls under braking (<see cref="ProxyLead.SetDrive"/>).
    /// </summary>
    public static class ProxyMotion
    {
        /// <summary>Integration step, seconds (the physics step).</summary>
        public const float Step = 0.02f;
        const int MaxSteps = 32;

        /// <summary>
        /// Moves <paramref name="velocity"/> on for <paramref name="time"/> seconds turning at <paramref name="yawRate"/> (degrees/s,
        /// clockwise seen from above like Unity's yaw), which eases toward <paramref name="targetYawRate"/> over
        /// <paramref name="yawEase"/> seconds (0: held). Horizontal speed falls by <paramref name="deceleration"/> m/s², never
        /// below 0. The total turn is capped at <paramref name="maxTurn"/> degrees. Returns the displacement.
        /// </summary>
        public static Vector3 Advance(Vector3 velocity, float yawRate, float targetYawRate, float yawEase, float deceleration,
            float time, float maxTurn, out Vector3 endVelocity, out float turned, out float endYawRate)
        {
            endVelocity = velocity;
            turned = 0f;
            endYawRate = yawRate;
            if (!Finite(velocity))
            {
                endVelocity = Vector3.zero;
                return Vector3.zero;
            }
            if (!(time > 0f)) return Vector3.zero;
            if (!float.IsFinite(yawRate)) yawRate = endYawRate = 0f;
            if (!float.IsFinite(targetYawRate)) targetYawRate = yawRate;
            if (!float.IsFinite(deceleration) || deceleration < 0f) deceleration = 0f;
            maxTurn = Mathf.Max(0f, maxTurn);

            int steps = Mathf.Clamp(Mathf.CeilToInt(time / Step), 1, MaxSteps);
            float h = time / steps;
            float ease = yawEase > 0f ? 1f - Mathf.Exp(-h / yawEase) : 0f;
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            float vertical = velocity.y;
            Vector3 moved = Vector3.zero;
            float rate = yawRate;
            for (int i = 0; i < steps; i++)
            {
                rate += (targetYawRate - rate) * ease;
                float turn = Mathf.Clamp(turned + rate * h, -maxTurn, maxTurn) - turned;
                // midpoint: the step's travel along the heading halfway through its turn (exact on a circle to second order)
                Vector3 mid = Quaternion.AngleAxis(turn * 0.5f, Vector3.up) * flat;
                float speed = flat.magnitude;
                float slower = Mathf.Max(0f, speed - deceleration * h);
                float midScale = speed > 1e-4f ? (speed + slower) * 0.5f / speed : 0f;
                moved += mid * (midScale * h);
                flat = Quaternion.AngleAxis(turn, Vector3.up) * flat;
                flat = speed > 1e-4f ? flat * (slower / speed) : Vector3.zero;
                turned += turn;
            }
            moved.y = vertical * time;
            endVelocity = new Vector3(flat.x, vertical, flat.z);
            endYawRate = rate;
            return moved;
        }

        /// <summary>
        /// How much of a car's yaw rate its path follows, 0..1: gripping, the path turns with the nose; sliding or spinning (the
        /// travel far off the body's axis, either way along it), the nose turns and the path does not.
        /// </summary>
        public static float PathFollowsYaw(Vector3 velocity, float yawDegrees)
        {
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude < 1f) return 0f;
            Vector3 forward = Quaternion.Euler(0f, yawDegrees, 0f) * Vector3.forward;
            float along = Mathf.Abs(Vector3.Dot(flat.normalized, forward));
            float slip = Mathf.Acos(Mathf.Clamp01(along)) * Mathf.Rad2Deg;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SlideFrom, SlideFull, slip));
        }

        /// <summary>Slip angle (degrees) from which a car counts as sliding, and fully so.</summary>
        public const float SlideFrom = 20f, SlideFull = 40f;

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
