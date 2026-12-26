using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A wide, nearly straight stretch where the pack spreads out and shots fly. The road itself stays clear: rocks (a theme's tanks, logs) stand beside it, past the verge.</summary>
    [CombatPiece("combat-zone")]
    public class CombatZonePiece : ICombatPiece, IPieceRaceData
    {
        const float Blend = 40f;
        /// <summary>From the verge's end to the middle of what stands beside the road (m): a long tank turned across still clears the road.</summary>
        const float OffRoad = 6f;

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
                bool right = side > 0f;
                var edge = right ? plan.right[i] : plan.left[i];
                float lateral = side * ((right ? s.widthRight : s.widthLeft) + edge.shoulder + edge.verge + random.Range(OffRoad, OffRoad + 5f));
                side = -side;
                var at = s.PointAt(lateral);
                if (build.land == null || build.land.SlopeAt(at.x, at.z) > 26f || !build.occupancy.Free(new Vector2(at.x, at.z), 3f) || NearRoad(plan, at)) continue;
                at.y = build.land.GroundAt(at.x, at.z);
                CombatProps.Outcrop(build, CombatRoles.Cover, random, at, Vector3.up, s.tangent, random.Range(4.2f, 5.2f),
                    random.Range(2.2f, 2.8f), "Cover");
                build.occupancy.Add(new Vector2(at.x, at.z), 5f);
            }
        }

        // a rock put beside one stretch may land on another
        static bool NearRoad(CombatPlan plan, Vector3 p)
        {
            foreach (var s in plan.samples)
            {
                float x = p.x - s.position.x, z = p.z - s.position.z, clear = Mathf.Max(s.widthLeft, s.widthRight) + 4.5f;
                if (x * x + z * z < clear * clear) return true;
            }
            return false;
        }

        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            RaceExtrasPlanner.AddRow(plan, into, 0.5f * (span.from + span.to));
        }
    }
}
