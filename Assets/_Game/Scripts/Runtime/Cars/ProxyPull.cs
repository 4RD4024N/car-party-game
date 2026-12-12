using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// How another player's car, while it is a real body here (CarController.Loose), is led back to where its owner has it:
    /// by forces, let go in a crash and taken hold of again little by little, never by placing it.
    /// </summary>
    public static class ProxyPull
    {
        /// <summary>Hold while the cars touch: enough to keep it from wandering, weak enough that it gives way.</summary>
        public const float TouchingHold = 0.1f;
        const float TouchTail = 0.05f;      // s after the last touch before the hold grows
        const float RegainTime = 0.35f;     // s for it to grow to full
        const float CatchUpTime = 0.2f;     // s an error is closed in, held in full
        const float MaxCatchUpSpeed = 8f;   // m/s
        const float MaxCatchUpTurn = 4f;    // rad/s
        const float Response = 0.05f;       // s for the velocity to follow, held in full
        const float MaxPull = 80f;          // m/s², held in full
        const float MaxTwist = 60f;         // rad/s², held in full
        const float HeightSlack = 0.3f;     // m: the suspension's business up to here
        const float TiltSlack = 15f;        // degrees: likewise

        /// <summary>
        /// 0 (free) .. 1 (held to its owner's movement). Free until <paramref name="crashUntil"/>: before that the owner's
        /// states cannot show the crash yet and would drag the car back through it.
        /// </summary>
        public static float Hold(float now, float touchedAt, float crashUntil)
        {
            if (now < crashUntil) return 0f;
            float since = now - Mathf.Max(touchedAt, crashUntil) - TouchTail;
            return Mathf.Lerp(TouchingHold, 1f, Mathf.SmoothStep(0f, 1f, since / RegainTime));
        }

        /// <summary>Velocity change this step toward the owner's movement.</summary>
        public static Vector3 Push(Vector3 velocity, Vector3 toGoal, Vector3 goalVelocity, float hold, float dt)
        {
            if (hold <= 0f) return Vector3.zero;
            Vector3 change = goalVelocity + Vector3.ClampMagnitude(toGoal / CatchUpTime, MaxCatchUpSpeed) - velocity;
            if (Mathf.Abs(toGoal.y) < HeightSlack) change.y = 0f;
            change *= hold * (1f - Mathf.Exp(-dt / Response));
            return Vector3.ClampMagnitude(change, MaxPull * hold * dt);
        }

        /// <summary>Spin change (rad/s, world) this step toward the owner's heading, and toward its tilt where that is far off (one lies over, the other not).</summary>
        public static Vector3 Twist(Quaternion rotation, Vector3 spin, Quaternion goal, float goalYawRate, float hold, float dt)
        {
            if (hold <= 0f) return Vector3.zero;
            Vector3 up = rotation * Vector3.up, goalUp = goal * Vector3.up;
            Vector3 change = Vector3.zero;
            float tilt = Vector3.Angle(up, goalUp);
            if (tilt > TiltSlack)
            {
                Vector3 axis = Vector3.Cross(up, goalUp);
                // exactly upside down: any way round, its own length
                axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : rotation * Vector3.forward;
                change = axis * Mathf.Min(tilt * Mathf.Deg2Rad / CatchUpTime, MaxCatchUpTurn) - spin;
                change.y = 0f;
            }
            // a car lying over has no heading to speak of
            if (up.y > 0.5f && goalUp.y > 0.5f)
            {
                Vector3 nose = rotation * Vector3.forward, goalNose = goal * Vector3.forward;
                float off = Mathf.DeltaAngle(Mathf.Atan2(nose.x, nose.z) * Mathf.Rad2Deg,
                    Mathf.Atan2(goalNose.x, goalNose.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                change.y = goalYawRate * Mathf.Deg2Rad + Mathf.Clamp(off / CatchUpTime, -MaxCatchUpTurn, MaxCatchUpTurn) - spin.y;
            }
            change *= hold * (1f - Mathf.Exp(-dt / Response));
            return Vector3.ClampMagnitude(change, MaxTwist * hold * dt);
        }
    }
}
