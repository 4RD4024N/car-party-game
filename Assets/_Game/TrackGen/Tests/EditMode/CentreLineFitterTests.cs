using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>Checks for fitting control points to a dense centre line (importing a modelled track).</summary>
    public class CentreLineFitterTests
    {
        // A modelled-track-like line: the default layout sampled every ~8 m, with up to 10 cm of wobble.
        static List<Vector3> DenseTrack(out float length)
        {
            var definition = ScriptableObject.CreateInstance<TrackDefinition>();
            definition.ResetToDefaultLayout();
            var spline = new TrackSpline(definition.controlPoints, true);
            Object.DestroyImmediate(definition);
            var table = new ArcLengthTable(spline);
            length = table.TotalLength;
            var random = new System.Random(3);
            var line = new List<Vector3>();
            for (float d = 0f; d < length - 4f; d += 8f)
            {
                var p = spline.Evaluate(table.ParameterAt(d));
                line.Add(p + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.2f);
            }
            return line;
        }

        static float DistanceToSpline(TrackSpline spline, Vector3 p)
        {
            float best = float.MaxValue;
            int steps = spline.SegmentCount * 32;
            Vector3 previous = spline.Evaluate(0f);
            for (int k = 1; k <= steps; k++)
            {
                Vector3 next = spline.Evaluate((float)k / 32);
                Vector3 ab = next - previous;
                float t = Mathf.Clamp01(Vector3.Dot(p - previous, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector3.Distance(p, previous + ab * t));
                previous = next;
            }
            return best;
        }

        [Test]
        public void Fit_FollowsTheLineWithinTolerance_WithFarFewerPoints()
        {
            var line = DenseTrack(out float length);
            const float tolerance = 1f;
            var fit = CentreLineFitter.Fit(line, true, tolerance, 60f);
            Assert.That(fit.points.Count, Is.LessThan(line.Count / 2), "far fewer points than the original");
            Assert.That(fit.maxDeviation, Is.LessThanOrEqualTo(tolerance));

            var spline = new TrackSpline(fit.points, true);
            foreach (var p in line) Assert.That(DistanceToSpline(spline, p), Is.LessThanOrEqualTo(tolerance + 0.05f));
            Assert.That(new ArcLengthTable(spline).TotalLength, Is.EqualTo(length).Within(length * 0.01f), "the same length");
        }

        [Test]
        public void Fit_KeepsTheStart_AndTheSpacing()
        {
            var line = DenseTrack(out _);
            var fit = CentreLineFitter.Fit(line, true, 1f, 40f);
            Assert.That(fit.points[0], Is.EqualTo(line[0]), "the start stays the start");
            for (int i = 0; i < fit.points.Count; i++)
            {
                float gap = Vector3.Distance(fit.points[i], fit.points[(i + 1) % fit.points.Count]);
                Assert.That(gap, Is.LessThanOrEqualTo(40f + 8.5f), $"gap after point {i}"); // within one original step of the limit
            }
        }

        [Test]
        public void Fit_TighterToleranceKeepsMorePoints()
        {
            var line = DenseTrack(out _);
            var loose = CentreLineFitter.Fit(line, true, 3f, 150f);
            var tight = CentreLineFitter.Fit(line, true, 0.3f, 150f);
            Assert.That(tight.points.Count, Is.GreaterThan(loose.points.Count));
            Assert.That(tight.maxDeviation, Is.LessThanOrEqualTo(0.3f + 0.05f));
        }

        [Test]
        public void Fit_OpenLineKeepsBothEnds()
        {
            var line = new List<Vector3>();
            for (int i = 0; i <= 100; i++) line.Add(new Vector3(i * 3f, 0f, Mathf.Sin(i * 0.1f) * 20f));
            var fit = CentreLineFitter.Fit(line, false, 0.5f, 60f);
            Assert.That(fit.points[0], Is.EqualTo(line[0]));
            Assert.That(fit.points[^1], Is.EqualTo(line[^1]));
            Assert.That(fit.maxDeviation, Is.LessThanOrEqualTo(0.5f));
        }
    }
}
