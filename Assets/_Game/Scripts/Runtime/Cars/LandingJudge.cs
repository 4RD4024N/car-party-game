using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Judges each touchdown after real air time: clean (on the wheels, all of them down within a moment of each
    /// other, the body not tumbling) or bad (on its side, nose first, still rolling over). Fed only what every machine
    /// sees of a car - its grounded wheels, its up, its velocity and spin - so proxies judge the same landings.
    /// </summary>
    public struct LandingJudge
    {
        /// <summary>Seconds in the air (no wheel down) before a touchdown is judged at all: a kerb's hop is not a landing.</summary>
        public const float MinAirTime = 0.4f;
        /// <summary>Seconds from the first wheel down by which all of them (or all but one) must be down.</summary>
        public const float Window = 0.25f;
        /// <summary>The car's up against the world's up, at the first touch and when judged (0.7: within about 45 degrees,
        /// so a landing ramp's slope still counts).</summary>
        public const float MinUp = 0.7f;
        /// <summary>The most pitch and roll rate (rad/s) a clean landing has left: a nose slapping down is no clean one.</summary>
        public const float MaxTiltRate = 3f;

        public enum Verdict { None, Clean, Bad }

        float airTime, window, fall, firstUp;
        bool touching;
        int peak;
        Vector3 airVelocity;

        /// <summary>The velocity in the last moment before touching down.</summary>
        public Vector3 AirVelocity => airVelocity;
        /// <summary>Seconds in the air so far (counted until a touchdown is judged).</summary>
        public float AirTime => airTime;

        /// <summary>
        /// One step: <paramref name="grounded"/> of <paramref name="wheels"/> wheels down, the car's world up, its
        /// velocity and its spin in car space (x pitch, z roll). On a verdict <paramref name="strength"/> says how big a
        /// landing it was, 0 (a hop off a ramp) .. 1 (a long drop at speed).
        /// </summary>
        public Verdict Step(float dt, int grounded, int wheels, Vector3 up, Vector3 velocity, Vector3 localSpin, out float strength)
        {
            strength = 0f;
            if (grounded <= 0)
            {
                // In the air (again: a bounce off the first wheel only puts the judging off until it is down for good).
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
