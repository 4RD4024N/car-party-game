using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    public enum BridgeLook
    {
        /// <summary>A lake where nothing else stands too near, else a valley; the seed decides between them.</summary>
        Auto,
        Valley,
        Lake,
    }

    /// <summary>
    /// The road crosses low ground on a bridge: a winding valley running on across the land, or a lake in a closed bowl.
    /// The bridge builder gives the road a deck and piers wherever it stands clear of the ground. Narrow and without rails,
    /// it is a squeeze too, and a car pushed off is put back at its last gate (a fall box fills the low ground below).
    /// </summary>
    [CombatPiece("bridge")]
    public class BridgePiece : ICombatPiece, IPieceRaceData
    {
        const float BankSlope = 0.45f;      // about 24°: grass, not rock
        const float FallBelow = 3.5f;
        const float FallMargin = 10f;  // the fall box stops this far inside the deck's ends
        const float LakeClearance = 35f;    // no other stretch of road this near a lake's water

        public float Length(System.Random random, Vector2 wish) => random.Range(Mathf.Max(wish.x, 110f), Mathf.Max(wish.y, 150f));

        public float Fits(CombatPlan plan, float from, float to)
        {
            float k = PieceTools.MaxCurvature(plan, from - 30f, to + 30f);
            return Mathf.Clamp01(Mathf.InverseLerp(1f / 90f, 1f / 260f, k));
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var random = new System.Random(span.seed);
            float half = random.Range(5.4f, 6.2f);
            PieceTools.SetWidth(plan, span.from - 10f, span.to + 10f, half, half, 25f, plan.definition.widths.insideRadiusShare);

            var mid = plan.samples[plan.SampleAt(0.5f * (span.from + span.to))];
            float depth = random.Range(10f, 13f);
            // the floor as wide as leaves the banks reaching the road at the span's ends
            float floorHalf = Mathf.Max(15f, 0.5f * (span.to - span.from) - depth / BankSlope);
            var across = new Vector2(mid.tangent.x, mid.tangent.z).normalized;
            var basin = new Basin
            {
                kind = BasinKind.Lake,
                centre = new Vector2(mid.position.x, mid.position.z),
                along = new Vector2(across.y, -across.x),
                floorY = mid.position.y - depth,
                floorHalfWidth = floorHalf,
                bankSlope = BankSlope,
                floorLength = random.Range(45f, 70f),
                endSlope = 0.2f,
                fall = random.Range(0.004f, 0.01f) * (random.NextDouble() < 0.5 ? 1f : -1f),
                meander = random.Range(10f, 22f),
                meanderLength = random.Range(240f, 380f),
                meanderPhase = random.Range(0f, Mathf.PI * 2f),
                protectFrom = span.from - 40f,
                protectTo = span.to + 40f,
            };
            basin.waterLevel = basin.floorY + random.Range(2.5f, 3.5f);
            basin.kind = Kind(plan, span, basin, random);
            plan.basins.Add(basin);

            foreach (bool right in new[] { false, true })
                PieceTools.FixEdge(plan, "open", span.from - 30f, span.to + 30f, right, default, 0.5f);
            PieceTools.CleanRoad(plan, span.from - 25f, span.to + 25f);

            // the low ground under the deck, from a little below the road's lowest point near it down past the floor (a
            // road that dips off the bridge's end must never be inside it: a car driving there would be sent back), and
            // along the road no further than the deck's ends
            float lowest = float.PositiveInfinity;
            for (float d = span.from - FallMargin; d <= span.to + FallMargin; d += 2f)
                lowest = Mathf.Min(lowest, plan.samples[plan.SampleAt(d)].position.y);
            float top = lowest - FallBelow, bottom = basin.floorY - 8f;
            var reach = basin.kind == BasinKind.Lake ? basin.WaterReach : new Vector2(0.5f * (span.to - span.from), 45f);
            float alongRoad = Mathf.Min(reach.x, 0.5f * (span.to - span.from) - FallMargin);
            if (top > bottom + 1f && alongRoad > 5f)
                plan.fallZones.Add(new FallZone
                {
                    centre = new Vector3(mid.position.x, 0.5f * (top + bottom), mid.position.z),
                    halfSize = new Vector3(reach.y, 0.5f * (top - bottom), alongRoad),
                    forward = new Vector3(across.x, 0f, across.y),
                });
        }

        // a lake only where no other stretch of road comes near its water
        static BasinKind Kind(CombatPlan plan, PieceSpan span, Basin lake, System.Random random)
        {
            var look = plan.definition.bridgeLook;
            bool wantLake = look == BridgeLook.Lake || (look == BridgeLook.Auto && random.NextDouble() < 0.5);
            if (!wantLake) return BasinKind.Valley;
            for (int i = 0; i < plan.samples.Length; i++)
            {
                float x = Mathf.Repeat(plan.samples[i].distance - (span.from - 60f), plan.length);
                if (x <= span.to - span.from + 120f) continue;
                var p = plan.samples[i].position;
                if (lake.UnderWater(new Vector2(p.x, p.z), LakeClearance)) return BasinKind.Valley;
            }
            return BasinKind.Lake;
        }

        const float RailStep = 3f;
        // a railing only where the deck stands this far above the ground under it; the edge beam from a little lower
        const float RailAbove = 1.2f, BeamAbove = 0.4f;
        // the concrete edge beam: this wide past the road's edge, its top this far above the road, down past the deck. Low
        // and bevelled on the road side so a wheel rolls up it (a kerb a car bounces off keeps everyone on the deck; a fall
        // off the bridge is meant to be possible, 2026-12-08)
        const float BeamWidth = 0.9f, BeamRise = 0.06f, BeamDepth = 1.5f, BeamBevel = 0.35f;
        // railings stand on the beam, this far out from the road's edge
        const float RailInset = 0.5f;

        /// <summary>A concrete edge beam along both sides wherever the road stands clear of the ground, railings on top.</summary>
        public void Build(CombatBuild build, PieceSpan span)
        {
            var plan = build.plan;
            if (build.land == null) return;
            var railing = build.generator.RailingMaterial;
            var concrete = build.generator.PropMaterial;
            foreach (bool right in new[] { false, true })
            {
                var run = new System.Collections.Generic.List<TrackSample>();
                for (float along = span.from - 30f; along <= span.to + 30f + 1e-3f; along += RailStep)
                {
                    var s = SeamBlend.Interpolate(plan, along, out _);
                    var edge = Edge(s, right, BeamWidth);
                    bool raised = s.position.y - build.land.GroundAt(edge.x, edge.z) > BeamAbove;
                    if (raised)
                    {
                        run.Add(s);
                        continue;
                    }
                    if (run.Count > 0) run.Add(s); // one step on, so the beam runs into the bank
                    Beam(build, run, right, concrete, railing);
                    run.Clear();
                }
                Beam(build, run, right, concrete, railing);
            }
        }

        void Beam(CombatBuild build, System.Collections.Generic.List<TrackSample> run, bool right, Material concrete, Material railing)
        {
            if (run.Count < 2) return;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            var centre = Vector3.zero;
            foreach (var s in run) centre += s.position;
            centre /= run.Count;
            float sideSign = right ? 1f : -1f;
            for (int k = 0; k < run.Count; k++)
            {
                var s = run[k];
                var inner = Edge(s, right, 0f);
                var outer = Edge(s, right, BeamWidth);
                vertices.Add(inner - s.up * 0.05f);            // 0 inner foot, just under the road
                vertices.Add(Edge(s, right, BeamBevel) + s.up * BeamRise); // 1 inner top, set back: the bevel
                vertices.Add(outer + s.up * BeamRise);         // 2 outer top
                vertices.Add(outer - s.up * BeamDepth);        // 3 outer foot, below the deck's face
                if (k == 0) continue;
                int a = (k - 1) * 4, b = k * 4;
                var across = s.right * sideSign;
                Quad(vertices, triangles, a + 0, a + 1, b + 1, b + 0, -across);   // face to the road
                Quad(vertices, triangles, a + 1, a + 2, b + 2, b + 1, s.up);      // top
                Quad(vertices, triangles, a + 2, a + 3, b + 3, b + 2, across);    // outer face
                Quad(vertices, triangles, a + 3, a + 0, b + 0, b + 3, -s.up);     // underside
            }
            int last = (run.Count - 1) * 4;
            Quad(vertices, triangles, 0, 1, 2, 3, -run[0].tangent);
            Quad(vertices, triangles, last + 0, last + 1, last + 2, last + 3, run[run.Count - 1].tangent);

            var mesh = new Mesh { name = "BridgeBeam" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var beam = CombatProps.AddMesh(build, mesh, concrete, "Beam", CombatRoles.Beam, convex: false);

            for (int k = 0; k + 1 < run.Count; k++)
            {
                var s0 = run[k];
                var s1 = run[k + 1];
                if (s0.position.y - build.land.GroundAt(s0.position.x, s0.position.z) < RailAbove) continue;
                CombatProps.AddRailing(build, Edge(s0, right, RailInset) + s0.up * BeamRise, Edge(s1, right, RailInset) + s1.up * BeamRise,
                    s0.up, railing);
            }
        }

        // a quad's two triangles, turned to face the way given
        static void Quad(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> t, int a, int b, int c, int d, Vector3 facing)
        {
            bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) < 0f;
            if (flip) t.AddRange(new[] { a, c, b, a, d, c });
            else t.AddRange(new[] { a, b, c, a, c, d });
        }

        static Vector3 Edge(TrackSample s, bool right, float outward) =>
            s.PointAt(right ? s.widthRight + outward : -(s.widthLeft + outward));

        // no boxes on the deck: a box there only pulls cars off it
        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into) => into.blocked.Add((span.from - 15f, span.to + 15f));
    }
}
