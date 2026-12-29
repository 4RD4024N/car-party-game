using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    public class TrackVenueTests
    {
        [Test]
        public void TownBlocks_KeepEveryCornerWhereItsBuildingStood()
        {
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(model.GetComponent<Collider>());
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            model.GetComponent<MeshRenderer>().sharedMaterial = paint;
            model.transform.localScale = new Vector3(10f, 30f, 8f);
            Assert.That(TownBlocks.Plain(model));
            var buildings = new List<(GameObject model, Vector3 position, Quaternion rotation)>();
            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2f / 30f;
                buildings.Add((model, new Vector3(Mathf.Cos(a) * 300f, i, Mathf.Sin(a) * 300f), Quaternion.Euler(0f, i * 12f, 0f)));
            }
            var blocks = TownBlocks.Build(buildings);
            Assert.That(blocks.Count, Is.InRange(2, 5), "a ring in a few slices");
            var corners = new List<Vector3>();
            foreach (var (mesh, materials) in blocks)
            {
                Assert.That(materials, Is.EqualTo(new[] { paint }), "one paint, one draw");
                corners.AddRange(mesh.vertices);
                Object.DestroyImmediate(mesh);
            }
            Assert.That(corners.Count, Is.EqualTo(30 * 24));
            foreach (var (_, position, rotation) in buildings)
            {
                var corner = position + rotation * new Vector3(5f, 15f, 4f);
                Assert.That(corners.Exists(c => (c - corner).magnitude < 0.01f), $"the corner at {corner}");
            }
            model.AddComponent<BoxCollider>();
            Assert.That(TownBlocks.Plain(model), Is.False, "what is hit is placed as it is");
            Object.DestroyImmediate(model);
            Object.DestroyImmediate(paint);
        }

        struct Built
        {
            public TrackLine line;
            public CrossSection[] sections;
        }

        static Built Build(TrackBandSettings bands = null)
        {
            var definition = ScriptableObject.CreateInstance<TrackDefinition>();
            definition.ResetToDefaultLayout();
            var spline = new TrackSpline(definition.controlPoints, true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings());
            var line = new TrackLine(samples, true, table.TotalLength);
            var analysis = TrackAnalyzer.Analyse(samples, true, table.TotalLength, new TrackAnalysisSettings(), new List<TrackIssue>());
            Object.DestroyImmediate(definition);
            return new Built { line = line, sections = BandAssigner.Assign(line, analysis, bands ?? new TrackBandSettings()) };
        }

        [Test]
        public void PavedApron_RunsAllTheWayRound_AsAsphalt()
        {
            var b = Build(new TrackBandSettings { pavedApron = 6f, asphaltRunoffAboveSpeed = 0f });
            for (int i = 0; i < b.sections.Length; i++)
                foreach (var side in new[] { b.sections[i].left, b.sections[i].right })
                {
                    if (side.outer <= 0f) continue; // squeezed out on the inside of a tight bend
                    Assert.That(side.outerType, Is.EqualTo(BandType.Runoff), $"sample {i}");
                }
            int straight = 0;
            while (b.line.samples[straight].distance < 60f) straight++;
            Assert.That(b.sections[straight].left.outer, Is.EqualTo(6f).Within(0.01f));
            Assert.That(b.sections[straight].right.outer, Is.EqualTo(6f).Within(0.01f));
        }

        [Test]
        public void Pit_OnTheInside_AlongTheStartStraight_OpensTheWallAtBothEnds()
        {
            var b = Build();
            var pit = new TrackPitSettings { enabled = true, length = 300f, merge = 50f };
            var plan = VenuePlanner.PlanPit(b.line, b.sections, pit, 36f, new List<TrackIssue>());
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.right, Is.True, "the default layout turns right: its inside is on the right");
            Assert.That(plan.length, Is.InRange(200f, 301f));
            Assert.That(plan.middleTo, Is.GreaterThan(plan.middleFrom));

            // full width in the middle, behind the wall; leaving from and joining at the road's very edge
            int mid = plan.samples.Length / 2;
            int last = plan.samples.Length - 1;
            Assert.That(plan.blend[mid], Is.EqualTo(1f).Within(1e-3f));
            Assert.That(plan.inner[0], Is.EqualTo(b.line.samples[plan.samples[0]].widthRight).Within(0.01f));
            Assert.That(plan.inner[last], Is.EqualTo(b.line.samples[plan.samples[last]].widthRight).Within(0.01f));
            Assert.That(plan.inner[mid], Is.EqualTo(plan.wallOffset).Within(0.01f));
            // the mouths come to a point at the road's edge, and widen along it
            Assert.That(plan.outer[0] - plan.inner[0], Is.LessThan(0.05f));
            Assert.That(plan.outer[last] - plan.inner[last], Is.LessThan(0.05f));
            Assert.That(plan.outer[3] - plan.inner[3], Is.GreaterThan(0f));
            Assert.That(plan.frontOffset, Is.GreaterThan(plan.lineOffset));

            Assert.That(plan.entryGap.right && plan.exitGap.right, Is.True);
            float lap = b.line.length;
            // the barrier stands at the lane's very tips (the lane is still inside it there) and opens where the lane crosses its line
            Assert.That(plan.entryGap.Contains(b.line.samples[plan.samples[0]].distance, lap, true), Is.False);
            Assert.That(plan.exitGap.Contains(b.line.samples[plan.samples[last]].distance, lap, true), Is.False);
            Assert.That(plan.outer[0], Is.LessThan(plan.barrierLine[0]));
            // the lane's wall starts two samples before the barrier opens (they overlap) and ends two after it closes
            Assert.That(plan.entryGap.Contains(b.line.samples[plan.samples[plan.wallFrom]].distance, lap, true), Is.False);
            Assert.That(plan.entryGap.Contains(b.line.samples[plan.samples[plan.wallFrom + 2]].distance, lap, true), Is.True);
            Assert.That(plan.exitGap.Contains(b.line.samples[plan.samples[plan.wallTo - 2]].distance, lap, true), Is.True);
            Assert.That(plan.wallFrom, Is.LessThan(plan.middleFrom));
            Assert.That(plan.wallTo, Is.GreaterThan(plan.middleTo));
            Assert.That(plan.entryGap.Contains(0f, lap, true) || plan.exitGap.Contains(0f, lap, true), Is.False,
                "the wall stands at the start line");
            VenuePlanner.Level(b.line, b.sections, plan, 20f);
            Assert.That(plan.zones.Count, Is.GreaterThan(0));
        }

        [Test]
        public void PitSection_BendsWithItsLine_FacingTheLane_OnEitherHand()
        {
            // a box section as the model is: front on +z, 3 m long
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var box = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(cube);
            var v = box.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x * 3f, v[i].y, v[i].z * 0.4f);
            box.vertices = v;

            foreach (float hand in new[] { -1f, 1f })
            {
                var path = new List<Vector3>();
                var outward = new List<Vector3>();
                for (int k = 0; k <= 60; k++)
                {
                    float a = k * 0.01f;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * hand);
                    path.Add(way * 100f + Vector3.up * a);
                    outward.Add(way);
                }
                var bent = PitSections.Bend(box, 3f, path, outward, Vector2.one, "Bent");
                Assert.That(bent.vertexCount, Is.EqualTo(20 * box.vertexCount), "60 m in 3 m lengths");
                var at = bent.vertices;
                var normals = bent.normals;
                var tris = bent.triangles;
                for (int i = 0; i < at.Length; i++)
                    Assert.That(new Vector2(at[i].x, at[i].z).magnitude, Is.InRange(99.7f, 100.3f), "every corner stays by the line");
                for (int i = 0; i < tris.Length; i += 3)
                {
                    var face = Vector3.Cross(at[tris[i + 1]] - at[tris[i]], at[tris[i + 2]] - at[tris[i]]);
                    Assert.That(Vector3.Dot(face, normals[tris[i]]), Is.GreaterThanOrEqualTo(-1e-4f), "no face turned inside out");
                }
                Object.DestroyImmediate(bent);
            }
            Object.DestroyImmediate(box);
        }

        [Test]
        public void Pit_GoesWhereItIsPut_AndClearsTheKerbsAtItsMouths()
        {
            var b = Build();
            // the back straight: the default layout's long downhill run, about 1.1 km round
            var pit = new TrackPitSettings { enabled = true, at = 1150f, length = 220f, merge = 40f, nose = 30f, side = PitSide.Left };
            var plan = VenuePlanner.PlanPit(b.line, b.sections, pit, 30f, new List<TrackIssue>());
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.right, Is.False);
            float middle = b.line.samples[plan.samples[plan.samples.Length / 2]].distance;
            Assert.That(Mathf.Abs(middle - 1150f), Is.LessThan(60f));
            foreach (int k in new[] { 0, plan.samples.Length - 1 }) b.sections[plan.samples[k]].left.kerb = 1f;
            VenuePlanner.ClearKerbs(plan, b.sections);
            Assert.That(b.sections[plan.samples[0]].left.kerb, Is.EqualTo(0f));
            Assert.That(b.sections[plan.samples[plan.samples.Length - 1]].left.kerb, Is.EqualTo(0f));
        }

        [Test]
        public void Pit_SkippedWithAWarning_WhenTheStraightIsTooShort()
        {
            var b = Build();
            var issues = new List<TrackIssue>();
            var plan = VenuePlanner.PlanPit(b.line, b.sections, new TrackPitSettings { enabled = true, length = 120f, merge = 60f }, 90f, issues);
            Assert.That(plan, Is.Null);
            Assert.That(issues.Exists(i => i.severity == TrackIssueSeverity.Warning), Is.True);
        }

        [Test]
        public void TurnedFlatZone_MeasuresInItsOwnAxes()
        {
            var zone = new TerrainFlatZone { center = Vector2.zero, size = new Vector2(10f, 100f), yaw = 90f };
            // turned a quarter: its 100 m now runs along world x
            Assert.That(zone.DistanceTo(new Vector2(45f, 0f)), Is.EqualTo(0f));
            Assert.That(zone.DistanceTo(new Vector2(0f, 15f)), Is.EqualTo(10f).Within(1e-3f));
        }
    }
}
