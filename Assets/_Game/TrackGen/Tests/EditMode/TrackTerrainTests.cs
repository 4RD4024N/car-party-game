using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Checks for the distance field, the land around the track and the bridges.</summary>
    public class TrackTerrainTests
    {
        struct Built
        {
            public TrackSample[] samples;
            public TrackLine line;
            public TrackAnalysis analysis;
            public CrossSection[] sections;
        }

        static Built Build(List<TrackControlPoint> points, bool closed)
        {
            var spline = new TrackSpline(points, closed);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings { spacing = 3f, minSpacing = 0.5f });
            var line = new TrackLine(samples, closed, table.TotalLength);
            var analysis = TrackAnalyzer.Analyse(samples, closed, table.TotalLength, new TrackAnalysisSettings(), new List<TrackIssue>());
            return new Built { samples = samples, line = line, analysis = analysis, sections = BandAssigner.Assign(line, analysis, new TrackBandSettings()) };
        }

        static TrackTerrainSettings Settings(HeightmapResolution resolution = HeightmapResolution._257) =>
            new() { resolution = resolution, margin = 120f };

        static List<TrackControlPoint> Straight() =>
            new TrackSketch(Vector3.zero, 0f, 6f).Straight(600f).Build(false);

        static List<TrackControlPoint> FigureEight(float size, float height)
        {
            var points = new List<TrackControlPoint>();
            for (int i = 0; i < 40; i++)
            {
                float t = i * Mathf.PI * 2f / 40;
                points.Add(new TrackControlPoint(new Vector3(size * Mathf.Sin(t) * Mathf.Cos(t), height * Mathf.Cos(t), size * Mathf.Sin(t))));
            }
            return points;
        }

        static (int x, int z) CellNear(TrackDistanceField f, float px, float pz)
        {
            int res = f.resolution;
            int x = Mathf.RoundToInt((px - f.origin.x) / f.size.x * (res - 1));
            int z = Mathf.RoundToInt((pz - f.origin.y) / f.size.y * (res - 1));
            return (Mathf.Clamp(x, 0, res - 1), Mathf.Clamp(z, 0, res - 1));
        }

        // ================= Distance field =================

        [Test]
        public void Field_KnowsSideOffsetAndDistancePastTheBarrier()
        {
            var b = Build(Straight(), false); // along +z, so +x is right
            var field = TrackDistanceField.Build(b.line, b.sections, 257, new Vector2(-100f, 0f), new Vector2(200f, 600f), 60f);
            int mid = b.samples.Length / 2;
            var s = b.samples[mid];
            float barrier = TrackDistanceField.Outer(s, b.sections[mid], true);

            var (cx, cz) = CellNear(field, s.position.x, s.position.z);
            var centre = field.At(cx, cz);
            Assert.That(centre.segment, Is.GreaterThanOrEqualTo(0));
            Assert.That(centre.beyond, Is.LessThan(0f), "on the road: inside the barriers");
            Assert.That(centre.surfaceY, Is.EqualTo(s.position.y).Within(0.05f));

            var (rx, rz) = CellNear(field, s.position.x + barrier + 20f, s.position.z);
            var right = field.At(rx, rz);
            float px = field.PointOf(rx, rz).x;
            Assert.That(right.lateral, Is.EqualTo(px - s.position.x).Within(0.2f), "sideways offset, + right");
            Assert.That(right.beyond, Is.EqualTo(px - s.position.x - barrier).Within(0.2f));

            var (lx, lz) = CellNear(field, s.position.x - barrier - 20f, s.position.z);
            Assert.That(field.At(lx, lz).lateral, Is.LessThan(0f), "left is negative");

            var (fx, fz) = CellNear(field, s.position.x + barrier + 90f, s.position.z);
            Assert.That(field.At(fx, fz).segment, Is.EqualTo(-1), "beyond the reach: unclaimed");
        }

        [Test]
        public void Field_AtACrossing_TheLowerRoadKeepsTheGround()
        {
            var b = Build(FigureEight(300f, 6f), true);
            var c = b.analysis.crossings[0];
            var field = TrackDistanceField.Build(b.line, b.sections, 257, new Vector2(-200f, -350f), new Vector2(400f, 700f), 60f);
            var (x, z) = CellNear(field, c.point.x, c.point.z);
            var cell = field.At(x, z);
            Assert.That(cell.beyond, Is.LessThan(0f));
            Assert.That(cell.surfaceY, Is.EqualTo(b.samples[c.lower].position.y).Within(0.5f));
        }

        // ================= Land =================

        [Test]
        public void Land_SitsUnderTheTrack_BlendsOut_AndKeepsItsBanks()
        {
            var settings = Settings();
            settings.erosion = 0f; // the land's own shape (rain on the banks: Land_Erosion_*)
            var b = Build(new TrackSketch(Vector3.zero, 0f, 6f).Straight(250f, rise: 15f).Arc(80f, 120f).Straight(250f, rise: -10f)
                .Build(false), false);
            var land = new TrackTerrainBuilder(b.line, b.sections, settings);
            var field = land.field;
            int res = land.Resolution;
            for (int z = 0; z < res; z += 3)
            for (int x = 0; x < res; x += 3)
            {
                var cell = field.At(x, z);
                float h = land.heights[z, x];
                var p = field.PointOf(x, z);
                if (cell.segment < 0)
                {
                    Assert.That(h, Is.EqualTo(land.Hills(p)).Within(1e-3f), "far away: the hills alone");
                    continue;
                }
                if (cell.beyond <= 0f)
                {
                    if (land.IsVisibleGround(cell))
                        Assert.That(h, Is.EqualTo(cell.surfaceY - TrackTerrainBuilder.GroundBelowSurface).Within(1e-3f), "the verge is the land");
                    else
                        Assert.That(h, Is.LessThanOrEqualTo(cell.surfaceY - 0.05f), $"under the {cell.band}");
                }
                else if (cell.beyond > settings.platform && TrackTerrainBuilder.PartShare(cell) <= 0f) // between two parts: both banks blended
                    Assert.That(Mathf.Abs(h - cell.surfaceY), Is.LessThanOrEqualTo(settings.maxSlope * (cell.beyond - settings.platform) + 1e-3f),
                        "no bank steeper than the limit");
            }

            // The road stands above the ground everywhere across it (deep under the middle, a few centimetres at the edges).
            foreach (var s in b.samples)
            {
                Assert.That(s.position.y - land.GroundAt(s.position.x, s.position.z), Is.GreaterThan(0.1f), "under the middle");
                foreach (float lateral in new[] { -s.widthLeft + 0.05f, s.widthRight - 0.05f })
                {
                    var edge = s.PointAt(lateral);
                    Assert.That(edge.y - land.GroundAt(edge.x, edge.z), Is.GreaterThan(0.005f), "at the edges");
                }
            }
        }

        [Test]
        public void Land_Erosion_CutsTheBanks_LeavesTheTrackAndPlatform_KeepsTheLimit()
        {
            // A climb through hills, so there are tall cut and fill banks for the rain to work on.
            var b = Build(new TrackSketch(Vector3.zero, 0f, 6f).Straight(250f, rise: 15f).Arc(80f, 120f).Straight(250f, rise: -10f)
                .Build(false), false);
            var dry = Settings();
            dry.erosion = 0f;
            dry.amplitude = 40f;
            var wet = Settings();
            wet.erosion = 1f;
            wet.amplitude = 40f;
            var before = new TrackTerrainBuilder(b.line, b.sections, dry);
            var after = new TrackTerrainBuilder(b.line, b.sections, wet);
            var again = new TrackTerrainBuilder(b.line, b.sections, wet);

            var field = after.field;
            int res = after.Resolution;
            int changed = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var cell = field.At(x, z);
                float h = after.heights[z, x];
                Assert.That(h, Is.EqualTo(again.heights[z, x]), "the same rain for the same seed");
                if (cell.segment >= 0 && cell.beyond <= wet.platform + 1f)
                {
                    Assert.That(h, Is.EqualTo(before.heights[z, x]).Within(1e-4f), $"the track, its bands and the platform untouched ({cell.band}, {cell.beyond:0.0} m past)");
                    continue;
                }
                if (cell.segment >= 0 && TrackTerrainBuilder.PartShare(cell) <= 0f)
                    Assert.That(Mathf.Abs(h - cell.surfaceY), Is.LessThanOrEqualTo(wet.maxSlope * (cell.beyond - wet.platform) + 1e-3f),
                        "no bank steeper than the limit");
                if (Mathf.Abs(h - before.heights[z, x]) > 0.05f) changed++;
            }
            Assert.That(changed, Is.GreaterThan(200), "the rain has worn the banks");
        }

        [Test]
        public void Land_BetweenTwoPartsOfTheTrack_HasNoStep()
        {
            // A climbing hairpin: its two legs 60 m apart side by side, 8 m apart in height where they pass.
            var b = Build(new TrackSketch(Vector3.zero, 0f, 6f).Straight(200f, rise: 8f).Arc(30f, 180f).Straight(200f, rise: 8f)
                .Build(false), false);
            var settings = Settings();
            settings.erosion = 0f;
            var land = new TrackTerrainBuilder(b.line, b.sections, settings);
            var field = land.field;
            int res = land.Resolution, switches = 0;
            float worst = 0f;
            for (int z = 0; z < res; z++)
            for (int x = 0; x + 1 < res; x++)
            {
                var a1 = field.At(x, z);
                var a2 = field.At(x + 1, z);
                if (a1.segment < 0 || a2.segment < 0 || a1.beyond <= settings.platform || a2.beyond <= settings.platform) continue;
                if (b.line.Separation(a1.segment, a2.segment) <= TrackDistanceField.OtherPart) continue;
                // Neighbours that belong to the two legs: the line halfway between them.
                switches++;
                worst = Mathf.Max(worst, Mathf.Abs(land.heights[z, x + 1] - land.heights[z, x]));
            }
            Assert.That(switches, Is.GreaterThan(10), "the land between the legs is found");
            float cell = field.size.x / (res - 1);
            Assert.That(worst, Is.LessThan(settings.maxSlope * cell + 0.3f), "no step where the nearest leg changes");
        }

        [Test]
        public void Land_IsDeterministicPerSeed()
        {
            var b = Build(Straight(), false);
            var a1 = new TrackTerrainBuilder(b.line, b.sections, Settings());
            var a2 = new TrackTerrainBuilder(b.line, b.sections, Settings());
            var other = Settings();
            other.seed = 99;
            var a3 = new TrackTerrainBuilder(b.line, b.sections, other);
            bool differs = false;
            for (int z = 0; z < a1.Resolution; z += 7)
            for (int x = 0; x < a1.Resolution; x += 7)
            {
                Assert.That(a2.heights[z, x], Is.EqualTo(a1.heights[z, x]));
                differs |= Mathf.Abs(a3.heights[z, x] - a1.heights[z, x]) > 0.01f;
            }
            Assert.That(differs, Is.True, "another seed, other hills");
        }

        [Test]
        public void Paint_WeightsAddUpToOne_DirtByTheBarriers()
        {
            var b = Build(Straight(), false);
            var land = new TrackTerrainBuilder(b.line, b.sections, Settings());
            var w = land.Paint(128);
            float dirtNear = 0f;
            int dirty = 0;
            for (int z = 0; z < 128; z++)
            for (int x = 0; x < 128; x++)
            {
                Assert.That(w[z, x, 0] + w[z, x, 1] + w[z, x, 2], Is.EqualTo(1f).Within(1e-3f));
                dirtNear = Mathf.Max(dirtNear, w[z, x, 1]);
                if (w[z, x, 1] > 0.5f) dirty++;
            }
            // A thin worn strip along the barriers (about a metre each side): there, but a small share of the land.
            Assert.That(dirtNear, Is.GreaterThan(0.5f), "a worn strip by the barriers");
            Assert.That(dirty, Is.LessThan(128 * 128 / 20), "only a thin strip");
        }

        // ================= Bridges =================

        [Test]
        public void Bridge_OverTheCrossing_WithNoPierOnTheRoadBelow()
        {
            var settings = Settings();
            var b = Build(FigureEight(320f, 6f), true);
            var land = new TrackTerrainBuilder(b.line, b.sections, settings);
            var bridges = BridgeBuilder.Build(b.line, b.sections, land, settings, 0.06f);
            Assert.That(bridges.Count, Is.GreaterThanOrEqualTo(1));

            var c = b.analysis.crossings[0];
            float lowerY = b.samples[c.lower].position.y;
            bool overCrossing = false;
            foreach (var bridge in bridges)
            {
                var bounds = bridge.mesh.bounds;
                overCrossing |= bounds.Contains(new Vector3(c.point.x, bounds.center.y, c.point.z));
                // Pier bodies come down near the lower road's level: none may stand inside its barriers.
                foreach (var v in bridge.mesh.vertices)
                {
                    if (v.y > lowerY + 3f) continue;
                    var (x, z) = CellNear(land.field, v.x, v.z);
                    var cell = land.field.At(x, z);
                    bool onLowerRoad = cell.segment >= 0 && cell.beyond < -0.5f && b.line.Separation(cell.segment, c.lower) < 40f;
                    Assert.That(onLowerRoad, Is.False, $"pier vertex {v} on the road below");
                }
                Object.DestroyImmediate(bridge.mesh);
            }
            Assert.That(overCrossing, Is.True, "a deck over the crossing");
        }
    }
}
