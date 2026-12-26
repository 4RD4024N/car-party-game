using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>Labyrinth kits (docs/MazeKitSpec.md): a "CarParty/Maze Kit" material per MZ_* slot, importers, FBX remaps; redone when report, piece or texture changes</summary>
    public static partial class PrototypeBuilder
    {
        const int MazeKitVersion = 3;
        const string MazeKitReportFolder = "ArtSource/Maze/_build";
        static readonly string[] MazeKitThemes = { "Garden", "Corn", "Temple", "Library" };

        [Serializable]
        class MazeKitReport
        {
            public string theme, code;
            public float wallHeight;
            public MazeKitPiece[] pieces;
            public MazeKitSlot[] materials;
        }

        [Serializable]
        class MazeKitPiece
        {
            public string key, file;
            public int tris;
            public string[] slots;
        }

        [Serializable]
        class MazeKitSlot
        {
            public string slot, baseColor, shader;
            public float emissionIntensity;
            public bool alphaClip;
            public float[] emission;
        }

        static string MazeKitReportPath(string theme) => $"{MazeKitReportFolder}/MazeKit_{theme}_report.json";
        static string MazeKitModelFolder(string theme) => $"{Root}/Art/Resources/MazeKit/{theme}";
        static string MazeKitTextureFolder(string theme) => $"{Root}/Art/Maze/{theme}/Textures";
        static string MazeKitMaterialFolder(string theme) => $"{Root}/Art/Maze/{theme}/Materials";
        static string MazeKitStampPath(string theme) => $"Library/MazeKit/{theme}.stamp";

        static double nextMazeKitPoll;
        static readonly Dictionary<string, DateTime> mazeKitReportTimes = new();

        /// <summary>True when a report changed since last check (reports sit outside Assets, so no import tells)</summary>
        static bool MazeKitReportsChanged()
        {
            if (EditorApplication.timeSinceStartup < nextMazeKitPoll) return false;
            nextMazeKitPoll = EditorApplication.timeSinceStartup + 5.0;
            bool changed = false;
            foreach (string theme in MazeKitThemes)
            {
                string path = MazeKitReportPath(theme);
                var time = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                if (mazeKitReportTimes.TryGetValue(theme, out var seen) && seen == time) continue;
                bool first = !mazeKitReportTimes.ContainsKey(theme);
                mazeKitReportTimes[theme] = time;
                if (!first) changed = true;
            }
            return changed;
        }

        [MenuItem("Car Party/Labyrinth/Rebuild Maze Kits")]
        static void RebuildMazeKitsMenu() => BuildMazeKits(force: true);

        /// <summary>Builds kits from the command line: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunMazeKitOnce</c> (always rebuilds)</summary>
        /// Add <c>-mazeKitThemes Temple,Garden</c> to do only those.
        public static void RunMazeKitOnce()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-mazeKitThemes");
            string[] only = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : null;
            BuildMazeKits(force: true, only);
            Debug.Log("[CarParty] Maze kits run from the command line.");
        }

        static void BuildMazeKitsIfOutOfDate() => BuildMazeKits(force: false);

        static void BuildMazeKits(bool force, string[] only = null)
        {
            foreach (string theme in MazeKitThemes)
            {
                if (only != null && !only.Any(t => string.Equals(t.Trim(), theme, StringComparison.OrdinalIgnoreCase))) continue;
                string reportPath = MazeKitReportPath(theme);
                if (!File.Exists(reportPath)) continue;
                string stamp = MazeKitStamp(theme, reportPath);
                string stampPath = MazeKitStampPath(theme);
                if (!force && File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp) continue;
                var report = JsonUtility.FromJson<MazeKitReport>(File.ReadAllText(reportPath));
                if (report == null || report.materials == null)
                {
                    Debug.LogWarning($"[CarParty] Maze kit {theme}: {reportPath} has no materials, skipped.");
                    continue;
                }
                // kit still being exported waits: the game keeps the old look
                var missing = (report.pieces ?? Array.Empty<MazeKitPiece>()).Where(p => !string.IsNullOrEmpty(p.file) && !File.Exists(p.file)).Select(p => p.key).ToList();
                if (missing.Count > 0)
                {
                    Debug.LogWarning($"[CarParty] Maze kit {theme}: waiting for {missing.Count} pieces ({string.Join(", ", missing.Take(5))}).");
                    continue;
                }
                int pieces = BuildMazeKit(theme, report);
                Directory.CreateDirectory(Path.GetDirectoryName(stampPath));
                // import changes no source file
                File.WriteAllText(stampPath, MazeKitStamp(theme, reportPath));
                Debug.Log($"[CarParty] Maze kit {theme}: {report.materials.Length} materials, {pieces} pieces set up.");
            }
        }

        /// <summary>Report, piece and texture stamps (size, time) plus builder version</summary>
        static string MazeKitStamp(string theme, string reportPath)
        {
            var text = new System.Text.StringBuilder($"v{MazeKitVersion}|");
            text.Append(File.ReadAllText(reportPath));
            foreach (string folder in new[] { MazeKitModelFolder(theme), MazeKitTextureFolder(theme) })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta")).OrderBy(f => f, StringComparer.Ordinal))
                {
                    var info = new FileInfo(file);
                    text.Append('|').Append(Path.GetFileName(file)).Append(':').Append(info.Length).Append(':').Append(info.LastWriteTimeUtc.Ticks);
                }
            }
            return Hash128.Compute(text.ToString()).ToString();
        }

        static int BuildMazeKit(string theme, MazeKitReport report)
        {
            EnsureFolder(MazeKitMaterialFolder(theme));
            var materials = new Dictionary<string, Material>();
            foreach (var slot in report.materials)
            {
                if (string.IsNullOrEmpty(slot.slot)) continue;
                var material = MazeKitMaterial(theme, slot);
                if (material) materials[slot.slot] = material;
            }
            AssetDatabase.SaveAssets();

            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (report.pieces != null)
                foreach (var piece in report.pieces)
                    if (!string.IsNullOrEmpty(piece.file)) files.Add(piece.file.Replace('\\', '/'));
            string modelFolder = MazeKitModelFolder(theme);
            if (Directory.Exists(modelFolder))
                foreach (string file in Directory.GetFiles(modelFolder, "*.fbx")) files.Add(file.Replace('\\', '/'));
            int done = 0;
            foreach (string file in files)
                if (MazeKitImport(file, materials)) done++;
            // game uses a kit only once this exists (PartyArt.MazeKitReady)
            if (done > 0 && Directory.Exists(modelFolder))
            {
                string marker = $"{modelFolder}/{CarParty.Modes.PartyArt.MazeKitReadyMarker}.txt";
                string text = $"{report.code} kit set up by PrototypeBuilder.MazeKit v{MazeKitVersion}";
                if (!File.Exists(marker) || File.ReadAllText(marker) != text)
                {
                    File.WriteAllText(marker, text);
                    AssetDatabase.ImportAsset(marker);
                }
            }
            return done;
        }

        static Texture2D MazeKitTexture(string theme, string file, bool coverage = false)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string path = $"{MazeKitTextureFolder(theme)}/{Path.GetFileName(file)}";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                Debug.LogWarning($"[CarParty] Maze kit {theme}: texture {path} missing.");
                return null;
            }
            bool changed = importer.textureType != TextureImporterType.Default || !importer.sRGBTexture || !importer.mipmapEnabled
                           || importer.wrapMode != TextureWrapMode.Repeat || importer.maxTextureSize != 2048 || importer.anisoLevel != 4
                           || importer.mipMapsPreserveCoverage != coverage;
            if (changed)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 2048;
                // the floor and wall faces are seen at a steep slant
                importer.anisoLevel = 4;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                // leaf cards keep cut-out coverage in smaller mips; material clips at 0.5
                importer.mipMapsPreserveCoverage = coverage;
                importer.alphaTestReferenceValue = 0.5f;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        class MazeKitLook
        {
            public float metallic, smoothness = 0.25f, relief = 0.8f, drift = 0.5f, foot = 0.5f, soil, sway, backlight;
            public Color earth = new(0.62f, 0.52f, 0.42f);
        }

        static readonly Dictionary<string, MazeKitLook> MazeKitLooks = new()
        {
            ["MZ_CRN_Corn"] = new() { smoothness = 0.04f, relief = 1f, drift = 0.8f, foot = 0.8f, backlight = 0.12f },
            ["MZ_CRN_Corn_Cut"] = new() { smoothness = 0.14f, relief = 0.7f, drift = 0.8f, foot = 0.5f, sway = 1f, backlight = 0.5f },
            ["MZ_CRN_Dirt"] = new() { smoothness = 0.08f, relief = 1.3f, drift = 0.7f, foot = 0f, soil = 1f },
            ["MZ_CRN_Props"] = new() { smoothness = 0.15f, relief = 0.9f },
            ["MZ_GDN_Hedge"] = new() { smoothness = 0.04f, relief = 1f, drift = 0.9f, foot = 0.6f, backlight = 0.08f },
            ["MZ_GDN_HedgeCut"] = new() { smoothness = 0.1f, relief = 0.5f, drift = 0.9f, foot = 0.4f, sway = 0.45f, backlight = 0.35f },
            ["MZ_GDN_Gravel"] = new() { smoothness = 0.12f, relief = 1.1f, drift = 0.6f, foot = 0f, soil = 0.35f },
            ["MZ_GDN_Stone"] = new() { smoothness = 0.18f, relief = 1f, drift = 0.6f, earth = new Color(0.55f, 0.6f, 0.45f) },
            ["MZ_TPL_Stone"] = new() { smoothness = 0.14f, relief = 1.2f, drift = 0.9f, foot = 0.7f, earth = new Color(0.7f, 0.58f, 0.46f) },
            ["MZ_TPL_Carve"] = new() { smoothness = 0.16f, relief = 1.3f, drift = 0.6f, foot = 0.6f, earth = new Color(0.7f, 0.58f, 0.46f) },
            ["MZ_TPL_Floor"] = new() { smoothness = 0.24f, relief = 1.1f, drift = 0.9f, foot = 0f },
            ["MZ_TPL_Metal"] = new() { metallic = 0.7f, smoothness = 0.5f, relief = 0.5f, foot = 0f },
            ["MZ_LIB_Floor"] = new() { smoothness = 0.42f, relief = 0.5f, drift = 0.6f, foot = 0f },
            ["MZ_LIB_Wood"] = new() { smoothness = 0.38f, relief = 0.7f, drift = 0.4f, foot = 0.2f },
            ["MZ_LIB_Books"] = new() { smoothness = 0.22f, relief = 1f, drift = 0.3f, foot = 0.2f },
            ["MZ_LIB_Brass"] = new() { metallic = 0.75f, smoothness = 0.55f, relief = 0.4f, drift = 0.2f, foot = 0f },
        };

        static Material MazeKitMaterial(string theme, MazeKitSlot slot)
        {
            bool water = string.Equals(slot.shader, "MapWater", StringComparison.OrdinalIgnoreCase) || slot.slot.EndsWith("_Water", StringComparison.Ordinal);
            if (water)
            {
                // the pools' models bring no foam painted in their vertices: read as white, it was foam all over
                var pool = MapWaterMaterial($"MazeKit_{slot.slot}", flow: false);
                pool.SetFloat("_VertexFoam", 0f);
                // a hand deep: foam by depth covered it whole, and the bed showed through
                pool.SetFloat("_FoamWidth", 0.01f);
                pool.SetFloat("_FoamStrength", 0.15f);
                pool.SetFloat("_DepthFade", 0.12f);
                pool.SetFloat("_Clarity", 0.12f);
                pool.SetFloat("_Reflection", 0.35f);
                EditorUtility.SetDirty(pool);
                return pool;
            }

            bool cut = slot.alphaClip || slot.slot.EndsWith("Cut", StringComparison.Ordinal);
            var baseMap = MazeKitTexture(theme, slot.baseColor, coverage: cut);

            string path = $"{MazeKitMaterialFolder(theme)}/{slot.slot}.mat";
            var shader = Shader.Find("CarParty/Maze Kit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // the same asset on another shader keeps its id: the models' remaps stay
            if (material && material.shader != shader) material.shader = shader;
            if (!material)
            {
                material = new Material(shader) { name = slot.slot };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            var look = MazeKitLooks.TryGetValue(slot.slot, out var found) ? found : new MazeKitLook();
            // colour only: the shader takes the relief from the paint, no normal or metallic map
            material.SetFloat("_Metallic", look.metallic);
            material.SetFloat("_Smoothness", look.smoothness);
            material.SetFloat("_Relief", look.relief);
            material.SetFloat("_Drift", look.drift);
            material.SetFloat("_Foot", look.foot);
            material.SetColor("_FootColor", look.earth);
            material.SetFloat("_Soil", look.soil);
            material.SetFloat("_Sway", look.sway);
            material.SetFloat("_Backlight", look.backlight);

            material.SetFloat("_Cutoff", 0.5f);
            CoreUtils.SetKeyword(material, "_ALPHATEST_ON", cut);
            material.SetFloat("_Cull", cut ? (float)CullMode.Off : (float)CullMode.Back);
            material.SetOverrideTag("RenderType", cut ? "TransparentCutout" : "Opaque");
            material.renderQueue = cut ? (int)RenderQueue.AlphaTest : -1;

            var glow = slot.emission != null && slot.emission.Length >= 3
                ? new Color(slot.emission[0], slot.emission[1], slot.emission[2]) * Mathf.Max(0f, slot.emissionIntensity)
                : Color.black;
            bool glows = glow.maxColorComponent > 0f || slot.slot.EndsWith("Glow", StringComparison.Ordinal);
            if (glows && glow.maxColorComponent <= 0f) glow = Color.white;
            material.SetColor("_EmissionColor", glows ? glow : Color.black);
            material.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Kit FBX: MZ_* slots mapped to kit materials by name; no colliders, animation, cameras or lights</summary>
        static bool MazeKitImport(string path, Dictionary<string, Material> materials)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return false;
            bool changed = importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription
                           || importer.materialLocation != ModelImporterMaterialLocation.InPrefab
                           || importer.addCollider || importer.importAnimation || importer.importCameras || importer.importLights
                           || importer.animationType != ModelImporterAnimationType.None || !Mathf.Approximately(importer.globalScale, 1f);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.globalScale = 1f;
            var map = importer.GetExternalObjectMap();
            foreach (var (slot, material) in materials)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                if (map.TryGetValue(id, out var have) && have == material) continue;
                importer.AddRemap(id, material);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
            return true;
        }
    }
}
