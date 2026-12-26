using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    public class TrackBandTests
    {
        struct Built
        {
            public TrackSample[] samples;
            public TrackLine line;
            public TrackAnalysis analysis;
            public CrossSection[] sections;
        }

        static Built Build(List<TrackControlPoint> points, bool closed, TrackBandSettings bands = null)
        {
            var spline = new TrackSpline(points, closed);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings { spacing = 3f, minSpacing = 0.5f });
            var line = new TrackLine(samples, closed, table.TotalLength);
            var analysis = TrackAnalyzer.Analyse(samples, closed, table.TotalLength, new TrackAnalysisSettings(), new List<TrackIssue>());
            return new Built
            {
                samples = samples,
                line = line,
                analysis = analysis,
                sections = BandAssigner.Assign(line, analysis, bands ?? new TrackBandSettings()),
            };
        }

        static List<TrackControlPoint> Corner(float radius, float degrees, float halfWidth = 6f) =>
            new TrackSketch(Vector3.zero, 0f, halfWidth).Straight(300f).Arc(radius, degrees).Straight(300f).Build(false);

        static float Beyond(SideBands side) => side.Beyond;

        [Test]
        public void Kerbs_InsideAtTheApex_OutsideOnTheExit_NoneOnTheStraight()
        {
            var b = Build(Corner(40f, 90f), false);
            var corner = b.analysis.corners[0];
            Assert.That(b.sections[corner.apex].right.kerb, Is.GreaterThan(1f), "inside kerb at the apex");

            int exitSide = IndexAt(b.samples, b.samples[corner.exit].distance + 5f);
            Assert.That(b.sections[exitSide].left.kerb, Is.GreaterThan(1f), "outside kerb past the exit");

            int straight = IndexAt(b.samples, 100f);
            Assert.That(b.sections[straight].left.kerb, Is.EqualTo(0f));
            Assert.That(b.sections[straight].right.kerb, Is.EqualTo(0f));
            Assert.That(b.sections[straight].left.grass, Is.EqualTo(new TrackBandSettings().grassWidth));
        }

        [Test]
        public void Runoff_OnTheOutside_GravelWhenSlow_AsphaltWhenFast()
        {
            var slow = Build(Corner(25f, -90f), false);
            var c = slow.analysis.corners[0];
            var apex = slow.sections[c.apex];
            Assert.That(apex.right.outer, Is.GreaterThan(5f), "run-off on the outside");
            Assert.That(apex.right.outerType, Is.EqualTo(BandType.Gravel));
            Assert.That(apex.left.outer, Is.EqualTo(0f), "nothing beyond the grass on the inside");

            var fast = Build(Corner(160f, -90f), false);
            var f = fast.analysis.corners[0];
            Assert.That(fast.sections[f.apex].right.outerType, Is.EqualTo(BandType.Runoff), $"apex {f.apexSpeed:0} m/s");
            Assert.That(fast.sections[f.apex].right.outer, Is.GreaterThan(apex.right.outer), "faster entry, deeper run-off");

            int straight = IndexAt(slow.samples, 60f);
            Assert.That(slow.sections[straight].right.outer, Is.EqualTo(0f), "no run-off far from the corner");
        }

        [Test]
        public void Runoff_KeepsItsKindToItsTip_AndEndsWithoutANeedle()
        {
            foreach (var (radius, kind) in new[] { (160f, BandType.Runoff), (25f, BandType.Gravel) })
            {
                var b = Build(Corner(radius, -90f), false);
                int with = 0;
                for (int i = 0; i < b.sections.Length; i++)
                    foreach (var side in new[] { b.sections[i].left, b.sections[i].right })
                    {
                        if (side.outer <= 0f) continue;
                        with++;
                        Assert.That(side.outerType, Is.EqualTo(kind), $"radius {radius} sample {i}, {side.outer:0.0} m wide");
                        Assert.That(side.outer, Is.GreaterThan(1f), $"radius {radius} sample {i}: a sliver");
                    }
                Assert.That(with, Is.GreaterThan(5));
            }
        }

        [Test]
        public void Mesh_KnowsHowFarTheSeamIs([Values] bool landAsVerge)
        {
            var b = Build(Corner(25f, -90f), false);
            var heights = new RoadMeshBuilder.BandHeights { kerb = 0.03f, gravel = 0.06f, skipGrass = landAsVerge };
            var mesh = RoadMeshBuilder.BuildSingle(b.samples, b.sections, heights, false, b.line.length, 4);
            var seams = new List<Vector3>();
            mesh.GetUVs(2, seams);
            Assert.That(seams.Count, Is.EqualTo(mesh.vertexCount));
            int columns = mesh.vertexCount / b.samples.Length, row = b.analysis.corners[0].apex;
            var side = b.sections[row].right;
            var ofRow = seams.GetRange(row * columns, columns);
            Assert.That(ofRow.Exists(s => Mathf.Abs(s.x) < 1e-3f && Mathf.Abs(s.y - side.outer) < 1e-3f && s.z == 1f), "0 on the seam, gravel beyond it");
            Assert.That(ofRow.Exists(s => Mathf.Abs(s.y) < 1e-3f && Mathf.Abs(s.x - side.outer) < 1e-3f), "0 at the trap's far edge");
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void InsideOfATightBend_StaysWithinItsRadius()
        {
            var settings = new TrackBandSettings();
            var b = Build(Corner(14f, 120f, 6f), false, settings);
            var corner = b.analysis.corners[0];
            for (int i = corner.entry; i <= corner.exit; i++)
            {
                float k = Mathf.Abs(b.analysis.smoothedCurvature[i]);
                var inside = b.sections[i].right;
                float total = b.samples[i].widthRight + inside.Beyond + inside.barrierGap;
                Assert.That(total, Is.LessThanOrEqualTo(settings.insideRadiusShare / k + 0.01f), $"sample {i}");
            }
        }

        [Test]
        public void BandsBetweenTwoCloseStretches_MeetHalfway()
        {
            // two straights 30 m apart, 12 m roads: 18 m of ground, but each side asks for 20 m of grass
            var bands = new TrackBandSettings { grassWidth = 20f };
            var points = new TrackSketch(Vector3.zero, 0f, 6f).Straight(300f).Arc(15f, 180f).Straight(300f).Arc(15f, 180f).Build(true);
            var b = Build(points, true, bands);

            int mid = IndexAt(b.samples, 150f); // first straight, heading +z; the other straight is to its right
            var right = b.sections[mid].right;
            float gapBetweenRoads = 30f - 12f;
            Assert.That(right.Beyond + right.barrierGap, Is.LessThanOrEqualTo(gapBetweenRoads * 0.5f + 0.6f));
            Assert.That(b.sections[mid].left.grass, Is.EqualTo(20f), "the open side keeps its grass");
        }

        [Test]
        public void BandedMesh_HasASubmeshPerBand_AndColumnsInOrder()
        {
            var b = Build(Corner(30f, 90f), false);
            const int lateral = 4;
            var heights = new RoadMeshBuilder.BandHeights { kerb = 0.03f, gravel = 0.06f };
            var mesh = RoadMeshBuilder.BuildSingle(b.samples, b.sections, heights, false, b.line.length, lateral);

            Assert.That(mesh.subMeshCount, Is.EqualTo(RoadMeshBuilder.BandSubmeshCount));
            Assert.That(mesh.GetIndexCount((int)BandType.Asphalt), Is.GreaterThan(0));
            Assert.That(mesh.GetIndexCount((int)BandType.EdgeLine), Is.GreaterThan(0));
            Assert.That(mesh.GetIndexCount((int)BandType.Kerb), Is.GreaterThan(0));
            Assert.That(mesh.GetIndexCount((int)BandType.Grass), Is.GreaterThan(0));
            Assert.That(mesh.GetIndexCount((int)BandType.Gravel), Is.GreaterThan(0));

            int side = RoadMeshBuilder.KerbSegments + 3; // outer end, grass end, the kerb's columns, road edge
            int columns = lateral + 1 + 2 * side;
            Assert.That(mesh.vertexCount, Is.EqualTo(b.samples.Length * columns));
            var uv = mesh.uv;
            for (int r = 0; r < b.samples.Length; r++)
            for (int c = 1; c < columns; c++)
                Assert.That(uv[r * columns + c].x, Is.GreaterThanOrEqualTo(uv[r * columns + c - 1].x - 1e-4f), $"row {r} column {c}");

            int row = b.analysis.corners[0].apex;
            var sec = b.sections[row];
            float asphaltLeft = uv[row * columns + side].x, asphaltRight = uv[row * columns + side + lateral].x;
            Assert.That(asphaltRight - asphaltLeft,
                Is.EqualTo(b.samples[row].widthLeft + b.samples[row].widthRight - sec.left.line - sec.right.line).Within(1e-3f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Kerb_HasARoundedCrown_FlatAtBothEdges()
        {
            var b = Build(Corner(40f, 90f), false);
            const int lateral = 4;
            const float crown = 0.06f;
            var heights = new RoadMeshBuilder.BandHeights { kerb = crown, gravel = 0.06f };
            var mesh = RoadMeshBuilder.BuildSingle(b.samples, b.sections, heights, false, b.line.length, lateral);
            int side = RoadMeshBuilder.KerbSegments + 3;
            int columns = lateral + 1 + 2 * side;
            int row = b.analysis.corners[0].apex;
            var s = b.samples[row];
            float kerb = b.sections[row].right.kerb;
            Assert.That(kerb, Is.GreaterThan(0.6f), "a full-width kerb at the apex");

            var v = mesh.vertices;
            var n = mesh.normals;
            int edge = row * columns + side + lateral + 1;
            float Lift(int c) => Vector3.Dot(v[c] - s.PointAt(Vector3.Dot(v[c] - s.position, s.right)), s.up);
            Assert.That(Lift(edge), Is.EqualTo(0f).Within(1e-3f), "level with the road at its edge");
            Assert.That(Lift(edge + RoadMeshBuilder.KerbSegments / 2), Is.EqualTo(crown).Within(1e-3f), "highest in the middle");
            Assert.That(Lift(edge + RoadMeshBuilder.KerbSegments), Is.EqualTo(0f).Within(1e-3f), "level again at its outer edge");
            Assert.That(Vector3.Angle(n[edge], s.up), Is.LessThan(0.1f), "no crease where it meets the road");
            // On its way up the normal leans back towards the road (left), on its way down out towards the verge (right).
            Assert.That(Vector3.Dot(n[edge + 1], s.right), Is.LessThan(-0.01f));
            Assert.That(Vector3.Dot(n[edge + RoadMeshBuilder.KerbSegments - 1], s.right), Is.GreaterThan(0.01f));

            // Where there is no kerb its columns collapse with no crown: no wall at the road's edge.
            int straight = IndexAt(b.samples, 100f);
            int flat = straight * columns + side + lateral + 1;
            for (int c = 0; c <= RoadMeshBuilder.KerbSegments; c++)
                Assert.That(Mathf.Abs(Vector3.Dot(v[flat + c] - b.samples[straight].position, b.samples[straight].up)), Is.LessThan(1e-3f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void SurfaceMap_FindsTheBandUnderAPoint()
        {
            var b = Build(Corner(30f, -90f), false);
            var go = new GameObject("map");
            try
            {
                var map = go.AddComponent<TrackSurfaceMap>();
                map.Bake(b.samples, b.sections);
                var corner = b.analysis.corners[0];
                var s = b.samples[corner.apex];
                var sec = b.sections[corner.apex];

                Assert.That(Band(map, s.PointAt(0f)), Is.EqualTo(BandType.Asphalt));
                Assert.That(Band(map, s.PointAt(s.widthRight - 0.1f)), Is.EqualTo(BandType.EdgeLine));
                Assert.That(Band(map, s.PointAt(-(s.widthLeft + sec.left.kerb * 0.5f))), Is.EqualTo(BandType.Kerb), "inside kerb");
                float grassMid = s.widthRight + sec.right.kerb + sec.right.grass * 0.5f;
                Assert.That(Band(map, s.PointAt(grassMid)), Is.EqualTo(BandType.Grass));
                float outerMid = s.widthRight + sec.right.kerb + sec.right.grass + sec.right.outer * 0.5f;
                Assert.That(Band(map, s.PointAt(outerMid)), Is.EqualTo(sec.right.outerType), "run-off on the outside");
                Assert.That(Band(map, s.PointAt(s.widthRight + sec.right.Beyond + 5f)), Is.EqualTo(BandType.None), "past it all");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static BandType Band(TrackSurfaceMap map, Vector3 point)
        {
            map.TryGetBand(point, out var band, out _, out _);
            return band;
        }

        static int IndexAt(TrackSample[] samples, float distance)
        {
            int best = 0;
            for (int i = 0; i < samples.Length; i++)
                if (Mathf.Abs(samples[i].distance - distance) < Mathf.Abs(samples[best].distance - distance)) best = i;
            return best;
        }
    }
}
