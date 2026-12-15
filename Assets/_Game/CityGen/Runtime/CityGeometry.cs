using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cities
{
    /// <summary>Plane geometry for the city's plan (x, z as a Vector2). Polygons are counter-clockwise: inside is on the left.</summary>
    public static class CityGeometry
    {
        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        public static Vector2 Left(Vector2 v) => new(-v.y, v.x);

        public static float Length(IReadOnlyList<Vector2> line)
        {
            float l = 0f;
            for (int i = 1; i < line.Count; i++) l += Vector2.Distance(line[i - 1], line[i]);
            return l;
        }

        public static float Area(IReadOnlyList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++) a += Cross(p[i], p[(i + 1) % p.Count]);
            return a * 0.5f;
        }

        public static Vector2 Centroid(IReadOnlyList<Vector2> p)
        {
            // from the first corner, so far-off coordinates lose no precision
            Vector2 o = p[0], sum = Vector2.zero;
            float a = 0f;
            for (int i = 1; i < p.Count - 1; i++)
            {
                Vector2 u = p[i] - o, v = p[i + 1] - o;
                float c = Cross(u, v);
                a += c;
                sum += (u + v) * c;
            }
            return Mathf.Abs(a) < 1e-5f ? o : o + sum / (3f * a);
        }

        public static bool Inside(IReadOnlyList<Vector2> p, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if (p[i].y > q.y != p[j].y > q.y && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            return inside;
        }

        public static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
            return Vector2.Distance(p, a + ab * t);
        }

        public static float Distance(Vector2 p, IReadOnlyList<Vector2> line, bool closed = false)
        {
            float best = float.MaxValue;
            int n = closed ? line.Count : line.Count - 1;
            for (int i = 0; i < n; i++) best = Mathf.Min(best, Distance(p, line[i], line[(i + 1) % line.Count]));
            return best;
        }

        public static Vector2 At(IReadOnlyList<Vector2> line, float s, out Vector2 dir)
        {
            for (int i = 1; i < line.Count; i++)
            {
                float l = Vector2.Distance(line[i - 1], line[i]);
                if (s <= l || i == line.Count - 1)
                {
                    dir = (line[i] - line[i - 1]).normalized;
                    return line[i - 1] + dir * s;
                }
                s -= l;
            }
            dir = Vector2.up;
            return line[0];
        }

        /// <summary>The smallest box round the polygon: its long axis, length and width.</summary>
        public static void Box(IReadOnlyList<Vector2> p, out Vector2 axis, out float length, out float width)
        {
            axis = Vector2.right;
            length = width = 0f;
            float best = float.MaxValue;
            for (int d = 0; d < 180; d += 3)
            {
                var u = new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad));
                Vector2 v = Left(u);
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (var q in p)
                {
                    float a = Vector2.Dot(q, u), b = Vector2.Dot(q, v);
                    a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a);
                    b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b);
                }
                float l = a1 - a0, w = b1 - b0;
                if (l < w || l * w >= best) continue;
                best = l * w;
                (axis, length, width) = (u, l, w);
            }
        }

        static bool Meet(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float s)
        {
            Vector2 r = b - a, q = d - c;
            float den = Cross(r, q);
            t = s = 0f;
            if (Mathf.Abs(den) < 1e-9f) return false;
            t = Cross(c - a, q) / den;
            s = Cross(c - a, r) / den;
            return t >= 0f && t <= 1f && s >= 0f && s <= 1f;
        }

        public static bool Simple(IReadOnlyList<Vector2> p)
        {
            int n = p.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                    if ((j + 1) % n != i && Meet(p[i], p[(i + 1) % n], p[j], p[(j + 1) % n], out _, out _)) return false;
            return true;
        }

        static List<Vector2> Offset(List<Vector2> line, float by)
        {
            var moved = new List<Vector2>(line.Count);
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 before = i > 0 ? (line[i] - line[i - 1]).normalized : Vector2.zero, after = i < line.Count - 1 ? (line[i + 1] - line[i]).normalized : Vector2.zero;
                if (i == 0) before = after;
                if (i == line.Count - 1) after = before;
                Vector2 n = Left((before + after).normalized);
                moved.Add(line[i] + n * (by / Mathf.Max(0.5f, Vector2.Dot(n, Left(after)))));
            }
            return moved;
        }

        sealed class Chain
        {
            public List<Vector2> line;
            public Vector2 corner; // where it met the one before, before moving in
        }

        /// <summary>
        /// The polygon with every side moved in by its road's own amount. A side is the run of edges along one road; sides that go
        /// on nearly straight into the next stay one line, the others are cut where they cross, and a side left with nothing goes.
        /// Corners are rounded by <paramref name="round"/>. Empty when there is no room.
        /// </summary>
        public static List<Vector2> Inset(List<Vector2> poly, List<int> sides, Func<int, float> by, float round)
        {
            var none = new List<Vector2>();
            int n = poly.Count, first = 0;
            for (int i = 0; i < n; i++)
                if (sides[i] != sides[(i + n - 1) % n]) { first = i; break; }

            var runs = new List<(List<Vector2> line, int side)>();
            for (int k = 0; k < n;)
            {
                int i = (first + k) % n, side = sides[i];
                var line = new List<Vector2> { poly[i] };
                while (k < n && sides[(first + k) % n] == side)
                {
                    k++;
                    line.Add(poly[(first + k) % n]);
                }
                // a street's end falls anywhere on this line: crumbs beside it would point any way
                while (line.Count > 2 && Vector2.Distance(line[0], line[1]) < 0.8f) line.RemoveAt(1);
                while (line.Count > 2 && Vector2.Distance(line[^1], line[^2]) < 0.8f) line.RemoveAt(line.Count - 2);
                runs.Add((line, side));
            }

            var chains = new List<Chain>();
            foreach (var (line, side) in runs)
            {
                var moved = Offset(line, by(side));
                var last = chains.Count > 0 ? chains[^1] : null;
                if (last != null && Vector2.Angle(last.line[^1] - last.line[^2], moved[1] - moved[0]) < 22f) Join(last.line, moved);
                else chains.Add(new Chain { line = moved, corner = line[0] });
            }
            if (chains.Count > 1 && Vector2.Angle(chains[^1].line[^1] - chains[^1].line[^2], chains[0].line[1] - chains[0].line[0]) < 22f)
            {
                var last = chains[^1];
                Join(last.line, chains[0].line);
                chains[0] = new Chain { line = last.line, corner = last.corner };
                chains.RemoveAt(chains.Count - 1);
            }

            for (int guard = 0; guard < 24; guard++)
            {
                int m = chains.Count;
                if (m < 2) return none;
                var from = new float[m];
                var to = new float[m];
                int drop = -1;
                for (int i = 0; i < m && drop < 0; i++)
                {
                    int j = (i + 1) % m;
                    if (Crossing(chains[i].line, chains[j].line, chains[j].corner, out float a, out float b)) (to[i], from[j]) = (a, b);
                    else drop = Length(chains[i].line) < Length(chains[j].line) ? i : j;
                }
                if (drop < 0)
                {
                    float worst = 0.05f;
                    for (int i = 0; i < m; i++)
                        if (from[i] - to[i] + 0.05f > worst) (worst, drop) = (from[i] - to[i] + 0.05f, i);
                }
                if (drop >= 0)
                {
                    chains.RemoveAt(drop);
                    continue;
                }
                var parts = new List<List<Vector2>>();
                for (int i = 0; i < m; i++) parts.Add(Part(chains[i].line, from[i], to[i]));
                var result = Rounded(parts, round);
                return result.Count >= 3 && Area(result) > 1f ? result : none;
            }
            return none;
        }

        static void Join(List<Vector2> line, List<Vector2> next)
        {
            if (Vector2.Distance(line[^1], next[0]) < 0.6f)
            {
                line[^1] = (line[^1] + next[0]) * 0.5f;
                line.AddRange(next.GetRange(1, next.Count - 1));
                return;
            }
            // a wider road goes on: step across over a few metres, never backwards
            line.RemoveAt(line.Count - 1);
            if (next.Count > 2) next = next.GetRange(1, next.Count - 1);
            if (line.Count == 0) line.Add(next[0]);
            line.AddRange(next);
        }

        const float Reach = 60f;

        // where line a's end meets line b's start (both run on straight past their ends), nearest the corner; as point index + share
        static bool Crossing(List<Vector2> a, List<Vector2> b, Vector2 corner, out float onA, out float onB)
        {
            onA = onB = 0f;
            float best = float.MaxValue;
            for (int i = -1; i < a.Count; i++)
            {
                Ends(a, i, out Vector2 a0, out Vector2 a1);
                for (int j = -1; j < b.Count; j++)
                {
                    Ends(b, j, out Vector2 b0, out Vector2 b1);
                    if (!Meet(a0, a1, b0, b1, out float t, out float s)) continue;
                    float d = Vector2.Distance(a0 + (a1 - a0) * t, corner);
                    if (d >= best) continue;
                    best = d;
                    onA = Index(a, i, t);
                    onB = Index(b, j, s);
                }
            }
            return best < float.MaxValue;
        }

        static void Ends(List<Vector2> line, int i, out Vector2 p, out Vector2 q)
        {
            if (i < 0) (p, q) = (line[0] - (line[1] - line[0]).normalized * Reach, line[0]);
            else if (i == line.Count - 1) (p, q) = (line[i], line[i] + (line[i] - line[i - 1]).normalized * Reach);
            else (p, q) = (line[i], line[i + 1]);
        }

        // before the first point: -Reach..0 in metres; past the last one the same, so it can be turned back into a point
        static float Index(List<Vector2> line, int i, float t) =>
            i < 0 ? (t - 1f) * Reach : i == line.Count - 1 ? i + t * Reach : i + t;

        static Vector2 Point(List<Vector2> line, float x)
        {
            if (x < 0f) return line[0] + (line[1] - line[0]).normalized * x;
            int last = line.Count - 1;
            if (x >= last) return line[last] + (line[last] - line[last - 1]).normalized * (x - last);
            int i = (int)x;
            return Vector2.Lerp(line[i], line[i + 1], x - i);
        }

        static List<Vector2> Part(List<Vector2> line, float from, float to)
        {
            var part = new List<Vector2> { Point(line, from) };
            for (int i = 0; i < line.Count; i++)
                if (i > from && i < to && Vector2.Distance(line[i], part[^1]) > 0.05f) part.Add(line[i]);
            Vector2 end = Point(line, to);
            if (part.Count > 1 && Vector2.Distance(end, part[^1]) < 0.05f) part[^1] = end;
            else part.Add(end);
            return part;
        }

        static List<Vector2> Rounded(List<List<Vector2>> parts, float round)
        {
            int m = parts.Count;
            var cut = new float[m];
            for (int i = 0; i < m; i++)
            {
                var next = parts[(i + 1) % m];
                float turn = Vector2.Angle(parts[i][^1] - parts[i][^2], next[1] - next[0]);
                cut[i] = Mathf.Min(round * Mathf.Tan(Mathf.Min(turn, 130f) * 0.5f * Mathf.Deg2Rad), Length(parts[i]) * 0.4f, Length(next) * 0.4f);
            }
            var result = new List<Vector2>();
            void Add(Vector2 p)
            {
                if (result.Count == 0 || Vector2.Distance(result[^1], p) > 0.04f) result.Add(p);
            }
            for (int i = 0; i < m; i++)
            {
                var line = parts[i];
                float l = Length(line), s0 = cut[(i + m - 1) % m], s1 = l - cut[i], s = 0f;
                Add(At(line, s0, out _));
                for (int k = 1; k < line.Count - 1; k++)
                {
                    s += Vector2.Distance(line[k - 1], line[k]);
                    if (s > s0 + 0.05f && s < s1 - 0.05f) Add(line[k]);
                }
                Vector2 a = At(line, s1, out _), c = line[^1], b = At(parts[(i + 1) % m], cut[i], out _);
                Add(a);
                if (cut[i] < 0.1f) continue;
                for (int k = 1; k < 6; k++)
                {
                    float t = k / 6f;
                    Add((1f - t) * (1f - t) * a + 2f * (1f - t) * t * c + t * t * b);
                }
            }
            if (result.Count > 1 && Vector2.Distance(result[0], result[^1]) < 0.04f) result.RemoveAt(result.Count - 1);
            return result;
        }

        /// <summary>Every corner moved in by the same small amount: as many points as before.</summary>
        public static List<Vector2> Shrink(List<Vector2> p, float by)
        {
            int n = p.Count;
            var r = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 e0 = (p[i] - p[(i + n - 1) % n]).normalized, e1 = (p[(i + 1) % n] - p[i]).normalized;
                Vector2 mid = (Left(e0) + Left(e1)).normalized;
                r.Add(p[i] + mid * (by / Mathf.Max(0.6f, Vector2.Dot(mid, Left(e1)))));
            }
            return r;
        }

        /// <summary>The polygon with a disc taken out of its corner.</summary>
        public static List<Vector2> WithoutDisc(List<Vector2> p, Vector2 centre, float radius)
        {
            int n = p.Count, start = -1;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                bool inside = Vector2.Distance(p[i], centre) < radius;
                any |= inside;
                if (!inside && start < 0) start = i;
            }
            if (!any) return p;
            if (start < 0) return new List<Vector2>();
            var r = new List<Vector2>();
            Vector2 entry = default;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = p[(start + k) % n], b = p[(start + k + 1) % n];
                bool ina = Vector2.Distance(a, centre) < radius, inb = Vector2.Distance(b, centre) < radius;
                if (!ina) r.Add(a);
                if (ina == inb) continue;
                Vector2 d = b - a, f = a - centre;
                float qa = d.sqrMagnitude, qb = 2f * Vector2.Dot(f, d), qc = f.sqrMagnitude - radius * radius;
                float root = Mathf.Sqrt(Mathf.Max(0f, qb * qb - 4f * qa * qc));
                Vector2 hit = a + d * ((ina ? -qb + root : -qb - root) / (2f * qa));
                if (inb)
                {
                    entry = hit;
                    r.Add(hit);
                    continue;
                }
                Vector2 u = entry - centre;
                float sweep = Vector2.SignedAngle(u, hit - centre);
                int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(sweep) / 8f));
                for (int s = 1; s <= steps; s++)
                {
                    float t = sweep * s / steps * Mathf.Deg2Rad;
                    r.Add(centre + new Vector2(u.x * Mathf.Cos(t) - u.y * Mathf.Sin(t), u.x * Mathf.Sin(t) + u.y * Mathf.Cos(t)));
                }
            }
            return r;
        }

        /// <summary>Ear clipping; indices into the polygon, counter-clockwise.</summary>
        public static List<int> Triangulate(IReadOnlyList<Vector2> p)
        {
            var result = new List<int>();
            var left = new List<int>();
            for (int i = 0; i < p.Count; i++) left.Add(i);
            while (left.Count > 3)
            {
                int ear = -1;
                float best = -1f;
                for (int i = 0; i < left.Count; i++)
                {
                    int m = left.Count;
                    Vector2 a = p[left[(i + m - 1) % m]], b = p[left[i]], c = p[left[(i + 1) % m]];
                    float area = Cross(b - a, c - b);
                    if (area <= 1e-7f) continue;
                    bool clear = true;
                    for (int k = 2; k < m - 1 && clear; k++)
                    {
                        Vector2 q = p[left[(i + k) % m]];
                        if (q == a || q == b || q == c) continue;
                        clear = !(Cross(b - a, q - a) >= 0f && Cross(c - b, q - b) >= 0f && Cross(a - c, q - c) >= 0f);
                    }
                    if (!clear) continue;
                    // the roundest ear first: fewer slivers
                    float shape = area / Mathf.Max(1e-6f, (b - a).sqrMagnitude + (c - b).sqrMagnitude + (a - c).sqrMagnitude);
                    if (shape <= best) continue;
                    best = shape;
                    ear = i;
                }
                if (ear < 0)
                {
                    // only straight runs left: drop a flat corner
                    int flat = -1;
                    for (int i = 0; i < left.Count && flat < 0; i++)
                    {
                        int m = left.Count;
                        Vector2 a = p[left[(i + m - 1) % m]], b = p[left[i]], c = p[left[(i + 1) % m]];
                        if (Mathf.Abs(Cross(b - a, c - b)) <= 1e-6f) flat = i;
                    }
                    if (flat < 0) break;
                    left.RemoveAt(flat);
                    continue;
                }
                int l = left.Count;
                result.Add(left[(ear + l - 1) % l]);
                result.Add(left[ear]);
                result.Add(left[(ear + 1) % l]);
                left.RemoveAt(ear);
            }
            if (left.Count == 3) result.AddRange(left);
            return result;
        }

        /// <summary>The part of the polygon inside a square.</summary>
        public static List<Vector2> ClipToRect(IReadOnlyList<Vector2> p, Rect r)
        {
            var current = new List<Vector2>(p);
            for (int side = 0; side < 4 && current.Count > 0; side++)
            {
                float Depth(Vector2 q) => side switch { 0 => q.x - r.xMin, 1 => r.xMax - q.x, 2 => q.y - r.yMin, _ => r.yMax - q.y };
                var next = new List<Vector2>();
                for (int i = 0; i < current.Count; i++)
                {
                    Vector2 a = current[i], b = current[(i + 1) % current.Count];
                    float da = Depth(a), db = Depth(b);
                    if (da >= 0f) next.Add(a);
                    if (da >= 0f != db >= 0f) next.Add(a + (b - a) * (da / (da - db)));
                }
                current = next;
            }
            for (int i = current.Count - 1; i >= 0 && current.Count > 0; i--)
                if (Vector2.Distance(current[i], current[(i + 1) % current.Count]) < 1e-3f) current.RemoveAt(i);
            return current;
        }

        /// <summary>The corners that matter: the rest lie within <paramref name="tolerance"/> of the lines between them.</summary>
        public static List<Vector2> Corners(List<Vector2> p, float tolerance)
        {
            int n = p.Count, far = 0;
            for (int i = 1; i < n; i++)
                if (Vector2.Distance(p[i], p[0]) > Vector2.Distance(p[far], p[0])) far = i;
            var keep = new SortedSet<int> { 0, far };
            void Walk(int a, int b)
            {
                int worst = -1;
                float most = tolerance;
                for (int i = a + 1; i < b; i++)
                {
                    float d = Distance(p[i % n], p[a % n], p[b % n]);
                    if (d > most) (most, worst) = (d, i);
                }
                if (worst < 0) return;
                keep.Add(worst % n);
                Walk(a, worst);
                Walk(worst, b);
            }
            Walk(0, far);
            Walk(far, n);
            var r = new List<Vector2>();
            foreach (int i in keep) r.Add(p[i]);
            return r;
        }
    }
}
