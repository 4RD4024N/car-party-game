using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>
    /// One piece of ground of many kinds: a grid over the field cut along each region's edge, so a path, a bunker or a stream bed ends in a clean curve. What is
    /// drawn and what the wheels feel are the same triangles: a submesh to a kind, a tagged collider to a drive surface.
    /// </summary>
    public sealed class FlagGround
    {
        public sealed class Kind
        {
            public Material material;
            public string surface;
            /// <summary>Not drawn / not solid: a hole under a bridge.</summary>
            public bool unseen, hollow;
        }

        readonly Func<float, float, float> height;
        readonly List<Kind> kinds = new();
        readonly List<Vector2> points = new();
        readonly Dictionary<long, int> index = new();
        List<(int a, int b, int c, int kind)> faces = new();

        public FlagGround(Func<float, float, float> height, Rect area, float step, Kind first)
        {
            this.height = height;
            kinds.Add(first);
            int n = Mathf.RoundToInt(area.width / step), m = Mathf.RoundToInt(area.height / step);
            int At(int i, int j) => Point(new Vector2(Mathf.Lerp(area.xMin, area.xMax, i / (float)n), Mathf.Lerp(area.yMin, area.yMax, j / (float)m)));
            for (int j = 0; j < m; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = At(i, j), b = At(i + 1, j), c = At(i, j + 1), d = At(i + 1, j + 1);
                    // the diagonal turns from cell to cell, so slopes show no grain
                    if ((i + j) % 2 == 0) { faces.Add((a, c, d, 0)); faces.Add((a, d, b, 0)); }
                    else { faces.Add((a, c, b, 0)); faces.Add((b, c, d, 0)); }
                }
        }

        int Point(Vector2 p)
        {
            long key = ((long)Mathf.RoundToInt(p.x * 500f) << 32) ^ (uint)Mathf.RoundToInt(p.y * 500f);
            if (index.TryGetValue(key, out int i)) return i;
            index[key] = points.Count;
            points.Add(p);
            return points.Count - 1;
        }

        /// <summary>What lies within <paramref name="edge"/> (its signed distance, under 0 inside) becomes this kind; null takes it away. Only where <paramref name="over"/> lies, if named.</summary>
        public void Lay(Kind kind, Func<float, float, float> edge, params Kind[] over)
        {
            int id = kind == null ? -1 : kinds.IndexOf(kind);
            if (kind != null && id < 0) { id = kinds.Count; kinds.Add(kind); }
            var may = over.Select(o => kinds.IndexOf(o)).ToHashSet();
            var side = new Dictionary<int, float>();
            float Side(int i)
            {
                if (side.TryGetValue(i, out float s)) return s;
                s = edge(points[i].x, points[i].y);
                // a corner on the edge itself is taken as inside, or slivers grow there
                return side[i] = Mathf.Abs(s) < 0.02f ? -0.0001f : s;
            }
            var cuts = new Dictionary<(int, int), int>();
            int Cut(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (cuts.TryGetValue(key, out int at)) return at;
                // inside to outside, halved until it is there
                Vector2 p = points[Side(a) < 0f ? a : b], q = points[Side(a) < 0f ? b : a];
                for (int k = 0; k < 12; k++)
                {
                    var half = (p + q) * 0.5f;
                    if (edge(half.x, half.y) < 0f) p = half; else q = half;
                }
                at = Point((p + q) * 0.5f);
                side[at] = -0.0001f;
                return cuts[key] = at;
            }
            var next = new List<(int, int, int, int)>(faces.Count + 1000);
            void Add(int a, int b, int c, int k, bool inside)
            {
                if (a == b || b == c || c == a) return;
                if (inside && (may.Count == 0 || may.Contains(k))) k = id;
                if (k >= 0) next.Add((a, b, c, k));
            }
            foreach (var (a, b, c, k) in faces)
            {
                bool x = Side(a) < 0f, y = Side(b) < 0f, z = Side(c) < 0f;
                if (x == y && y == z) { Add(a, b, c, k, x); continue; }
                // the corner that is alone on its side first
                var (p, q, r, alone) = x != y && x != z ? (a, b, c, x) : y != x && y != z ? (b, c, a, y) : (c, a, b, z);
                int u = Cut(p, q), v = Cut(p, r);
                Add(p, u, v, k, alone);
                Add(u, q, r, k, !alone);
                Add(u, r, v, k, !alone);
            }
            faces = next;
        }

        /// <summary>The ground into the scene, its solid part under it. Returns the drawn triangles.</summary>
        public int Show(Transform root, string name, string assets, bool solid = true)
        {
            const float e = 0.35f;
            var at = points.Select(p => new Vector3(p.x, height(p.x, p.y), p.y)).ToArray();
            var normals = points.Select(p => new Vector3(height(p.x - e, p.y) - height(p.x + e, p.y), 2f * e, height(p.x, p.y - e) - height(p.x, p.y + e)).normalized).ToArray();
            int[] Turned((int a, int b, int c, int kind) f) => Vector3.Cross(at[f.b] - at[f.a], at[f.c] - at[f.a]).y >= 0f ? new[] { f.a, f.b, f.c } : new[] { f.a, f.c, f.b };

            Mesh Of(string called, IEnumerable<int[]> parts)
            {
                var mesh = new Mesh { name = called, indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var used = new Dictionary<int, int>();
                var list = parts.Select(part => part.Select(i => used.TryGetValue(i, out int k) ? k : used[i] = used.Count).ToArray()).ToArray();
                var order = used.OrderBy(u => u.Value).Select(u => u.Key).ToArray();
                (mesh.vertices, mesh.normals, mesh.uv) = (order.Select(i => at[i]).ToArray(), order.Select(i => normals[i]).ToArray(), order.Select(i => points[i]).ToArray());
                mesh.subMeshCount = list.Length;
                for (int i = 0; i < list.Length; i++) mesh.SetTriangles(list[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }

            var seen = faces.Where(f => !kinds[f.kind].unseen).GroupBy(f => kinds[f.kind].material).ToArray();
            CarParty.ParkGen.EditorTools.ParkKit.Show(root, name, Keep(Of(name.Replace(" ", ""), seen.Select(g => g.SelectMany(Turned).ToArray())), assets), false, seen.Select(g => g.Key).ToArray());
            if (solid)
                foreach (var g in faces.Where(f => !kinds[f.kind].hollow).GroupBy(f => kinds[f.kind].surface))
                {
                    var go = new GameObject($"{name} {g.Key}");
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshCollider>().sharedMesh = Keep(Of(name.Replace(" ", "") + "_" + g.Key, new[] { g.SelectMany(Turned).ToArray() }), assets);
                    FlagKit.Tag(go, g.Key);
                }
            return faces.Count(f => !kinds[f.kind].unseen);
        }

        // ---------- edges ----------

        public static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - a) / (b - a)));

        /// <summary>A line's distance, its points' own.</summary>
        public sealed class Line
        {
            public readonly Vector2[] p;
            public Line(IEnumerable<Vector2> points) => p = points.ToArray();

            public float Off(float x, float z)
            {
                float best = float.MaxValue;
                for (int i = 0; i < p.Length - 1; i++)
                {
                    Vector2 d = p[i + 1] - p[i], v = new(x - p[i].x, z - p[i].y);
                    best = Mathf.Min(best, (v - d * Mathf.Clamp01(Vector2.Dot(v, d) / d.sqrMagnitude)).sqrMagnitude);
                }
                return Mathf.Sqrt(best);
            }
        }

        /// <summary>A smooth line through points, <paramref name="sub"/> steps between two of them.</summary>
        public static Vector2[] Spline(int sub, params Vector2[] q)
        {
            var line = new List<Vector2>();
            for (int i = 0; i < q.Length - 1; i++)
                for (int k = 0; k < sub; k++)
                {
                    Vector2 a = i > 0 ? q[i - 1] : 2f * q[0] - q[1], b = q[i], c = q[i + 1], d = i + 2 < q.Length ? q[i + 2] : 2f * q[^1] - q[^2];
                    float t = k / (float)sub;
                    line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            line.Add(q[^1]);
            return line.ToArray();
        }
    }
}
