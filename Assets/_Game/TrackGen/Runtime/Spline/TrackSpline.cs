using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The centre line as a chain of centripetal Catmull-Rom segments through the control points, plus the per-point values
    /// (width, bank) carried along it. Parameter <c>u</c> runs 0..SegmentCount: segment i is u in [i, i+1).
    /// An open line gets a mirrored phantom point past each end, so it starts and ends heading along its first and last chords.
    /// </summary>
    public class TrackSpline
    {
        readonly Vector3[] points;
        readonly float[] banks, widthsLeft, widthsRight;

        public bool Closed { get; }
        public float Alpha { get; }
        public int PointCount => points.Length;
        public int SegmentCount => Closed ? points.Length : points.Length - 1;

        public TrackSpline(IReadOnlyList<TrackControlPoint> controlPoints, bool closed, float alpha = 0.5f)
        {
            if (controlPoints == null) throw new ArgumentNullException(nameof(controlPoints));
            int min = closed ? 3 : 2;
            if (controlPoints.Count < min)
                throw new ArgumentException($"A {(closed ? "closed" : "open")} track needs at least {min} control points.");

            int n = controlPoints.Count;
            points = new Vector3[n];
            banks = new float[n];
            widthsLeft = new float[n];
            widthsRight = new float[n];
            for (int i = 0; i < n; i++)
            {
                var p = controlPoints[i];
                points[i] = p.position;
                banks[i] = p.bank;
                widthsLeft[i] = Mathf.Max(TrackDefinition.MinHalfWidth, p.widthLeft);
                widthsRight[i] = Mathf.Max(TrackDefinition.MinHalfWidth, p.widthRight);
            }
            Closed = closed;
            Alpha = alpha;
        }

        public TrackSpline(IReadOnlyList<Vector3> positions, bool closed, float alpha = 0.5f)
            : this(ToControlPoints(positions), closed, alpha) { }

        public Vector3 ControlPoint(int i) => points[i];

        /// <summary>Position at <paramref name="u"/>, and the derivative per unit of u.</summary>
        public Vector3 Evaluate(float u, out Vector3 derivative)
        {
            Locate(u, out int seg, out float local);
            return CentripetalCatmullRom.Evaluate(Point(seg - 1), Point(seg), Point(seg + 1), Point(seg + 2), local, Alpha,
                out derivative);
        }

        public Vector3 Evaluate(float u) => Evaluate(u, out _);

        public float BankAt(float u) => Scalar(banks, u);
        public float WidthLeftAt(float u) => Mathf.Max(TrackDefinition.MinHalfWidth, Scalar(widthsLeft, u));
        public float WidthRightAt(float u) => Mathf.Max(TrackDefinition.MinHalfWidth, Scalar(widthsRight, u));

        float Scalar(float[] values, float u)
        {
            Locate(u, out int seg, out float local);
            return CentripetalCatmullRom.EvaluateScalar(Value(values, seg - 1), Value(values, seg), Value(values, seg + 1),
                Value(values, seg + 2), local);
        }

        void Locate(float u, out int segment, out float local)
        {
            int count = SegmentCount;
            if (Closed)
            {
                u = Mathf.Repeat(u, count);
            }
            else
            {
                u = Mathf.Clamp(u, 0f, count);
            }
            segment = Mathf.Min(Mathf.FloorToInt(u), count - 1);
            local = u - segment;
        }

        Vector3 Point(int i)
        {
            int n = points.Length;
            if (Closed) return points[((i % n) + n) % n];
            if (i < 0) return 2f * points[0] - points[1];
            if (i >= n) return 2f * points[n - 1] - points[n - 2];
            return points[i];
        }

        float Value(float[] values, int i)
        {
            int n = values.Length;
            if (Closed) return values[((i % n) + n) % n];
            if (i < 0) return values[0];
            if (i >= n) return values[n - 1];
            return values[i];
        }

        static TrackControlPoint[] ToControlPoints(IReadOnlyList<Vector3> positions)
        {
            var result = new TrackControlPoint[positions.Count];
            for (int i = 0; i < result.Length; i++) result[i] = new TrackControlPoint(positions[i]);
            return result;
        }
    }
}
