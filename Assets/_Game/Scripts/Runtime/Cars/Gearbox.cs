using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Automatic gearbox and clutch; revs follow the driven wheels and give the pull (<see cref="Pull"/>)</summary>
    public class Gearbox
    {
        const float IdleRpm = 0.12f;
        const float ClutchOut = 0.2f, ClutchIn = 0.7f;            // of the shift: drive down by the first, back from the second
        const float ShiftDrive = 0.3f;                             // share of the drive that still reaches the wheels mid-shift
        const float ShiftTimeScale = 0.6f;                         // every car's tuned shift time, cut short
        const float UpGentle = 0.66f, UpFlat = 0.94f;              // of the gear's band, by how much gas is asked for
        const float DownGentle = 0.5f,  DownFlat = 0.62f;          // of the next gear down's band
        // slowing down, each gear is left about where it was taken on the way up, so all of them last about as long
        const float DownBraking = 0.86f, DownCoasting = 0.72f;
        const float DownHold = 1.2f;                               // s a gear taken on the way down is kept, short of the redline
        const float KickdownPedal = 0.85f, KickdownInto = 0.8f;    // a stab of the gas takes a gear that still leaves this much band
        const float DemandFall = 1.6f;                             // s for a lifted foot to be believed: no shift up in the middle of a bend
        const float ShiftPause = 0.35f;                            // s between two changes
        const float SpinSpeed = 1.5f, SpinShare = 0.12f;           // m/s and share of the speed the tyres run over the road: spinning
        const float HeldAtRedline = 0.45f;                         // s on the limiter after which it changes up even so
        const float ClutchBite = 0.5f;                             // revs a full throttle holds while the clutch slips off the line
        const float RevUp = 5f, RevDown = 2.6f;                    // per second, the flywheel
        const float Blip = 0.13f;                                  // revs over the mark when the gas is stabbed on the way down the gears
        const float BlipUp = 0.08f, BlipTop = 0.5f;                // of the change: the revs leave, and are at their highest
        const float DownTime = 0.3f;                               // s a change down takes at least off the gas: a shorter stab isn't heard
        const float CoastBlip = 0.55f;                             // of the stab when merely rolling to a stop
        const float BlipFrom = 0.16f, BlipFull = 0.34f;            // revs of the gear taken: nobody blips at a walking pace
        // top gear's redline sits this far over top speed: the limiter is for pushing past it, not a cap
        const float TopGearHeadroom = 1.72f;
        const float LongTopGear = 0.2f; // the top gear is this much longer again, the ones under it less: about 200 km/h needs the revs
        const float LimiterPeriod = 0.1f, LimiterCut = 0.45f;     // seconds a cut-and-catch takes, the share cut
        const float LimiterIn = 0.995f, LimiterOut = 0.975f;      // revs it engages at, and drops out under
        const float LimiterBounce = 0.035f;                        // how far the revs fall during a cut

        int gearCount = 5;
        float shiftTime = 0.25f;
        float topSpeed = 29f;
        float shiftTimer, shiftLength;
        float blip;                                                // strength of this change's stab, 0 up the gears
        float remoteBlip = 1f;                                     // progress of another player's, 1 when over
        float rpmFrom;
        float limiterTime = -1f;                                   // < 0: off

        public int Gear { get; private set; } = 1;
        public int GearCount => gearCount;
        public float Rpm { get; private set; } = IdleRpm;
        public bool Shifting => shiftTimer > 0f;
        public bool Limiting => limiterTime >= 0f;
        /// <summary>Gas the driver stabs in with the clutch out to bring the revs up to a lower gear, 0..1. Heard, never driven with.</summary>
        public float Stab { get; private set; }
        public float DriveFactor { get; private set; } = 1f;
        /// <summary>Share of the engine's full pull at the revs it turns at (<see cref="EngineCharacter"/>).</summary>
        public float Pull => engine.Pull(Rpm);
        EngineCharacter engine = EngineCharacter.Of(EngineSound.Standard);
        float demand, sinceShift = 10f, atRedline;
        public float CurrentGearTopSpeed => GearTop(Mathf.Max(1, Gear));

        // remote cars follow the owner's drivetrain instead of inferring from road speed
        public void ApplyRemote(int gear, float rpm, float drive, bool limiting, float dt)
        {
            int was = Gear;
            Gear = Mathf.Clamp(gear == 0 ? 1 : gear, -1, gearCount);
            remoteBlip = Gear >= 1 && Gear < was ? 0f : Mathf.Min(1f, remoteBlip + dt / DownTime);
            Stab = StabAt(remoteBlip) * Mathf.InverseLerp(BlipFrom, BlipFull, rpm);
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
            shiftTimer = Stab = 0f;
            remoteBlip = 1f;
            blip = 0f;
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
            float climb = gearCount > 1 ? (clamped - 1f) / (gearCount - 1f) : 1f;
            return topSpeed * TopGearHeadroom * (1f + LongTopGear * climb * climb) * bandScale * Mathf.Pow(clamped / (float)gearCount, 0.7f);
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
            Stab = 0f;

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

            if (Shifting && shiftLength > 0f)
            {
                float progress = 1f - shiftTimer / shiftLength;
                if (blip > 0f)
                {
                    // down the gears: clutch out, a stab of gas throws the revs over the lower gear's, and they fall onto it as the clutch bites
                    float stab = blip * Mathf.InverseLerp(BlipFrom, BlipFull, target);
                    float peak = Mathf.Max(target, Mathf.Min(0.98f, target + Blip * stab));
                    Rpm = progress < BlipTop
                        ? Mathf.Lerp(rpmFrom, peak, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlipUp, BlipTop, progress)))
                        : Mathf.Lerp(peak, target, Mathf.SmoothStep(0f, 1f, (progress - BlipTop) / (1f - BlipTop)));
                    Stab = stab * StabAt(progress);
                }
                else Rpm = Mathf.Min(1f, Mathf.Lerp(rpmFrom, target, Mathf.SmoothStep(0f, 1f, progress)));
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

        // the foot over a change down: on by a fifth of it, off again before the clutch bites
        static float StabAt(float progress) =>
            Mathf.SmoothStep(0f, 1f, progress / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.45f) / 0.22f));

        void ChooseGear(float speed, float pedal, bool braking, bool hold, float dt)
        {
            float revs = speed / GearTop(Gear);
            atRedline = Limiting ? atRedline + dt : 0f;
            if (hold)
            {
                // no change in wheelspin or a slide, unless it would sit on the limiter or bog down
                if (atRedline > HeldAtRedline && Gear < gearCount && sinceShift > ShiftPause) Shift(1, pedal, false);
                else if (Rpm < 0.25f && Gear > 1) Shift(-1, pedal, braking);
                return;
            }
            if (sinceShift < ShiftPause) return;
            bool coasting = !braking && pedal < 0.05f;
            // nobody shifts up off the gas, nor straight after shifting down
            float up = coasting || (blip > 0f && sinceShift < DownHold) ? UpFlat : Mathf.Lerp(UpGentle, UpFlat, demand);
            if (!braking && Gear < gearCount && revs > up) Shift(1, pedal, false);
            else if (Gear > 1)
            {
                float below = speed / GearTop(Gear - 1);
                if (pedal > KickdownPedal && below < KickdownInto)
                {
                    // as many down as still leave it some revs to climb
                    int down = 1;
                    while (Gear - down > 1 && speed / GearTop(Gear - down - 1) < KickdownInto) down++;
                    Shift(-down, pedal, false);
                }
                else if (below < (braking ? DownBraking : coasting ? DownCoasting : Mathf.Lerp(DownGentle, DownFlat, demand))) Shift(-1, pedal, braking);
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

        void Shift(int step, float pedal, bool braking)
        {
            Gear += step;
            rpmFrom = Rpm;
            blip = step > 0 ? 0f : braking || pedal > 0.3f ? 1f : CoastBlip;
            // on the gas a change down stays as quick as the car's own: the longer one would cost it speed
            shiftTimer = shiftLength = step < 0 && pedal < 0.3f && shiftTime > 0f ? Mathf.Max(shiftTime, DownTime) : shiftTime;
            sinceShift = atRedline = 0f;
        }
    }
}
