using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>Finds stretches of road that overlap seen from above: a crossing if there is height between them, else an error.</summary>
    public static class CrossingFinder
    {
        public struct Overlap
        {
            public int a, b;
            public float heightGap;
            public float distance;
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
                        // a bend of radius R returns within 2R only after ~πR, and the validator keeps width below R
                        if (line.Separation(i, j) < Mathf.PI * reach + 1f) continue;
                        pairs.Add((i, j, d));
                    }
                }
            }
            if (pairs.Count == 0) return overlaps;

            // group into stretches: consecutive along a, b moving too (legs can run opposite ways)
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

        // sorting by a can split one meeting when b wanders, and a seam meeting shows up twice: join same-place groups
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
