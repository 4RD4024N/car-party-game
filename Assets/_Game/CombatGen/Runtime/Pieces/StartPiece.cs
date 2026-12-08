using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Across the start line: wide, open both sides, asphalt (the surface planner keeps it so). The lap is turned so the
    /// line sits on its straightest stretch before pieces are placed (see <see cref="CombatPlan"/>). Gates and grid: C3.
    /// </summary>
    [CombatPiece(RecipePlacer.StartId)]
    public class StartPiece : ICombatPiece
    {
        public float Length(System.Random random, Vector2 wish) => random.Range(220f, 250f);

        public float Fits(CombatPlan plan, float from, float to) => 1f;

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var widths = plan.definition.widths;
            PieceTools.SetWidth(plan, span.from, span.to, widths.startWidth, widths.startWidth, 30f, widths.insideRadiusShare);
            foreach (bool right in new[] { false, true })
                PieceTools.FixEdge(plan, "open", span.from, span.to, right, default, 7f);
        }

        public void Build(CombatBuild build, PieceSpan span) { }
    }
}
