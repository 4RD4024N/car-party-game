using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Turns a dense centre line (a modelled track's path, hundreds of points) into a few control points whose spline
    /// follows it within a tolerance, so an existing track can be re-dressed by the generator and still be edited by hand.
    /// <list type="number">
    /// <item>Douglas-Peucker: keep only the points the polyline cannot do without at the tolerance (a closed line is split
    /// at its start and the point furthest from it, so both halves have fixed ends).</item>
    /// <item>No two points further apart than <c>maxSpacing</c>: Catmull-Rom between far points bulges.</item>
    /// <item>Refine: fit the spline through the points, measure how far each original point is from it, and where a span
    /// misses by more than the tolerance put back the original point that misses most; repeat until it fits.</item>
    /// </list>
    /// </summary>
    public static class CentreLineFitter
    {
        public struct Result
        {
            public List<Vector3> points;
            /// <summary>Largest distance from an original point to the fitted spline (m).</summary>
            public float maxDeviation;
            public int iterations;
        }

        public static Result Fit(IReadOnlyList<Vector3> polyline, bool closed, float tolerance = 1f, float maxSpacing = 60f,
            int maxIterations = 12)
        {
            int n = polyline.Count;
            var keep = new bool[n];
            if (n < 4)
            {
                return new Result { points = new List<Vector3>(polyline), maxDeviation = 0f };
            }

            // 1. Douglas-Peucker.
            keep[0] = true;
            if (closed)
            {
                int far = 0;
                float best = -1f;
                for (int i = 1; i < n; i++)
                {
                    float d = (polyline[i] - polyline[0]).sqrMagnitude;
                    if (d > best)
                    {
                        best = d;
                        far = i;
                    }
                }
                keep[far] = true;
                Simplify(polyline, 0, far, tolerance, keep);
                Simplify(polyline, far, n, tolerance, keep); // index n is point 0 again
            }
            else
            {
                keep[n - 1] = true;
                Simplify(polyline, 0, n - 1, tolerance, keep);
            }

            // 2. Spacing.
            float since = 0f;
            for (int i = 1; i < n; i++)
            {
                since += Vector3.Distance(polyline[i - 1], polyline[i]);
                if (keep[i]) since = 0f;
                else if (since >= maxSpacing)
                {
                    keep[i] = true;
                    since = 0f;
                }
            }

            // 3. Refine against the spline itself.
            int iterations = 0;
            float maxDeviation = 0f;
            for (; iterations < maxIterations; iterations++)
            {
                var indices = Kept(keep);
                var points = indices.ConvertAll(i => polyline[i]);
                var spline = new TrackSpline(points, closed);
                var dense = Dense(spline, 16);
                maxDeviation = 0f;
                bool added = false;
                // Per span between kept points: the original point furthest from the spline.
                for (int s = 0; s < indices.Count; s++)
                {
                    int a = indices[s];
                    int b = s + 1 < indices.Count ? indices[s + 1] : (closed ? n : a);
                    int worst = -1;
                    float worstDistance = 0f;
                    for (int i = a + 1; i < b; i++)
                    {
                        float d = DistanceTo(dense, polyline[i % n]);
                        maxDeviation = Mathf.Max(maxDeviation, d);
                        if (d > worstDistance)
                        {
                            worstDistance = d;
                            worst = i % n;
                        }
                    }
                    if (worst >= 0 && worstDistance > tolerance)
                    {
                        keep[worst] = true;
                        added = true;
                    }
                }
                if (!added) break;
            }

            return new Result { points = Kept(keep).ConvertAll(i => polyline[i]), maxDeviation = maxDeviation, iterations = iterations };
        }

        static void Simplify(IReadOnlyList<Vector3> polyline, int from, int to, float tolerance, bool[] keep)
        {
            int n = polyline.Count;
            if (to - from < 2) return;
            Vector3 a = polyline[from % n], b = polyline[to % n];
            int worst = -1;
            float worstDistance = tolerance;
            for (int i = from + 1; i < to; i++)
            {
                float d = DistanceToSegment(polyline[i % n], a, b);
                if (d > worstDistance)
                {
                    worstDistance = d;
                    worst = i;
                }
            }
            if (worst < 0) return;
            keep[worst % n] = true;
            Simplify(polyline, from, worst, tolerance, keep);
            Simplify(polyline, worst, to, tolerance, keep);
        }

        static List<int> Kept(bool[] keep)
        {
            var list = new List<int>();
            for (int i = 0; i < keep.Length; i++)
                if (keep[i]) list.Add(i);
            return list;
        }

        static List<Vector3> Dense(TrackSpline spline, int perSegment)
        {
            var list = new List<Vector3>();
            int steps = spline.SegmentCount * perSegment;
            for (int k = 0; k <= steps; k++) list.Add(spline.Evaluate((float)k / perSegment));
            return list;
        }

        // Distance from a point to a dense polyline of the spline (nearest segment).
        static float DistanceTo(List<Vector3> dense, Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < dense.Count - 1; i++)
                best = Mathf.Min(best, DistanceToSegment(p, dense[i], dense[i + 1]));
            return best;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
