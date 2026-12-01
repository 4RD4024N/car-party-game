using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Finds where the road comes back over or onto itself: two stretches far apart along the track whose surfaces overlap
    /// seen from above. With enough height between them it is a crossing (a bridge over the lower road); without, the road
    /// runs into itself, which is an error. Samples are bucketed in a horizontal grid so only nearby ones are compared.
    /// </summary>
    public static class CrossingFinder
    {
        public struct Overlap
        {
            public int a, b;           // closest pair of the stretch
            public float heightGap;    // |y_a - y_b|
            public float distance;     // horizontal distance between their centres
        }

        public static List<Overlap> FindOverlaps(TrackLine line)
        {
            var overlaps = new List<Overlap>();
            int n = line.Count;
            if (n < 4) return overlaps;
            var samples = line.samples;

            float maxHalf = 0f;
            foreach (var s in samples) maxHalf = Mathf.Max(maxHalf, Mathf.Max(s.widthLeft, s.widthRight));
            float cell = Mathf.Max(4f, maxHalf * 2f + 1f);

            var grid = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                var key = Cell(samples[i].position, cell);
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                list.Add(i);
            }

            // Every close pair far apart along the road, a < b.
            var pairs = new List<(int a, int b, float d)>();
            for (int i = 0; i < n; i++)
            {
                var si = samples[i];
                var c = Cell(si.position, cell);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var list)) continue;
                    foreach (int j in list)
                    {
                        if (j <= i) continue;
                        var sj = samples[j];
                        float reach = Mathf.Max(si.widthLeft, si.widthRight) + Mathf.Max(sj.widthLeft, sj.widthRight) + 0.5f;
                        float d = Horizontal(si.position - sj.position);
                        if (d > reach) continue;
                        // Neighbours along the road are always close; far apart along it, closeness means overlap. A bend
                        // of radius R brings the road back within 2R only after about πR, and the road is wider than R
                        // nowhere (the validator sees to that), so π times the reach is a safe separation.
                        if (line.Separation(i, j) < Mathf.PI * reach + 1f) continue;
                        pairs.Add((i, j, d));
                    }
                }
            }
            if (pairs.Count == 0) return overlaps;

            // Group pairs into stretches: consecutive along a, with b moving along as well (either way: crossing legs can run
            // in opposite directions).
            pairs.Sort((p, q) => p.a != q.a ? p.a.CompareTo(q.a) : p.b.CompareTo(q.b));
            var group = new List<(int a, int b, float d)>();
            foreach (var p in pairs)
            {
                if (group.Count > 0)
                {
                    var last = group[^1];
                    bool continues = line.Separation(last.a, p.a) <= 3f * cell && line.Separation(last.b, p.b) <= 6f * cell;
                    if (!continues)
                    {
                        overlaps.Add(Summarise(group, samples));
                        group.Clear();
                    }
                }
                group.Add(p);
            }
            overlaps.Add(Summarise(group, samples));
            return MergeSame(overlaps, line, cell);
        }

        static Overlap Summarise(List<(int a, int b, float d)> group, TrackSample[] samples)
        {
            var best = group[0];
            foreach (var p in group)
                if (p.d < best.d) best = p;
            return new Overlap
            {
                a = best.a,
                b = best.b,
                distance = best.d,
                heightGap = Mathf.Abs(samples[best.a].position.y - samples[best.b].position.y),
            };
        }

        // The sort by a can split one meeting into several groups when b wanders, and a meeting on the seam of a closed lap
        // shows up as (first samples, other leg) and (other leg, last samples): join groups describing the same place,
        // whichever way round their pairs are.
        static List<Overlap> MergeSame(List<Overlap> overlaps, TrackLine line, float cell)
        {
            var result = new List<Overlap>();
            float near = 6f * cell;
            foreach (var o in overlaps)
            {
                int same = result.FindIndex(r =>
                    (line.Separation(r.a, o.a) <= near && line.Separation(r.b, o.b) <= near) ||
                    (line.Separation(r.a, o.b) <= near && line.Separation(r.b, o.a) <= near));
                if (same < 0) result.Add(o);
                else if (o.distance < result[same].distance) result[same] = o;
            }
            return result;
        }

        static Vector2Int Cell(Vector3 p, float cell) => new(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
