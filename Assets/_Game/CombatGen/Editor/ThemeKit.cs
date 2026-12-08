using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>
    /// Kit pieces out of the old combat maps' models: objects of a model (by name) baked into one mesh with its foot at the
    /// origin, saved as a mesh asset and a prefab whose root holds the mesh (so the terrain can draw it as a tree too).
    /// The first name's first object leads; for each other name the object nearest it is taken (a flag and its pole, a
    /// terrace and its water, a dinosaur's legs).
    /// </summary>
    public static class ThemeKit
    {
        /// <summary>
        /// The models are imported without materials: the old map scenes give theirs (the city palette, glow, glass) to
        /// each object, so the materials are read from <paramref name="scenePath"/> by object name.
        /// </summary>
        public static GameObject Extract(string modelPath, string scenePath, string[] names, string folder, string prefabName,
            bool keepOne = true)
        {
            string prefabPath = $"{folder}/{prefabName}.prefab";
            var sceneMaterials = Materials(scenePath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!model)
            {
                Debug.LogWarning($"[CombatGen] Kit: no model at {modelPath}.");
                return null;
            }
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            var chosen = new List<MeshFilter>();
            Vector3 lead = Vector3.zero;
            foreach (var name in names)
            {
                var pattern = new Regex("^" + Regex.Escape(name) + @"([._]\d+)?$");
                MeshFilter best = null;
                float bestDistance = float.MaxValue;
                foreach (var filter in filters)
                {
                    if (!filter.sharedMesh || !pattern.IsMatch(filter.name)) continue;
                    if (chosen.Count == 0)
                    {
                        best = filter;
                        break;
                    }
                    float d = (Centre(filter) - lead).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = filter;
                }
                if (!best)
                {
                    Debug.LogWarning($"[CombatGen] Kit: no {name} in {modelPath}.");
                    continue;
                }
                if (chosen.Count == 0) lead = Centre(best);
                chosen.Add(best);
            }
            if (chosen.Count == 0) return null;

            var combine = new List<CombineInstance>();
            var materials = new List<Material>();
            foreach (var filter in chosen)
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var mesh = filter.sharedMesh;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    combine.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                    var own = sceneMaterials.TryGetValue(filter.name, out var found) ? found : renderer ? renderer.sharedMaterials : null;
                    var material = own != null && own.Length > 0 ? own[Mathf.Min(sub, own.Length - 1)] : null;
                    materials.Add(Bare(material) ? AssetDatabase.LoadAssetAtPath<Material>(PalettePath) : material);
                }
            }
            var baked = new Mesh { name = prefabName, indexFormat = IndexFormat.UInt32 };
            baked.CombineMeshes(combine.ToArray(), false, true);
            // some objects hold every copy on the old map in one mesh (a row of trees, a skyline): keep one
            if (keepOne) baked = KeepOne(baked);
            // the foot at the origin: centred across, standing on y = 0
            var bounds = baked.bounds;
            var shift = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            var vertices = baked.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] += shift;
            baked.vertices = vertices;
            baked.RecalculateBounds();

            Directory.CreateDirectory($"{folder}/Meshes");
            string meshPath = $"{folder}/Meshes/{prefabName}.asset";
            // the same asset kept if there is one (prefabs and scenes point at it), its contents replaced
            var target = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool created = !target;
            if (created) target = new Mesh();
            Fill(target, baked, prefabName);
            Object.DestroyImmediate(baked);
            baked = target;
            if (created) AssetDatabase.CreateAsset(baked, meshPath);
            else EditorUtility.SetDirty(baked);
            var go = new GameObject(prefabName);
            go.AddComponent<MeshFilter>().sharedMesh = baked;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>
        /// The mesh's pieces (triangles joined through shared corners, welded by position), grouped where their boxes touch
        /// (a trunk and its crown, a body and its legs); the biggest group is kept, the rest dropped.
        /// </summary>
        public static Mesh KeepOne(Mesh mesh)
        {
            var vertices = mesh.vertices;
            int n = vertices.Length;
            // weld by position (1 mm), so flat-shaded faces still join
            var weld = new int[n];
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 1000f);
                if (!at.TryGetValue(key, out int first)) at[key] = first = i;
                weld[i] = first;
            }
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            void Join(int a, int b)
            {
                a = Find(a);
                b = Find(b);
                if (a != b) parent[a] = b;
            }
            var triangles = new int[mesh.subMeshCount][];
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                triangles[sub] = mesh.GetTriangles(sub);
                var t = triangles[sub];
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Join(weld[t[i]], weld[t[i + 1]]);
                    Join(weld[t[i]], weld[t[i + 2]]);
                }
            }
            // each piece's box
            var boxes = new Dictionary<int, Bounds>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(weld[i]);
                if (boxes.TryGetValue(r, out var b)) b.Encapsulate(vertices[i]);
                else b = new Bounds(vertices[i], Vector3.zero);
                boxes[r] = b;
            }
            if (boxes.Count <= 1) return mesh;
            // pieces whose boxes touch (with a little room) are one thing
            var keys = new List<int>(boxes.Keys);
            var group = new Dictionary<int, int>();
            foreach (var k in keys) group[k] = k;
            int Top(int x)
            {
                while (group[x] != x) x = group[x] = group[group[x]];
                return x;
            }
            for (int i = 0; i < keys.Count; i++)
            {
                var a = boxes[keys[i]];
                a.Expand(0.6f);
                for (int j = i + 1; j < keys.Count; j++)
                {
                    if (!a.Intersects(boxes[keys[j]])) continue;
                    int x = Top(keys[i]), y = Top(keys[j]);
                    if (x != y) group[x] = y;
                }
            }
            var groupBox = new Dictionary<int, Bounds>();
            foreach (var k in keys)
            {
                int top = Top(k);
                if (groupBox.TryGetValue(top, out var b)) b.Encapsulate(boxes[k]);
                else b = boxes[k];
                groupBox[top] = b;
            }
            if (groupBox.Count <= 1) return mesh;
            int best = -1;
            float bestSize = -1f;
            foreach (var pair in groupBox)
            {
                float size = pair.Value.size.sqrMagnitude;
                if (size <= bestSize) continue;
                bestSize = size;
                best = pair.Key;
            }

            // the kept group, its vertices renumbered
            var remap = new int[n];
            for (int i = 0; i < n; i++) remap[i] = -1;
            var keep = new List<int>();
            for (int i = 0; i < n; i++)
                if (Top(Find(weld[i])) == best)
                {
                    remap[i] = keep.Count;
                    keep.Add(i);
                }
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var colours = mesh.colors;
            var uv = new List<Vector2>();
            mesh.GetUVs(0, uv);
            var result = new Mesh { name = mesh.name, indexFormat = keep.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var v = new Vector3[keep.Count];
            for (int i = 0; i < keep.Count; i++) v[i] = vertices[keep[i]];
            result.vertices = v;
            if (normals.Length == n)
            {
                var a = new Vector3[keep.Count];
                for (int i = 0; i < keep.Count; i++) a[i] = normals[keep[i]];
                result.normals = a;
            }
            if (tangents.Length == n)
            {
                var a = new Vector4[keep.Count];
                for (int i = 0; i < keep.Count; i++) a[i] = tangents[keep[i]];
                result.tangents = a;
            }
            if (colours.Length == n)
            {
                var a = new Color[keep.Count];
                for (int i = 0; i < keep.Count; i++) a[i] = colours[keep[i]];
                result.colors = a;
            }
            if (uv.Count == n)
            {
                var a = new List<Vector2>(keep.Count);
                foreach (int i in keep) a.Add(uv[i]);
                result.SetUVs(0, a);
            }
            result.subMeshCount = mesh.subMeshCount;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var kept = new List<int>();
                var t = triangles[sub];
                for (int i = 0; i + 2 < t.Length; i += 3)
                    if (remap[t[i]] >= 0 && remap[t[i + 1]] >= 0 && remap[t[i + 2]] >= 0)
                    {
                        kept.Add(remap[t[i]]);
                        kept.Add(remap[t[i + 1]]);
                        kept.Add(remap[t[i + 2]]);
                    }
                result.SetTriangles(kept, sub);
            }
            result.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            return result;
        }

        static readonly Dictionary<string, Dictionary<string, Material[]>> sceneCache = new();

        // object name → materials, as the old map scene has them
        static Dictionary<string, Material[]> Materials(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return new Dictionary<string, Material[]>();
            if (sceneCache.TryGetValue(scenePath, out var cached)) return cached;
            var map = new Dictionary<string, Material[]>();
            sceneCache[scenePath] = map;
            if (!File.Exists(scenePath)) return map;
            var open = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
            bool wasOpen = open.IsValid() && open.isLoaded;
            var scene = wasOpen ? open : UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath,
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                map.TryAdd(renderer.name, renderer.sharedMaterials);
            if (!wasOpen) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            return map;
        }

        static Vector3 Centre(MeshFilter filter) => filter.transform.TransformPoint(filter.sharedMesh.bounds.center);

        const string PalettePath = "Assets/_Game/Materials/CityPalette.mat";
        const string SharedFolder = "Assets/_Game/CombatGen/Themes/Shared";

        /// <summary>
        /// The party models are imported without materials (the game gives them the city palette when it spawns them):
        /// a model whose renderers have no material of their own is copied to a prefab that wears the palette, so the
        /// scatter, the terrain's trees and the props show its colours. One with materials is used as it is.
        /// </summary>
        public static GameObject Paletted(GameObject model)
        {
            if (!model || !NeedsPalette(model)) return model;
            string path = $"{SharedFolder}/{model.name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var palette = AssetDatabase.LoadAssetAtPath<Material>(PalettePath);
            Directory.CreateDirectory(SharedFolder);
            var copy = Object.Instantiate(model);
            copy.name = model.name;
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (Bare(materials[i])) materials[i] = palette;
                renderer.sharedMaterials = materials;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(copy, path);
            Object.DestroyImmediate(copy);
            return prefab;
        }

        static bool NeedsPalette(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (Bare(material)) return true;
            return false;
        }

        // no material, or the importer's stand-in (plain grey Lit, no texture)
        static bool Bare(Material material) => !material || (material.name == "Lit" && !material.mainTexture);

        /// <summary>A prefab's height (m), as modelled.</summary>
        public static float Height(GameObject prefab)
        {
            float top = 0f, bottom = 0f;
            bool any = false;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var b = filter.sharedMesh.bounds;
                float scale = filter.transform.lossyScale.y;
                float lo = (b.min.y) * scale + filter.transform.position.y, hi = b.max.y * scale + filter.transform.position.y;
                top = any ? Mathf.Max(top, hi) : hi;
                bottom = any ? Mathf.Min(bottom, lo) : lo;
                any = true;
            }
            return any ? Mathf.Max(0.05f, top - bottom) : 1f;
        }

        const string ThemesFolder = "Assets/_Game/CombatGen/Themes/";
        /// <summary>Column width (m) of a fitted collider: the shape is followed to within about this.</summary>
        const float ColumnSize = 0.5f;
        /// <summary>Each column is drawn in this much (m) on every side, so no box reaches past the model.</summary>
        const float ColumnInset = 0.08f;
        /// <summary>Columns side by side whose tops differ by less than this (m) are merged into one box.</summary>
        const float ColumnMerge = 0.25f;
        /// <summary>The boxes reach this far (m) below the model's foot, so no lip shows under them.</summary>
        const float ColumnSink = 1f;

        /// <summary>
        /// Gives one of the themes' own prefabs (not a shared kit's) colliders in its own shape, if it has none: upright
        /// boxes over a grid of columns, each as tall as the model there, merged along its length where the tops agree.
        /// <para>
        /// One box round a whole log, roots and bends and all, stood well out from its sides: a car met an invisible wall
        /// beside it. Upright sides, as in <see cref="CombatProps"/>, push a car back and never throw it up a slant. Baked
        /// here because the models can't be read at run time in a build (no Read/Write).
        /// </para>
        /// </summary>
        public static void FitColliders(GameObject prefab)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (!path.StartsWith(ThemesFolder) || prefab.GetComponentInChildren<Collider>(true)) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var toRoot = root.transform.worldToLocalMatrix;
                var points = new List<Vector3>();
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                    if (filter.sharedMesh) Sample(filter.sharedMesh, toRoot * filter.transform.localToWorldMatrix, points);
                if (points.Count == 0) return;
                var min = points[0];
                var max = points[0];
                foreach (var p in points)
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                // rows run along the longer side, so a log's columns merge into a few long boxes
                bool alongX = max.x - min.x >= max.z - min.z;
                Vector2 lo = alongX ? new Vector2(min.x, min.z) : new Vector2(min.z, min.x);
                Vector2 hi = alongX ? new Vector2(max.x, max.z) : new Vector2(max.z, max.x);
                int columns = Mathf.Max(1, Mathf.CeilToInt((hi.x - lo.x) / ColumnSize));
                int rows = Mathf.Max(1, Mathf.CeilToInt((hi.y - lo.y) / ColumnSize));
                var top = new float[columns, rows];
                var filled = new bool[columns, rows];
                foreach (var p in points)
                {
                    float a = alongX ? p.x : p.z, b = alongX ? p.z : p.x;
                    int i = Mathf.Clamp((int)((a - lo.x) / ColumnSize), 0, columns - 1);
                    int j = Mathf.Clamp((int)((b - lo.y) / ColumnSize), 0, rows - 1);
                    top[i, j] = filled[i, j] ? Mathf.Max(top[i, j], p.y) : p.y;
                    filled[i, j] = true;
                }
                float bottom = min.y - ColumnSink / Mathf.Max(0.01f, Mathf.Abs(root.transform.lossyScale.y));
                int boxes = 0;
                for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns;)
                {
                    if (!filled[i, j])
                    {
                        i++;
                        continue;
                    }
                    int end = i;
                    float runTop = top[i, j], runLow = top[i, j];
                    while (end + 1 < columns && filled[end + 1, j] && Mathf.Abs(top[end + 1, j] - top[i, j]) < ColumnMerge)
                    {
                        end++;
                        runTop = Mathf.Max(runTop, top[end, j]);
                        runLow = Mathf.Min(runLow, top[end, j]);
                    }
                    float a0 = lo.x + i * ColumnSize + ColumnInset, a1 = lo.x + (end + 1) * ColumnSize - ColumnInset;
                    float b0 = lo.y + j * ColumnSize + ColumnInset, b1 = lo.y + (j + 1) * ColumnSize - ColumnInset;
                    float height = 0.5f * (runTop + runLow);
                    var box = root.AddComponent<BoxCollider>();
                    var centre = new Vector2(0.5f * (a0 + a1), 0.5f * (b0 + b1));
                    box.center = alongX ? new Vector3(centre.x, 0.5f * (height + bottom), centre.y)
                        : new Vector3(centre.y, 0.5f * (height + bottom), centre.x);
                    box.size = alongX ? new Vector3(a1 - a0, height - bottom, b1 - b0) : new Vector3(b1 - b0, height - bottom, a1 - a0);
                    boxes++;
                    i = end + 1;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[ThemeKit] {prefab.name}: {boxes} collider boxes fitted");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // points over the mesh's surface, no further apart than a fifth of a column (a long bare triangle has none inside)
        static void Sample(Mesh mesh, Matrix4x4 matrix, List<Vector3> points)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            float step = ColumnSize * 0.2f;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                var a = matrix.MultiplyPoint3x4(vertices[triangles[t]]);
                var b = matrix.MultiplyPoint3x4(vertices[triangles[t + 1]]);
                var c = matrix.MultiplyPoint3x4(vertices[triangles[t + 2]]);
                float longest = Mathf.Max((b - a).magnitude, (c - b).magnitude, (a - c).magnitude);
                int n = Mathf.Clamp(Mathf.CeilToInt(longest / step), 1, 200);
                for (int u = 0; u <= n; u++)
                for (int v = 0; u + v <= n; v++)
                    points.Add(a + (b - a) * ((float)u / n) + (c - a) * ((float)v / n));
            }
        }

        /// <summary>
        /// Moves a tree model sideways in its prefab so its trunk, where it meets the ground (height 0: terrain trees stand
        /// on their pivots), is on the pivot, where the generator puts its trunk collider. A palm modelled leaning or off
        /// centre stood beside its own collider: an invisible post a car hit next to the visible trunk.
        /// </summary>
        public static GameObject StandOnTrunk(GameObject prefab)
        {
            if (!prefab) return prefab;
            string path = AssetDatabase.GetAssetPath(prefab);
            if (!path.StartsWith(ThemesFolder)) return prefab;
            var filter = prefab.GetComponentInChildren<MeshFilter>();
            if (!filter || !filter.sharedMesh) return prefab;
            var matrix = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var vertices = filter.sharedMesh.vertices;
            var triangles = filter.sharedMesh.triangles;
            // where the mesh's edges cross the ground: the trunk's ring
            var sum = Vector2.zero;
            int count = 0;
            for (int t = 0; t < triangles.Length; t += 3)
            for (int e = 0; e < 3; e++)
            {
                var a = matrix.MultiplyPoint3x4(vertices[triangles[t + e]]);
                var b = matrix.MultiplyPoint3x4(vertices[triangles[t + (e + 1) % 3]]);
                if (a.y * b.y >= 0f) continue;
                var p = Vector3.Lerp(a, b, -a.y / (b.y - a.y));
                sum += new Vector2(p.x, p.z);
                count++;
            }
            if (count == 0) return prefab;
            var offset = sum / count;
            if (offset.magnitude < 0.05f) return prefab;

            // a moved copy of the mesh, not the mesh moved into a child: a terrain tree draws the renderer on its root
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var target = root.GetComponentInChildren<MeshFilter>();
                var moved = Object.Instantiate(target.sharedMesh);
                moved.name = target.sharedMesh.name + "_OnTrunk";
                var shift = target.transform.InverseTransformVector(root.transform.TransformVector(new Vector3(offset.x, 0f, offset.y)));
                var points = moved.vertices;
                for (int i = 0; i < points.Length; i++) points[i] -= shift;
                moved.vertices = points;
                moved.RecalculateBounds();
                string meshPath = $"{Path.GetDirectoryName(path)}/{prefab.name}_OnTrunk.asset".Replace('\\', '/');
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(moved, meshPath);
                target.sharedMesh = moved;
                prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[ThemeKit] {prefab.name}: trunk moved onto the pivot by {offset.magnitude:F2} m");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return prefab;
        }

        /// <summary>
        /// <paramref name="target"/> made a copy of <paramref name="source"/>, channel by channel. Not CopySerialized: a mesh
        /// built in memory hands that its vertices but not its triangles, and the kit's models were saved with none (drawn
        /// as nothing, their colliders left standing in the road).
        /// </summary>
        static void Fill(Mesh target, Mesh source, string name)
        {
            var triangles = new int[source.subMeshCount][];
            for (int sub = 0; sub < triangles.Length; sub++) triangles[sub] = source.GetTriangles(sub);
            target.Clear();
            target.name = name;
            target.indexFormat = source.vertexCount < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32;
            target.vertices = source.vertices;
            target.normals = source.normals;
            target.tangents = source.tangents;
            target.colors32 = source.colors32;
            target.uv = source.uv;
            target.uv2 = source.uv2;
            target.subMeshCount = triangles.Length;
            for (int sub = 0; sub < triangles.Length; sub++) target.SetTriangles(triangles[sub], sub, false);
            target.RecalculateBounds();
        }
    }
}
