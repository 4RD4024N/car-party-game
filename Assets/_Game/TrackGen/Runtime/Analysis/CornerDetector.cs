using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Finds the corners in the smoothed curvature: runs of samples bending tighter than <c>cornerMaxRadius</c> one way,
    /// same-way runs with only a short gap between them joined (a double apex is one corner), and runs that turn too little
    /// in all dropped (a kink in a straight is not a corner). Then chicanes (opposite corners close together) and hairpins
    /// are marked and the corners numbered from the start line.
    /// </summary>
    public static class CornerDetector
    {
        struct Run
        {
            public int start, end, sign; // positions in the scan order, inclusive
        }

        public static List<CornerInfo> Detect(TrackLine line, float[] curvature, TrackAnalysisSettings settings)
        {
            var corners = new List<CornerInfo>();
            int n = line.Count;
            if (n < 3) return corners;

            float threshold = 1f / Mathf.Max(1f, settings.cornerMaxRadius);

            // A closed lap is scanned from its straightest sample, so no corner is cut in two by the seam.
            int origin = 0;
            if (line.closed)
            {
                float least = float.MaxValue;
                for (int i = 0; i < n; i++)
                    if (Mathf.Abs(curvature[i]) < least)
                    {
                        least = Mathf.Abs(curvature[i]);
                        origin = i;
                    }
            }
            int At(int scan) => line.closed ? (origin + scan) % n : scan;

            // Runs of samples bending the same way past the threshold.
            var runs = new List<Run>();
            for (int s = 0; s < n; s++)
            {
                float k = curvature[At(s)];
                int sign = k > threshold ? 1 : k < -threshold ? -1 : 0;
                if (sign == 0) continue;
                if (runs.Count > 0 && runs[^1].sign == sign && runs[^1].end == s - 1)
                {
                    var r = runs[^1];
                    r.end = s;
                    runs[^1] = r;
                }
                else runs.Add(new Run { start = s, end = s, sign = sign });
            }

            // Same-way runs a short gap apart: one corner.
            for (int i = runs.Count - 1; i > 0; i--)
            {
                var a = runs[i - 1];
                var b = runs[i];
                if (a.sign == b.sign && line.Forward(At(a.end), At(b.start)) < settings.cornerMergeGap)
                {
                    a.end = b.end;
                    runs[i - 1] = a;
                    runs.RemoveAt(i);
                }
            }

            foreach (var run in runs)
            {
                float turn = 0f, peak = 0f, length = 0f;
                int apex = At(run.start);
                for (int s = run.start; s <= run.end; s++)
                {
                    int i = At(s);
                    float ds = 0.5f * (line.Gap(i) + line.Gap(line.Wrap(i - 1)));
                    turn += curvature[i] * ds;
                    length += s < run.end ? line.Gap(i) : 0f;
                    if (Mathf.Abs(curvature[i]) > peak)
                    {
                        peak = Mathf.Abs(curvature[i]);
                        apex = i;
                    }
                }
                float degrees = Mathf.Abs(turn) * Mathf.Rad2Deg;
                if (degrees < settings.cornerMinTurn) continue;
                corners.Add(new CornerInfo
                {
                    entry = At(run.start),
                    apex = apex,
                    exit = At(run.end),
                    direction = run.sign,
                    turnDegrees = degrees,
                    minRadius = peak > 0f ? 1f / peak : float.PositiveInfinity,
                    length = length,
                    hairpin = degrees >= settings.hairpinTurn,
                });
            }

            // Driving order from the start line, then T1, T2...
            corners.Sort((a, b) => line.samples[a.entry].distance.CompareTo(line.samples[b.entry].distance));
            for (int i = 0; i < corners.Count; i++) corners[i].number = i + 1;

            // Chicanes: a short corner and the next one the other way, close together. Short: a hairpin followed by a left
            // is an S-bend, not a chicane.
            const float ChicaneMaxTurn = 100f;
            int count = corners.Count;
            int pairs = line.closed ? count : count - 1;
            for (int i = 0; i < pairs && count > 1; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % count];
                if (a.direction != b.direction && a.turnDegrees <= ChicaneMaxTurn && b.turnDegrees <= ChicaneMaxTurn &&
                    line.Forward(a.exit, b.entry) < settings.chicaneMaxGap)
                    a.chicane = b.chicane = true;
            }
            return corners;
        }
    }
}
