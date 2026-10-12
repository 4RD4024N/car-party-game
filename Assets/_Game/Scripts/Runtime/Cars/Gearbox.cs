using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A simple automatic gearbox, for feel and sound rather than simulation: the gear and engine revs follow from
    /// the car's speed and throttle, so a proxy works out the same gear as the car's owner. Each gear covers a band
    /// of the top speed; it shifts up near the top of a band (earlier off the throttle) and down near the bottom.
    /// A shift takes <c>shiftTime</c>: the revs swing to the new gear and the drive dips and comes back smoothly
    /// (cutting it in one step would bob the body).
    /// </summary>
    public class Gearbox
    {
        const float IdleRpm = 0.12f;
        const float ShiftDrive = 0.5f;             // share of the drive left at the bottom of a shift
        const float UpOnThrottle = 0.94f, UpCoasting = 0.65f;     // of the gear's band
        const float DownOnThrottle = 0.6f, DownCoasting = 0.45f;  // of the next gear down's band

        int gearCount = 5;
        float shiftTime = 0.25f;
        float topSpeed = 24f;
        float shiftTimer;
        float rpmFrom;

        /// <summary>-1 reverse, 1..GearCount forward.</summary>
        public int Gear { get; private set; } = 1;
        public int GearCount => gearCount;
        /// <summary>Engine revs, 0..1 of the redline.</summary>
        public float Rpm { get; private set; } = IdleRpm;
        public bool Shifting => shiftTimer > 0f;
        /// <summary>Share of the motor's drive getting through right now (dips during a shift).</summary>
        public float DriveFactor { get; private set; } = 1f;

        public void Configure(int gears, float shiftSeconds, float carTopSpeed)
        {
            gearCount = Mathf.Max(1, gears);
            shiftTime = Mathf.Max(0f, shiftSeconds);
            topSpeed = Mathf.Max(1f, carTopSpeed);
            Gear = Mathf.Clamp(Gear, -1, gearCount);
            if (Gear == 0) Gear = 1;
        }

        public void Reset()
        {
            Gear = 1;
            Rpm = IdleRpm;
            shiftTimer = 0f;
            DriveFactor = 1f;
        }

        // Top of gear g's band: the low gears short, the high ones long.
        float GearTop(int g) => topSpeed * 1.03f * Mathf.Pow(Mathf.Clamp(g, 1, gearCount) / (float)gearCount, 0.7f);

        public void Step(float forwardSpeed, float throttle, float dt)
        {
            float speed = Mathf.Abs(forwardSpeed);
            bool onThrottle = Mathf.Abs(throttle) > 0.05f;

            if (forwardSpeed < -0.3f || (throttle < -0.05f && forwardSpeed < 0.5f))
            {
                Gear = -1;
                shiftTimer = 0f;
            }
            else if (Gear == -1)
            {
                Gear = 1;
            }

            if (shiftTimer > 0f)
            {
                shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            }
            else if (Gear >= 1 && gearCount > 1)
            {
                if (Gear < gearCount && speed / GearTop(Gear) > (onThrottle ? UpOnThrottle : UpCoasting)) Shift(1);
                else if (Gear > 1 && speed / GearTop(Gear - 1) < (onThrottle ? DownOnThrottle : DownCoasting)) Shift(-1);
            }

            float target = Mathf.Clamp01(speed / GearTop(Mathf.Max(1, Gear)));
            // Standing on the throttle (or spinning the wheels) the engine revs up on its own.
            if (onThrottle && Mathf.Abs(Gear) == 1) target = Mathf.Max(target, 0.4f * Mathf.Abs(throttle));
            target = Mathf.Max(IdleRpm, target);

            if (Shifting && shiftTime > 0f)
            {
                float progress = 1f - shiftTimer / shiftTime;
                Rpm = Mathf.Lerp(rpmFrom, target, Mathf.SmoothStep(0f, 1f, progress));
                DriveFactor = 1f - (1f - ShiftDrive) * Mathf.Sin(Mathf.PI * progress);
            }
            else
            {
                Rpm = Mathf.MoveTowards(Rpm, target, 3f * dt);
                DriveFactor = 1f;
            }
        }

        void Shift(int step)
        {
            Gear += step;
            rpmFrom = Rpm;
            shiftTimer = shiftTime;
        }
    }
}
