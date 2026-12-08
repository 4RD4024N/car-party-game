using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A wedge on one half of a fast straight: take it and fly, with a row of boxes hanging over its landing; leave it
    /// and drive on. Off a ramp of angle θ at speed v a car lands about v²·sin2θ/g further on a level road
    /// (30 m/s at 10° ≈ 31 m), so the landing is a long straight.
    /// </summary>
    [CombatPiece("ramp")]
    public class RampPiece : ICombatPiece, IPieceRaceData
    {
        public const float RampLength = 8f, RampHeight = 1.4f, Landing = 55f, RunUp = 30f;
        const float MinTakeOff = 22f;
        const float LaneHalfWidth = 8f;

        public float Length(System.Random random, Vector2 wish) => RampLength + Landing;

        public float Fits(CombatPlan plan, float from, float to)
        {
            if (PieceTools.MaxCurvature(plan, from + RampLength, to) > 1f / 260f) return 0f;
            float k = PieceTools.MaxCurvature(plan, from - RunUp, to);
            float straight = Mathf.Clamp01(Mathf.InverseLerp(1f / 160f, 1f / 360f, k));
            float speed = PieceTools.MinSpeed(plan, from - RunUp, from);
            return straight * Mathf.Clamp01((speed - MinTakeOff + 4f) / 8f);
        }

        public void Shape(CombatPlan plan, PieceSpan span)
        {
            var mid = plan.samples[plan.SampleAt(span.from)];
            // wide enough that the half without the ramp is a whole lane
            float left = Mathf.Max(mid.widthLeft, LaneHalfWidth), right = Mathf.Max(mid.widthRight, LaneHalfWidth);
            PieceTools.SetWidth(plan, span.from - 10f, span.to, left, right, 25f, plan.definition.widths.insideRadiusShare);
            foreach (bool side in new[] { false, true })
                PieceTools.FixEdge(plan, "open", span.from - 15f, span.to, side, default, 5f);
        }

        /// <summary>Which half and how far across: the ramp's lane from the road's middle out to near its edge.</summary>
        static (float from, float to) Lane(CombatPlan plan, PieceSpan span)
        {
            var s = plan.samples[plan.SampleAt(span.from)];
            bool right = (span.seed & 1) == 0;
            return right ? (0.6f, s.widthRight - 0.8f) : (-(s.widthLeft - 0.8f), -0.6f);
        }

        public void Build(CombatBuild build, PieceSpan span)
        {
            var plan = build.plan;
            var (a, b) = Lane(plan, span);
            var start = plan.samples[plan.SampleAt(span.from)];
            var end = SeamBlend.Interpolate(plan, span.from + RampLength, out _);
            var mesh = Wedge(start, end, a, b, RampHeight);
            var ramp = CombatProps.AddMesh(build, mesh, build.generator.PropMaterial, "Ramp", CombatRoles.Ramp);
            // chevrons up the slope, in the boost pads' colour: from a distance it reads as "take me"
            var mark = build.generator.MarkMaterial;
            if (!ramp || !mark) return;
            var foot = start.PointAt(0.5f * (a + b));
            var top = end.PointAt(0.5f * (a + b)) + end.up * RampHeight;
            var slope = top - foot;
            var normal = Vector3.Cross(slope, start.right).normalized;
            if (Vector3.Dot(normal, start.up) < 0f) normal = -normal;
            var chevrons = new GameObject("Chevrons");
            chevrons.transform.SetParent(ramp.transform, false);
            chevrons.transform.SetLocalPositionAndRotation(foot + 0.5f * slope + normal * 0.03f, Quaternion.LookRotation(slope.normalized, normal));
            chevrons.AddComponent<MeshFilter>().sharedMesh = BoostPadMesh.Chevrons(0.4f * slope.magnitude, 0.35f * Mathf.Abs(b - a));
            var meshRenderer = chevrons.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = mark;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A wedge lying on the road between two cross-sections, from lateral <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static Mesh Wedge(TrackSample start, TrackSample end, float a, float b, float height)
        {
            const float Sink = 0.04f;
            Vector3 f0 = start.PointAt(a) - start.up * Sink, f1 = start.PointAt(b) - start.up * Sink;
            Vector3 b0 = end.PointAt(a) - end.up * Sink, b1 = end.PointAt(b) - end.up * Sink;
            Vector3 t0 = b0 + end.up * (height + Sink), t1 = b1 + end.up * (height + Sink);
            // flat-shaded faces: each its own vertices
            var vertices = new[]
            {
                f0, t0, t1, f1,       // slope
                b0, b1, t1, t0,       // back
                f0, b0, t0,           // side a
                f1, t1, b1,           // side b
                f0, f1, b1, b0,       // bottom
            };
            var triangles = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7,
                8, 9, 10,
                11, 12, 13,
                14, 15, 16, 14, 16, 17,
            };
            // every face turned to face out of the wedge, whichever side a is
            var centre = (f0 + f1 + b0 + b1 + t0 + t1) / 6f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 v0 = vertices[triangles[i]], v1 = vertices[triangles[i + 1]], v2 = vertices[triangles[i + 2]];
                if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), (v0 + v1 + v2) / 3f - centre) < 0f)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            var mesh = new Mesh { name = "Ramp" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // a row of boxes across the ramp's lane at its lip, as high over the ramp as a box over the road: every car that
        // takes the ramp drives through it, a low one too (hung in its flight path they were out of reach of a low or a
        // slow car, 2026-12-08); nothing else on the run-up or landing
        const float LipBack = 1.5f, OverRamp = 1.2f;

        public void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into)
        {
            var (a, b) = Lane(plan, span);
            float along = RampLength - LipBack;
            RaceExtrasPlanner.AddRowAcross(plan, into, span.from + along, a + 0.8f, b - 0.8f, RampHeight * along / RampLength + OverRamp, true);
            into.blocked.Add((span.from - RunUp, span.to));
        }
    }
}
