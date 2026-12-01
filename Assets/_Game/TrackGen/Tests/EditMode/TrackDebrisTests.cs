using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Checks for the marks on the track (skids, marbles, gravel, dirt) and the loose things.</summary>
    public class TrackDebrisTests
    {
        struct Built
        {
            public TrackSample[] samples;
            public TrackLine line;
            public TrackAnalysis analysis;
            public CrossSection[] sections;
        }

        static Built Build()
        {
            var definition = ScriptableObject.CreateInstance<TrackDefinition>();
            definition.ResetToDefaultLayout();
            var points = definition.controlPoints;
            Object.DestroyImmediate(definition);
            var spline = new TrackSpline(points, true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings());
            var line = new TrackLine(samples, true, table.TotalLength);
            var analysis = TrackAnalyzer.Analyse(samples, true, table.TotalLength, new TrackAnalysisSettings(), new List<TrackIssue>());
            return new Built { samples = samples, line = line, analysis = analysis, sections = BandAssigner.Assign(line, analysis, new TrackBandSettings()) };
        }

        static IEnumerable<(int sample, float centre)> Along(TrackLine line, DecalStrip strip)
        {
            int i = strip.from;
            for (int k = 0; k < strip.centre.Length; k++)
            {
                yield return (i, strip.centre[k]);
                i = line.Wrap(i + 1);
            }
        }

        [Test]
        public void Marks_EachKindWhereItBelongs()
        {
            var b = Build();
            var marks = DebrisPlanner.PlanMarks(b.line, b.analysis, b.sections, new TrackDebrisSettings(), 1);
            var kinds = new int[4];
            foreach (var m in marks) kinds[(int)m.kind]++;
            Assert.That(kinds[(int)DecalKind.SkidMark], Is.GreaterThan(4));
            Assert.That(kinds[(int)DecalKind.Marbles], Is.GreaterThan(0));
            Assert.That(kinds[(int)DecalKind.GravelSpill], Is.GreaterThan(0));
            Assert.That(kinds[(int)DecalKind.DirtTrack], Is.GreaterThan(0));

            foreach (var m in marks)
            {
                Assert.That(m.alpha, Is.InRange(0f, 1f));
                foreach (var (i, c) in Along(b.line, m))
                {
                    var s = b.samples[i];
                    var side = c >= 0f ? b.sections[i].right : b.sections[i].left;
                    float road = c >= 0f ? s.widthRight : s.widthLeft;
                    switch (m.kind)
                    {
                        case DecalKind.SkidMark:
                            // On the racing line (each wheel 0.8 m off it, a set shifted by up to half a metre).
                            Assert.That(Mathf.Abs(c - b.analysis.racingLineOffset[i]), Is.LessThanOrEqualTo(1.35f), "skids follow the line");
                            break;
                        case DecalKind.Marbles:
                        case DecalKind.GravelSpill:
                            Assert.That(Mathf.Abs(c) + m.halfWidth, Is.LessThanOrEqualTo(road + 0.01f), $"{m.kind} stay on the asphalt");
                            break;
                        case DecalKind.DirtTrack:
                            Assert.That(Mathf.Abs(c), Is.GreaterThan(road + side.kerb - 0.8f), "dirt tracks are on the grass");
                            Assert.That(Mathf.Abs(c), Is.LessThan(road + side.kerb + side.grass + 0.8f), "dirt tracks are on the grass");
                            break;
                    }
                }
            }
        }

        [Test]
        public void Marks_GravelOnlyAfterAGravelTrap()
        {
            var b = Build();
            var marks = DebrisPlanner.PlanMarks(b.line, b.analysis, b.sections, new TrackDebrisSettings(), 1);
            foreach (var m in marks)
            {
                if (m.kind != DecalKind.GravelSpill) continue;
                var corner = b.analysis.corners.Find(c => c.exit == m.from);
                Assert.That(corner, Is.Not.Null, "spill starts at a corner's exit");
                var outside = corner.direction > 0 ? b.sections[corner.exit].left : b.sections[corner.exit].right;
                Assert.That(outside.outerType, Is.EqualTo(BandType.Gravel));
            }
        }

        [Test]
        public void MarksMesh_FadesAtTheEnds_AndKeepsEachKindInItsAtlasBand()
        {
            var b = Build();
            var marks = DebrisPlanner.PlanMarks(b.line, b.analysis, b.sections, new TrackDebrisSettings(), 1);
            var one = new List<DecalStrip> { marks.Find(m => m.kind == DecalKind.Marbles) };
            var mesh = DebrisMeshBuilder.Marks(b.line, one, b.sections, new RoadMeshBuilder.BandHeights { kerb = 0.03f, gravel = 0.06f }, 0.02f, "Marks");
            var colors = mesh.colors;
            var uv = mesh.uv;
            Assert.That(colors[0].a, Is.EqualTo(0f).Within(1e-3f), "fades in");
            Assert.That(colors[^1].a, Is.EqualTo(0f).Within(1e-3f), "fades out");
            float peak = 0f;
            foreach (var c in colors) peak = Mathf.Max(peak, c.a);
            Assert.That(peak, Is.GreaterThan(0.3f));
            float low = (int)DecalKind.Marbles / (float)DebrisMeshBuilder.AtlasBands, high = low + 1f / DebrisMeshBuilder.AtlasBands;
            foreach (var t in uv) Assert.That(t.y, Is.InRange(low, high), "inside the marbles band");

            // A hair above the road everywhere.
            var v = mesh.vertices;
            var s = b.samples[one[0].from];
            Assert.That(Vector3.Dot(v[0] - s.position, s.up), Is.InRange(0.015f, 0.06f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Loose_ConesInsideChicanes_TyresInHairpinRunoff_WithinTheCap()
        {
            var b = Build();
            var settings = new TrackDebrisSettings();
            var things = DebrisPlanner.PlanLoose(b.line, b.analysis, b.sections, settings);
            Assert.That(things.Exists(t => t.kind == LooseKind.Cone), "cones at the chicane");
            Assert.That(things.Exists(t => t.kind == LooseKind.Tyre), "tyres at the hairpin");
            Assert.That(things.Count, Is.LessThanOrEqualTo(settings.maxLoose));
            foreach (var t in things)
            {
                var s = b.samples[t.sample];
                float lateral = Vector3.Dot(t.pose.position - s.position, s.right);
                bool right = lateral >= 0f;
                var side = right ? b.sections[t.sample].right : b.sections[t.sample].left;
                float road = right ? s.widthRight : s.widthLeft;
                float past = Mathf.Abs(lateral) - road;
                if (t.kind == LooseKind.Cone)
                    Assert.That(past, Is.InRange(side.kerb, side.kerb + side.grass), "a cone on the grass past the kerb");
                else
                    Assert.That(past, Is.InRange(side.kerb + side.grass, side.Beyond), "a tyre in the run-off");
            }

            settings.maxLoose = 4;
            Assert.That(DebrisPlanner.PlanLoose(b.line, b.analysis, b.sections, settings).Count, Is.LessThanOrEqualTo(4));
        }

        [Test]
        public void LooseProp_GoesBackHome()
        {
            var go = new GameObject("Cone");
            try
            {
                go.AddComponent<Rigidbody>();
                var prop = go.AddComponent<TrackLooseProp>();
                go.transform.SetLocalPositionAndRotation(new Vector3(3f, 1f, 2f), Quaternion.Euler(0f, 30f, 0f));
                prop.SetHome(go.transform.localPosition, go.transform.localRotation);
                go.transform.SetLocalPositionAndRotation(new Vector3(9f, 0.2f, -4f), Quaternion.Euler(80f, 10f, 40f)); // knocked over
                prop.ResetToHome();
                Assert.That(Vector3.Distance(go.transform.localPosition, new Vector3(3f, 1f, 2f)), Is.LessThan(1e-4f));
                Assert.That(Quaternion.Angle(go.transform.localRotation, Quaternion.Euler(0f, 30f, 0f)), Is.LessThan(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LooseMeshes_AreBuilt()
        {
            var cone = DebrisMeshBuilder.Cone("Cone");
            var tyre = DebrisMeshBuilder.LooseTyre("Tyre");
            Assert.That(cone.subMeshCount, Is.EqualTo(2), "orange body and white band");
            Assert.That(cone.bounds.size.y, Is.EqualTo(0.7f).Within(0.01f));
            Assert.That(tyre.bounds.size.x, Is.EqualTo(0.64f).Within(0.01f));
            Object.DestroyImmediate(cone);
            Object.DestroyImmediate(tyre);
        }
    }
}
