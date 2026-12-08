using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A narrow, winding cut with steep rock walls both sides: nowhere to dodge, so mines, oil and shockwaves rule here.
    /// The land's paint turns the walls to rock by their steepness.
    /// </summary>
    [CombatPiece("canyon")]
    public class CanyonPiece : ICombatPiece, IPieceRaceData
    {
        public float Length(System.Random random, Vector2 wish) => random.Range(wish.x, wish.y);

        // bends, but no hairpins: a narrow road through tight corners would be a wall ride
        public float Fits(CombatPlan plan, float from, float to)
        {
            float most = PieceTools.MaxCurvature(plan, from, to);
            if (most > 1f / 45f) return 0f;
            float mean = PieceTools.MeanCurvature(plan, from, to);
            return Mathf.Clamp01(Mathf.InverseLerp(1f / 900f, 1f / 300f, mean));
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var random = new System.Random(span.seed);
            float half = random.Range(5.2f, 6.2f);
            PieceTools.SetWidth(plan, span.from, span.to, half, half, 35f, plan.definition.widths.insideRadiusShare);
            foreach (bool right in new[] { false, true })
            {
                var wall = new EdgeParams
                {
                    height = random.Range(10f, 17f),
                    steepness = Mathf.Tan(random.Range(50f, 58f) * Mathf.Deg2Rad),
                };
                PieceTools.FixEdge(plan, "slope", span.from, span.to, right, wall, random.Range(0.8f, 1.6f));
            }
        }

        public void Build(CombatBuild build, PieceSpan span) { }

        // a reward just before the way in: take it and you may have a shield for the squeeze
        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            RaceExtrasPlanner.AddRow(plan, into, span.from - 50f, reward: true);
            into.blocked.Add((span.from - 20f, span.to));
        }
    }
}
