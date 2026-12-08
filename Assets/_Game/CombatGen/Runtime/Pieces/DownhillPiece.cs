using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A long, steady descent on a gentle line: speed builds, the car behind sees over the one in front, mines roll into
    /// play. Made steeper by lifting its top and lowering its foot, the change eased out over the road either side.
    /// </summary>
    [CombatPiece("downhill")]
    public class DownhillPiece : ICombatPiece
    {
        const float Tail = 140f;
        const float MaxGrade = 0.115f;

        public float Length(System.Random random, Vector2 wish) => random.Range(wish.x, wish.y);

        public float Fits(CombatPlan plan, float from, float to)
        {
            float k = PieceTools.MaxCurvature(plan, from, to);
            float gentle = Mathf.Clamp01(Mathf.InverseLerp(1f / 90f, 1f / 220f, k));
            float grade = PieceTools.MeanGrade(plan, from, to);
            return gentle * Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(0.02f, -0.03f, grade));
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            float length = span.to - span.from;
            var region = new System.Collections.Generic.List<(int sample, float x)>(PieceTools.Samples(plan, span.from - Tail, span.to + Tail));
            region.Sort((a, b) => a.x.CompareTo(b.x));
            var original = new float[region.Count];
            for (int k = 0; k < region.Count; k++) original[k] = plan.samples[region[k].sample].position.y;

            // the most drop the grade limit allows, tried from a big one down
            foreach (float drop in new[] { 7f, 5.5f, 4f, 2.5f, 1f })
            {
                bool fits = true;
                for (int k = 1; k < region.Count && fits; k++)
                {
                    float dy = original[k] + Offset(region[k].x, drop, length) - original[k - 1] - Offset(region[k - 1].x, drop, length);
                    float dx = Mathf.Max(0.1f, region[k].x - region[k - 1].x);
                    fits = Mathf.Abs(dy / dx) <= MaxGrade;
                }
                if (!fits && drop > 1f) continue;
                for (int k = 0; k < region.Count; k++)
                    plan.samples[region[k].sample].position.y = original[k] + Offset(region[k].x, drop, length);
                plan.framesStale = true;
                break;
            }
        }

        // x from the start of the lead-in tail: eases up to +h, falls to -h across the piece, eases back to 0
        static float Offset(float x, float h, float length)
        {
            if (x < Tail) return h * Mathf.SmoothStep(0f, 1f, x / Tail);
            if (x < Tail + length) return h - 2f * h * (x - Tail) / length;
            return -h * (1f - Mathf.SmoothStep(0f, 1f, (x - Tail - length) / Tail));
        }

        public void Build(CombatBuild build, PieceSpan span) { }
    }
}
