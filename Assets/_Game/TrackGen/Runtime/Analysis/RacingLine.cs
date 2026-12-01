using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The line a driver takes: out wide before a corner, clipping the inside at the apex, out wide on the exit. Found as the
    /// path through the road (inside its edges less a margin) with the least bending: each point is moved to where its four
    /// neighbours' second differences are smallest, then slid back onto its own cross-section and clamped to the road.
    /// <para>
    /// The relaxation is a fourth-order smoothing, and on its own it creeps: a few hundred passes over 3 m stations only
    /// straighten a few dozen metres, while a corner's line is shaped over a hundred or more. So it runs coarse to fine:
    /// stations 48 m apart first (fast, shapes whole corners), then each level's offsets seed one twice as fine, down to
    /// <c>racingLineSpacing</c>. A cheap multigrid.
    /// </para>
    /// </summary>
    public static class RacingLine
    {
        const float CoarsestSpacing = 48f;

        struct Station
        {
            public Vector3 centre, right;
            public float lo, hi; // allowed offsets
        }

        /// <summary>The line's offset from the centre at every sample (m, + right).</summary>
        public static float[] Solve(TrackLine line, TrackAnalysisSettings settings)
        {
            int n = line.Count;
            var offsets = new float[n];
            if (n < 4 || line.length <= 0f) return offsets;

            float finest = Mathf.Max(0.5f, settings.racingLineSpacing);
            float spacing = Mathf.Max(finest, Mathf.Min(CoarsestSpacing, line.length / 16f));
            float[] stationDistances = null, stationOffsets = null;

            while (true)
            {
                var distances = StationDistances(line, spacing);
                var stations = BuildStations(line, distances, settings.racingLineEdgeMargin);
                var l = new float[stations.Length];
                if (stationOffsets != null)
                    for (int k = 0; k < l.Length; k++)
                        l[k] = Mathf.Clamp(Interpolate(stationDistances, stationOffsets, distances[k], line), stations[k].lo, stations[k].hi);
                Relax(stations, l, line.closed, settings.racingLineIterations);
                stationDistances = distances;
                stationOffsets = l;
                if (spacing <= finest * 1.01f) break;
                spacing = Mathf.Max(finest, spacing * 0.5f);
            }

            for (int i = 0; i < n; i++)
            {
                var s = line.samples[i];
                float lo = -s.widthLeft + settings.racingLineEdgeMargin, hi = s.widthRight - settings.racingLineEdgeMargin;
                float value = Interpolate(stationDistances, stationOffsets, s.distance, line);
                offsets[i] = lo <= hi ? Mathf.Clamp(value, lo, hi) : 0.5f * (lo + hi);
            }
            return offsets;
        }

        static float[] StationDistances(TrackLine line, float spacing)
        {
            int count = Mathf.Max(4, Mathf.RoundToInt(line.length / spacing));
            if (!line.closed) count += 1;
            var d = new float[count];
            float step = line.closed ? line.length / count : line.length / (count - 1);
            for (int k = 0; k < count; k++) d[k] = k * step;
            return d;
        }

        static Station[] BuildStations(TrackLine line, float[] distances, float margin)
        {
            var stations = new Station[distances.Length];
            int cursor = 0;
            for (int k = 0; k < distances.Length; k++)
            {
                var s = SampleAt(line, distances[k], ref cursor);
                float lo = -s.widthLeft + margin, hi = s.widthRight - margin;
                if (lo > hi) lo = hi = 0.5f * (lo + hi); // a road narrower than two margins: the middle only
                stations[k] = new Station { centre = s.position, right = s.right, lo = lo, hi = hi };
            }
            return stations;
        }

        /// <summary>Gauss-Seidel on the second differences: each point to (-P[k-2] + 4P[k-1] + 4P[k+1] - P[k+2]) / 6.</summary>
        static void Relax(Station[] stations, float[] l, bool closed, int iterations)
        {
            int m = stations.Length;
            // Points kept up to date as offsets change, so each update reads four of them instead of rebuilding them.
            var points = new Vector3[m];
            for (int k = 0; k < m; k++) points[k] = stations[k].centre + stations[k].right * l[k];
            int first = closed ? 0 : 2, last = closed ? m - 1 : m - 3;

            for (int iter = 0; iter < iterations; iter++)
            {
                for (int k = first; k <= last; k++)
                {
                    int km2 = k - 2, km1 = k - 1, kp1 = k + 1, kp2 = k + 2;
                    if (closed)
                    {
                        if (km2 < 0) km2 += m;
                        if (km1 < 0) km1 += m;
                        if (kp1 >= m) kp1 -= m;
                        if (kp2 >= m) kp2 -= m;
                    }
                    Vector3 target = (4f * (points[km1] + points[kp1]) - points[km2] - points[kp2]) * (1f / 6f);
                    var st = stations[k];
                    float offset = Mathf.Clamp(Vector3.Dot(target - st.centre, st.right), st.lo, st.hi);
                    l[k] = offset;
                    points[k] = st.centre + st.right * offset;
                }
            }
        }

        static float Interpolate(float[] distances, float[] values, float d, TrackLine line)
        {
            int m = distances.Length;
            if (line.closed) d = Mathf.Repeat(d, line.length);
            else d = Mathf.Clamp(d, 0f, distances[m - 1]);

            // The last station at or before d (stations are evenly spaced, but bisection keeps this independent of that).
            int lo = 0, top = m - 1;
            while (lo < top)
            {
                int mid = (lo + top + 1) >> 1;
                if (distances[mid] <= d) lo = mid;
                else top = mid - 1;
            }
            int hi = lo + 1;
            float d0 = distances[lo];
            float d1, v1;
            if (hi < m)
            {
                d1 = distances[hi];
                v1 = values[hi];
            }
            else if (line.closed)
            {
                d1 = line.length; // past the last station: towards the first, one lap on
                v1 = values[0];
            }
            else return values[m - 1];
            float f = d1 > d0 ? (d - d0) / (d1 - d0) : 0f;
            return Mathf.Lerp(values[lo], v1, f);
        }

        /// <summary>The road's cross-section at a distance, between the two samples around it (cursor speeds up in-order calls).</summary>
        internal static TrackSample SampleAt(TrackLine line, float d, ref int cursor)
        {
            var samples = line.samples;
            int n = samples.Length;
            if (line.closed) d = Mathf.Repeat(d, line.length);
            else d = Mathf.Clamp(d, 0f, samples[n - 1].distance);
            if (cursor < 0 || cursor >= n || samples[cursor].distance > d) cursor = 0;
            while (cursor + 1 < n && samples[cursor + 1].distance <= d) cursor++;

            var a = samples[cursor];
            TrackSample b;
            float d1;
            if (cursor + 1 < n)
            {
                b = samples[cursor + 1];
                d1 = b.distance;
            }
            else if (line.closed)
            {
                b = samples[0];
                d1 = line.length;
            }
            else return a;

            float f = d1 > a.distance ? (d - a.distance) / (d1 - a.distance) : 0f;
            return new TrackSample
            {
                position = Vector3.Lerp(a.position, b.position, f),
                tangent = Vector3.Slerp(a.tangent, b.tangent, f).normalized,
                right = Vector3.Slerp(a.right, b.right, f).normalized,
                up = Vector3.Slerp(a.up, b.up, f).normalized,
                distance = d,
                widthLeft = Mathf.Lerp(a.widthLeft, b.widthLeft, f),
                widthRight = Mathf.Lerp(a.widthRight, b.widthRight, f),
                bank = Mathf.Lerp(a.bank, b.bank, f),
                curvature = Mathf.Lerp(a.curvature, b.curvature, f),
                grade = Mathf.Lerp(a.grade, b.grade, f),
            };
        }
    }
}
