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
            if (baked.vertexCount < 65000) baked.indexFormat = IndexFormat.UInt16;

            Directory.CreateDirectory($"{folder}/Meshes");
            string meshPath = $"{folder}/Meshes/{prefabName}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (old)
            {
                // the same asset kept (prefabs and scenes point at it), its contents replaced
                EditorUtility.CopySerialized(baked, old);
                Object.DestroyImmediate(baked);
                baked = old;
                EditorUtility.SetDirty(old);
            }
            else AssetDatabase.CreateAsset(baked, meshPath);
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
    }
}
