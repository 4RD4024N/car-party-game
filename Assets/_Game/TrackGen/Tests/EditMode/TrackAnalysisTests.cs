using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Checks for the track analysis: curvature smoothing, corners, racing line, speed profile, crossings.</summary>
    public class TrackAnalysisTests
    {
        /// <summary>Draws a centre line like a turtle: straights and arcs, a point every few metres.</summary>
        class Turtle
        {
            public readonly List<Vector3> points = new();
            Vector3 position;
            float heading; // degrees from +z, clockwise seen from above (positive turns right)
            const float Step = 6f;

            public Turtle(Vector3 start = default, float heading = 0f)
            {
                position = start;
                this.heading = heading;
                points.Add(position);
            }

            Vector3 Forward => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

            public Turtle Straight(float length)
            {
                int steps = Mathf.Max(1, Mathf.RoundToInt(length / Step));
                for (int i = 0; i < steps; i++)
                {
                    position += Forward * (length / steps);
                    points.Add(position);
                }
                return this;
            }

            /// <summary>Positive degrees turn right, negative left.</summary>
            public Turtle Arc(float radius, float degrees)
            {
                float arcLength = radius * Mathf.Abs(degrees) * Mathf.Deg2Rad;
                int steps = Mathf.Max(2, Mathf.RoundToInt(arcLength / Step));
                for (int i = 0; i < steps; i++)
                {
                    float turn = degrees / steps;
                    // Chord of the small arc, along the mid heading.
                    float chord = 2f * radius * Mathf.Sin(Mathf.Abs(turn) * 0.5f * Mathf.Deg2Rad);
                    heading += turn * 0.5f;
                    position += Forward * chord;
                    heading += turn * 0.5f;
                    points.Add(position);
                }
                return this;
            }

            /// <summary>For a closed loop: drop the last point when it lands back on the first.</summary>
            public List<Vector3> Closed()
            {
                if (points.Count > 1 && Vector3.Distance(points[0], points[^1]) < 1f) points.RemoveAt(points.Count - 1);
                return points;
            }
        }

        static TrackSamplingSettings Sampling() => new() { spacing = 3f, maxAngleStep = 3f, minSpacing = 0.5f, alpha = 0.5f };

        static TrackAnalysisSettings Analysis() => new();

        static (TrackSample[] samples, TrackLine line, TrackAnalysis analysis, List<TrackIssue> issues) Run(
            List<Vector3> points, bool closed, float halfWidth = 6f, TrackAnalysisSettings settings = null, float bank = 0f)
        {
            var cps = new List<TrackControlPoint>();
            foreach (var p in points) cps.Add(new TrackControlPoint(p, halfWidth, bank));
            var spline = new TrackSpline(cps, closed);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, Sampling());
            var issues = new List<TrackIssue>();
            var analysis = TrackAnalyzer.Analyse(samples, closed, table.TotalLength, settings ?? Analysis(), issues);
            return (samples, new TrackLine(samples, closed, table.TotalLength), analysis, issues);
        }

        static List<Vector3> RoundedSquare(float side = 200f, float radius = 30f) =>
            new Turtle(new Vector3(0, 0, 0), 0f)
                .Straight(side).Arc(radius, -90f)
                .Straight(side).Arc(radius, -90f)
                .Straight(side).Arc(radius, -90f)
                .Straight(side).Arc(radius, -90f)
                .Closed();

        // ================= Curvature =================

        [Test]
        public void Smoothing_KeepsTheTotalTurnOfALap()
        {
            var (samples, line, analysis, _) = Run(RoundedSquare(), true);
            float raw = 0f, smooth = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                raw += samples[i].curvature * line.Gap(i);
                smooth += analysis.smoothedCurvature[i] * line.Gap(i);
            }
            Assert.That(raw, Is.EqualTo(-2f * Mathf.PI).Within(0.03f));
            Assert.That(smooth, Is.EqualTo(raw).Within(0.03f));
        }

        // ================= Corners =================

        [Test]
        public void Corners_RoundedSquareHasFourLeftNinetyDegreeCornersInOrder()
        {
            var (samples, _, analysis, _) = Run(RoundedSquare(), true);
            Assert.That(analysis.corners.Count, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                var c = analysis.corners[i];
                Assert.That(c.number, Is.EqualTo(i + 1));
                Assert.That(c.direction, Is.EqualTo(-1));
                Assert.That(c.turnDegrees, Is.EqualTo(90f).Within(6f));
                Assert.That(c.minRadius, Is.EqualTo(30f).Within(8f));
                Assert.That(c.hairpin || c.chicane, Is.False);
                if (i > 0) Assert.That(samples[c.entry].distance, Is.GreaterThan(samples[analysis.corners[i - 1].entry].distance));
            }
        }

        [Test]
        public void Corners_FindsAHairpin()
        {
            var points = new Turtle().Straight(200f).Arc(20f, 180f).Straight(200f).points;
            var (_, _, analysis, _) = Run(points, false);
            Assert.That(analysis.corners.Count, Is.EqualTo(1));
            Assert.That(analysis.corners[0].hairpin, Is.True);
            Assert.That(analysis.corners[0].direction, Is.EqualTo(1));
            Assert.That(analysis.corners[0].turnDegrees, Is.EqualTo(180f).Within(8f));
        }

        [Test]
        public void Corners_FindsAChicane()
        {
            var points = new Turtle().Straight(200f).Arc(40f, -45f).Straight(10f).Arc(40f, 90f).Straight(10f).Arc(40f, -45f)
                .Straight(200f).points;
            var (_, _, analysis, _) = Run(points, false);
            Assert.That(analysis.corners.Count, Is.EqualTo(3));
            Assert.That(analysis.corners.TrueForAll(c => c.chicane), Is.True);
            Assert.That(analysis.corners[0].direction, Is.EqualTo(-1));
            Assert.That(analysis.corners[1].direction, Is.EqualTo(1));
        }

        [Test]
        public void Corners_MergesADoubleApex()
        {
            // Two left arcs with a 6 m straight between: one corner.
            var points = new Turtle().Straight(150f).Arc(50f, -45f).Straight(6f).Arc(50f, -45f).Straight(150f).points;
            var (_, _, analysis, _) = Run(points, false);
            Assert.That(analysis.corners.Count, Is.EqualTo(1));
            Assert.That(analysis.corners[0].turnDegrees, Is.EqualTo(90f).Within(6f));
        }

        [Test]
        public void Corners_IgnoresAKink()
        {
            var points = new Turtle().Straight(200f).Arc(300f, 5f).Straight(200f).points;
            var settings = Analysis();
            settings.cornerMaxRadius = 400f;
            var (_, _, analysis, _) = Run(points, false, settings: settings);
            Assert.That(analysis.corners, Is.Empty);
        }

        // ================= Speed =================

        [Test]
        public void Speed_OnACircleIsTheGripLimit()
        {
            const float radius = 80f;
            var points = new Turtle().Arc(radius, -360f).Closed();
            var settings = Analysis();
            settings.racingLineEdgeMargin = 6f; // pin the line to the centre: a 12 m road with 6 m margins
            var (_, line, analysis, _) = Run(points, true, 6f, settings);
            float expected = Mathf.Sqrt(9.81f * radius * settings.grip);
            foreach (float v in analysis.speed) Assert.That(v, Is.EqualTo(expected).Within(expected * 0.06f));
            Assert.That(analysis.lapTime, Is.EqualTo(line.length / expected).Within(line.length / expected * 0.06f));
        }

        [Test]
        public void Speed_BankingHelpsOnlyWhenItLeansIntoTheBend()
        {
            var points = new Turtle().Arc(80f, -360f).Closed(); // left-hand circle
            var settings = Analysis();
            settings.racingLineEdgeMargin = 6f;
            float flat = Run(points, true, 6f, settings).analysis.speed[0];
            float into = Run(points, true, 6f, settings, bank: -10f).analysis.speed[0];   // left edge lower
            float away = Run(points, true, 6f, settings, bank: 10f).analysis.speed[0];
            Assert.That(into, Is.GreaterThan(flat * 1.03f));
            Assert.That(away, Is.LessThan(flat * 0.97f));
        }

        [Test]
        public void Speed_NeverBeatsGripAccelerationOrBraking()
        {
            var settings = Analysis();
            var (samples, line, analysis, _) = Run(RoundedSquare(300f, 25f), true, 6f, settings);
            var v = analysis.speed;
            for (int i = 0; i < samples.Length; i++)
            {
                int j = (i + 1) % samples.Length;
                float ds = line.Gap(i);
                Assert.That(v[i], Is.LessThanOrEqualTo(analysis.speedLimit[i] + 1e-3f));
                Assert.That(v[j] * v[j] - v[i] * v[i], Is.LessThanOrEqualTo(2f * settings.acceleration * ds + 0.05f), $"accelerating at {i}");
                Assert.That(v[i] * v[i] - v[j] * v[j], Is.LessThanOrEqualTo(2f * settings.braking * ds + 0.05f), $"braking at {i}");
            }
            Assert.That(analysis.maxSpeed, Is.GreaterThan(analysis.minSpeed * 1.5f), "straights are faster than corners");
        }

        [Test]
        public void BrakeZones_OneBeforeEachCornerOfASquare()
        {
            var (samples, line, analysis, _) = Run(RoundedSquare(300f, 25f), true);
            Assert.That(analysis.brakeZones.Count, Is.EqualTo(4));
            foreach (var zone in analysis.brakeZones)
            {
                Assert.That(zone.startSpeed, Is.GreaterThan(zone.endSpeed));
                Assert.That(zone.corner, Is.GreaterThanOrEqualTo(0), "each zone brakes for a corner");
                var corner = analysis.corners[zone.corner];
                // It ends around the corner's entry or apex, not halfway down the next straight.
                Assert.That(line.Forward(zone.to, corner.apex), Is.LessThan(60f).Or.GreaterThan(line.length - 60f));
                // Its length matches v0² - v1² = 2·b·d.
                float expected = (zone.startSpeed * zone.startSpeed - zone.endSpeed * zone.endSpeed) / (2f * Analysis().braking);
                Assert.That(zone.length, Is.EqualTo(expected).Within(expected * 0.15f + 3f));
            }
        }

        // ================= Racing line =================

        [Test]
        public void RacingLine_GoesOutsideInsideOutside()
        {
            // A left-hand 90° corner between long straights, 14 m road.
            var points = new Turtle().Straight(250f).Arc(40f, -90f).Straight(250f).points;
            var settings = Analysis();
            var (samples, line, analysis, _) = Run(points, false, 7f, settings);
            var corner = analysis.corners[0];
            float limit = 7f - settings.racingLineEdgeMargin;

            float apexOffset = analysis.racingLineOffset[corner.apex];
            Assert.That(apexOffset, Is.LessThan(-limit * 0.6f), "at the apex it clips the inside (left)");

            // 40 m before the entry and 40 m after the exit it is out wide (right).
            int before = IndexAt(samples, samples[corner.entry].distance - 40f);
            int after = IndexAt(samples, samples[corner.exit].distance + 40f);
            Assert.That(analysis.racingLineOffset[before], Is.GreaterThan(limit * 0.4f), "entry from the outside");
            Assert.That(analysis.racingLineOffset[after], Is.GreaterThan(limit * 0.4f), "exit to the outside");

            foreach (float l in analysis.racingLineOffset) Assert.That(Mathf.Abs(l), Is.LessThanOrEqualTo(limit + 1e-3f));

            float centreMax = 0f, lineMax = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                centreMax = Mathf.Max(centreMax, Mathf.Abs(analysis.smoothedCurvature[i]));
                lineMax = Mathf.Max(lineMax, Mathf.Abs(analysis.racingLineCurvature[i]));
            }
            Assert.That(lineMax, Is.LessThan(centreMax * 0.85f), "the line bends less than the road");
        }

        static int IndexAt(TrackSample[] samples, float distance)
        {
            int best = 0;
            for (int i = 0; i < samples.Length; i++)
                if (Mathf.Abs(samples[i].distance - distance) < Mathf.Abs(samples[best].distance - distance)) best = i;
            return best;
        }

        [Test]
        public void RacingLine_IsFasterThanTheCentreLine()
        {
            var points = RoundedSquare(250f, 30f);
            var normal = Run(points, true, 7f).analysis;
            var pinned = Analysis();
            pinned.racingLineEdgeMargin = 7f; // no room: the line is the centre line
            var centre = Run(points, true, 7f, pinned).analysis;
            Assert.That(normal.lapTime, Is.LessThan(centre.lapTime * 0.98f));
        }

        // ================= Crossings =================

        static List<Vector3> FigureEight(float size, float height)
        {
            // Lemniscate of Gerono; the two passes of the middle are at t = 0 and t = π, where y = ±height.
            var points = new List<Vector3>();
            const int count = 48;
            for (int i = 0; i < count; i++)
            {
                float t = i * Mathf.PI * 2f / count;
                points.Add(new Vector3(size * Mathf.Sin(t) * Mathf.Cos(t), height * Mathf.Cos(t), size * Mathf.Sin(t)));
            }
            return points;
        }

        [Test]
        public void Crossing_WithClearanceIsABridge()
        {
            var (samples, _, analysis, issues) = Run(FigureEight(250f, 5f), true);
            Assert.That(analysis.crossings.Count, Is.EqualTo(1));
            var c = analysis.crossings[0];
            Assert.That(c.clearance, Is.EqualTo(10f).Within(1.5f));
            Assert.That(samples[c.upper].position.y, Is.GreaterThan(samples[c.lower].position.y));
            Assert.That(issues.Exists(i => i.message.Contains("runs into itself")), Is.False);
        }

        [Test]
        public void Crossing_WithoutClearanceIsAnError()
        {
            var (_, _, analysis, issues) = Run(FigureEight(250f, 0f), true);
            Assert.That(analysis.crossings, Is.Empty);
            Assert.That(issues.Exists(i => i.severity == TrackIssueSeverity.Error && i.message.Contains("runs into itself")));
        }

        [Test]
        public void Crossing_NoneOnASimpleLoop()
        {
            var (_, _, analysis, issues) = Run(RoundedSquare(), true);
            Assert.That(analysis.crossings, Is.Empty);
            Assert.That(issues, Is.Empty);
        }

        // ================= Whole =================

        [Test]
        public void Analysis_IsDeterministic()
        {
            var a = Run(RoundedSquare(220f, 35f), true).analysis;
            var b = Run(RoundedSquare(220f, 35f), true).analysis;
            Assert.That(a.lapTime, Is.EqualTo(b.lapTime));
            Assert.That(a.corners.Count, Is.EqualTo(b.corners.Count));
            for (int i = 0; i < a.racingLineOffset.Length; i++) Assert.That(a.racingLineOffset[i], Is.EqualTo(b.racingLineOffset[i]));
        }

        [Test]
        public void DefaultLayout_AnalysesCleanly()
        {
            var definition = ScriptableObject.CreateInstance<TrackDefinition>();
            definition.ResetToDefaultLayout();
            var spline = new TrackSpline(definition.controlPoints, true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, definition.sampling);
            var issues = TrackValidator.Validate(samples, new TrackValidationLimits());
            var analysis = TrackAnalyzer.Analyse(samples, true, table.TotalLength, definition.analysis, issues);
            Object.DestroyImmediate(definition);

            Assert.That(issues.FindAll(i => i.severity == TrackIssueSeverity.Error), Is.Empty);
            Assert.That(analysis.corners.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(analysis.brakeZones.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(analysis.lapTime, Is.InRange(20f, 120f));
        }
    }
}
