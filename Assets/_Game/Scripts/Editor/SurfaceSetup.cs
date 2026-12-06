using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // Art/Surfaces into the game: map import settings, texture arrays, palette cells, library and materials (also via -executeMethod BuildFromCommandLine)
    public static class SurfaceSetup
    {
        const string Folder = "Assets/_Game/Art/Surfaces";
        const string JsonPath = Folder + "/surfaces.json";
        const string BuiltFolder = Folder + "/_Built";
        const string LibraryFolder = Folder + "/Resources";
        const string LibraryPath = LibraryFolder + "/SurfaceLibrary.asset";
        const string ShaderPath = "Assets/_Game/Shaders/SurfaceTriplanar.shader";
        const string PalettePath = "Assets/_Game/Art/City/city_palette.png";
        const string PaletteMaterialPath = "Assets/_Game/Materials/CityPalette.mat";
        const int Size = 2048, Cells = 16;

        // map sizes: colour at full, relief/detail at half, metallic/smoothness at a quarter to save memory
        static int SizeOf(Kind kind) => kind switch
        {
            Kind.BaseColor => Size,
            Kind.MetallicSmoothness => Size / 4,
            _ => Size / 2,
        };

        static readonly (string material, string surface, bool detail)[] FlatMaterials =
        {
            ("Asphalt", "Asphalt", false), ("Grass", "Grass", false), ("Pitch", "GrassPitch", false),
            ("Platform", "Concrete", true), ("PlatformRing", "PaintedMetal", true), ("Ramp", "PaintedMetal", true),
            ("Wall", "Plaster", true), ("FieldWall", "Concrete", true), ("Crate", "WoodPlanks", true),
            ("Cone", "Plastic", true), ("GatePillar", "PaintedMetal", true), ("TreeLeaves", "Hedge", true),
        };

        enum Kind { BaseColor, Detail, Normal, MetallicSmoothness }

        [Serializable] class Json { public SetJson[] sets; public PaletteJson[] palette; }
        [Serializable] class SetJson { public string key; public float tileMeters; public bool directional; }
        [Serializable] class PaletteJson { public string hex; public string surface; public string use; public string finish; }

        static bool due = true;
        static double nextTry;

        [InitializeOnLoadMethod]
        static void StartWatching()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update -= BuildWhenDue;
            EditorApplication.update += BuildWhenDue;
        }

        class Watch : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (string path in imported.Concat(deleted).Concat(moved))
                {
                    string p = path.Replace('\\', '/');
                    if (!p.StartsWith(Folder + "/") || p.StartsWith(BuiltFolder) || p.StartsWith(LibraryFolder)) continue;
                    if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        due = true;
                }
            }
        }

        static void BuildWhenDue()
        {
            if (!due || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating
                || BuildPipeline.isBuildingPlayer || EditorApplication.timeSinceStartup < nextTry) return;
            nextTry = EditorApplication.timeSinceStartup + 2.0;
            due = false;
            if (!File.Exists(JsonPath)) return;
            // nothing to do when already built and nothing newer (editor start-up)
            var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMaterialPath);
            bool paletteOnShader = !palette || palette.shader == AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (paletteOnShader && File.Exists(LibraryPath) && Directory.GetFiles(Folder, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.Replace('\\', '/').Contains("/_Built/") && !f.Replace('\\', '/').Contains("/Resources/") && !f.EndsWith(".meta"))
                    .All(f => File.GetLastWriteTimeUtc(f) <= File.GetLastWriteTimeUtc(LibraryPath)))
                return;
            Build();
        }

        public static void BuildFromCommandLine()
        {
            Build();
            AssetDatabase.SaveAssets();
        }

        public static void Build()
        {
            if (!File.Exists(JsonPath))
            {
                Debug.LogWarning($"[CarParty] No {JsonPath}: no surfaces to build.");
                return;
            }
            var json = JsonUtility.FromJson<Json>(File.ReadAllText(JsonPath));
            var sets = json.sets.Where(s => !string.IsNullOrEmpty(s.key)).ToList();
            if (sets.Count == 0 || sets.Count > 255) return;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var set in sets)
                    foreach (Kind kind in Enum.GetValues(typeof(Kind)))
                        Configure(MapPath(set.key, kind), kind);
            }
            finally { AssetDatabase.StopAssetEditing(); }

            Directory.CreateDirectory(BuiltFolder);
            Directory.CreateDirectory(LibraryFolder);
            var albedo = BuildArray(sets, Kind.BaseColor, linear: false);
            var detail = BuildArray(sets, Kind.Detail, linear: true);
            var normal = BuildArray(sets, Kind.Normal, linear: true);
            var mask = BuildArray(sets, Kind.MetallicSmoothness, linear: true);
            if (!albedo || !detail || !normal || !mask) return;

            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < sets.Count; i++) index[sets[i].key] = i;
            var byHex = new Dictionary<string, (int index, bool detail, int finish)>(StringComparer.OrdinalIgnoreCase);
            var colors = new List<SurfaceLibrary.ColorSurface>();
            foreach (var entry in json.palette ?? Array.Empty<PaletteJson>())
            {
                if (string.IsNullOrEmpty(entry.hex) || !ColorUtility.TryParseHtmlString(entry.hex, out Color c)) continue;
                int at = !string.IsNullOrEmpty(entry.surface) && index.TryGetValue(entry.surface, out int found) ? found : -1;
                bool asDetail = entry.use == "detail";
                int finish = FinishCode(entry.finish);
                byHex[Hex(c)] = (at, asDetail, finish);
                colors.Add(new SurfaceLibrary.ColorSurface { color = c, index = at, detail = asDetail, finish = (byte)finish });
            }
            var cells = SaveTexture(BuiltFolder + "/SurfaceCells.asset", PaletteCells(byHex));
            var scales = SaveTexture(BuiltFolder + "/SurfaceScales.asset", Scales(sets));

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            var library = AssetDatabase.LoadAssetAtPath<SurfaceLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<SurfaceLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            var so = new SerializedObject(library);
            so.FindProperty("shader").objectReferenceValue = shader;
            so.FindProperty("albedo").objectReferenceValue = albedo;
            so.FindProperty("detail").objectReferenceValue = detail;
            so.FindProperty("normal").objectReferenceValue = normal;
            so.FindProperty("mask").objectReferenceValue = mask;
            so.FindProperty("cellSurfaces").objectReferenceValue = cells;
            so.FindProperty("surfaceScales").objectReferenceValue = scales;
            var names = so.FindProperty("surfaceNames");
            names.arraySize = sets.Count;
            for (int i = 0; i < sets.Count; i++) names.GetArrayElementAtIndex(i).stringValue = sets[i].key;
            var list = so.FindProperty("colors");
            list.arraySize = colors.Count;
            for (int i = 0; i < colors.Count; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("color").colorValue = colors[i].color;
                element.FindPropertyRelative("index").intValue = colors[i].index;
                element.FindPropertyRelative("detail").boolValue = colors[i].detail;
                element.FindPropertyRelative("finish").intValue = colors[i].finish;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);

            if (shader)
            {
                Convert(PaletteMaterialPath, shader, library, surface: -1, asDetail: true);
                foreach (var (material, surface, asDetail) in FlatMaterials)
                    if (index.TryGetValue(surface, out int at))
                        Convert($"Assets/_Game/Materials/{material}.mat", shader, library, at, asDetail);
            }
            else Debug.LogError($"[CarParty] {ShaderPath} is missing: the surfaces are built, but no material uses them.");
            PrototypeBuilder.RebindMapSurfaces();

            AssetDatabase.SaveAssets();
            int mapped = colors.Count(c => c.index >= 0);
            Debug.Log($"[CarParty] Surfaces built: {sets.Count} surfaces, {mapped} of {colors.Count} colours textured.");
        }

        // finish numbering matches SurfaceTriplanar FinishOf
        static readonly string[] Finishes = { "matte", "gloss", "metal", "chrome", "glass", "rubber", "satin" };
        static int FinishCode(string finish) => string.IsNullOrEmpty(finish) ? 0 : Math.Max(0, Array.IndexOf(Finishes, finish.ToLowerInvariant()));

        static string MapPath(string key, Kind kind) => $"{Folder}/{key}/{key}_{kind}.png";

        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // BC1 colour, BC4 detail, BC5 relief, BC3 metallic/smoothness; readable so they can be copied into the arrays
        static void Configure(string path, Kind kind)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                Debug.LogWarning($"[CarParty] Surface map missing: {path}");
                return;
            }
            var format = kind switch
            {
                Kind.BaseColor => TextureImporterFormat.DXT1,
                Kind.Detail => TextureImporterFormat.BC4,
                Kind.Normal => TextureImporterFormat.BC5,
                _ => TextureImporterFormat.DXT5,
            };
            bool changed = false;
            void Set<T>(T current, T wanted, Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }
            Set(importer.textureType, TextureImporterType.Default, v => importer.textureType = v);
            Set(importer.sRGBTexture, kind == Kind.BaseColor, v => importer.sRGBTexture = v);
            Set(importer.alphaSource, kind == Kind.MetallicSmoothness ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None, v => importer.alphaSource = v);
            Set(importer.alphaIsTransparency, false, v => importer.alphaIsTransparency = v);
            Set(importer.mipmapEnabled, true, v => importer.mipmapEnabled = v);
            Set(importer.isReadable, true, v => importer.isReadable = v);
            Set(importer.wrapMode, TextureWrapMode.Repeat, v => importer.wrapMode = v);
            Set(importer.filterMode, FilterMode.Trilinear, v => importer.filterMode = v);
            Set(importer.maxTextureSize, SizeOf(kind), v => importer.maxTextureSize = v);
            Set(importer.npotScale, TextureImporterNPOTScale.ToNearest, v => importer.npotScale = v);
            foreach (string platform in new[] { "Standalone", "DefaultTexturePlatform" })
            {
                var settings = importer.GetPlatformTextureSettings(platform);
                if (platform == "DefaultTexturePlatform")
                {
                    Set(settings.maxTextureSize, SizeOf(kind), v => settings.maxTextureSize = v);
                    Set(settings.textureCompression, TextureImporterCompression.CompressedHQ, v => settings.textureCompression = v);
                }
                else
                {
                    Set(settings.overridden, true, v => settings.overridden = v);
                    Set(settings.maxTextureSize, SizeOf(kind), v => settings.maxTextureSize = v);
                    Set(settings.format, format, v => settings.format = v);
                }
                importer.SetPlatformTextureSettings(settings);
            }
            if (changed) importer.SaveAndReimport();
        }

        static Texture2DArray BuildArray(List<SetJson> sets, Kind kind, bool linear)
        {
            var maps = sets.Select(s => AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath(s.key, kind))).ToList();
            if (maps.Any(m => !m))
            {
                Debug.LogError($"[CarParty] Surface {kind} maps missing: {string.Join(", ", sets.Where((s, i) => !maps[i]).Select(s => s.key))}");
                return null;
            }
            var first = maps[0];
            foreach (var (map, i) in maps.Select((m, i) => (m, i)))
                if (map.width != first.width || map.height != first.height || map.format != first.format || map.mipmapCount != first.mipmapCount)
                {
                    Debug.LogError($"[CarParty] Surface {sets[i].key}_{kind} is {map.width}×{map.height} {map.format}, not {first.width}×{first.height} {first.format} like the rest.");
                    return null;
                }
            var array = new Texture2DArray(first.width, first.height, maps.Count, first.format, first.mipmapCount, linear)
            {
                name = $"Surface{kind}", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
            };
            for (int i = 0; i < maps.Count; i++)
                for (int mip = 0; mip < first.mipmapCount; mip++)
                    array.SetPixelData(maps[i].GetPixelData<byte>(mip), mip, i);
            array.Apply(false, false);
            return SaveTexture($"{BuiltFolder}/Surface{kind}.asset", array);
        }

        static Texture2D PaletteCells(Dictionary<string, (int index, bool detail, int finish)> byHex)
        {
            var palette = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            palette.LoadImage(File.ReadAllBytes(PalettePath));
            var cells = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false, true)
                { name = "SurfaceCells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            int cellSize = palette.width / Cells;
            for (int cy = 0; cy < Cells; cy++)
                for (int cx = 0; cx < Cells; cx++)
                {
                    Color c = palette.GetPixel(cx * cellSize + cellSize / 2, cy * cellSize + cellSize / 2);
                    var surface = byHex.TryGetValue(Hex(c), out var s) ? s : (-1, false, 0);
                    cells.SetPixel(cx, cy, new Color32((byte)(surface.Item1 + 1), (byte)(surface.Item2 ? 255 : 0), (byte)surface.Item3, 255));
                }
            cells.Apply(false, false);
            UnityEngine.Object.DestroyImmediate(palette);
            return cells;
        }

        // patterns that must line up from tile to tile (one-way or grid of joints)
        static readonly HashSet<string> GridPatterns = new(StringComparer.OrdinalIgnoreCase) { "ConcretePanels", "MetalTread" };
        static bool Patterned(SetJson set) => set.directional || GridPatterns.Contains(set.key);

        // R: 1 / metres per tile; G: whether shifted tiling variants are allowed
        static Texture2D Scales(List<SetJson> sets)
        {
            var scales = new Texture2D(Mathf.Max(1, sets.Count), 1, TextureFormat.RGBAFloat, false, true)
                { name = "SurfaceScales", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < sets.Count; i++)
                scales.SetPixel(i, 0, new Color(1f / Mathf.Max(0.1f, sets[i].tileMeters), Patterned(sets[i]) ? 0f : 1f, 0f, 1f));
            scales.Apply(false, false);
            return scales;
        }

        // overwrites in place so the GUID stays and materials keep pointing at it
        static T SaveTexture<T>(string path, T texture) where T : Texture
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing && existing.GetType() == texture.GetType())
            {
                EditorUtility.CopySerialized(texture, existing);
                UnityEngine.Object.DestroyImmediate(texture);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            if (existing) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        // surface -1 uses the palette cell's
        static void Convert(string path, Shader shader, SurfaceLibrary library, int surface, bool asDetail)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) return;
            if (material.shader != shader)
            {
                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                Texture map = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                float smoothness = material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : 0.2f;
                material.shader = shader;
                material.SetColor("_BaseColor", color);
                material.SetTexture("_BaseMap", map);
                material.SetFloat("_Smoothness", smoothness);
            }
            library.Bind(material);
            material.SetFloat("_SurfaceIndex", surface);
            material.SetFloat("_SurfaceUse", asDetail ? 1f : 0f);
            EditorUtility.SetDirty(material);
        }
    }
}
