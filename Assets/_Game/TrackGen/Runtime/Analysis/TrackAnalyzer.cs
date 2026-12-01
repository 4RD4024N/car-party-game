using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Works out what the road means for driving, in this order (each step needs the ones before):
    /// smoothed curvature → corners → racing line → its curvature → speed (grip limit, acceleration, braking) → brake
    /// zones → crossings. Adds what it finds wrong to <paramref name="issues"/>.
    /// </summary>
    public static class TrackAnalyzer
    {
        public static TrackAnalysis Analyse(TrackSample[] samples, bool closed, float length, TrackAnalysisSettings settings,
            List<TrackIssue> issues)
        {
            var analysis = new TrackAnalysis();
            int n = samples?.Length ?? 0;
            if (n < 3) return analysis;
            var line = new TrackLine(samples, closed, length);

            var raw = new float[n];
            for (int i = 0; i < n; i++) raw[i] = samples[i].curvature;
            analysis.smoothedCurvature = line.Smooth(raw, settings.curvatureSmoothing);
            analysis.corners = CornerDetector.Detect(line, analysis.smoothedCurvature, settings);

            analysis.racingLineOffset = RacingLine.Solve(line, settings);
            analysis.racingLinePoints = new Vector3[n];
            for (int i = 0; i < n; i++) analysis.racingLinePoints[i] = samples[i].PointAt(analysis.racingLineOffset[i]);
            analysis.racingLineCurvature = line.Smooth(LineCurvature(analysis.racingLinePoints, closed), settings.curvatureSmoothing);

            analysis.speedLimit = SpeedProfile.GripLimit(line, analysis.racingLineCurvature, settings);
            analysis.speed = SpeedProfile.Solve(line, analysis.speedLimit, settings, out var forwardOnly);
            analysis.brakeZones = SpeedProfile.BrakeZones(line, analysis.speed, forwardOnly, analysis.corners, settings);
            analysis.lapTime = SpeedProfile.LapTime(line, analysis.speed);
            analysis.maxSpeed = float.MinValue;
            analysis.minSpeed = float.MaxValue;
            foreach (float v in analysis.speed)
            {
                analysis.maxSpeed = Mathf.Max(analysis.maxSpeed, v);
                analysis.minSpeed = Mathf.Min(analysis.minSpeed, v);
            }

            foreach (var corner in analysis.corners)
            {
                corner.apexSpeed = analysis.speed[corner.apex];
                // The fastest point in the 250 m before the entry: what the driver brakes from.
                float best = analysis.speed[corner.entry];
                float d = 0f;
                for (int i = corner.entry, guard = 0; guard < n && d < 250f; guard++)
                {
                    int prev = line.Wrap(i - 1);
                    if (!closed && prev == i) break;
                    d += line.Gap(prev);
                    i = prev;
                    best = Mathf.Max(best, analysis.speed[i]);
                }
                corner.approachSpeed = best;
            }

            foreach (var overlap in CrossingFinder.FindOverlaps(line))
            {
                bool aAbove = samples[overlap.a].position.y >= samples[overlap.b].position.y;
                if (overlap.heightGap >= settings.bridgeClearance)
                {
                    analysis.crossings.Add(new TrackCrossing
                    {
                        upper = aAbove ? overlap.a : overlap.b,
                        lower = aAbove ? overlap.b : overlap.a,
                        clearance = overlap.heightGap,
                        point = 0.5f * (samples[overlap.a].position + samples[overlap.b].position),
                    });
                }
                else
                {
                    issues?.Add(new TrackIssue(TrackIssueSeverity.Error, overlap.a, overlap.a,
                        $"The road runs into itself (at {samples[overlap.a].distance:0} m and {samples[overlap.b].distance:0} m, " +
                        $"{overlap.heightGap:0.0} m apart in height). Move it apart, or lift one level at least {settings.bridgeClearance:0} m for a bridge."));
                    issues?.Add(new TrackIssue(TrackIssueSeverity.Error, overlap.b, overlap.b,
                        $"The road runs into itself here too: the other side of the overlap at {samples[overlap.a].distance:0} m."));
                }
            }
            return analysis;
        }

        /// <summary>Signed horizontal curvature of a polyline, by central differences over its own arc length.</summary>
        static float[] LineCurvature(Vector3[] points, bool closed)
        {
            int n = points.Length;
            var k = new float[n];
            for (int i = 0; i < n; i++)
            {
                int a = closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1);
                int b = closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1);
                if (a == i || b == i) continue;
                Vector3 ta = Vector3.ProjectOnPlane(points[i] - points[a], Vector3.up);
                Vector3 tb = Vector3.ProjectOnPlane(points[b] - points[i], Vector3.up);
                float ds = 0.5f * (ta.magnitude + tb.magnitude);
                if (ds < 1e-4f || ta.sqrMagnitude < 1e-8f || tb.sqrMagnitude < 1e-8f) continue;
                k[i] = Vector3.SignedAngle(ta, tb, Vector3.up) * Mathf.Deg2Rad / ds;
            }
            return k;
        }
    }
}
