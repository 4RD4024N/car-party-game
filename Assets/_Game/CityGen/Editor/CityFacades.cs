using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>The city's houses get the race and drift maps' windows: the palette models' glass is cut out into a second sub-mesh drawn with the shared
    /// <c>CarParty/Building Facade</c> (rooms behind the panes, irregularly lit), the rest of the house stays one palette mesh.</summary>
    public static class CityFacades
    {
        /// <summary>Palette cells of every vertical face of a model, by area (to find the glass).</summary>
        public static string Report(string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Resources/Party/" + model + ".fbx");
            var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
            var (v, n, uv, tri) = Read(mesh);
            var palette = new Texture2D(2, 2);
            palette.LoadImage(System.IO.File.ReadAllBytes("Assets/_Game/Art/City/city_palette.png"));
            var area = new Dictionary<Vector2Int, (float upright, float flat, int tris)>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                var cell = Cell(uv[tri[i]]);
                float a = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).magnitude * 0.5f;
                area.TryGetValue(cell, out var sum);
                if (Mathf.Abs(n[tri[i]].y) < 0.3f) sum.upright += a;
                else sum.flat += a;
                sum.tris++;
                area[cell] = sum;
            }
            var sb = new StringBuilder($"{model}: {v.Length} vertices\n");
            foreach (var kv in area.OrderByDescending(k => k.Value.upright))
            {
                var c = palette.GetPixel((int)((kv.Key.x + 0.5f) * palette.width / 16f), (int)((kv.Key.y + 0.5f) * palette.height / 16f));
                sb.AppendLine($"  {kv.Key.x},{kv.Key.y} #{ColorUtility.ToHtmlStringRGB(c)} upright {kv.Value.upright:0.0} flat {kv.Value.flat:0.0} tris {kv.Value.tris}");
            }
            Object.DestroyImmediate(palette);
            return sb.ToString();
        }

        /// <summary>The palette cell the models' glass is painted in.</summary>
        public static readonly Vector2Int GlassCell = new(5, 3), ShopGlassCell = new(15, 4);
        // a pane bigger than this is a glass core seen through holes in the wall: rooms on a grid instead of one window
        const float LargestPane = 9f;
        // the grid of a core and the storeys panes are counted in (m)
        const float Bay = 2.8f, Storey = 3.2f;

        /// <summary>The house's mesh in two parts: sub-mesh 0 everything but the glass (palette), sub-mesh 1 the glass, laid out for the facade shader:
        /// UV0 metres along the wall and up, UV1 the window (bay and storey; a pane is one window, a core a grid of them), tangent along the wall.</summary>
        public static Mesh Split(Mesh source, string name)
        {
            var (v, n, uv, tri) = Read(source);
            var rest = new List<int>();
            var glass = new List<int>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                bool pane = Cell(uv[tri[i]]) is var cell && (cell == GlassCell || cell == ShopGlassCell) && Mathf.Abs(n[tri[i]].y) < 0.3f;
                (pane ? glass : rest).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
            }
            var vertices = new List<Vector3>(v);
            var normals = new List<Vector3>(n);
            var uv0 = new List<Vector2>(uv);
            var uv1 = Enumerable.Repeat(new Vector2(0f, -1f), v.Length).ToList();
            var tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), v.Length).ToList();
            var glassTris = new List<int>();

            // panes: the glass triangles joined by shared corners on one plane
            int count = glass.Count / 3;
            var parent = Enumerable.Range(0, count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var byCorner = new Dictionary<(int, int, int, int), int>();
            for (int t = 0; t < count; t++)
            {
                Vector3 normal = n[glass[t * 3]];
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = v[glass[t * 3 + k]];
                    var key = (Mathf.RoundToInt(p.x * 100f), Mathf.RoundToInt(p.y * 100f), Mathf.RoundToInt(p.z * 100f), Mathf.RoundToInt(Mathf.Atan2(normal.z, normal.x) * 10f));
                    if (byCorner.TryGetValue(key, out int other)) parent[Find(t)] = Find(other);
                    else byCorner[key] = t;
                }
            }
            foreach (var group in Enumerable.Range(0, count).GroupBy(Find))
            {
                Vector3 normal = n[glass[group.First() * 3]];
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                if (along.sqrMagnitude < 1e-4f) along = Vector3.right;
                along.Normalize();
                float minA = float.MaxValue, maxA = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                foreach (int t in group)
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = v[glass[t * 3 + k]];
                        float a = Vector3.Dot(p, along);
                        minA = Mathf.Min(minA, a); maxA = Mathf.Max(maxA, a);
                        minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    }
                float width = Mathf.Max(0.05f, maxA - minA), height = Mathf.Max(0.05f, maxY - minY);
                bool core = width * height > LargestPane;
                // a pane's number: where it is on the wall, so neighbours and storeys differ
                float bay = Mathf.Floor((minA + maxA) * 0.5f / 1.3f), storey = Mathf.Floor((minY + maxY) * 0.5f / Storey);
                foreach (int t in group)
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = v[glass[t * 3 + k]];
                        float a = Vector3.Dot(p, along);
                        glassTris.Add(vertices.Count);
                        vertices.Add(p);
                        normals.Add(normal);
                        uv0.Add(new Vector2(a, p.y));
                        uv1.Add(core ? new Vector2(a / Bay, p.y / Storey)
                            : new Vector2(bay + Mathf.Clamp((a - minA) / width, 0.001f, 0.999f), storey + Mathf.Clamp((p.y - minY) / height, 0.001f, 0.999f)));
                        tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                    }
            }

            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTangents(tangents);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(rest, 0);
            mesh.SetTriangles(glassTris, 1);
            mesh.RecalculateBounds();
            // kept readable: the houses are static-batched when the map loads
            mesh.UploadMeshData(false);
            return mesh;
        }

        /// <summary>A model's mesh cut into its loose parts (pieces that share no corner), the small ones merged into the nearest big one, at most
        /// <paramref name="most"/>; in the model's own space.</summary>
        public static Mesh[] Pieces(Mesh source, string name, int most)
        {
            var (v, n, uv, tri) = Read(source);
            int count = tri.Length / 3;
            var parent = Enumerable.Range(0, count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            var byCorner = new Dictionary<(int, int, int), int>();
            for (int t = 0; t < count; t++)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = v[tri[t * 3 + k]];
                    var key = (Mathf.RoundToInt(p.x * 200f), Mathf.RoundToInt(p.y * 200f), Mathf.RoundToInt(p.z * 200f));
                    if (byCorner.TryGetValue(key, out int other)) parent[Find(t)] = Find(other);
                    else byCorner[key] = t;
                }
            var islands = Enumerable.Range(0, count).GroupBy(Find).Select(g =>
            {
                var b = new Bounds(v[tri[g.First() * 3]], Vector3.zero);
                foreach (int t in g) for (int k = 0; k < 3; k++) b.Encapsulate(v[tri[t * 3 + k]]);
                return (tris: g.ToList(), bounds: b);
            }).OrderByDescending(i => i.bounds.size.sqrMagnitude).ToList();
            var kept = islands.Take(most).Select(i => (tris: new List<int>(i.tris), bounds: i.bounds)).ToList();
            var boxes = kept.Select(k => k.bounds).ToArray();
            foreach (var small in islands.Skip(most))
            {
                int best = Enumerable.Range(0, kept.Count).OrderBy(k => boxes[k].SqrDistance(small.bounds.center)).First();
                kept[best].tris.AddRange(small.tris);
                boxes[best].Encapsulate(small.bounds);
            }
            return kept.Select((piece, i) =>
            {
                var map = new Dictionary<int, int>();
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                foreach (int t in piece.tris)
                    for (int k = 0; k < 3; k++)
                    {
                        int from = tri[t * 3 + k];
                        if (!map.TryGetValue(from, out int to))
                        {
                            map[from] = to = vertices.Count;
                            vertices.Add(v[from]);
                            normals.Add(n[from]);
                            uvs.Add(uv[from]);
                        }
                        triangles.Add(to);
                    }
                var mesh = new Mesh { name = $"{name}_piece{i}" };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                return mesh;
            }).ToArray();
        }

        public static Vector2Int Cell(Vector2 uv) => new(Mathf.Clamp((int)(uv.x * 16f), 0, 15), Mathf.Clamp((int)(uv.y * 16f), 0, 15));

        public static (Vector3[] v, Vector3[] n, Vector2[] uv, int[] tri) Read(Mesh mesh)
        {
            using var data = Mesh.AcquireReadOnlyMeshData(mesh);
            var d = data[0];
            var v = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
            var n = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
            var uv = new Unity.Collections.NativeArray<Vector2>(d.vertexCount, Unity.Collections.Allocator.Temp);
            d.GetVertices(v);
            d.GetNormals(n);
            d.GetUVs(0, uv);
            var tris = new List<int>();
            for (int s = 0; s < d.subMeshCount; s++)
            {
                var t = new Unity.Collections.NativeArray<int>(d.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
                d.GetIndices(t, s);
                tris.AddRange(t);
                t.Dispose();
            }
            var result = (v.ToArray(), n.ToArray(), uv.ToArray(), tris.ToArray());
            v.Dispose();
            n.Dispose();
            uv.Dispose();
            return result;
        }
    }
}
