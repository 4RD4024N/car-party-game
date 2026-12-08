using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A crest on a fast straight, nothing on the road: a car leaves the ground where the road curves down more sharply
    /// than gravity can pull it round, κ > g/v². The rise is gentle, the top tight, the drop eases onto a long straight
    /// landing. A crest of height H over a half-cosine of length a curves at H/2·(π/a)² at its top.
    /// </summary>
    [CombatPiece("crest-jump")]
    public class CrestJumpPiece : ICombatPiece, IPieceRaceData
    {
        public const float Rise = 30f, Drop = 26f, Landing = 45f;
        const float MinTakeOff = 22f; // m/s

        public float Length(System.Random random, Vector2 wish) => Rise + Drop + Landing;

        public float Fits(CombatPlan plan, float from, float to)
        {
            // a car in the air cannot steer: the landing is a straight or nothing (the jump-landing rule's limit)
            if (PieceTools.MaxCurvature(plan, from + Rise + Drop, to) > 1f / 260f) return 0f;
            float k = PieceTools.MaxCurvature(plan, from - 15f, to);
            float straight = Mathf.Clamp01(Mathf.InverseLerp(1f / 140f, 1f / 320f, k));
            float speed = PieceTools.MinSpeed(plan, from, from + Rise + Drop);
            return straight * Mathf.Clamp01((speed - MinTakeOff + 4f) / 8f);
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var random = new System.Random(span.seed);
            float height = random.Range(2.2f, 2.8f) * plan.definition.jumpTuning;
            PieceTools.AddHeight(plan, span.from, span.from + Rise + Drop, x => Crest(x, height));
            foreach (bool right in new[] { false, true })
                PieceTools.FixEdge(plan, "open", span.from, span.to, right, default, random.Range(5f, 7f));
        }

        public static float Crest(float x, float height)
        {
            if (x <= 0f) return 0f;
            if (x <= Rise) return height * 0.5f * (1f - Mathf.Cos(Mathf.PI * x / Rise));
            if (x <= Rise + Drop) return height * 0.5f * (1f + Mathf.Cos(Mathf.PI * (x - Rise) / Drop));
            return 0f;
        }

        /// <summary>Slowest speed that leaves the ground at the top (m/s): v² = g / κ.</summary>
        public static float TakeOffSpeed(float height) => Mathf.Sqrt(9.81f / (height * 0.5f * Mathf.Pow(Mathf.PI / Drop, 2f)));

        public void Build(CombatBuild build, PieceSpan span) { }

        // a reward over the crest at the height of a box over the road, so a car driving over it takes it as surely as one
        // flying off it (2.4 m up, a low car passed under); a pad on the run-up; nothing else on the jump or its landing
        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            RaceExtrasPlanner.AddRow(plan, into, span.from + Rise, reward: true, lift: 1.3f);
            RaceExtrasPlanner.AddPad(plan, into, span.from - 45f);
            into.blocked.Add((span.from - 25f, span.to));
        }
    }
}
