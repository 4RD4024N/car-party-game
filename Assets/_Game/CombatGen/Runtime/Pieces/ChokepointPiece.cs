using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A short squeeze between rocks: the place for anything dropped behind. Big rocks mark its narrowest point.</summary>
    [CombatPiece("chokepoint")]
    public class ChokepointPiece : ICombatPiece, IPieceRaceData
    {
        public float Length(System.Random random, Vector2 wish) => random.Range(wish.x, wish.y);

        public float Fits(CombatPlan plan, float from, float to)
        {
            float k = PieceTools.MaxCurvature(plan, from - 25f, to + 25f);
            return Mathf.Clamp01(Mathf.InverseLerp(1f / 70f, 1f / 200f, k));
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var random = new System.Random(span.seed);
            float half = random.Range(4.3f, 4.9f);
            PieceTools.SetWidth(plan, span.from, span.to, half, half, 25f, plan.definition.widths.insideRadiusShare);
            foreach (bool right in new[] { false, true })
            {
                var sides = new EdgeParams { height = random.Range(4f, 7f), steepness = Mathf.Tan(52f * Mathf.Deg2Rad) };
                PieceTools.FixEdge(plan, "slope", span.from - 15f, span.to + 15f, right, sides, 0.6f);
            }
        }

        static Vector3 OnGround(CombatBuild build, Vector3 p)
        {
            if (build.land != null) p.y = build.land.GroundAt(p.x, p.z);
            return p;
        }

        public void Build(CombatBuild build, PieceSpan span)
        {
            var plan = build.plan;
            var random = new System.Random(span.seed ^ 0x6a7e);
            int i = plan.SampleAt(0.5f * (span.from + span.to));
            var s = plan.samples[i];
            foreach (bool right in new[] { false, true })
            {
                var edge = right ? plan.right[i] : plan.left[i];
                float lateral = (right ? s.widthRight : s.widthLeft) + edge.shoulder + edge.verge + 1.8f;
                var at = OnGround(build, s.PointAt(right ? lateral : -lateral));
                CombatProps.Outcrop(build, CombatRoles.ChokeGate, random, at, Vector3.up, s.tangent, random.Range(5f, 6.5f),
                    random.Range(3f, 4f), "Gate");
            }
        }

        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            RaceExtrasPlanner.AddRow(plan, into, span.from - 45f, reward: true);
            into.blocked.Add((span.from - 20f, span.to + 15f));
        }
    }
}
