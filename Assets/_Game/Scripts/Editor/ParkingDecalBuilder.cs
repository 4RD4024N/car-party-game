using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>Rebuilds floor paint from the original imported mesh, preserving its lettering and layout.</summary>
    public static class ParkingDecalBuilder
    {
        const string Art = "Assets/_Game/Art/Parking";
        const string Output = Art + "/Decals";
        const float Tile = 12f;
        const int Resolution = 1024;
        struct Triangle { public Vector2 a, b, c; public Color32 color; }

        [MenuItem("Car Party/Maps/Parking/Rebuild Floor Decals")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before rebuilding decals.");
            var root = GameObject.Find("MallParking_144");
            if (!root) throw new InvalidOperationException("Open Map_Parking first.");
            Build(root);
            EditorSceneManager.SaveScene(root.scene);
        }

        public static void Build(GameObject root)
        {
            var floor = root.transform.Find("Collision_Floor___satin_concrete").GetComponent<MeshRenderer>();
            var shader = Shader.Find("Shader Graphs/Decal");
            var floorShader = Shader.Find("CarParty/Parking Floor Decal Lit");
            if (!shader || !floorShader) throw new InvalidOperationException("Missing source mesh or decal shaders.");
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            var tiles = new Dictionary<Vector2Int, List<Triangle>>();
            int removed = 0;
            var retainedMeshes = new List<(MeshFilter filter, Mesh source, int[] indices)>();
            foreach (string sourceName in new[] { "Visual_Paint___ivory", "Visual_Safety___amber" })
            {
            var paint = root.transform.Find(sourceName).GetComponent<MeshFilter>();
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "/Meshes/" + sourceName + ".asset");
            if (!source) throw new InvalidOperationException("Missing original mesh: " + sourceName);
            Color32 ink = sourceName.Contains("amber") ? new Color32(250, 196, 66, 255) : new Color32(230, 226, 209, 255);
            var vertices = source.vertices;
            var indices = source.triangles;
            var remaining = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                // Only paint on the main level. Preserve wall text, overhead signs and exterior markings.
                if (!OnFloor(a) || !OnFloor(b) || !OnFloor(c))
                { remaining.Add(indices[i]); remaining.Add(indices[i + 1]); remaining.Add(indices[i + 2]); continue; }
                removed++;
                var t = new Triangle { a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z), c = new Vector2(c.x, c.z), color = ink };
                if (Mathf.Abs(Cross(t.b - t.a, t.c - t.a)) < 0.000001f) continue;
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x) / Tile), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Tile);
                int z0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z, c.z) / Tile), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Tile);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (!tiles.TryGetValue(key, out var list)) tiles.Add(key, list = new List<Triangle>());
                    list.Add(t);
                }
            }
            retainedMeshes.Add((paint, source, remaining.ToArray()));
            }
            if (removed == 0 || tiles.Count == 0) throw new InvalidOperationException("No floor paint found in original source.");
            ConfigureRenderer("Assets/Settings/PC_Renderer.asset");
            ConfigureRenderer("Assets/Settings/Mobile_Renderer.asset");
            var old = root.transform.Find("ParkingFloorDecals");
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var parent = new GameObject("ParkingFloorDecals");
            Undo.RegisterCreatedObjectUndo(parent, "Rebuild parking floor decals");
            parent.transform.SetParent(root.transform, false);
            foreach (var entry in tiles.OrderBy(p => p.Key.x).ThenBy(p => p.Key.y))
            {
                string stem = "Paint_" + entry.Key.x + "_" + entry.Key.y;
                string texturePath = Output + "/" + stem + ".png";
                var pixels = new Color32[Resolution * Resolution];
                // Transparent pixels retain the paint RGB to prevent dark filtered borders.
                for (int p = 0; p < pixels.Length; p++) pixels[p] = new Color32(230, 226, 209, 0);
                foreach (var tri in entry.Value) Rasterize(tri, entry.Key, pixels);
                var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
                texture.SetPixels32(pixels); texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true; importer.anisoLevel = 8; importer.maxTextureSize = Resolution;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
                string materialPath = Output + "/" + stem + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
                material.shader = shader; material.enableInstancing = true;
                material.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
                material.SetFloat("Normal_Blend", 0); EditorUtility.SetDirty(material);
                var go = new GameObject(stem);
                go.transform.SetParent(parent.transform, false);
                go.transform.localPosition = new Vector3((entry.Key.x + .5f) * Tile, 0, (entry.Key.y + .5f) * Tile);
                go.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var projector = go.AddComponent<DecalProjector>();
                projector.material = material; projector.pivot = Vector3.zero;
                // A shallow volume crosses the floor, without reaching vehicle bodies or signs.
                projector.size = new Vector3(Tile, Tile, .04f);
                projector.drawDistance = 180; projector.fadeScale = .9f;
            }
            foreach (var retainedInfo in retainedMeshes)
            {
                string meshPath = Output + "/" + retainedInfo.source.name + "_WithoutFloor.asset";
                var retained = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (!retained) { retained = UnityEngine.Object.Instantiate(retainedInfo.source); AssetDatabase.CreateAsset(retained, meshPath); }
                else EditorUtility.CopySerialized(retainedInfo.source, retained);
                retained.name = retainedInfo.source.name + "_WithoutFloor";
                retained.triangles = retainedInfo.indices; retained.RecalculateBounds();
                EditorUtility.SetDirty(retained); Undo.RecordObject(retainedInfo.filter, "Replace raised floor paint");
                retainedInfo.filter.sharedMesh = retained;
            }
            // Keep the concrete's existing triplanar texture, lighting and surface relief.
            Undo.RecordObject(floor.sharedMaterial, "Enable floor decals"); floor.sharedMaterial.shader = floorShader;
            EditorUtility.SetDirty(floor.sharedMaterial);
            EditorSceneManager.MarkSceneDirty(root.scene); AssetDatabase.SaveAssets();
            Selection.activeGameObject = parent;
            Debug.Log($"[ParkingDecals] Built {tiles.Count} projectors from {removed} floor-paint triangles. Other paint retained: {retainedMeshes.Sum(m => m.indices.Length / 3)} triangles.");
        }

        static bool OnFloor(Vector3 v) => v.y >= .001f && v.y <= .08f && v.x >= -22.51f && v.x <= 67.51f && v.z >= -69.01f && v.z <= 23.01f;
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static void Rasterize(Triangle t, Vector2Int tile, Color32[] pixels)
        {
            Vector2 origin = new Vector2(tile.x * Tile, tile.y * Tile);
            float scale = Resolution / Tile;
            Vector2 a = (t.a - origin) * scale, b = (t.b - origin) * scale, c = (t.c - origin) * scale;
            float area = Cross(b - a, c - a);
            if (Mathf.Abs(area) < .00001f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)));
            int x1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)));
            int y1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
            float sign = Mathf.Sign(area);
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                int coverage = 0;
                for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++)
                {
                    var p = new Vector2(x + .25f + sx * .5f, y + .25f + sy * .5f);
                    if (Cross(b - a, p - a) * sign >= 0 && Cross(c - b, p - b) * sign >= 0 && Cross(a - c, p - c) * sign >= 0) coverage++;
                }
                int index = y * Resolution + x;
                byte alpha = (byte)(coverage * 255 / 4);
                if (alpha > pixels[index].a)
                {
                    pixels[index] = t.color;
                    pixels[index].a = alpha;
                }
            }
        }

        static void ConfigureRenderer(string path)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (!renderer) throw new InvalidOperationException("Missing renderer: " + path);
            var feature = renderer.rendererFeatures.OfType<DecalRendererFeature>().FirstOrDefault();
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<DecalRendererFeature>(); feature.name = "Parking Decals";
                AssetDatabase.AddObjectToAsset(feature, renderer); renderer.rendererFeatures.Add(feature);
            }
            var so = new SerializedObject(feature);
            so.FindProperty("m_Settings.technique").enumValueIndex = 1; // DBuffer, including forward-only custom floors.
            so.FindProperty("m_Settings.dBufferSettings.surfaceData").enumValueIndex = 0; // Albedo only; retain concrete normal/roughness.
            so.FindProperty("m_Settings.maxDrawDistance").floatValue = 180;
            so.ApplyModifiedPropertiesWithoutUndo(); feature.SetActive(true); feature.Create();
            EditorUtility.SetDirty(feature); EditorUtility.SetDirty(renderer); renderer.SetDirty();
        }
    }
}
