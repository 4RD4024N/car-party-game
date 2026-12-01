using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Checks for the scatter (trees, rocks) and the trackside things (grandstands, brake boards, marshal posts).</summary>
    public class TrackEnvironmentTests
    {
        struct Built
        {
            public TrackSample[] samples;
            public TrackLine line;
            public TrackAnalysis analysis;
            public CrossSection[] sections;
            public TrackTerrainBuilder land;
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
            var sections = BandAssigner.Assign(line, analysis, new TrackBandSettings());
            var land = new TrackTerrainBuilder(line, sections, new TrackTerrainSettings { resolution = HeightmapResolution._257 });
            return new Built { samples = samples, line = line, analysis = analysis, sections = sections, land = land };
        }

        static List<ScatterRule> Rules(GameObject prefab) => new()
        {
            new ScatterRule { name = "Tree", prefab = prefab, spacing = 8f, density = 0.9f, minBeyondBarrier = 12f, maxSlope = 30f, patchiness = 0.4f, keepOutOfSightlines = true },
            new ScatterRule { name = "Rock", prefab = prefab, spacing = 4f, density = 0.4f, minBeyondBarrier = 6f, maxBeyondBarrier = 40f, maxSlope = 60f, patchiness = 0f, keepOutOfSightlines = false },
        };

        // ================= Scatter =================

        [Test]
        public void Scatter_KeepsItsRules()
        {
            var b = Build();
            var prefab = new GameObject("Prefab");
            try
            {
                var rules = Rules(prefab);
                var scatter = ScatterPlanner.Plan(b.line, b.analysis, b.land, rules, 1, new Occupancy());
                Assert.That(scatter.Count, Is.GreaterThan(200));
                var sightlines = ScatterPlanner.Sightlines(b.line, b.analysis);

                int rocks = 0;
                foreach (var s in scatter)
                {
                    var rule = rules[s.rule];
                    var p = new Vector2(s.position.x, s.position.z);
                    float beyond = ScatterPlanner.BeyondBarrier(b.land.field, p, out bool inReach);
                    Assert.That(beyond, Is.GreaterThanOrEqualTo(rule.minBeyondBarrier - 2f), $"{rule.name} too near the barrier");
                    if (rule.maxBeyondBarrier > 0f) Assert.That(inReach && beyond <= rule.maxBeyondBarrier + 2f, $"{rule.name} too far out");
                    Assert.That(b.land.SlopeAt(p.x, p.y), Is.LessThanOrEqualTo(rule.maxSlope + 0.01f));
                    if (rule.keepOutOfSightlines) Assert.That(ScatterPlanner.InAny(sightlines, p), Is.False, "a tree in a corner's sightline");
                    Assert.That(s.position.y, Is.EqualTo(b.land.GroundAt(p.x, p.y)).Within(1e-3f), "on the ground");
                    Assert.That(s.scale, Is.InRange(rule.scale.x, rule.scale.y));
                    if (s.rule == 1) rocks++;
                }
                Assert.That(rocks, Is.GreaterThan(0), "the smaller rule fills in too");

                // Nothing overlaps: any two are at least the mean of their half-spacings apart.
                for (int i = 0; i < scatter.Count; i += 7)
                for (int j = i + 1; j < scatter.Count; j++)
                {
                    float d = Vector2.Distance(new Vector2(scatter[i].position.x, scatter[i].position.z), new Vector2(scatter[j].position.x, scatter[j].position.z));
                    float need = (rules[scatter[i].rule].spacing + rules[scatter[j].rule].spacing) * 0.5f;
                    Assert.That(d, Is.GreaterThanOrEqualTo(need - 1e-3f), $"{i} and {j} overlap");
                }
            }
            finally
            {
                Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void Scatter_IsDeterministicPerSeed()
        {
            var b = Build();
            var prefab = new GameObject("Prefab");
            try
            {
                var one = ScatterPlanner.Plan(b.line, b.analysis, b.land, Rules(prefab), 3, new Occupancy());
                var two = ScatterPlanner.Plan(b.line, b.analysis, b.land, Rules(prefab), 3, new Occupancy());
                var other = ScatterPlanner.Plan(b.line, b.analysis, b.land, Rules(prefab), 4, new Occupancy());
                Assert.That(two.Count, Is.EqualTo(one.Count));
                for (int i = 0; i < one.Count; i++) Assert.That(two[i].position, Is.EqualTo(one[i].position));
                Assert.That(other.Count != one.Count || other[0].position != one[0].position, "another seed, another forest");
            }
            finally
            {
                Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void Sightline_CoversTheInsideOfACorner()
        {
            var b = Build();
            var sightlines = ScatterPlanner.Sightlines(b.line, b.analysis);
            Assert.That(sightlines.Count, Is.GreaterThan(3));
            // One polygon per corner of 30° or more, in order; each corner is checked against its own (a neighbour's may
            // well cover this one's outside: the outside of the bend after a hairpin is inside the hairpin).
            int polygon = -1;
            foreach (var corner in b.analysis.corners)
            {
                if (corner.turnDegrees < 30f) continue;
                polygon++;
                if (corner.turnDegrees < 60f) continue;
                var own = new List<Vector2[]> { sightlines[polygon] };
                var apex = b.samples[corner.apex];
                // A little inside the apex (towards the turn), not outside.
                Vector3 inside = apex.PointAt(corner.direction > 0 ? apex.widthRight + 3f : -(apex.widthLeft + 3f));
                Vector3 outside = apex.PointAt(corner.direction > 0 ? -(apex.widthLeft + 30f) : apex.widthRight + 30f);
                Assert.That(ScatterPlanner.InAny(own, new Vector2(inside.x, inside.z)), Is.True, $"{corner.Label} inside");
                Assert.That(ScatterPlanner.InAny(own, new Vector2(outside.x, outside.z)), Is.False, $"{corner.Label} outside");
            }
        }

        // ================= Trackside =================

        [Test]
        public void Trackside_StandsBoardsAndPostsWhereTheyBelong()
        {
            var b = Build();
            var settings = new TracksideSettings();
            var props = TracksidePlanner.Plan(b.line, b.analysis, b.sections, b.land, settings, 0.06f, new Occupancy());

            var stands = props.FindAll(p => p.kind == TracksideKind.Grandstand);
            var boards = props.FindAll(p => p.kind == TracksideKind.BrakeBoard);
            var posts = props.FindAll(p => p.kind == TracksideKind.MarshalPost);
            Assert.That(stands.Exists(p => p.sample == 0), "a grandstand on the start straight");
            Assert.That(boards.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(posts.Count, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(b.line.length / settings.marshalSpacing) - 1));

            foreach (var p in props)
            {
                var s = b.samples[p.sample];
                var pos = new Vector2(p.pose.position.x, p.pose.position.z);
                float beyond = ScatterPlanner.BeyondBarrier(b.land.field, pos, out _);
                Assert.That(beyond, Is.GreaterThan(0.4f), $"{p.kind} at {s.distance:0} m stands past the barrier");
                Assert.That(p.pose.position.y, Is.EqualTo(b.land.GroundAt(pos.x, pos.y)).Within(1e-3f), $"{p.kind} on the ground");

                Vector3 facing = p.pose.rotation * Vector3.forward;
                if (p.kind == TracksideKind.BrakeBoard)
                    Assert.That(Vector3.Dot(facing, s.tangent), Is.LessThan(-0.9f), "a board faces the oncoming cars");
                else
                {
                    // Faces the road: towards the centre line.
                    Vector3 toRoad = Vector3.ProjectOnPlane(s.position - p.pose.position, Vector3.up).normalized;
                    Assert.That(Vector3.Dot(facing, toRoad), Is.GreaterThan(0.8f), $"{p.kind} faces the road");
                }
            }

            // Boards count down to their corner: 3 furthest, 1 nearest, all before its entry, on its outside.
            foreach (var board in boards)
            {
                Assert.That(board.corner, Is.GreaterThanOrEqualTo(0));
                var corner = b.analysis.corners[board.corner];
                float toEntry = b.line.Forward(board.sample, corner.entry);
                Assert.That(toEntry, Is.LessThan(b.line.length * 0.5f), $"board {board.count} before {corner.Label}");
                var s = b.samples[board.sample];
                float side = Vector3.Dot(board.pose.position - s.position, s.right);
                Assert.That(Mathf.Sign(side), Is.EqualTo(corner.direction > 0 ? -1f : 1f), $"board {board.count} on the outside of {corner.Label}");
                foreach (var other in boards)
                    if (other.corner == board.corner && other.count > board.count)
                        Assert.That(b.line.Forward(other.sample, corner.entry), Is.GreaterThan(toEntry), $"{corner.Label}: {other.count} before {board.count}");
            }
        }

        [Test]
        public void TracksideMeshes_AreBuilt()
        {
            var stand = TracksideMeshBuilder.Grandstand(40f, 8, "Stand");
            var board = TracksideMeshBuilder.BrakeBoard(3, "Board");
            var post = TracksideMeshBuilder.MarshalPost("Post");
            Assert.That(stand.subMeshCount, Is.EqualTo(2));
            Assert.That(stand.bounds.size.x, Is.EqualTo(41f).Within(0.01f), "the roof overhangs half a metre each end");
            Assert.That(stand.GetIndexCount(1), Is.EqualTo(8u * 6u), "a tread per row");
            Assert.That(board.GetIndexCount(1), Is.EqualTo(3u * 5u * 6u), "three stripes");
            Assert.That(post.vertexCount, Is.GreaterThan(0));
            Object.DestroyImmediate(stand);
            Object.DestroyImmediate(board);
            Object.DestroyImmediate(post);
        }
    }
}
