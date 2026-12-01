using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Pure math checks for the track generator's spline, sampling, frames, validation and road mesh.</summary>
    public class TrackGenMathTests
    {
        const float Eps = 1e-3f;

        static List<Vector3> Circle(float radius, int points, float height = 0f)
        {
            var list = new List<Vector3>();
            // Anticlockwise seen from above (x right, z up): a left-hand loop.
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                list.Add(new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
            }
            return list;
        }

        static TrackSamplingSettings Settings(float spacing = 2f, FrameMode mode = FrameMode.Level) =>
            new() { spacing = spacing, maxAngleStep = 3f, minSpacing = 0.25f, frameMode = mode, alpha = 0.5f };

        // ================= Catmull-Rom =================

        [Test]
        public void Spline_PassesThroughEveryControlPoint([Values(0f, 0.5f, 1f)] float alpha)
        {
            var points = new List<Vector3> { new(0, 0, 0), new(10, 0, 3), new(25, 2, -4), new(30, 1, 20), new(5, 0, 18) };
            foreach (bool closed in new[] { true, false })
            {
                var spline = new TrackSpline(points, closed, alpha);
                for (int i = 0; i < points.Count; i++)
                    Assert.That(Vector3.Distance(spline.Evaluate(i), points[i]), Is.LessThan(Eps), $"point {i}, closed {closed}");
            }
        }

        [Test]
        public void Spline_AnalyticDerivativeMatchesFiniteDifference()
        {
            var spline = new TrackSpline(new List<Vector3> { new(0, 0, 0), new(2, 0, 30), new(40, 3, 31), new(45, 0, 0) }, true);
            for (float u = 0.05f; u < spline.SegmentCount; u += 0.37f)
            {
                spline.Evaluate(u, out Vector3 derivative);
                const float h = 1e-3f;
                Vector3 numeric = (spline.Evaluate(u + h) - spline.Evaluate(u - h)) / (2f * h);
                Assert.That(Vector3.Distance(derivative, numeric), Is.LessThan(0.05f * Mathf.Max(1f, numeric.magnitude)), $"u {u}");
            }
        }

        [Test]
        public void Spline_IsContinuousAcrossSegmentsAndTheSeam()
        {
            var spline = new TrackSpline(Circle(50f, 6), true);
            for (int i = 0; i <= spline.SegmentCount; i++)
            {
                spline.Evaluate(i - 1e-4f, out Vector3 before);
                spline.Evaluate(i + 1e-4f, out Vector3 after);
                Assert.That(Vector3.Angle(before, after), Is.LessThan(0.5f), $"tangent kink at point {i}");
            }
        }

        [Test]
        public void Centripetal_DoesNotLoopWhereUniformDoes()
        {
            // Two points close together between far ones: the classic case where uniform Catmull-Rom forms a loop.
            var points = new List<Vector3> { new(0, 0, 0), new(0, 0, 100), new(1, 0, 100.5f), new(100, 0, 100) };
            Assert.That(SelfIntersects(new TrackSpline(points, false, 0.5f), 1), Is.False, "centripetal");
            Assert.That(SelfIntersects(new TrackSpline(points, false, 0f), 1), Is.True, "uniform (the case is a real loop)");
        }

        static bool SelfIntersects(TrackSpline spline, int segment)
        {
            var poly = new List<Vector2>();
            for (int k = 0; k <= 400; k++)
            {
                Vector3 p = spline.Evaluate(segment - 0.3f + 1.6f * k / 400f);
                poly.Add(new Vector2(p.x, p.z));
            }
            for (int i = 0; i < poly.Count - 1; i++)
            for (int j = i + 2; j < poly.Count - 1; j++)
                if (SegmentsCross(poly[i], poly[i + 1], poly[j], poly[j + 1])) return true;
            return false;
        }

        static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float Cross(Vector2 o, Vector2 p, Vector2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return d1 * d2 < 0f && d3 * d4 < 0f;
        }

        // ================= Arc length and sampling =================

        [Test]
        public void ArcLength_OfACircleIsItsCircumference()
        {
            var spline = new TrackSpline(Circle(100f, 12), true);
            float length = new ArcLengthTable(spline, 128).TotalLength;
            Assert.That(length, Is.EqualTo(2f * Mathf.PI * 100f).Within(2f * Mathf.PI * 100f * 0.005f));
        }

        [Test]
        public void ArcLength_ParameterAtDistanceRoundTrips()
        {
            var spline = new TrackSpline(new List<Vector3> { new(0, 0, 0), new(5, 0, 60), new(80, 4, 70), new(60, 0, -10) }, true);
            var table = new ArcLengthTable(spline, 128);
            // Walking the curve by the table's parameters in equal distance steps gives equal chord lengths.
            const int steps = 200;
            float step = table.TotalLength / steps;
            Vector3 prev = spline.Evaluate(table.ParameterAt(0f));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = spline.Evaluate(table.ParameterAt(i * step));
                Assert.That(Vector3.Distance(prev, p), Is.EqualTo(step).Within(step * 0.02f), $"step {i}");
                prev = p;
            }
        }

        [Test]
        public void Sampler_StraightsUseTheFullSpacingAndBendsGetCloser()
        {
            // A long straight into a tight hairpin.
            var points = new List<Vector3> { new(0, 0, 0), new(0, 0, 200), new(10, 0, 215), new(20, 0, 200), new(20, 0, 0) };
            var spline = new TrackSpline(points, false);
            var samples = TrackSampler.Sample(spline, Settings(spacing: 4f));
            float straightGap = samples[3].distance - samples[2].distance;
            Assert.That(straightGap, Is.EqualTo(4f).Within(Eps));

            float minGap = float.MaxValue;
            for (int i = 1; i < samples.Length; i++) minGap = Mathf.Min(minGap, samples[i].distance - samples[i - 1].distance);
            Assert.That(minGap, Is.LessThan(2f), "the hairpin is sampled closer than the straight");

            // The angle limit holds wherever the spacing could still shrink; at the hairpin's apex (radius ~2.6 m) the minimum
            // spacing wins, as it should.
            for (int i = 1; i < samples.Length; i++)
                if (samples[i].distance - samples[i - 1].distance > 0.25f + Eps)
                    Assert.That(Vector3.Angle(samples[i - 1].tangent, samples[i].tangent), Is.LessThan(3.5f), $"sample {i}");
        }

        [Test]
        public void Sampler_OpenLineEndsExactlyAtItsEnd()
        {
            var spline = new TrackSpline(new List<Vector3> { new(0, 0, 0), new(0, 0, 50), new(30, 0, 90) }, false);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, Settings(3f));
            Assert.That(samples[0].distance, Is.EqualTo(0f));
            Assert.That(samples[^1].distance, Is.EqualTo(table.TotalLength).Within(Eps));
            Assert.That(Vector3.Distance(samples[^1].position, new Vector3(30, 0, 90)), Is.LessThan(0.01f));
        }

        [Test]
        public void Sampler_ClosedLoopLeavesNoSliverAtTheSeam()
        {
            var spline = new TrackSpline(Circle(80f, 8), true);
            var table = new ArcLengthTable(spline);
            var settings = Settings(5f);
            var samples = TrackSampler.Sample(spline, table, settings);
            float lastGap = table.TotalLength - samples[^1].distance;
            Assert.That(lastGap, Is.GreaterThan(settings.minSpacing * 0.5f));
            Assert.That(lastGap, Is.LessThanOrEqualTo(settings.spacing * 1.25f + Eps));
        }

        [Test]
        public void Sampler_IsDeterministic()
        {
            var points = new List<Vector3> { new(0, 0, 0), new(40, 2, 10), new(60, 5, 70), new(-20, 1, 50) };
            var a = TrackSampler.Sample(new TrackSpline(points, true), Settings());
            var b = TrackSampler.Sample(new TrackSpline(points, true), Settings());
            Assert.That(a.Length, Is.EqualTo(b.Length));
            for (int i = 0; i < a.Length; i++)
            {
                Assert.That(a[i].position, Is.EqualTo(b[i].position));
                Assert.That(a[i].right, Is.EqualTo(b[i].right));
            }
        }

        // ================= Frames, bank, curvature =================

        [Test]
        public void LevelFrame_IsOrthonormalAndRightIsHorizontal()
        {
            var points = new List<Vector3> { new(0, 0, 0), new(30, 8, 40), new(80, 0, 50), new(70, -5, -10) };
            var samples = TrackSampler.Sample(new TrackSpline(points, true), Settings());
            foreach (var s in samples)
            {
                Assert.That(s.tangent.magnitude, Is.EqualTo(1f).Within(Eps));
                Assert.That(s.right.magnitude, Is.EqualTo(1f).Within(Eps));
                Assert.That(Vector3.Dot(s.tangent, s.right), Is.EqualTo(0f).Within(Eps));
                Assert.That(Vector3.Dot(s.tangent, s.up), Is.EqualTo(0f).Within(Eps));
                Assert.That(s.right.y, Is.EqualTo(0f).Within(Eps), "no bank: level across");
                Assert.That(s.up.y, Is.GreaterThan(0f), "the surface faces up");
            }
        }

        [Test]
        public void Bank_PositiveLowersTheRightEdge()
        {
            var points = new List<TrackControlPoint>
            {
                new(new Vector3(0, 0, 0), 5f, 10f), new(new Vector3(0, 0, 50), 5f, 10f), new(new Vector3(0, 0, 100), 5f, 10f),
            };
            var samples = TrackSampler.Sample(new TrackSpline(points, false), Settings());
            var mid = samples[samples.Length / 2];
            Assert.That(mid.RightEdge.y, Is.LessThan(mid.LeftEdge.y));
            Assert.That(Vector3.Angle(mid.up, Vector3.up), Is.EqualTo(10f).Within(0.1f));
        }

        [Test]
        public void Curvature_OfACircleIsAboutOneOverRadius_SignedByDirection()
        {
            // Catmull-Rom is only C1: through points on a circle its curvature swings about ±10% around 1/R (and jumps at the
            // control points), though the radius is off by well under 0.1%. So: every sample within 15% of 1/R with the
            // right sign, and the curvature summed over the lap is exactly one full turn.
            const float radius = 60f;
            var leftSpline = new TrackSpline(Circle(radius, 16), true);
            var leftTable = new ArcLengthTable(leftSpline);
            var left = TrackSampler.Sample(leftSpline, leftTable, Settings());
            var clockwise = Circle(radius, 16);
            clockwise.Reverse();
            var right = TrackSampler.Sample(new TrackSpline(clockwise, true), Settings());

            foreach (var s in left) Assert.That(s.curvature, Is.EqualTo(-1f / radius).Within(0.15f / radius));
            foreach (var s in right) Assert.That(s.curvature, Is.EqualTo(1f / radius).Within(0.15f / radius));

            float turning = 0f;
            for (int i = 0; i < left.Length; i++)
            {
                float next = i + 1 < left.Length ? left[i + 1].distance : leftTable.TotalLength;
                turning += left[i].curvature * (next - left[i].distance);
            }
            Assert.That(turning, Is.EqualTo(-2f * Mathf.PI).Within(0.02f));
        }

        [Test]
        public void Grade_MatchesARamp()
        {
            var points = new List<Vector3> { new(0, 0, 0), new(0, 5, 50), new(0, 10, 100) };
            var samples = TrackSampler.Sample(new TrackSpline(points, false), Settings());
            Assert.That(samples[samples.Length / 2].grade, Is.EqualTo(0.1f).Within(0.002f));
        }

        [Test]
        public void RotationMinimizingFrame_ClosesWithoutATwistAtTheSeam()
        {
            // A loop that climbs and drops while it turns: transported frames pick up twist the seam must not show.
            var points = new List<Vector3> { new(0, 0, 0), new(60, 25, 10), new(80, 0, 70), new(20, -15, 90), new(-30, 10, 40) };
            var samples = TrackSampler.Sample(new TrackSpline(points, true), Settings(1f, FrameMode.RotationMinimizing));
            var first = samples[0];
            var last = samples[^1];
            // Over the last short step the frame barely turns, so the step into the seam must be as small as the others.
            float seamTurn = Vector3.Angle(last.right, first.right);
            float maxStep = 0f;
            for (int i = 1; i < samples.Length; i++) maxStep = Mathf.Max(maxStep, Vector3.Angle(samples[i - 1].right, samples[i].right));
            Assert.That(seamTurn, Is.LessThan(maxStep * 1.5f + 0.5f));
            foreach (var s in samples)
            {
                Assert.That(Vector3.Dot(s.tangent, s.right), Is.EqualTo(0f).Within(Eps));
                Assert.That(Vector3.Dot(s.up, s.right), Is.EqualTo(0f).Within(Eps));
            }
        }

        // ================= Validation =================

        [Test]
        public void Validator_FlagsAFoldingInsideEdge()
        {
            // Radius 15 m, inside half-width 14 m: the margin (x1.2) is broken.
            var points = new List<TrackControlPoint>();
            foreach (var p in Circle(15f, 10)) points.Add(new TrackControlPoint(p, 14f));
            var samples = TrackSampler.Sample(new TrackSpline(points, true), Settings(1f));
            var issues = TrackValidator.Validate(samples, new TrackValidationLimits());
            Assert.That(issues.Exists(i => i.severity == TrackIssueSeverity.Error && i.message.Contains("too tight")));

            var wide = new List<TrackControlPoint>();
            foreach (var p in Circle(100f, 10)) wide.Add(new TrackControlPoint(p, 6f));
            var fine = TrackValidator.Validate(TrackSampler.Sample(new TrackSpline(wide, true), Settings()), new TrackValidationLimits());
            Assert.That(fine, Is.Empty);
        }

        [Test]
        public void Validator_ReportsAStretchOnce()
        {
            var points = new List<Vector3> { new(0, 0, 0), new(0, 0, 50), new(0, 15, 100), new(0, 30, 150), new(0, 30, 200) };
            var issues = TrackValidator.Validate(TrackSampler.Sample(new TrackSpline(points, false), Settings()), new TrackValidationLimits());
            Assert.That(issues.FindAll(i => i.message.StartsWith("Steep")).Count, Is.EqualTo(1));
        }

        // ================= Road mesh =================

        [Test]
        public void RoadMesh_TrianglesFaceUpAlongTheSurfaceNormals()
        {
            var spline = new TrackSpline(Circle(70f, 8), true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, Settings());
            var mesh = RoadMeshBuilder.BuildSingle(samples, true, table.TotalLength, 4);
            var v = mesh.vertices;
            var n = mesh.normals;
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                Assert.That(Vector3.Dot(face, n[t[i]]), Is.GreaterThan(0f), $"triangle {i / 3} winds the wrong way");
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void RoadMesh_UVsAreInMetres_AndTheLapSeamCloses()
        {
            var spline = new TrackSpline(Circle(70f, 8), true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, Settings());
            const int lateral = 4;
            var mesh = RoadMeshBuilder.BuildSingle(samples, true, table.TotalLength, lateral);
            int columns = lateral + 1;
            Assert.That(mesh.vertexCount, Is.EqualTo((samples.Length + 1) * columns));

            var v = mesh.vertices;
            var uv = mesh.uv;
            var uv2 = mesh.uv2;
            // Across: U spans exactly the road's width in metres.
            Assert.That(uv[columns - 1].x - uv[0].x, Is.EqualTo(samples[0].widthLeft + samples[0].widthRight).Within(Eps));
            Assert.That(Vector3.Distance(v[0], v[columns - 1]), Is.EqualTo(uv[columns - 1].x - uv[0].x).Within(0.01f));
            // Last row sits on the first row, one lap further in V.
            int lastRow = samples.Length * columns;
            for (int c = 0; c < columns; c++)
            {
                Assert.That(Vector3.Distance(v[c], v[lastRow + c]), Is.LessThan(Eps));
                Assert.That(uv[lastRow + c].y, Is.EqualTo(table.TotalLength).Within(Eps));
                Assert.That(uv2[lastRow + c].y, Is.EqualTo(1f).Within(Eps));
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void RoadMesh_ChunksCoverTheLapWithoutGapsOrStubs()
        {
            var spline = new TrackSpline(Circle(150f, 12), true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, Settings());
            var settings = new RoadMeshSettings { lateralSegments = 2, chunkLength = 100f };
            var chunks = RoadMeshBuilder.Build(samples, true, table.TotalLength, settings);

            Assert.That(chunks[0].fromSample, Is.EqualTo(0));
            Assert.That(chunks[^1].toSample, Is.EqualTo(0), "the last chunk closes back to the first sample");
            for (int i = 1; i < chunks.Count; i++)
                Assert.That(chunks[i].fromSample, Is.EqualTo(chunks[i - 1].toSample), "chunks share their boundary row");
            float lastLength = table.TotalLength - samples[chunks[^1].fromSample].distance;
            Assert.That(lastLength, Is.GreaterThanOrEqualTo(settings.chunkLength / 3f - 5f));
            foreach (var c in chunks) Object.DestroyImmediate(c.mesh);
        }
    }
}
