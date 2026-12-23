using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.FrontGen
{
    /// <summary>Spreads a biome's things over the land past the line: a jittered grid per rule, the widest spaced first. The race tracks' scatter, measured from the strip's line instead of a road.</summary>
    public static class FrontScatter
    {
        // nothing nearer the line than its pieces and a trench need (m)
        const float LineRoom = 7.5f, MapEdge = 6f;

        public static List<ScatterInstance> Plan(FrontPlan plan, IReadOnlyList<ScatterRule> rules, Occupancy occupancy)
        {
            var result = new List<ScatterInstance>();
            var order = new List<int>();
            for (int i = 0; i < rules.Count; i++)
                if (rules[i] != null && rules[i].prefab && rules[i].density > 0f) order.Add(i);
            order.Sort((a, b) => rules[b].spacing.CompareTo(rules[a].spacing));
            foreach (int r in order)
            {
                var rule = rules[r];
                var random = plan.Random(100 + r);
                var foot = ScatterPlanner.Footprint.Of(rule.prefab);
                float patchX = FrontPlan.Next(random, 0f, 5000f), patchZ = FrontPlan.Next(random, 0f, 5000f);
                float step = Mathf.Max(0.5f, rule.spacing);
                int nx = Mathf.FloorToInt(plan.size.x / step), nz = Mathf.FloorToInt(plan.size.y / step);
                for (int gz = 0; gz < nz; gz++)
                for (int gx = 0; gx < nx; gx++)
                {
                    float jx = (float)random.NextDouble(), jz = (float)random.NextDouble(), keep = (float)random.NextDouble(),
                        turn = (float)random.NextDouble(), big = (float)random.NextDouble();
                    if (keep > rule.density) continue;
                    var p = new Vector2((gx + jx) * step - plan.size.x * 0.5f, (gz + jz) * step - plan.size.y * 0.5f);
                    if (Mathf.Abs(p.x) > plan.size.x * 0.5f - MapEdge || Mathf.Abs(p.y) > plan.size.y * 0.5f - MapEdge) continue;
                    if (rule.patchiness > 0f && Mathf.PerlinNoise(p.x / rule.patchScale + patchX, p.y / rule.patchScale + patchZ) < rule.patchiness) continue;
                    float slope = plan.SlopeAt(p.x, p.y);
                    float likes = rule.slopeAffinity > 0f
                        ? Mathf.Lerp(1f - rule.slopeAffinity, 1f, Mathf.SmoothStep(0f, 1f, (slope - 12f) / 18f))
                        : 1f - Mathf.SmoothStep(0f, 1f, (slope - rule.maxSlope * 0.65f) / Mathf.Max(0.01f, rule.maxSlope * 0.35f));
                    if (slope > rule.maxSlope || keep > rule.density * likes) continue;
                    if (rule.maxRock < 0.9f && slope > plan.theme.country.rockSlope) continue;
                    float beyond = plan.Beyond(p.x, p.y);
                    float scale = Mathf.Lerp(rule.scale.x, rule.scale.y, big);
                    float body = rule.bury > 0f && foot.radius > 0f ? foot.radius * scale * 0.9f : step * 0.5f;
                    if (beyond < Mathf.Max(rule.minBeyondBarrier, LineRoom + Mathf.Min(body, 4f)) || rule.maxBeyondBarrier > 0f && beyond > rule.maxBeyondBarrier) continue;
                    if (!occupancy.Free(p, body)) continue;
                    occupancy.Add(p, body);
                    float tall = scale * Mathf.Lerp(1f, Mathf.Max(1f, rule.heightVariation), Mathf.Repeat(turn * 7.31f + big * 3.17f, 1f));
                    result.Add(new ScatterInstance
                    {
                        rule = r,
                        position = new Vector3(p.x, plan.HeightAt(p.x, p.y) - foot.Sink(scale, tall, rule.bury, slope), p.y),
                        yaw = turn * Mathf.PI * 2f, scale = scale, heightScale = tall,
                    });
                }
            }
            return result;
        }
    }
}
