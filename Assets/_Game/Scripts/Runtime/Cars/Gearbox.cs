using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Automatic gearbox and clutch. The engine turns with the driven wheels, not with the road: spinning tyres send the revs
    /// up, biting ones pull them down. Revs give the pull (<see cref="Pull"/>), the pull turns the wheels. Shifts as a
    /// driver would: early on light gas, at the end of the revs on full, down for a stab of the gas, never in a slide.
    /// </summary>
    public class Gearbox
    {
        const float IdleRpm = 0.12f;
        const float ClutchOut = 0.2f, ClutchIn = 0.7f;            // of the shift: drive down by the first, back from the second
        const float ShiftDrive = 0.3f;                             // share of the drive that still reaches the wheels mid-shift
        const float ShiftTimeScale = 0.6f;                         // every car's tuned shift time, cut short
        const float UpGentle = 0.58f, UpFlat = 0.94f;              // of the gear's band, by how much gas is asked for
        const float DownGentle = 0.42f, DownFlat = 0.62f;          // of the next gear down's band
        const float DownBraking = 0.66f;                           // on the brake it goes down early: the engine helps, and the gear is there on the way out
        const float KickdownPedal = 0.85f, KickdownInto = 0.8f;    // a stab of the gas takes a gear that still leaves this much band
        const float DemandFall = 1.6f;                             // s for a lifted foot to be believed: no shift up in the middle of a bend
        const float ShiftPause = 0.35f;                            // s between two changes
        const float SpinSpeed = 1.5f, SpinShare = 0.12f;           // m/s and share of the speed the tyres run over the road: spinning
        const float HeldAtRedline = 0.45f;                         // s on the limiter after which it changes up even so
        const float ClutchBite = 0.5f;                             // revs a full throttle holds while the clutch slips off the line
        const float RevUp = 5f, RevDown = 2.6f;                    // per second, the flywheel
        const float Blip = 0.07f;                                  // revs over the mark on the way down the gears
        // top gear's redline sits this far over top speed: the limiter is for pushing past it, not a cap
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

        public int Gear { get; private set; } = 1;
        public int GearCount => gearCount;
        public float Rpm { get; private set; } = IdleRpm;
        public bool Shifting => shiftTimer > 0f;
        public bool Limiting => limiterTime >= 0f;
        public float DriveFactor { get; private set; } = 1f;
        /// <summary>Share of the engine's full pull at the revs it turns at (<see cref="EngineCharacter"/>).</summary>
        public float Pull => engine.Pull(Rpm);
        EngineCharacter engine = EngineCharacter.Of(EngineSound.Standard);
        float demand, sinceShift = 10f, atRedline;
        public float CurrentGearTopSpeed => GearTop(Mathf.Max(1, Gear));

        // remote cars follow the owner's drivetrain instead of inferring from road speed
        public void ApplyRemote(int gear, float rpm, float drive, bool limiting)
        {
            Gear = Mathf.Clamp(gear == 0 ? 1 : gear, -1, gearCount);
            Rpm = Mathf.Clamp(rpm, IdleRpm, 1f);
            DriveFactor = Mathf.Clamp01(drive);
            limiterTime = limiting ? 0f : -1f;
            shiftTimer = 0f;
        }

        public void Configure(int gears, float shiftSeconds, float carTopSpeed, EngineSound sound = EngineSound.Standard)
        {
            engine = EngineCharacter.Of(sound);
            gearCount = Mathf.Max(1, gears);
            shiftTime = Mathf.Max(0f, shiftSeconds) * ShiftTimeScale;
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
            demand = atRedline = 0f;
            sinceShift = 10f;
        }

        // low gears short, high ones long
        float GearTop(int g)
        {
            int clamped = Mathf.Clamp(g, 1, gearCount);
            float bandScale = gearCount > 1 ? Mathf.Lerp(0.562f, 1f, (clamped - 1f) / (gearCount - 1f)) : 1f;
            return topSpeed * TopGearHeadroom * bandScale * Mathf.Pow(clamped / (float)gearCount, 0.7f);
        }

        /// <summary>Without wheels to ask (a proxy without its owner's drivetrain): as if they rolled.</summary>
        public void Step(float forwardSpeed, float throttle, float dt) => Step(forwardSpeed, throttle, dt, forwardSpeed, false);

        /// <param name="tread">Speed (m/s) the driven tyres' tread runs at.</param>
        /// <param name="sliding">The car goes sideways: a change now would throw it.</param>
        public void Step(float forwardSpeed, float throttle, float dt, float tread, bool sliding)
        {
            float speed = Mathf.Abs(forwardSpeed);
            float pedal = Mathf.Abs(throttle);
            bool onThrottle = pedal > 0.05f;
            bool braking = throttle < -0.05f && forwardSpeed > 0.5f;
            if (braking) pedal = 0f;
            // the gas asked for: believed at once, forgotten slowly; the brake ends it
            demand = braking ? 0f : Mathf.MoveTowards(demand, pedal, dt * (pedal > demand ? 12f : 1f / DemandFall));
            sinceShift += dt;

            if (forwardSpeed < -0.3f || (throttle < -0.05f && forwardSpeed < 0.5f))
            {
                Gear = -1;
                shiftTimer = 0f;
            }
            else if (Gear == -1)
            {
                Gear = 1;
            }

            float spin = Mathf.Abs(tread) - speed;
            bool spinning = onThrottle && spin > Mathf.Max(SpinSpeed, speed * SpinShare);
            if (shiftTimer > 0f) shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            else if (Gear >= 1 && gearCount > 1) ChooseGear(speed, pedal, braking, spinning || sliding, dt);

            // the engine turns with the driven wheels; off the line the clutch slips and lets it rev over them
            float target = Mathf.Clamp01(Mathf.Abs(tread) / GearTop(Mathf.Max(1, Gear)));
            if (onThrottle && !braking && Mathf.Abs(Gear) == 1) target = Mathf.Max(target, ClutchBite * Mathf.Abs(throttle));
            target = Mathf.Max(IdleRpm, target);

            if (Shifting && shiftTime > 0f)
            {
                float progress = 1f - shiftTimer / shiftTime;
                // down the gears the engine is blipped up to them
                float blip = target > rpmFrom ? Blip * Mathf.Sin(progress * Mathf.PI) : 0f;
                Rpm = Mathf.Min(1f, Mathf.Lerp(rpmFrom, target, Mathf.SmoothStep(0f, 1f, progress)) + blip);
                float clutch = progress < ClutchOut ? 1f - Mathf.SmoothStep(0f, 1f, progress / ClutchOut)
                    : progress < ClutchIn ? 0f
                    : Mathf.SmoothStep(0f, 1f, (progress - ClutchIn) / (1f - ClutchIn));
                DriveFactor = Mathf.Lerp(ShiftDrive, 1f, clutch);
            }
            else
            {
                Rpm = Mathf.MoveTowards(Rpm, target, (target > Rpm ? RevUp : RevDown) * dt);
                DriveFactor = 1f;
                StepLimiter(target, onThrottle && Gear >= 1, dt);
            }
        }

        void ChooseGear(float speed, float pedal, bool braking, bool hold, float dt)
        {
            float revs = speed / GearTop(Gear);
            atRedline = Limiting ? atRedline + dt : 0f;
            if (hold)
            {
                // no change in wheelspin or a slide, unless it would sit on the limiter or bog down
                if (atRedline > HeldAtRedline && Gear < gearCount && sinceShift > ShiftPause) Shift(1);
                else if (Rpm < 0.25f && Gear > 1) Shift(-1);
                return;
            }
            if (sinceShift < ShiftPause) return;
            if (!braking && Gear < gearCount && revs > Mathf.Lerp(UpGentle, UpFlat, demand)) Shift(1);
            else if (Gear > 1)
            {
                float below = speed / GearTop(Gear - 1);
                if (pedal > KickdownPedal && below < KickdownInto)
                {
                    // as many down as still leave it some revs to climb
                    int down = 1;
                    while (Gear - down > 1 && speed / GearTop(Gear - down - 1) < KickdownInto) down++;
                    Shift(-down);
                }
                else if (below < (braking ? DownBraking : Mathf.Lerp(DownGentle, DownFlat, demand))) Shift(-1);
            }
        }

        void StepLimiter(float target, bool pulling, float dt)
        {
            if (!pulling || target < LimiterOut) limiterTime = -1f;
            else if (limiterTime < 0f && target >= LimiterIn) limiterTime = 0f;
            if (limiterTime < 0f) return;
            // fuel cut first (revs sag), then it fires again and catches the redline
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
            sinceShift = atRedline = 0f;
        }
    }
}
