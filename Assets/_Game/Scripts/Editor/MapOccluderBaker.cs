using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Finds the solid heart of every big arena and city model for <see cref="MapCulling"/>: a box all of whose inside is walled in on
    /// all four sides and roofed over, so no line of sight goes through it. Runs by itself before a build when a model changed.</summary>
    public static class MapOccluderBaker
    {
        const string AssetPath = "Assets/_Game/Resources/" + MapOccluders.ResourceName + ".asset";
        static readonly string[] Folders = { "Assets/_Game/Art/Resources/Party", "Assets/_Game/CityGen" };
        const int Version = 2, Cells = 16;
        // m: smaller ones hide too little to be worth asking
        const float LeastHeight = 3.5f, LeastWidth = 4.5f;

        [MenuItem("Car Party/Perf/Bake Map Occluders")]
        public static void Bake() => Bake(true);

        public static void BakeIfOutOfDate() => Bake(false);

        static void Bake(bool force)
        {
            var folders = Folders.Where(AssetDatabase.IsValidFolder).ToArray();
            var paths = AssetDatabase.FindAssets("t:Mesh", folders).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            string stamp = $"v{Version}|" + Hash128.Compute(string.Join(";", paths.Select(p => p + AssetDatabase.GetAssetDependencyHash(p))));
            var table = AssetDatabase.LoadAssetAtPath<MapOccluders>(AssetPath);
            if (!force && table && table.stamp == stamp) return;
            var found = new SortedDictionary<string, Bounds>(System.StringComparer.Ordinal);
            var clash = new HashSet<string>();
            foreach (string path in paths)
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                {
                    // models of the kit may lie on their side or be made in centimetres: judged as they stand in the file
                    var size = mesh.bounds.size;
                    var sorted = new[] { size.x, size.y, size.z }.OrderByDescending(x => x).ToArray();
                    if (sorted[0] < LeastWidth || sorted[1] < LeastHeight || sorted[2] < 0.5f) continue;
                    string key = MapOccluders.KeyOf(mesh);
                    if (clash.Contains(key)) continue;
                    var heart = Heart(mesh);
                    // two different models under one key: neither
                    if (found.TryGetValue(key, out var other) && (heart == null || (other.center - heart.Value.center).magnitude + (other.size - heart.Value.size).magnitude > 0.05f))
                    {
                        found.Remove(key);
                        clash.Add(key);
                    }
                    else if (heart != null) found[key] = heart.Value;
                }
            if (!table)
            {
                table = ScriptableObject.CreateInstance<MapOccluders>();
                AssetDatabase.CreateAsset(table, AssetPath);
            }
            table.stamp = stamp;
            table.keys = found.Keys.ToArray();
            table.boxes = found.Values.ToArray();
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] Map occluders: {found.Count} models hide what is behind them ({string.Join(", ", found.Select(f => $"{f.Key.Split('|')[0]} {f.Value.size:F1}"))})");
        }

        /// <summary>The biggest box of walled-in cells, in the mesh's own space; null when there is none worth having.</summary>
        static Bounds? Heart(Mesh mesh)
        {
            var tris = new List<Vector3>();
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                using var points = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                data[0].GetVertices(points);
                for (int s = 0; s < data[0].subMeshCount; s++)
                {
                    var part = data[0].GetSubMesh(s);
                    if (part.topology != MeshTopology.Triangles) continue;
                    using var list = new Unity.Collections.NativeArray<int>(part.indexCount, Unity.Collections.Allocator.Temp);
                    data[0].GetIndices(list, s);
                    foreach (int i in list) tris.Add(points[i]);
                }
            }
            if (tris.Count > 300000) return null;
            var box = mesh.bounds;
            Vector3 cell = box.size / Cells;
            // per axis and line of cells: the first and the last surface it meets
            var first = new float[3, Cells, Cells];
            var last = new float[3, Cells, Cells];
            for (int a = 0; a < 3; a++)
                for (int i = 0; i < Cells; i++)
                    for (int j = 0; j < Cells; j++)
                    {
                        first[a, i, j] = float.MaxValue;
                        last[a, i, j] = float.MinValue;
                    }
            for (int t = 0; t < tris.Count; t += 3)
                for (int a = 0; a < 3; a++)
                {
                    int u = (a + 1) % 3, v = (a + 2) % 3;
                    Vector3 p = tris[t], q = tris[t + 1], r = tris[t + 2];
                    float area = (q[u] - p[u]) * (r[v] - p[v]) - (r[u] - p[u]) * (q[v] - p[v]);
                    if (Mathf.Abs(area) < 1e-9f) continue;
                    int From(int axis) => Mathf.Clamp(Mathf.CeilToInt((Mathf.Min(p[axis], Mathf.Min(q[axis], r[axis])) - box.min[axis]) / cell[axis] - 0.5f), 0, Cells);
                    int To(int axis) => Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(p[axis], Mathf.Max(q[axis], r[axis])) - box.min[axis]) / cell[axis] - 0.5f), -1, Cells - 1);
                    for (int i = From(u); i <= To(u); i++)
                        for (int j = From(v); j <= To(v); j++)
                        {
                            float x = box.min[u] + (i + 0.5f) * cell[u], y = box.min[v] + (j + 0.5f) * cell[v];
                            float w1 = ((x - p[u]) * (r[v] - p[v]) - (r[u] - p[u]) * (y - p[v])) / area;
                            float w2 = ((q[u] - p[u]) * (y - p[v]) - (x - p[u]) * (q[v] - p[v])) / area;
                            if (w1 < 0f || w2 < 0f || w1 + w2 > 1f) continue;
                            float at = p[a] + w1 * (q[a] - p[a]) + w2 * (r[a] - p[a]);
                            first[a, i, j] = Mathf.Min(first[a, i, j], at);
                            last[a, i, j] = Mathf.Max(last[a, i, j], at);
                        }
                }
            // walled in along two of the axes at least both ways, and along the third at least one way (a house has no floor)
            var solid = new bool[Cells, Cells, Cells];
            for (int x = 0; x < Cells; x++)
                for (int y = 0; y < Cells; y++)
                    for (int z = 0; z < Cells; z++)
                    {
                        var c = new[] { x, y, z };
                        int both = 0, one = 0;
                        for (int a = 0; a < 3; a++)
                        {
                            int i = c[(a + 1) % 3], j = c[(a + 2) % 3];
                            float low = box.min[a] + c[a] * cell[a], high = low + cell[a];
                            bool before = first[a, i, j] <= low + cell[a] * 0.5f, after = last[a, i, j] >= high - cell[a] * 0.5f;
                            if (before && after) both++;
                            else if (before || after) one++;
                        }
                        solid[x, y, z] = both == 3 || both == 2 && one == 1;
                    }
            // the box that covers most, seen from the side
            float best = 0f;
            Bounds? heart = null;
            for (int y0 = 0; y0 < Cells; y0++)
            {
                if (y0 > Cells / 2) break;
                var open = new bool[Cells, Cells];
                for (int y1 = y0; y1 < Cells; y1++)
                {
                    for (int x = 0; x < Cells; x++)
                        for (int z = 0; z < Cells; z++) open[x, z] |= !solid[x, y1, z];
                    for (int x0 = 0; x0 < Cells; x0++)
                    {
                        var shut = new bool[Cells];
                        for (int x1 = x0; x1 < Cells; x1++)
                        {
                            int run = 0;
                            for (int z = 0; z < Cells; z++)
                            {
                                shut[z] |= open[x1, z];
                                run = shut[z] ? 0 : run + 1;
                                if (run == 0) continue;
                                var size = new Vector3((x1 - x0 + 1) * cell.x, (y1 - y0 + 1) * cell.y, run * cell.z);
                                float cover = size.x * size.y + size.y * size.z + size.x * size.z;
                                if (cover <= best) continue;
                                best = cover;
                                var low = box.min + new Vector3(x0 * cell.x, y0 * cell.y, (z - run + 1) * cell.z);
                                heart = new Bounds(low + size * 0.5f, size);
                            }
                        }
                    }
                }
            }
            if (heart == null) return null;
            // half a cell in at the rims: the cells were asked at their middles
            var h = heart.Value;
            h.size -= cell * 0.6f;
            var s2 = new[] { h.size.x, h.size.y, h.size.z }.OrderByDescending(x => x).ToArray();
            return s2[0] > 3f && s2[1] > 2.5f && s2[2] > 0.05f ? h : null;
        }
    }
}
