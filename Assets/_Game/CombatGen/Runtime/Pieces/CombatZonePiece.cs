using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A wide, nearly straight stretch where the pack spreads out and shots fly: rock cover stands off the racing line to
    /// break line of sight. Berms or open ground at its sides.
    /// </summary>
    [CombatPiece("combat-zone")]
    public class CombatZonePiece : ICombatPiece, IPieceRaceData
    {
        const float Blend = 40f;

        public float Length(System.Random random, Vector2 wish) => random.Range(wish.x, wish.y);

        public float Fits(CombatPlan plan, float from, float to)
        {
            float k = PieceTools.MaxCurvature(plan, from - 20f, to + 20f);
            return Mathf.Clamp01(Mathf.InverseLerp(1f / 60f, 1f / 160f, k));
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var random = new System.Random(span.seed);
            float half = random.Range(12f, 16f);
            float skew = random.Range(-0.06f, 0.06f);
            PieceTools.SetWidth(plan, span.from, span.to, half * (1f - skew), half * (1f + skew), Blend,
                plan.definition.widths.insideRadiusShare);
            foreach (bool right in new[] { false, true })
            {
                bool berm = random.NextDouble() < 0.6;
                var p = berm ? new EdgeParams { height = random.Range(1.6f, 2.4f), width = random.Range(7f, 9f) } : default;
                PieceTools.FixEdge(plan, berm ? "berm" : "open", span.from - 10f, span.to + 10f, right, p, random.Range(3f, 5f));
            }
        }

        public void Build(CombatBuild build, PieceSpan span)
        {
            var plan = build.plan;
            var random = new System.Random(span.seed ^ 0x5eed);
            int count = 3 + random.Next(3);
            float usable = span.to - span.from - 30f;
            float side = random.NextDouble() < 0.5 ? -1f : 1f;
            for (int k = 0; k < count; k++)
            {
                float along = span.from + 15f + usable * (k + random.Range(0.25f, 0.75f)) / count;
                int i = plan.SampleAt(along);
                var s = plan.samples[i];
                float line = plan.analysis?.racingLineOffset != null ? plan.analysis.racingLineOffset[i] : 0f;
                float lateral = line + side * random.Range(4f, 7f);
                float room = (lateral > 0f ? s.widthRight : s.widthLeft) - 3f;
                lateral = Mathf.Clamp(lateral, -room, room);
                // still off the line after the clamp, or it moves to the other side
                if (Mathf.Abs(lateral - line) < 3.5f) lateral = Mathf.Clamp(line - side * 5f, -room, room);
                CombatProps.Outcrop(build, CombatRoles.Cover, random, s.PointAt(lateral), s.up, s.tangent, random.Range(3.4f, 4.4f),
                    random.Range(1.8f, 2.3f), "Cover");
                side = -side;
            }
        }

        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            RaceExtrasPlanner.AddRow(plan, into, 0.5f * (span.from + span.to));
        }
    }
}
