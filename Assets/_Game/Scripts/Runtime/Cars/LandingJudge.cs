using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Judges touchdowns after real air time as clean or bad. Uses only state every machine sees, so proxies judge alike.</summary>
    public struct LandingJudge
    {
        // seconds airborne before a touchdown counts: a kerb hop is not a landing
        public const float MinAirTime = 0.4f;
        // seconds from first wheel down by which all (or all but one) must be down
        public const float Window = 0.25f;
        // car up vs world up at first touch and when judged; 0.7 is ~45 degrees so ramp slopes count
        public const float MinUp = 0.7f;
        // max pitch/roll rate (rad/s) left after a clean landing
        public const float MaxTiltRate = 3f;

        public enum Verdict { None, Clean, Bad }

        float airTime, window, fall, firstUp;
        bool touching;
        int peak;
        Vector3 airVelocity;

        public Vector3 AirVelocity => airVelocity;
        public float AirTime => airTime;

        /// <summary>localSpin: x pitch, z roll. On a verdict strength runs 0 (ramp hop) to 1 (long drop at speed).</summary>
        public Verdict Step(float dt, int grounded, int wheels, Vector3 up, Vector3 velocity, Vector3 localSpin, out float strength)
        {
            strength = 0f;
            if (grounded <= 0)
            {
                // a bounce off the first wheel only postpones judging
                touching = false;
                airTime += dt;
                fall = Mathf.Max(fall, -velocity.y);
                airVelocity = velocity;
                return Verdict.None;
            }
            if (!touching)
            {
                if (airTime < MinAirTime)
                {
                    airTime = fall = 0f;
                    return Verdict.None;
                }
                touching = true;
                window = 0f;
                peak = 0;
                firstUp = Vector3.Dot(up, Vector3.up);
            }
            else window += dt;
            peak = Mathf.Max(peak, grounded);

            bool allDown = grounded >= wheels;
            if (!allDown && window < Window) return Verdict.None;

            float upNow = Vector3.Dot(up, Vector3.up);
            float tiltRate = new Vector2(localSpin.x, localSpin.z).magnitude;
            bool clean = peak >= Mathf.Max(1, wheels - 1) && firstUp >= MinUp && upNow >= MinUp && tiltRate <= MaxTiltRate;
            Vector3 flat = new(airVelocity.x, 0f, airVelocity.z);
            strength = Mathf.Clamp01(Mathf.InverseLerp(3f, 13f, fall) + 0.3f * Mathf.InverseLerp(8f, 30f, flat.magnitude));
            airTime = fall = 0f;
            touching = false;
            return clean ? Verdict.Clean : Verdict.Bad;
        }
    }
}
