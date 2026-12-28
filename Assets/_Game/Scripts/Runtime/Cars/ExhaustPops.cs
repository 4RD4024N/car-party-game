using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// When an engine bangs in its exhaust: the gas let go at high revs (a short crackle), the limiter, the nitro going out,
    /// and now and then a gear change, flat out going up or at speed coming down (seldom: there are a lot of those). Only an engine that has been working hard does it, and not every
    /// time. Reads what every machine knows of a car, so other players' cars bang without a message of their own.
    /// </summary>
    public sealed class ExhaustPops
    {
        /// <summary>The engine this frame.</summary>
        public struct Moment
        {
            public float rpm;       // 0..1
            public float gas;       // 0..1, forwards only
            public int gear;
            public bool limiting, boosting;
        }

        const float FullGas = 0.6f, NoGas = 0.2f;        // the foot down, and off
        const float LiftWithin = 0.35f;                  // s from one to the other for it to be a lift
        const float HeatTime = 1.7f, CoolTime = 4f;      // s of hard work until the pipe is hot, and of rest until it is cold
        const float HotEnough = 0.4f;
        const float LiftRevs = 0.58f, ShiftRevs = 0.68f, DownRevs = 0.45f, DeadRevs = 0.34f;
        const float LiftPause = 2.4f;                    // s between two crackles
        const float ShiftChance = 0.2f, ShiftPause = 6f; // of a lively engine's changes, and s between two that bang
        const float NitroLeast = 0.45f;                  // s the nitro burns at least for its bang

        readonly System.Random random;
        readonly float liveliness;
        float heat, peakRevs, sinceGas = 10f, liftWait, shiftWait, limiterDue, boosted;
        bool footDown;
        int lastGear;
        // the bangs still to come
        int left;
        float due, strength;

        public ExhaustPops(EngineSound engine, bool turbo, int seed = 0)
        {
            random = new System.Random(seed);
            liveliness = Liveliness(engine, turbo);
        }

        /// <summary>How readily an engine bangs, 0 (never: no fuel in it) .. 1.</summary>
        public static float Liveliness(EngineSound engine, bool turbo) => engine switch
        {
            EngineSound.Electric => 0f,
            EngineSound.Diesel => 0.3f,
            _ => Mathf.Min(1f, (turbo ? 0.25f : 0f) + engine switch
            {
                EngineSound.Sport => 0.85f,
                EngineSound.V10 => 1f,
                EngineSound.V8 => 0.85f,
                EngineSound.Buzzy => 0.75f,
                _ => 0.65f,
            }),
        };

        /// <summary>Hot engine, 0..1.</summary>
        public float Heat => heat;

        public void Reset()
        {
            heat = peakRevs = liftWait = shiftWait = limiterDue = boosted = 0f;
            sinceGas = 10f;
            footDown = false;
            lastGear = left = 0;
        }

        float Between(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        bool Chance(float p) => random.NextDouble() < p;

        /// <summary>One frame; the strength (0..1) of a bang now, 0 for none.</summary>
        public float Step(in Moment now, float dt)
        {
            if (liveliness <= 0f || dt <= 0f) return 0f;
            bool working = now.gas > 0.5f && now.rpm > 0.42f || now.boosting;
            heat = Mathf.MoveTowards(heat, working ? 1f : 0f, dt / (working ? HeatTime : CoolTime));
            peakRevs = Mathf.Max(now.rpm, peakRevs - dt * 0.8f);
            liftWait -= dt;
            shiftWait -= dt;

            if (now.gas > FullGas)
            {
                footDown = true;
                sinceGas = 0f;
            }
            else sinceGas += dt;

            Shifts(now);
            Nitro(now, dt);
            if (footDown && now.gas < NoGas)
            {
                footDown = false;
                if (sinceGas < LiftWithin && !now.boosting) Lift();
            }
            Limiter(now, dt);

            if (left <= 0) return 0f;
            // the crackle is unburnt fuel off the throttle: back on the gas, or the revs gone, and it is over
            if (left > 1 && now.gas > 0.4f && !now.limiting || now.rpm < DeadRevs && left > 1) left = 1;
            due -= dt;
            if (due > 0f) return 0f;
            float bang = strength;
            left--;
            due = Between(0.07f, 0.21f);
            strength = Mathf.Max(0.22f, strength * Between(0.6f, 0.88f));
            return bang;
        }

        void Lift()
        {
            float revs = Mathf.InverseLerp(LiftRevs, 0.92f, peakRevs);
            if (peakRevs < LiftRevs || heat < HotEnough || liftWait > 0f) return;
            liftWait = LiftPause;
            if (!Chance(liveliness * Mathf.Lerp(0.6f, 1f, revs))) return;
            Bang(1 + Mathf.RoundToInt(liveliness * Between(0.4f, 3f) * Mathf.Lerp(0.5f, 1f, revs)), Between(0.05f, 0.14f), Mathf.Lerp(0.5f, 0.9f, revs));
            heat *= 0.45f;
        }

        void Shifts(in Moment now)
        {
            int was = lastGear;
            lastGear = now.gear;
            if (was < 1 || now.gear < 1 || now.gear == was || shiftWait > 0f || now.boosting) return;
            if (now.gear > was)
            {
                if (now.gas < 0.5f || peakRevs < ShiftRevs || heat < HotEnough || !Chance(liveliness * ShiftChance)) return;
                Bang(1, 0.03f, Mathf.Lerp(0.45f, 0.8f, Mathf.InverseLerp(ShiftRevs, 0.95f, peakRevs)));
            }
            else
            {
                // off the gas the pipe is cooling already, and a crackle may still be running
                if (left > 0 || now.rpm < DownRevs || heat < HotEnough * 0.5f || !Chance(liveliness * ShiftChance)) return;
                Bang(1, Between(0.08f, 0.16f), 0.4f);
            }
            shiftWait = ShiftPause;
        }

        void Nitro(in Moment now, float dt)
        {
            if (now.boosting)
            {
                boosted += dt;
                return;
            }
            if (boosted >= NitroLeast) Bang(now.gas < NoGas ? 3 : 2, 0.05f, 1f);
            boosted = 0f;
        }

        void Limiter(in Moment now, float dt)
        {
            if (!now.limiting || now.gas < 0.5f || now.boosting || heat < 0.6f)
            {
                // longer than the gearbox sits on the limiter before it changes up in a slide (0.45 s)
                limiterDue = Mathf.Max(limiterDue, 0.7f);
                return;
            }
            limiterDue -= dt;
            if (limiterDue > 0f) return;
            limiterDue = Between(0.4f, 1.1f);
            if (left <= 0 && Chance(liveliness)) Bang(1, 0f, Between(0.35f, 0.65f));
        }

        void Bang(int count, float after, float hard)
        {
            left = count;
            due = after;
            strength = hard;
        }
    }
}
