using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>The lap takes about as long as a combat round's lap should, at the planner's speeds.</summary>
    [CombatRule("lap-time")]
    public class LapTimeRule : ICombatRule
    {
        const float Least = 80f, Most = 150f;

        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            float time = plan.analysis?.lapTime ?? 0f;
            if (time <= 0f || (time >= Least && time <= Most)) return;
            issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, plan.samples.Length - 1,
                $"Lap ≈ {time:0} s at the planner's speeds (expected {Least:0}–{Most:0} s)."));
        }
    }

    /// <summary>One to three squeezes: enough to matter, not so many that the lap is one long bottleneck.</summary>
    [CombatRule("choke-count")]
    public class ChokeCountRule : ICombatRule
    {
        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            int count = plan.pieces.FindAll(p => p.piece == "chokepoint").Count;
            if (count >= 1 && count <= 3) return;
            issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0, $"{count} chokepoints (expected 1–3)."));
        }
    }

    /// <summary>Every jump lands on a straight: a car in the air cannot steer, so a bend there throws it off the road.</summary>
    [CombatRule("jump-landing")]
    public class JumpLandingRule : ICombatRule
    {
        const float MaxCurvature = 1f / 250f;

        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            foreach (var span in plan.pieces)
            {
                float landing = span.piece switch
                {
                    "crest-jump" => span.from + CrestJumpPiece.Rise + CrestJumpPiece.Drop,
                    "ramp" => span.from + RampPiece.RampLength,
                    _ => float.NaN,
                };
                if (float.IsNaN(landing)) continue;
                float k = PieceTools.MaxCurvature(plan, landing, span.to);
                if (k <= MaxCurvature) continue;
                issues.Add(new TrackIssue(TrackIssueSeverity.Error, plan.SampleAt(landing), plan.SampleAt(span.to),
                    $"{span.piece} at {span.from:0} m lands on a bend (radius {1f / k:0} m, needs ≥ {1f / MaxCurvature:0})."));
            }
        }
    }

    /// <summary>Room between set pieces, so each reads on its own.</summary>
    [CombatRule("piece-gap")]
    public class PieceGapRule : ICombatRule
    {
        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            float breathing = plan.definition.recipe ? plan.definition.recipe.breathing : 60f;
            var spans = new List<PieceSpan>(plan.pieces);
            if (spans.Count < 2) return;
            spans.Sort((a, b) => Mathf.Repeat(a.from, plan.length).CompareTo(Mathf.Repeat(b.from, plan.length)));
            for (int i = 0; i < spans.Count; i++)
            {
                var a = spans[i];
                var b = spans[(i + 1) % spans.Count];
                float gap = Mathf.Repeat(b.from - a.to, plan.length);
                if (gap > plan.length * 0.5f) gap -= plan.length; // overlapping
                if (gap >= breathing - 1f) continue;
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, plan.SampleAt(a.to), plan.SampleAt(b.from),
                    $"{a.piece} and {b.piece} only {gap:0} m apart at {Mathf.Repeat(a.to, plan.length):0} m (wants {breathing:0})."));
            }
        }
    }

    /// <summary>Boxes never far apart along the open road (stretches no box may go in are left out of the count).</summary>
    [CombatRule("box-gap")]
    public class BoxGapRule : ICombatRule
    {
        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            var extras = RaceExtrasPlanner.Plan(plan);
            var along = new List<float>();
            foreach (var spot in extras.spots) along.Add(RaceExtrasPlanner.Along(plan, spot.position));
            if (along.Count == 0) return;
            along.Sort();
            for (int i = 0; i < along.Count; i++)
            {
                float a = along[i], b = i + 1 < along.Count ? along[i + 1] : along[0] + plan.length;
                float open = b - a - RaceExtrasPlanner.BlockedWithin(plan, extras, a, b);
                // the start's clearance either side of the line is no gap to fill
                if (i + 1 == along.Count) open -= 2f * RaceExtrasPlanner.StartClearance;
                if (open <= RaceExtrasPlanner.MaxGap + 20f) continue;
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, plan.SampleAt(a), plan.SampleAt(b),
                    $"No boxes for {open:0} m of open road after {a:0} m."));
            }
        }
    }
}
