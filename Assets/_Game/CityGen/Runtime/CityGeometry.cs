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

        // the same for a plain list, without an interface call per corner: a city asks this millions of times
        public static bool Inside(List<Vector2> p, Vector2 q)
        {
            int n = p.Count;
            if (n == 0) return false;
            bool inside = false;
            Vector2 b = p[n - 1];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[i];
                if (a.y > q.y != b.y > q.y && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                b = a;
            }
            return inside;
        }

        public static float Distance(Vector2 p, List<Vector2> line, bool closed = false)
        {
            int n = line.Count;
            if (n == 0 || n == 1 && !closed) return float.MaxValue;
            float best = float.MaxValue;
            Vector2 a = line[closed ? n - 1 : 0];
            for (int i = closed ? 0 : 1; i < n; i++)
            {
                Vector2 b = line[i];
                float abx = b.x - a.x, aby = b.y - a.y, sq = abx * abx + aby * aby;
                float t = ((p.x - a.x) * abx + (p.y - a.y) * aby) / (sq > 1e-9f ? sq : 1e-9f);
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                float dx = p.x - (a.x + abx * t), dy = p.y - (a.y + aby * t), d = dx * dx + dy * dy;
                if (d < best) best = d;
                a = b;
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>The box round it, for leaving out what is far off.</summary>
        public static Rect Bounds(List<Vector2> p)
        {
            Vector2 min = p[0], max = min;
            foreach (var q in p)
            {
                min = Vector2.Min(min, q);
                max = Vector2.Max(max, q);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Surely farther than this from everything in the box.</summary>
        public static bool Beyond(in Rect box, Vector2 p, float distance)
        {
            distance += 0.01f;
            return p.x < box.xMin - distance || p.x > box.xMax + distance || p.y < box.yMin - distance || p.y > box.yMax + distance;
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
        public static List<int> Triangulate(IReadOnlyList<Vector2> poly)
        {
            int n = poly.Count;
            var result = new List<int>(Mathf.Max(0, n - 2) * 3);
            var p = new Vector2[n];
            var left = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                p[i] = poly[i];
                left.Add(i);
            }
            // every corner's ear is measured once; after a cut only the two beside it change, and those the cut corner was in the way of
            var shapes = new float[n];
            var inWay = new int[n];
            for (int i = 0; i < n; i++) inWay[i] = Unknown;
            while (left.Count > 3)
            {
                int m = left.Count, ear = -1;
                float best = -1f;
                for (int i = 0; i < m; i++)
                {
                    int at = left[i];
                    if (inWay[at] == Unknown) Ear(p, left, i, shapes, inWay);
                    // the roundest ear first: fewer slivers
                    if (inWay[at] != Clear || shapes[at] <= best) continue;
                    best = shapes[at];
                    ear = i;
                }
                int cut = ear;
                if (ear < 0)
                {
                    // only straight runs left: drop a flat corner
                    for (int i = 0; i < m && cut < 0; i++)
                    {
                        Vector2 a = p[left[(i + m - 1) % m]], b = p[left[i]], c = p[left[(i + 1) % m]];
                        if (Mathf.Abs(Cross(b - a, c - b)) <= 1e-6f) cut = i;
                    }
                    if (cut < 0) break;
                }
                int before = left[(cut + m - 1) % m], gone = left[cut], after = left[(cut + 1) % m];
                if (ear >= 0)
                {
                    result.Add(before);
                    result.Add(gone);
                    result.Add(after);
                }
                left.RemoveAt(cut);
                inWay[before] = inWay[after] = Unknown;
                foreach (int i in left)
                    if (inWay[i] == gone) inWay[i] = Unknown;
            }
            if (left.Count == 3) result.AddRange(left);
            return result;
        }

        const int Clear = -1, NoEar = -2, Unknown = -3;

        // inWay: the corner that lies in this one's triangle, or one of the three above
        static void Ear(Vector2[] p, List<int> left, int i, float[] shapes, int[] inWay)
        {
            int m = left.Count, at = left[i];
            Vector2 a = p[left[i == 0 ? m - 1 : i - 1]], b = p[at], c = p[left[i == m - 1 ? 0 : i + 1]];
            float area = Cross(b - a, c - b);
            inWay[at] = NoEar;
            if (area <= 1e-7f) return;
            for (int k = 2, j = i + 2; k < m - 1; k++, j++)
            {
                if (j >= m) j -= m;
                Vector2 q = p[left[j]];
                if (Cross(b - a, q - a) < 0f || Cross(c - b, q - b) < 0f || Cross(a - c, q - c) < 0f || q == a || q == b || q == c) continue;
                inWay[at] = left[j];
                return;
            }
            inWay[at] = Clear;
            shapes[at] = area / Mathf.Max(1e-6f, (b - a).sqrMagnitude + (c - b).sqrMagnitude + (a - c).sqrMagnitude);
        }

        /// <summary>Where a line from inside a polygon leaves it.</summary>
        public static Vector2 Leaves(List<Vector2> p, Vector2 from, Vector2 dir)
        {
            float far = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], e = p[(i + 1) % p.Count] - a;
                float den = Cross(dir, e);
                if (Mathf.Abs(den) < 1e-6f) continue;
                float t = Cross(a - from, e) / den, s = Cross(a - from, dir) / den;
                if (s >= 0f && s <= 1f && t > far) far = t;
            }
            return from + dir * far;
        }

        /// <summary>The part of the polygon on the left of a line.</summary>
        public static List<Vector2> LeftOf(IReadOnlyList<Vector2> p, Vector2 at, Vector2 dir)
        {
            var part = new List<Vector2>(p.Count + 4);
            Vector2 inward = Left(dir);
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                float da = Vector2.Dot(a - at, inward), db = Vector2.Dot(b - at, inward);
                if (da >= 0f) part.Add(a);
                if (da >= 0f != db >= 0f) part.Add(a + (b - a) * (da / (da - db)));
            }
            Tidy(part);
            return part;
        }

        /// <summary>The part of the polygon inside a square.</summary>
        public static List<Vector2> ClipToRect(IReadOnlyList<Vector2> p, Rect r)
        {
            List<Vector2> current = new(p), next = new(p.Count + 4);
            for (int side = 0; side < 4 && current.Count > 0; side++)
            {
                float edge = side switch { 0 => r.xMin, 1 => r.xMax, 2 => r.yMin, _ => r.yMax };
                next.Clear();
                Vector2 a = current[0];
                float first = Depth(a, side, edge), da = first;
                for (int i = 0, n = current.Count; i < n; i++)
                {
                    bool last = i == n - 1;
                    Vector2 b = current[last ? 0 : i + 1];
                    float db = last ? first : Depth(b, side, edge);
                    if (da >= 0f) next.Add(a);
                    if (da >= 0f != db >= 0f) next.Add(a + (b - a) * (da / (da - db)));
                    (a, da) = (b, db);
                }
                (current, next) = (next, current);
            }
            Tidy(current);
            return current;
        }

        static void Tidy(List<Vector2> current)
        {
            for (int i = current.Count - 1; i >= 0 && current.Count > 0; i--)
                if (Vector2.Distance(current[i], current[(i + 1) % current.Count]) < 1e-3f) current.RemoveAt(i);
            // where a hollow outline leaves the square and comes back, it runs up the side and down again: an ear cut there would lie outside the outline
            for (int i = 0, clean = 0; current.Count > 3 && clean < current.Count; i = (i + 1) % current.Count)
            {
                int n = current.Count;
                Vector2 to = current[i] - current[(i + n - 1) % n], on = current[(i + 1) % n] - current[i];
                if (Mathf.Abs(Cross(to, on)) > 1e-5f * to.magnitude * on.magnitude + 1e-9f || Vector2.Dot(to, on) > 0f)
                {
                    clean++;
                    continue;
                }
                current.RemoveAt(i);
                clean = 0;
                i = (i + current.Count - 2) % current.Count;
            }
        }

        /// <summary>Turns the side two triangles share wherever that leaves rounder ones: no thin slivers, which stand up steeply where the ground bends.</summary>
        public static void Round(IReadOnlyList<Vector2> p, List<int> t)
        {
            bool turned = true;
            for (int pass = 0; turned && pass < 12; pass++)
            {
                turned = false;
                for (int i = 0; i < t.Count; i += 3)
                    for (int j = i + 3; j < t.Count; j += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            int a = t[i + e], b = t[i + (e + 1) % 3], c = t[i + (e + 2) % 3], f = -1;
                            for (int k = 0; k < 3; k++)
                                if (t[j + k] == b && t[j + (k + 1) % 3] == a) f = t[j + (k + 2) % 3];
                            if (f < 0) continue;
                            // both new ones have to lie the right way round, and the two corners facing the side be wider than a half turn together
                            if (Cross(p[f] - p[c], p[b] - p[c]) <= 1e-5f || Cross(p[a] - p[c], p[f] - p[c]) <= 1e-5f) continue;
                            if (Vector2.Angle(p[a] - p[c], p[b] - p[c]) + Vector2.Angle(p[a] - p[f], p[b] - p[f]) < 180.1f) continue;
                            (t[i], t[i + 1], t[i + 2]) = (c, f, b);
                            (t[j], t[j + 1], t[j + 2]) = (c, a, f);
                            turned = true;
                            break;
                        }
            }
        }

        static float Depth(Vector2 q, int side, float edge) => side switch { 0 => q.x - edge, 1 => edge - q.x, 2 => q.y - edge, _ => edge - q.y };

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
