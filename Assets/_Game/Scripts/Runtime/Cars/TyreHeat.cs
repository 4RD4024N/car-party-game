using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// What a tyre's slide amounts to, one value for everything that shows it (smoke, marks, the pad): how hard it rubs, past
    /// its grip and under load, and how hot that has made it. A tyre at the edge of its grip does neither: it corners.
    /// Worked out on every machine from the wheel's replicated slip, so all see the same.
    /// </summary>
    public static class TyreHeat
    {
        /// <summary>Slip over the grip's peak from which a tyre slides, and at which it slides fully.</summary>
        public static float SlideFrom = 1.15f, SlideFull = 2f;
        /// <summary>Heat a second per m/s of rubbing under its usual load; the share it loses a second.</summary>
        public static float Warming = 0.18f, Cooling = 0.8f;
        /// <summary>Heat (0..1) at which it starts to smoke, and smokes its most.</summary>
        public static float SmokeFrom = 0.28f, SmokeFull = 0.8f;
        /// <summary>Rubbing (m/s) from which it leaves a mark on hard ground: a real slide, not a corner taken briskly.</summary>
        public static float MarkFrom = 2f;
        const float MarkFull = 7f;

        /// <summary>Rubbing (m/s) from which a hot tyre may smoke, mark or no mark.</summary>
        public const float SmokeRub = 0.9f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTrials()
        {
            SlideFrom = 1.15f;
            SlideFull = 2f;
            Warming = 0.18f;
            Cooling = 0.8f;
            SmokeFrom = 0.28f;
            SmokeFull = 0.8f;
            MarkFrom = 2f;
        }

        /// <summary>How hard a tyre rubs (m/s at its usual load): 0 while it grips.</summary>
        public static float Rub(float slip, float slipSpeed, float loadShare)
        {
            float rub = Mathf.InverseLerp(SlideFrom, Mathf.Max(SlideFrom + 0.01f, SlideFull), slip) * slipSpeed * Mathf.Clamp(loadShare, 0f, 2f);
            return float.IsFinite(rub) ? rub : 0f;
        }

        public static float Step(float heat, float rub, float dt) =>
            Mathf.Clamp01(heat + (rub * Warming - heat * Cooling) * dt);

        /// <summary>0..1: it must be hot and still rubbing.</summary>
        public static float Smoke(float heat, float rub) =>
            Mathf.InverseLerp(SmokeFrom, Mathf.Max(SmokeFrom + 0.01f, SmokeFull), heat) * Mathf.InverseLerp(0.2f, 1.2f, rub);

        public static float Mark(float rub) => Mathf.InverseLerp(MarkFrom, MarkFull, rub);
    }
}
