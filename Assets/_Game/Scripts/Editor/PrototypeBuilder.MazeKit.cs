using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The labyrinth's modular kits (docs/MazeKitSpec.md): for each look whose Blender build wrote ArtSource/Maze/_build/MazeKit_&lt;Theme&gt;_report.json,
    /// one URP Lit material per MZ_* slot (instanced; _Cut alpha-clipped and two-sided, _Glow emissive, _Water the map water), its textures' importers set,
    /// and the FBX pieces in Art/Resources/MazeKit/&lt;Theme&gt; remapped onto them by slot name. Done again only when the report, a piece or a texture changes.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int MazeKitVersion = 1;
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
            public string slot, baseColor, normal, ms, shader;
            public float metallic, smoothness, emissionIntensity;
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

        /// <summary>For the upkeep: a report written or changed since last looked (a few times a minute; the reports are outside Assets, so no import tells).</summary>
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

        /// <summary>Kits once from the command line: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunMazeKitOnce</c> (always rebuilds).</summary>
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
                // a kit still being exported (a listed piece not there yet) waits: the game keeps the old look
                var missing = (report.pieces ?? Array.Empty<MazeKitPiece>()).Where(p => !string.IsNullOrEmpty(p.file) && !File.Exists(p.file)).Select(p => p.key).ToList();
                if (missing.Count > 0)
                {
                    Debug.LogWarning($"[CarParty] Maze kit {theme}: waiting for {missing.Count} pieces ({string.Join(", ", missing.Take(5))}).");
                    continue;
                }
                int pieces = BuildMazeKit(theme, report);
                Directory.CreateDirectory(Path.GetDirectoryName(stampPath));
                // a stamp from before the import is fine: the import changes no source file
                File.WriteAllText(stampPath, MazeKitStamp(theme, reportPath));
                Debug.Log($"[CarParty] Maze kit {theme}: {report.materials.Length} materials, {pieces} pieces set up.");
            }
        }

        /// <summary>The report, every piece and texture of the theme (size and time) and this builder's version.</summary>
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
            // the game uses a kit only once this is there (PartyArt.MazeKitReady)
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

        static Texture2D MazeKitTexture(string theme, string file, bool normal, bool linear, bool coverage = false)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string path = $"{MazeKitTextureFolder(theme)}/{Path.GetFileName(file)}";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                Debug.LogWarning($"[CarParty] Maze kit {theme}: texture {path} missing.");
                return null;
            }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = !normal && !linear;
            bool changed = importer.textureType != type || importer.sRGBTexture != srgb || !importer.mipmapEnabled
                           || importer.wrapMode != TextureWrapMode.Repeat || importer.maxTextureSize != 2048 || importer.anisoLevel != 4
                           || importer.mipMapsPreserveCoverage != coverage;
            if (changed)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 2048;
                // the floor and wall faces are seen at a steep slant
                importer.anisoLevel = 4;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                // leaf cards keep their cut-out coverage in the smaller mips, as the material clips at 0.5
                importer.mipMapsPreserveCoverage = coverage;
                importer.alphaTestReferenceValue = 0.5f;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material MazeKitMaterial(string theme, MazeKitSlot slot)
        {
            bool water = string.Equals(slot.shader, "MapWater", StringComparison.OrdinalIgnoreCase) || slot.slot.EndsWith("_Water", StringComparison.Ordinal);
            if (water) return MapWaterMaterial($"MazeKit_{slot.slot}", flow: false);

            bool cut = slot.alphaClip || slot.slot.EndsWith("Cut", StringComparison.Ordinal);
            var baseMap = MazeKitTexture(theme, slot.baseColor, normal: false, linear: false, coverage: cut);
            var normalMap = MazeKitTexture(theme, slot.normal, normal: true, linear: true);
            var msMap = MazeKitTexture(theme, slot.ms, normal: false, linear: true);

            string path = $"{MazeKitMaterialFolder(theme)}/{slot.slot}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material && material.shader != shader)
            {
                AssetDatabase.DeleteAsset(path);
                material = null;
            }
            if (!material)
            {
                material = new Material(shader) { name = slot.slot };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 1f);
            CoreUtils.SetKeyword(material, "_NORMALMAP", normalMap);
            material.SetTexture("_MetallicGlossMap", msMap);
            CoreUtils.SetKeyword(material, "_METALLICSPECGLOSSMAP", msMap);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Metallic", slot.metallic);
            // with a map, smoothness is its alpha times this
            material.SetFloat("_Smoothness", msMap ? 1f : slot.smoothness);

            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", cut ? 1f : 0f);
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
            CoreUtils.SetKeyword(material, "_EMISSION", glows);
            material.SetTexture("_EmissionMap", glows ? baseMap : null);
            material.SetColor("_EmissionColor", glows ? glow : Color.black);
            material.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A kit FBX: its MZ_* slots taken over by the kit's materials (by name), no colliders, animation, cameras or lights; reimported only when that changes.</summary>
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
