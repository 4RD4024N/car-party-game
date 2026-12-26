using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    public class TrackRaceTests
    {
        struct Built
        {
            public TrackSample[] samples;
            public TrackLine line;
            public TrackAnalysis analysis;
            public CrossSection[] sections;
            public List<TrackIssue> issues;
        }

        static Built Build(List<TrackControlPoint> points, bool closed)
        {
            var spline = new TrackSpline(points, closed);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings { spacing = 3f, minSpacing = 0.5f });
            var line = new TrackLine(samples, closed, table.TotalLength);
            var issues = new List<TrackIssue>();
            var analysis = TrackAnalyzer.Analyse(samples, closed, table.TotalLength, new TrackAnalysisSettings(), issues);
            return new Built
            {
                samples = samples,
                line = line,
                analysis = analysis,
                sections = BandAssigner.Assign(line, analysis, new TrackBandSettings()),
                issues = issues,
            };
        }

        static List<TrackControlPoint> Square() =>
            new TrackSketch(Vector3.zero, 0f, 6f)
                .Straight(150f).Arc(30f, 90f).Straight(300f).Arc(30f, 90f).Straight(300f).Arc(30f, 90f).Straight(300f).Arc(30f, 90f)
                .Straight(150f).Build(true);

        [Test]
        public void Barriers_ConcreteAtTheStart_TyresBehindRunoff_ArmcoElsewhere_AndClosedAllRound()
        {
            var b = Build(Square(), true);
            var settings = new TrackBarrierSettings();
            var runs = BarrierPlanner.Plan(b.line, b.sections, settings);

            foreach (bool right in new[] { false, true })
            {
                var side = runs.FindAll(r => r.right == right);
                Assert.That(side.Count, Is.GreaterThan(1));
                for (int i = 0; i < side.Count; i++)
                    Assert.That(side[(i + 1) % side.Count].from, Is.EqualTo(side[i].to), $"{(right ? "right" : "left")} run {i}");
            }

            BarrierType TypeAt(int sample, bool right)
            {
                foreach (var run in runs)
                {
                    if (run.right != right) continue;
                    var list = BarrierMeshBuilder.RunSamples(b.line, run);
                    if (list.IndexOf(sample) >= 0 && list[^1] != sample) return run.type;
                }
                return (BarrierType)255;
            }

            Assert.That(TypeAt(0, false), Is.EqualTo(BarrierType.Concrete), "at the start line");
            var corner = b.analysis.corners[1];
            Assert.That(b.sections[corner.apex].left.outer, Is.GreaterThanOrEqualTo(settings.tyreWallMinRunoff));
            Assert.That(TypeAt(corner.apex, false), Is.EqualTo(BarrierType.TyreWall), "outside of a corner");
            Assert.That(TypeAt(corner.apex, true), Is.EqualTo(BarrierType.Armco), "inside of a corner");
        }

        [Test]
        public void DriftTyres_LineTheOutsideOfEveryCorner_AndMarkItsApex()
        {
            var b = Build(Square(), true);
            var settings = new TrackBarrierSettings { tyresAtCorners = true, paintBlock = 2.5f, minRunLength = 12f };
            var runs = BarrierPlanner.Plan(b.line, b.sections, settings, b.analysis);

            BarrierRun At(int sample, bool right) =>
                runs.Find(r => r.right == right && BarrierMeshBuilder.RunSamples(b.line, r).IndexOf(sample) is var k && k >= 0 && sample != r.to);

            foreach (var corner in b.analysis.corners)
            {
                bool outside = corner.direction < 0;
                foreach (int i in new[] { corner.entry, corner.apex, corner.exit })
                {
                    var wall = At(i, outside);
                    Assert.That(wall.type, Is.EqualTo(BarrierType.TyreWall), $"{corner.Label} outside");
                    Assert.That(wall.paint[i], Is.EqualTo(TyrePaint.Outside));
                }
                var clip = At(corner.apex, !outside);
                Assert.That(clip.type, Is.EqualTo(BarrierType.TyreWall), $"{corner.Label} apex");
                Assert.That(clip.paint[corner.apex], Is.EqualTo(TyrePaint.Apex));
                foreach (var piece in BarrierMeshBuilder.Build(b.line, b.sections, clip, settings, 0.06f, 100f, "Clip"))
                    Assert.That(piece.looks, Is.Not.Empty);
            }
            var straight = runs.Find(r => r.type == BarrierType.Armco);
            Assert.That(BarrierMeshBuilder.RunSamples(b.line, straight).Count, Is.GreaterThan(1), "armco along the straights");
        }

        [Test]
        public void BarrierCollider_IsOneSmoothFaceTowardsTheRoad_AndTallerThanItLooks()
        {
            var b = Build(Square(), true);
            var settings = new TrackBarrierSettings();
            var runs = BarrierPlanner.Plan(b.line, b.sections, settings);
            foreach (var type in new[] { BarrierType.Concrete, BarrierType.TyreWall, BarrierType.Armco })
            {
                var run = runs.Find(r => r.type == type);
                var pieces = BarrierMeshBuilder.Build(b.line, b.sections, run, settings, 0.06f, 100f, type.ToString());
                Assert.That(pieces.Count, Is.GreaterThan(0), type.ToString());
                foreach (var piece in pieces)
                {
                    Assert.That(piece.visual.vertexCount, Is.GreaterThan(0));
                    var bounds = piece.collider.bounds;
                    Assert.That(bounds.max.y - b.samples[piece.fromSample].position.y, Is.GreaterThan(settings.colliderHeight - 0.5f));
                    Assert.That(piece.visual.bounds.max.y, Is.LessThan(bounds.max.y), "the collider rises above what is seen");

                    var v = piece.collider.vertices;
                    var n = piece.collider.normals;
                    var t = piece.collider.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                        if (face.sqrMagnitude < 1e-10f) continue;
                        Assert.That(Vector3.Dot(face, n[t[i]]), Is.GreaterThan(0f), $"{type} triangle {i / 3}");
                    }
                    foreach (var look in piece.looks ?? new List<(Mesh near, Mesh far)>())
                    {
                        Object.DestroyImmediate(look.near);
                        Object.DestroyImmediate(look.far);
                    }
                    if (piece.visual) Object.DestroyImmediate(piece.visual);
                    Object.DestroyImmediate(piece.collider);
                }
            }
        }

        [Test]
        public void TyreWall_NearStacksStandWhereTheFarStripDrawsThem()
        {
            var b = Build(Square(), true);
            var settings = new TrackBarrierSettings();
            var run = BarrierPlanner.Plan(b.line, b.sections, settings).Find(r => r.type == BarrierType.TyreWall);
            foreach (var piece in BarrierMeshBuilder.Build(b.line, b.sections, run, settings, 0.06f, 100f, "Tyres"))
            {
                Assert.That(piece.looks, Is.Not.Empty);
                foreach (var (near, far) in piece.looks)
                {
                    // both levels say what the tyre shader needs, and the far one is next to nothing
                    Assert.That(near.uv2.Length, Is.EqualTo(near.vertexCount));
                    Assert.That(far.uv2.Length, Is.EqualTo(far.vertexCount));
                    Assert.That(far.GetIndexCount(0) * 8, Is.LessThan(near.GetIndexCount(0)));
                    Assert.That(far.bounds.max.y, Is.EqualTo(near.bounds.max.y).Within(0.05f), "as tall near as far");
                    foreach (var v in far.uv2) Assert.That(v.y, Is.InRange(0f, 4f), "a known paint");
                    Object.DestroyImmediate(near);
                    Object.DestroyImmediate(far);
                }
                Object.DestroyImmediate(piece.collider);
            }
        }

        [Test]
        public void GrandstandFans_AreACardEachInTheirSeats_AndEveryStyleHasALighterFarLevel()
        {
            var stand = new CurvedStand();
            for (int i = 0; i <= 20; i++)
            {
                stand.front.Add(new Vector3(i * 1.5f, 0f, 0f));
                stand.outward.Add(Vector3.forward);
            }
            foreach (StandStyle style in System.Enum.GetValues(typeof(StandStyle)))
            {
                var look = new VenueStands { rows = 6, style = style };
                var fans = CurvedStandBuilder.Fans(stand, look, 5, 7, "Fans");
                Assert.That(fans.vertexCount / 4, Is.GreaterThan(50));
                Assert.That(fans.bounds.min.y, Is.EqualTo(look.frontHeight + look.rowRise).Within(1e-3f), "feet on the first row");
                foreach (var v in fans.uv2)
                {
                    Assert.That(v.x, Is.InRange(0f, 4f), "one of the shirts");
                    Assert.That(v.y, Is.GreaterThan(0f).And.LessThan(2f), "sitting or standing, and a number");
                }
                var near = CurvedStandBuilder.Build(stand, look, "Near");
                var far = CurvedStandBuilder.Build(stand, look, "Far", detail: false);
                Assert.That(near.subMeshCount, Is.LessThanOrEqualTo(6));
                Assert.That(far.triangles.Length, Is.LessThan(near.triangles.Length), style.ToString());
                Assert.That(far.bounds.max.y, Is.EqualTo(near.bounds.max.y).Within(0.3f), "as tall near as far");
                Object.DestroyImmediate(fans);
                Object.DestroyImmediate(near);
                Object.DestroyImmediate(far);
            }
        }

        [Test]
        public void BarrierFoot_StandsPastEveryBand()
        {
            var b = Build(Square(), true);
            for (int i = 0; i < b.samples.Length; i += 7)
            {
                var s = b.samples[i];
                foreach (bool right in new[] { false, true })
                {
                    var foot = BarrierPlanner.FootAt(s, b.sections[i], right, 0.06f);
                    var side = b.sections[i].Side(right);
                    float expected = (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap;
                    float lateral = Vector3.Dot(foot - s.position, s.right);
                    Assert.That(Mathf.Abs(lateral), Is.EqualTo(expected).Within(0.05f));
                    Assert.That(Mathf.Sign(lateral), Is.EqualTo(right ? 1f : -1f));
                }
            }
        }

        [Test]
        public void Race_GatesStartOnTheLine_FollowEveryCorner_AndAreNeverTooFarApart()
        {
            var b = Build(Square(), true);
            var settings = new RaceLayoutSettings();
            var layout = RaceLayoutPlanner.Plan(b.line, b.analysis, b.sections, settings, b.issues);

            Assert.That(layout.gateSamples[0], Is.EqualTo(0), "the start gate is the start line");
            Assert.That(layout.gates.Length, Is.GreaterThanOrEqualTo(b.analysis.corners.Count + 1));
            for (int g = 0; g < layout.gates.Length; g++)
            {
                int next = layout.gateSamples[(g + 1) % layout.gates.Length];
                float gap = b.line.Forward(layout.gateSamples[g], next);
                if (g == layout.gates.Length - 1) gap = b.line.length - b.samples[layout.gateSamples[g]].distance;
                Assert.That(gap, Is.LessThanOrEqualTo(settings.maxGateSpacing + 6f), $"after gate {g}");
                Assert.That(gap, Is.GreaterThanOrEqualTo(settings.minGateSpacing * 0.5f), $"after gate {g}");

                var s = b.samples[layout.gateSamples[g]];
                Assert.That(Vector3.Dot(layout.gates[g].rotation * Vector3.forward, s.tangent), Is.GreaterThan(0.95f));
                var sec = b.sections[layout.gateSamples[g]];
                Assert.That(layout.gateHalfWidths[g], Is.GreaterThanOrEqualTo(s.widthLeft + sec.left.Beyond - 0.01f));
                Assert.That(layout.gateHalfWidths[g], Is.GreaterThanOrEqualTo(s.widthRight + sec.right.Beyond - 0.01f));
            }
        }

        [Test]
        public void Race_GridIsBehindTheLine_OnTheRoad_FacingForward()
        {
            var b = Build(Square(), true);
            var layout = RaceLayoutPlanner.Plan(b.line, b.analysis, b.sections, new RaceLayoutSettings(), b.issues);
            var start = b.samples[0];
            Assert.That(layout.spawns.Length, Is.EqualTo(8));
            foreach (var spawn in layout.spawns)
            {
                Vector3 d = spawn.position - start.position;
                Assert.That(Vector3.Dot(d, start.tangent), Is.LessThan(-1f), "behind the start line");
                Assert.That(Mathf.Abs(Vector3.Dot(d, start.right)), Is.LessThan(start.widthLeft - 1f), "on the road");
                Assert.That(Vector3.Dot(spawn.rotation * Vector3.forward, start.tangent), Is.GreaterThan(0.95f), "facing the line");
            }
            Assert.That(b.issues.Exists(i => i.message.Contains("grid slot")), Is.False, "the grid is on the straight");
        }

        [Test]
        public void Race_PathAndFallHeight()
        {
            var b = Build(Square(), true);
            var settings = new RaceLayoutSettings();
            var layout = RaceLayoutPlanner.Plan(b.line, b.analysis, b.sections, settings, b.issues);
            Assert.That(layout.path.Length, Is.EqualTo(Mathf.RoundToInt(b.line.length / settings.pathSpacing)));
            for (int i = 0; i < layout.path.Length; i++)
            {
                float step = Vector3.Distance(layout.path[i], layout.path[(i + 1) % layout.path.Length]);
                Assert.That(step, Is.LessThan(settings.pathSpacing * 1.5f), $"path step {i}");
            }
            for (int g = 0; g < layout.gates.Length; g++)
                Assert.That(Vector3.Distance(layout.path[layout.gatePathIndex[g]], layout.gates[g].position), Is.LessThan(10f));

            float lowest = float.MaxValue;
            foreach (var s in b.samples) lowest = Mathf.Min(lowest, s.position.y);
            Assert.That(layout.fallY, Is.EqualTo(lowest - settings.fallBelow).Within(1e-3f));
        }

        [Test]
        public void Race_GatesKeepClearOfACrossing()
        {
            var points = new List<TrackControlPoint>();
            for (int i = 0; i < 48; i++)
            {
                float t = i * Mathf.PI * 2f / 48;
                points.Add(new TrackControlPoint(new Vector3(300f * Mathf.Sin(t) * Mathf.Cos(t), 5f * Mathf.Cos(t), 300f * Mathf.Sin(t))));
            }
            var b = Build(points, true);
            Assert.That(b.analysis.crossings.Count, Is.EqualTo(1));
            var settings = new RaceLayoutSettings();
            var layout = RaceLayoutPlanner.Plan(b.line, b.analysis, b.sections, settings, b.issues);
            var c = b.analysis.crossings[0];
            for (int g = 1; g < layout.gates.Length; g++)
            {
                Assert.That(b.line.Separation(layout.gateSamples[g], c.upper), Is.GreaterThanOrEqualTo(settings.crossingClearance - 5f), $"gate {g}");
                Assert.That(b.line.Separation(layout.gateSamples[g], c.lower), Is.GreaterThanOrEqualTo(settings.crossingClearance - 5f), $"gate {g}");
            }
        }
    }
}
