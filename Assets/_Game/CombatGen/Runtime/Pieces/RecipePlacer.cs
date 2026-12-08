using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Puts a recipe's pieces on the lap in order: the start across the line, then each piece on the first stretch after
    /// the last one that suits it well, looking no further than its fair share of the lap left (else the best it saw).
    /// </summary>
    public static class RecipePlacer
    {
        public const string StartId = "start";
        const float Step = 12f;
        const float GoodFit = 0.6f;
        // a stretch scoring less than this is no place for the piece at all
        const float MinFit = 0.15f;

        public static List<PieceSpan> Place(CombatPlan plan, CombatRecipe recipe, int seed)
        {
            var spans = new List<PieceSpan>();
            var random = CombatSeed.Random(seed, "recipe");
            float breathing = recipe ? recipe.breathing : 60f;
            float lapStart = 0f, cursor = 0f;

            var start = CombatPieces.Get(StartId);
            if (start != null)
            {
                float length = start.Length(random, new Vector2(220f, 240f));
                var span = new PieceSpan { piece = StartId, from = -length * 0.55f, to = length * 0.45f, seed = random.Next() };
                spans.Add(span);
                lapStart = span.from;
                cursor = span.to + breathing;
            }
            if (!recipe) return spans;

            var entries = recipe.entries.FindAll(e => e != null && e.piece != StartId);
            float lapEnd = plan.length + lapStart - breathing;
            for (int k = 0; k < entries.Count; k++)
            {
                var entry = entries[k];
                var piece = CombatPieces.Get(entry.piece);
                if (piece == null)
                {
                    plan.issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0, $"Recipe: no piece \"{entry.piece}\"."));
                    continue;
                }
                float length = piece.Length(random, entry.length);
                // room the pieces after this one need at least
                float after = 0f;
                for (int j = k + 1; j < entries.Count; j++) after += Mathf.Min(entries[j].length.x, entries[j].length.y) + breathing;
                float limit = lapEnd - after - length;
                // spread over the lap: each piece looks first round the middle of its share of the road left
                float share = (limit - cursor) / (entries.Count - k);
                float aim = cursor + 0.5f * share;
                float chosen = float.NaN, nearest = float.MaxValue;
                float bestNear = float.NaN, bestNearScore = MinFit, bestFar = float.NaN, bestFarScore = 0f;
                float window = cursor + Mathf.Max(2f * share, 300f);
                for (float s = cursor; s <= limit; s += Step)
                {
                    float score = piece.Fits(plan, s, s + length);
                    float away = Mathf.Abs(s - aim);
                    if (score >= GoodFit && away <= Mathf.Max(share, 150f) && away < nearest)
                    {
                        chosen = s;
                        nearest = away;
                    }
                    if (s <= window && score > bestNearScore)
                    {
                        bestNearScore = score;
                        bestNear = s;
                    }
                    if (score > bestFarScore)
                    {
                        bestFarScore = score;
                        bestFar = s;
                    }
                }
                // no good fit near its share: the best near it will do; only a piece the map needs goes further, since
                // jumping ahead takes the room of all the pieces after it
                if (float.IsNaN(chosen)) chosen = bestNear;
                if (float.IsNaN(chosen) && entry.required) chosen = bestFar;
                if (float.IsNaN(chosen))
                {
                    plan.issues.Add(new TrackIssue(entry.required ? TrackIssueSeverity.Error : TrackIssueSeverity.Warning, 0, 0,
                        $"Recipe: no stretch for \"{entry.piece}\" ({length:0} m) after {cursor:0} m. Try another seed."));
                    continue;
                }
                spans.Add(new PieceSpan { piece = entry.piece, from = chosen, to = chosen + length, seed = random.Next() });
                cursor = chosen + length + breathing;
            }
            return spans;
        }
    }
}
