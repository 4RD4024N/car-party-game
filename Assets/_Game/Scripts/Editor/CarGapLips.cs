using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The gaps round doors, bonnet and boot are 7 mm wide: a few metres off that is less than a pixel, and they broke up into black dots. On
    /// import both edges of such a gap get a lip of paint that meets the other's in the middle. A lip's texture place says how far across the
    /// gap it is (x: <see cref="Mark"/> at the panel's edge, one more in the middle) and CarParty/Car Paint Damage draws the line on it, soft at
    /// any distance. A lip belongs to its panel: it dents with it and leaves with it.
    /// </summary>
    static class CarGapLips
    {
        // off until the next cars are in (owner, 2026-12-30): turning it on takes a higher RealCarPostprocessor.GetVersion, which imports every
        // car again, and new far models (BuildCarLodsIfOutOfDate)
        public static readonly bool On = false;

        // CarPaintDamage.shader reads the same number
        public const float Mark = 10f;
        const float Narrowest = 0.0012f, Widest = 0.013f;
        // what lies between the edges must be at least this deep, or it is a strip of trim and not a gap
        const float Sunk = 0.0015f;
        const float Cell = 0.02f;

        sealed class Edge
        {
            public int mesh, a, b, cornerA, cornerB;   // welded points, and the mesh's own corners
            public Vector3 from, to, outward, normal;
        }

        sealed class Part
        {
            public Mesh mesh;
            public Matrix4x4 toRoot;
            public Material[] materials;
        }

        public static int Add(GameObject root, AssetImportContext context)
        {
            var parts = PartsOf(root);
            if (!parts.Any(p => p.materials.Any(Paint))) return 0;
            var edges = new List<Edge>();
            for (int i = 0; i < parts.Count; i++) edges.AddRange(EdgesOf(parts[i], i));
            int own = edges.Count;
            var solids = new Dictionary<Vector3Int, List<(Vector3 a, Vector3 b, Vector3 c)>>();
            foreach (var part in parts) Solids(part, solids);

            // a tuning part has its gaps with the car it is made for
            var folder = Path.GetDirectoryName(context.assetPath)?.Replace('\\', '/');
            if (folder != null && folder.EndsWith("/parts"))
            {
                folder = folder.Substring(0, folder.Length - "/parts".Length);
                string carPath = $"{folder}/{Path.GetFileName(folder)}.fbx";
                context.DependsOnArtifact(carPath);
                var car = AssetDatabase.LoadAssetAtPath<GameObject>(carPath);
                if (car)
                    foreach (var part in PartsOf(car)) edges.AddRange(EdgesOf(part, -1));
            }

            var near = new Dictionary<Vector3Int, List<Edge>>();
            foreach (var e in edges)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt((e.to - e.from).magnitude / (Cell * 0.5f)));
                var last = new Vector3Int(int.MinValue, 0, 0);
                for (int s = 0; s <= steps; s++)
                {
                    var cell = CellOf(Vector3.Lerp(e.from, e.to, s / (float)steps));
                    if (cell == last) continue;
                    last = cell;
                    if (!near.TryGetValue(cell, out var list)) near[cell] = list = new List<Edge>();
                    if (list.Count == 0 || list[^1] != e) list.Add(e);
                }
            }

            int made = 0;
            foreach (var group in edges.Take(own).GroupBy(e => e.mesh))
            {
                var list = group.ToList();
                var points = new Dictionary<int, (Vector3 at, Vector3 outward, Vector3 normal)>();
                foreach (var e in list)
                {
                    points[e.a] = points.TryGetValue(e.a, out var a) ? (a.at, a.outward + e.outward, a.normal + e.normal) : (e.from, e.outward, e.normal);
                    points[e.b] = points.TryGetValue(e.b, out var b) ? (b.at, b.outward + e.outward, b.normal + e.normal) : (e.to, e.outward, e.normal);
                }
                var reach = new Dictionary<int, Vector3>();
                foreach (var (id, p) in points)
                    if (Across(p.at, p.outward.normalized, p.normal.normalized, near, solids, out var half)) reach[id] = half;
                made += Sew(parts[group.Key], list, reach);
            }
            return made;
        }

        static bool Paint(Material m) => m && m.name.StartsWith("CarPaint") && !m.GetTexture("_BaseMap");

        static List<Part> PartsOf(GameObject root)
        {
            var list = new List<Part>();
            var seen = new HashSet<Mesh>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool turns = false;
                for (var t = r.transform; t && t != root.transform; t = t.parent) turns |= t.name.StartsWith("wheel") || t.name == "LampRig";
                if (turns || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh || f.sharedMesh.subMeshCount != r.sharedMaterials.Length || !seen.Add(f.sharedMesh)) continue;
                list.Add(new Part { mesh = f.sharedMesh, materials = r.sharedMaterials, toRoot = root.transform.worldToLocalMatrix * r.transform.localToWorldMatrix });
            }
            return list;
        }

        static Vector3Int CellOf(Vector3 p) => Vector3Int.FloorToInt(p / Cell);

        // the open edges of a part's paint, lips left out (a part's car has its own already)
        static List<Edge> EdgesOf(Part part, int index)
        {
            var edges = new List<Edge>();
            var vertices = part.mesh.vertices;
            var normals = part.mesh.normals;
            var uv = part.mesh.uv;
            var ids = new Dictionary<Vector3Int, int>();
            var open = new Dictionary<(int, int), Edge>();
            var shut = new HashSet<(int, int)>();
            int Weld(Vector3 p)
            {
                var key = Vector3Int.RoundToInt(p * 10000f);
                if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
                return id;
            }
            for (int s = 0; s < part.materials.Length; s++)
            {
                if (!Paint(part.materials[s])) continue;
                var tris = part.mesh.GetTriangles(s);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (uv.Length > 0 && uv[tris[t]].x > Mark - 0.5f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int i = tris[t + k], j = tris[t + (k + 1) % 3], o = tris[t + (k + 2) % 3];
                        Vector3 a = part.toRoot.MultiplyPoint3x4(vertices[i]), b = part.toRoot.MultiplyPoint3x4(vertices[j]), c = part.toRoot.MultiplyPoint3x4(vertices[o]);
                        int ia = Weld(a), ib = Weld(b);
                        if (ia == ib) continue;
                        var key = ia < ib ? (ia, ib) : (ib, ia);
                        if (shut.Contains(key)) continue;
                        if (open.Remove(key)) { shut.Add(key); continue; }
                        var along = (b - a).normalized;
                        var away = a - c;
                        open[key] = new Edge
                        {
                            mesh = index, a = ia, b = ib, cornerA = i, cornerB = j, from = a, to = b,
                            outward = (away - along * Vector3.Dot(away, along)).normalized,
                            normal = part.toRoot.MultiplyVector(normals[i] + normals[j]).normalized,
                        };
                    }
                }
            }
            edges.AddRange(open.Values);
            return edges;
        }

        static void Solids(Part part, Dictionary<Vector3Int, List<(Vector3, Vector3, Vector3)>> into)
        {
            var vertices = part.mesh.vertices.Select(v => part.toRoot.MultiplyPoint3x4(v)).ToArray();
            for (int s = 0; s < part.materials.Length; s++)
            {
                if (Paint(part.materials[s])) continue;
                var tris = part.mesh.GetTriangles(s);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 a = vertices[tris[t]], b = vertices[tris[t + 1]], c = vertices[tris[t + 2]];
                    Vector3Int low = CellOf(Vector3.Min(a, Vector3.Min(b, c))), high = CellOf(Vector3.Max(a, Vector3.Max(b, c)));
                    var size = high - low;
                    if ((size.x + 1) * (size.y + 1) * (size.z + 1) > 4000) continue;     // the big flat floors
                    for (int x = low.x; x <= high.x; x++)
                        for (int y = low.y; y <= high.y; y++)
                            for (int z = low.z; z <= high.z; z++)
                            {
                                var cell = new Vector3Int(x, y, z);
                                if (!into.TryGetValue(cell, out var list)) into[cell] = list = new List<(Vector3, Vector3, Vector3)>();
                                list.Add((a, b, c));
                            }
                }
            }
        }

        // half the way to the paint on the other side of the gap
        static bool Across(Vector3 at, Vector3 outward, Vector3 normal, Dictionary<Vector3Int, List<Edge>> near,
            Dictionary<Vector3Int, List<(Vector3 a, Vector3 b, Vector3 c)>> solids, out Vector3 half)
        {
            half = default;
            float best = Widest;
            var home = CellOf(at);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        if (!near.TryGetValue(home + new Vector3Int(x, y, z), out var list)) continue;
                        foreach (var e in list)
                        {
                            if (Vector3.Dot(e.outward, outward) > -0.5f || Vector3.Dot(e.normal, normal) < 0.5f) continue;
                            var line = e.to - e.from;
                            var to = e.from + line * Mathf.Clamp01(Vector3.Dot(at - e.from, line) / line.sqrMagnitude) - at;
                            float far = to.magnitude;
                            if (far < Narrowest || far >= best || Vector3.Dot(to, outward) < far * 0.6f) continue;
                            best = far;
                            half = to * 0.5f;
                        }
                    }
            if (best >= Widest) return false;
            // a little past the middle: the two sides' corners do not stand opposite each other, and a slit would stay open
            half *= 1.12f;
            // a ray down on the middle: trim lying in the way is not to be painted over
            var middle = at + half;
            if (!solids.TryGetValue(CellOf(middle), out var there)) return true;
            foreach (var (a, b, c) in there)
            {
                var face = Vector3.Cross(b - a, c - a);
                float slope = Vector3.Dot(face, normal);
                if (Mathf.Abs(slope) < 1e-12f) continue;
                float height = Vector3.Dot(a - middle, face) / slope;
                if (height < -Sunk || height > 0.02f) continue;
                var hit = middle + normal * height;
                float u = Vector3.Dot(Vector3.Cross(b - a, hit - a), face), v = Vector3.Dot(Vector3.Cross(c - b, hit - b), face), w = Vector3.Dot(Vector3.Cross(a - c, hit - c), face);
                if (u >= 0f && v >= 0f && w >= 0f) return false;
            }
            return true;
        }

        static int Sew(Part part, List<Edge> edges, Dictionary<int, Vector3> reach)
        {
            var mesh = part.mesh;
            var vertices = new List<Vector3>(mesh.vertices);
            var normals = new List<Vector3>(mesh.normals);
            var colours = new List<Color32>(mesh.colors32);
            var uv = new List<Vector2>(mesh.uv);
            if (uv.Count == 0) uv.AddRange(new Vector2[vertices.Count]);
            var more = new List<int>();
            var fromRoot = part.toRoot.inverse;
            var made = new Dictionary<(int point, Vector3 normal, bool middle), int>();
            int Corner(int corner, int point, bool middle)
            {
                var key = (point, normals[corner], middle);
                if (made.TryGetValue(key, out int index)) return index;
                made[key] = index = vertices.Count;
                vertices.Add(middle ? vertices[corner] + fromRoot.MultiplyVector(reach[point]) : vertices[corner]);
                normals.Add(normals[corner]);
                if (colours.Count > 0) colours.Add(colours[corner]);
                uv.Add(new Vector2(Mark + (middle ? 1f : 0f), 0f));
                return index;
            }
            foreach (var e in edges)
            {
                bool a = reach.ContainsKey(e.a), b = reach.ContainsKey(e.b);
                if (!a && !b) continue;
                int edgeA = Corner(e.cornerA, e.a, false), edgeB = Corner(e.cornerB, e.b, false);
                if (a) more.AddRange(new[] { edgeB, edgeA, Corner(e.cornerA, e.a, true) });
                if (b) more.AddRange(new[] { edgeB, a ? Corner(e.cornerA, e.a, true) : edgeA, Corner(e.cornerB, e.b, true) });
            }
            if (more.Count == 0) return 0;
            var bounds = mesh.bounds;
            var triangles = Enumerable.Range(0, mesh.subMeshCount).Select(s => mesh.GetTriangles(s)).ToArray();
            int paint = System.Array.FindIndex(part.materials, Paint);
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            if (colours.Count > 0) mesh.SetColors(colours);
            mesh.SetUVs(0, uv);
            for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(s == paint ? triangles[s].Concat(more).ToArray() : triangles[s], s, false);
            mesh.bounds = bounds;
            return more.Count / 3;
        }
    }
}
