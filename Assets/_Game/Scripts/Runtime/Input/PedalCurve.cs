using CarParty.Core;
using UnityEngine;

namespace CarParty.Controls
{
    /// <summary>A pedal as a foot works it: a held key goes quickly to most of the travel, then eases; a trigger is finer at the start</summary>
    public sealed class PedalCurve
    {
        /// <summary>Gas key: first travel and its seconds, seconds for the rest, extra delay at full steering</summary>
        public static float GasFirst = 0.62f, GasFirstTime = 0.09f, GasRestTime = 0.28f, GasSteerDelay = 0.8f;
        const float BrakeFirst = 0.6f, BrakeFirstTime = 0.05f, BrakeRestTime = 0.16f;
        const float Release = 0.05f;    // s from full: letting go is at once
        const float Touch = 0.12f;      // travel the key starts from
        /// <summary>Trigger: how much finer it is at the start (1: even).</summary>
        public static float TriggerCurve = 1.35f;
        const float TriggerDead = 0.04f, TriggerFull = 0.96f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTrials()
        {
            GasFirst = 0.62f;
            GasFirstTime = 0.09f;
            GasRestTime = 0.28f;
            GasSteerDelay = 0.8f;
            TriggerCurve = 1.35f;
        }

        readonly bool brake;
        float travel;

        public PedalCurve(bool brake) => this.brake = brake;

        public void Reset() => travel = 0f;

        public float Step(float raw, bool key, float steer, float dt)
        {
            if (!key)
            {
                travel = Mathf.Pow(Mathf.InverseLerp(TriggerDead, TriggerFull, raw), Mathf.Max(0.1f, TriggerCurve));
                return travel;
            }
            if (raw < 0.5f) return travel = Mathf.MoveTowards(travel, 0f, dt / Release);
            float first = brake ? BrakeFirst : GasFirst, firstTime = brake ? BrakeFirstTime : GasFirstTime;
            float restTime = brake ? BrakeRestTime : GasRestTime * (1f + GasSteerDelay * Mathf.Abs(steer));
            travel = Mathf.Max(travel, Touch);
            if (travel < first)
            {
                float step = first / Mathf.Max(0.01f, firstTime) * dt;
                if (travel + step <= first) return travel += step;
                dt -= (first - travel) / first * firstTime;
                travel = first;
            }
            return travel = Mathf.MoveTowards(travel, 1f, (1f - first) / Mathf.Max(0.01f, restTime) * Mathf.Max(0f, dt));
        }

        /// <summary>The pad's stick: a dead middle, then finer near it than at the end (both the player's setting).</summary>
        public static float Stick(float raw) => Stick(raw, GraphicsOptions.PadDeadzone.Value, GraphicsOptions.PadCurve.Value);

        public static float Stick(float raw, float dead, float curve) =>
            Mathf.Sign(raw) * Mathf.Pow(Mathf.InverseLerp(dead, 0.95f, Mathf.Abs(raw)), curve);
    }
}
