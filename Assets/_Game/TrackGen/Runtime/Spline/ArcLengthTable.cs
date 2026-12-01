using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Maps distance along the spline to its parameter. Spline parameter speed varies (a long segment covers more metres per
    /// unit of u than a short one, and the speed changes inside a segment), so sampling at equal steps of u would bunch
    /// samples in some places and spread them in others. The table is a dense polyline: cumulative length at each of
    /// <c>subdivisions</c> steps per segment, searched by bisection and interpolated linearly between steps.
    /// </summary>
    public class ArcLengthTable
    {
        readonly float[] lengths; // lengths[k]: distance at u = k / subdivisions
        readonly int subdivisions;
        readonly bool closed;

        public float TotalLength { get; }

        public ArcLengthTable(TrackSpline spline, int subdivisions = 64)
        {
            this.subdivisions = Mathf.Max(1, subdivisions);
            closed = spline.Closed;
            int steps = spline.SegmentCount * this.subdivisions;
            lengths = new float[steps + 1];
            Vector3 previous = spline.Evaluate(0f);
            for (int k = 1; k <= steps; k++)
            {
                Vector3 p = spline.Evaluate((float)k / this.subdivisions);
                // The closed spline's last step wraps to u = SegmentCount, which Evaluate folds back to the first point.
                lengths[k] = lengths[k - 1] + Vector3.Distance(previous, p);
                previous = p;
            }
            TotalLength = lengths[steps];
        }

        /// <summary>The spline parameter at <paramref name="distance"/> metres from the start.</summary>
        public float ParameterAt(float distance)
        {
            if (TotalLength <= 0f) return 0f;
            distance = closed ? Mathf.Repeat(distance, TotalLength) : Mathf.Clamp(distance, 0f, TotalLength);

            int lo = 0, hi = lengths.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (lengths[mid] <= distance) lo = mid;
                else hi = mid;
            }
            float span = lengths[hi] - lengths[lo];
            float f = span > 1e-6f ? (distance - lengths[lo]) / span : 0f;
            return (lo + f) / subdivisions;
        }
    }
}
