using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Ways across the land that beat the road: two points of the lap where the straight line between them is drivable
    /// (inside the corridor, gentle, near the road's height, nothing standing on it) and so much shorter that even off the
    /// road's grip it is quicker. Each one found gets a rock outcrop across its middle. A hairpin's inside is the usual one.
    /// </summary>
    public static class CornerCuts
    {
        const float MinAlong = 40f, MaxAlong = 320f;
        // off the road a car makes about this share of its road speed; the cut must still win by 3%
        const float OffRoadPace = 0.62f, Margin = 0.97f;
        const float Corridor = 30f, MaxSlope = 24f, MaxRise = 2.5f;
        const float Step = 3f, EndSkip = 8f;
        const int Stride = 3;

        public static List<(Vector3 from, Vector3 to)> Find(CombatBuild build)
        {
            var cuts = new List<(Vector3, Vector3)>();
            var plan = build.plan;
            if (build.land == null) return cuts;
            int n = plan.samples.Length;
            var blocked = new List<Vector2>();
            for (int i = 0; i < n; i += Stride)
            {
                var a = plan.samples[i];
                for (int j = i + Stride; ; j += Stride)
                {
                    int jw = j % n;
                    float along = Mathf.Repeat(plan.samples[jw].distance - a.distance, plan.length);
                    if (along > MaxAlong || j - i >= n) break;
                    if (along < MinAlong) continue;
                    var b = plan.samples[jw];
                    var chord = new Vector2(b.position.x - a.position.x, b.position.z - a.position.z);
                    float length = chord.magnitude;
                    if (length / OffRoadPace >= along * Margin) continue;
                    var middle = new Vector2(a.position.x + chord.x * 0.5f, a.position.z + chord.y * 0.5f);
                    bool handled = false;
                    foreach (var m in blocked)
                        if ((m - middle).sqrMagnitude < 25f * 25f) handled = true;
                    if (handled || !Drivable(build, a.position, b.position)) continue;
                    cuts.Add((a.position, b.position));
                    blocked.Add(middle);
                }
            }
            return cuts;
        }

        static bool Drivable(CombatBuild build, Vector3 a, Vector3 b)
        {
            var field = build.land.field;
            int res = field.resolution;
            float length = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            for (float d = EndSkip; d < length - EndSkip; d += Step)
            {
                float t = d / length;
                var p = Vector3.Lerp(a, b, t);
                int x = Mathf.Clamp(Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (res - 1)), 0, res - 1);
                int z = Mathf.Clamp(Mathf.RoundToInt((p.z - field.origin.y) / field.size.y * (res - 1)), 0, res - 1);
                var cell = field.At(x, z);
                if (cell.segment < 0 || cell.pastRoad > Corridor) return false;      // off course: the corridor brings it back
                float ground = build.land.GroundAt(p.x, p.z);
                if (Mathf.Abs(ground - p.y) > MaxRise) return false;                   // a berm, a ditch, a bank
                if (build.land.SlopeAt(p.x, p.z) > MaxSlope) return false;             // too steep to drive across
                if (!build.occupancy.Free(new Vector2(p.x, p.z), 0.9f)) return false;  // a tree or a rock in the way
            }
            return true;
        }

        /// <summary>A rock outcrop across each cut's middle, off the road (or nothing if there is no skin to take rocks from).</summary>
        public static int Block(CombatBuild build, List<(Vector3 from, Vector3 to)> cuts)
        {
            int placed = 0;
            var random = CombatSeed.Random(build.plan.seed, "corner.cuts");
            foreach (var (from, to) in cuts)
            {
                var middle = 0.5f * (from + to);
                var across = Vector3.Cross(Vector3.up, (to - from).normalized);
                foreach (float side in new[] { -4f, 0f, 4f })
                {
                    var p = middle + across * side;
                    p.y = build.land.GroundAt(p.x, p.z);
                    if (CombatProps.Outcrop(build, CombatRoles.ChokeGate, random, p, Vector3.up, to - from, random.Range(3f, 4f),
                            random.Range(1.6f, 2.2f), "Blocker")) placed++;
                    build.occupancy.Add(new Vector2(p.x, p.z), 2.5f);
                }
            }
            return placed;
        }
    }
}
