using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Reduces a dense centre line to a few control points whose spline follows it within a tolerance: Douglas-Peucker,
    /// a max-spacing pass (Catmull-Rom bulges between far points), then refinement against the fitted spline.
    /// </summary>
    public static class CentreLineFitter
    {
        public struct Result
        {
            public List<Vector3> points;
            public float maxDeviation; // m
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
                Simplify(polyline, far, n, tolerance, keep); // index n wraps to point 0
            }
            else
            {
                keep[n - 1] = true;
                Simplify(polyline, 0, n - 1, tolerance, keep);
            }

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
                // per span: the original point furthest from the spline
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
