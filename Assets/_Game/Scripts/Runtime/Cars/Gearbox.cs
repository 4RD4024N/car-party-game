using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A simple automatic gearbox, for feel and sound rather than simulation: the gear and engine revs follow from
    /// the car's speed and throttle, so a proxy works out the same gear as the car's owner. Each gear covers a band
    /// of the top speed; it shifts up near the top of a band (earlier off the throttle) and down near the bottom.
    /// A shift takes <c>shiftTime</c>: the revs swing to the new gear while the clutch is out, so no drive reaches the
    /// wheels for most of it. The cut and the take-up are eased (snapping the drive off or on would bob the body).
    /// At the redline the limiter cuts the drive in short bursts and the revs bounce under it.
    /// </summary>
    public class Gearbox
    {
        const float IdleRpm = 0.12f;
        const float ClutchOut = 0.2f, ClutchIn = 0.7f;            // of the shift: drive gone by the first, back from the second
        const float UpOnThrottle = 0.94f, UpCoasting = 0.65f;     // of the gear's band
        const float DownOnThrottle = 0.6f, DownCoasting = 0.45f;  // of the next gear down's band
        // The top gear's redline is this far over the car's top speed: the limiter is for pushing past it, not a cap.
        const float TopGearHeadroom = 1.72f;
        const float LimiterPeriod = 0.1f, LimiterCut = 0.45f;     // seconds a cut-and-catch takes, the share cut
        const float LimiterIn = 0.995f, LimiterOut = 0.975f;      // revs it engages at, and drops out under
        const float LimiterBounce = 0.035f;                        // how far the revs fall during a cut

        int gearCount = 5;
        float shiftTime = 0.25f;
        float topSpeed = 29f;
        float shiftTimer;
        float rpmFrom;
        float limiterTime = -1f;                                   // < 0: off

        /// <summary>-1 reverse, 1..GearCount forward.</summary>
        public int Gear { get; private set; } = 1;
        public int GearCount => gearCount;
        /// <summary>Engine revs, 0..1 of the redline.</summary>
        public float Rpm { get; private set; } = IdleRpm;
        public bool Shifting => shiftTimer > 0f;
        /// <summary>On the rev limiter (bouncing off the redline).</summary>
        public bool Limiting => limiterTime >= 0f;
        /// <summary>Share of the motor's drive getting through right now (dips during a shift).</summary>
        public float DriveFactor { get; private set; } = 1f;
        public float CurrentGearTopSpeed => GearTop(Mathf.Max(1, Gear));

        /// <summary>Presentation on a remote car follows its owner's drivetrain, not inferred road speed.</summary>
        public void ApplyRemote(int gear, float rpm, float drive, bool limiting)
        {
            Gear = Mathf.Clamp(gear == 0 ? 1 : gear, -1, gearCount);
            Rpm = Mathf.Clamp(rpm, IdleRpm, 1f);
            DriveFactor = Mathf.Clamp01(drive);
            limiterTime = limiting ? 0f : -1f;
            shiftTimer = 0f;
        }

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
            limiterTime = -1f;
            DriveFactor = 1f;
        }

        // Top of gear g's band: the low gears short, the high ones long.
        float GearTop(int g)
        {
            int clamped = Mathf.Clamp(g, 1, gearCount);
            float bandScale = gearCount > 1 ? Mathf.Lerp(0.562f, 1f, (clamped - 1f) / (gearCount - 1f)) : 1f;
            return topSpeed * TopGearHeadroom * bandScale * Mathf.Pow(clamped / (float)gearCount, 0.7f);
        }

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
                DriveFactor = progress < ClutchOut ? 1f - Mathf.SmoothStep(0f, 1f, progress / ClutchOut)
                    : progress < ClutchIn ? 0f
                    : Mathf.SmoothStep(0f, 1f, (progress - ClutchIn) / (1f - ClutchIn));
            }
            else
            {
                Rpm = Mathf.MoveTowards(Rpm, target, 3f * dt);
                DriveFactor = 1f;
                StepLimiter(target, onThrottle && Gear >= 1, dt);
            }
        }

        void StepLimiter(float target, bool pulling, float dt)
        {
            if (!pulling || target < LimiterOut) limiterTime = -1f;
            else if (limiterTime < 0f && target >= LimiterIn) limiterTime = 0f;
            if (limiterTime < 0f) return;
            // Fuel cut for the first part of each cycle (the revs sag), then it fires again and catches the redline.
            limiterTime = Mathf.Repeat(limiterTime + dt, LimiterPeriod);
            float phase = limiterTime / LimiterPeriod;
            bool cut = phase < LimiterCut;
            DriveFactor = Gear >= gearCount ? 1f : (cut ? 0.65f : 1f);
            float sag = cut ? Mathf.Sin(Mathf.PI * 0.5f * phase / LimiterCut)
                : 1f - Mathf.SmoothStep(0f, 1f, (phase - LimiterCut) / (1f - LimiterCut));
            Rpm = 1f - LimiterBounce * sag;
        }

        void Shift(int step)
        {
            Gear += step;
            rpmFrom = Rpm;
            shiftTimer = shiftTime;
        }
    }
}
