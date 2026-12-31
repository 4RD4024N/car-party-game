using System;
using System.Collections.Generic;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Flat-coloured URP Lit map materials (no texture, opaque, not glowing) onto CarParty/Map Painted with the detail
    /// map their name says (MapPaint.TryKind), and the Map Track Palette materials given their cells' detail maps.
    /// Runs when the editor loads and when a material is imported, so a builder's new material is caught too.</summary>
    [InitializeOnLoad]
    static class MapPaintUpkeep
    {
        const string Root = "Assets/_Game/";
        const string DetailFolder = "/Art/MapPaint/";
        const string LitName = "Universal Render Pipeline/Lit";
        const string FoliageName = "CarParty/Map Foliage";

        // leaves, needles and fronds that sway (Map Foliage); not what holds them up
        static readonly string[] Leafy = { "leaf", "leaves", "needle", "foliage", "frond", "canopy", "shrub", "bush", "scrub", "spruce", "pine" };
        static readonly string[] Woody = { "bark", "trunk", "wood", "stem", "branch", "log", "pot", "planter", "cone", "apple", "pineapple", "cutout" };

        // cars, the garage, effects and UI keep their own looks
        static readonly string[] Outside =
        {
            "/RealCars/", "/ImportedVehicles/", "/Cars/", "/Car/", "/Workshop/", "/Fx/", "/UI/", "/Weapons/", "/Hats/",
            "/Cosmetics/", "/Garage/",
        };

        static readonly HashSet<string> due = new(StringComparer.OrdinalIgnoreCase);
        static bool all = true;

        static MapPaintUpkeep()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        class Imports : AssetPostprocessor
        {
            void OnPreprocessTexture()
            {
                if (!assetPath.Replace('\\', '/').Contains(DetailFolder)) return;
                var importer = (TextureImporter)assetImporter;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.alphaSource = TextureImporterAlphaSource.None;
                if (assetPath.EndsWith("_N.png")) importer.textureType = TextureImporterType.NormalMap;
            }

            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (string raw in imported)
                {
                    string path = raw.Replace('\\', '/');
                    if (path.StartsWith(Root) && path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) due.Add(path);
                    else if (path.Contains(DetailFolder)) all = true;
                }
            }
        }

        /// <summary>Command line (-executeMethod): the scatter LODs, every material, then the shader audit</summary>
        public static void BatchApply()
        {
            var lods = Type.GetType("CarParty.TrackGen.EditorTools.ScatterLods, CarParty.TrackGen.Editor");
            lods?.GetMethod("Run", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.Invoke(null, null);
            all = true;
            Tick();
            ShaderAudit.Run();
        }

        /// <summary>Command line: every material's normal map alone.</summary>
        public static void BatchNormals()
        {
            int given = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material && Normals(material) | Still(material)) given++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] {given} materials given normal maps or their motion pass switched off.");
        }

        // a detail map's normal map goes wherever the detail map is
        static bool Normals(Material material)
        {
            bool changed = false;
            foreach (string kind in new[] { "Detail", "Concrete", "Brick", "Wood", "Metal", "Corrugated", "Stone" })
            {
                string map = $"_{kind}Map", normal = $"_{kind}Normal";
                if (!material.HasProperty(map) || !material.HasProperty(normal)) continue;
                var detail = material.GetTexture(map);
                var wanted = detail && detail.name.StartsWith("MapPaint_") ? Resources.Load<Texture2D>($"MapPaint/{detail.name}_N") : null;
                if (material.GetTexture(normal) == wanted) continue;
                material.SetTexture(normal, wanted);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(material);
            return changed;
        }

        // Unity draws a switched off motion pass only while the object moves; left on, a whole standing map is drawn again every frame
        static bool Still(Material material)
        {
            if (!material.shader || !material.shader.name.StartsWith("CarParty/")) return false;
            if (material.FindPass("MotionVectors") < 0 || !material.GetShaderPassEnabled("MotionVectors")) return false;
            material.SetShaderPassEnabled("MotionVectors", false);
            EditorUtility.SetDirty(material);
            return true;
        }

        static void Tick()
        {
            if (!all && due.Count == 0) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var shader = Shader.Find(MapPaint.ShaderName);
            // the shader or the maps not imported yet: next time
            if (!shader || !MapPaint.Detail(MapPaint.Kind.Paint)) return;

            var paths = new List<string>(due);
            due.Clear();
            if (all)
            {
                all = false;
                paths.Clear();
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root.TrimEnd('/') }))
                    paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            int painted = 0, palettes = 0, bumped = 0;
            foreach (string path in paths)
            {
                // a model's own materials can't be saved
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) continue;
                if (Convert(material, path, shader) || Restyle(material) || Foliage(material, path)) painted++;
                else if (Palette(material)) palettes++;
                if (Normals(material) | Still(material)) bumped++;
            }
            if (painted + palettes + bumped == 0) return;
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] Map Painted: {painted} flat materials given detail maps, {palettes} palettes, {bumped} normal maps and motion passes.");
        }

        static bool Convert(Material material, string path, Shader painted)
        {
            if (!material.shader || material.shader.name != LitName) return false;
            foreach (string folder in Outside)
                if (path.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (material.GetTexture("_BaseMap")) return false;
            if (material.GetFloat("_Surface") != 0f || material.GetFloat("_AlphaClip") != 0f) return false;
            if (material.IsKeywordEnabled("_EMISSION") && material.GetColor("_EmissionColor").maxColorComponent > 0.05f) return false;
            if (!MapPaint.TryKind(material.name, out var kind)) return false;

            var colour = material.GetColor("_BaseColor");
            float smoothness = material.GetFloat("_Smoothness"), metallic = material.GetFloat("_Metallic");
            float cull = material.HasProperty("_Cull") ? material.GetFloat("_Cull") : 2f;
            // Lit drew emission only with its keyword; Map Painted always does
            var emission = material.IsKeywordEnabled("_EMISSION") ? material.GetColor("_EmissionColor") : Color.black;
            bool instancing = material.enableInstancing;
            int queue = material.renderQueue;
            material.shader = painted;
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Cull", cull);
            material.SetColor("_EmissionColor", emission);
            material.enableInstancing = instancing;
            if (queue <= 2450) material.renderQueue = -1;
            MapPaint.Style(material, kind);
            EditorUtility.SetDirty(material);
            return true;
        }

        static bool Foliage(Material material, string path)
        {
            if (!material.shader || material.shader.name != LitName) return false;
            foreach (string folder in Outside)
                if (path.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (material.GetTexture("_BaseMap")) return false;
            if (material.GetFloat("_Surface") != 0f || material.GetFloat("_AlphaClip") != 0f) return false;
            if (material.IsKeywordEnabled("_EMISSION") && material.GetColor("_EmissionColor").maxColorComponent > 0.05f) return false;
            string name = material.name.ToLowerInvariant();
            bool leafy = false;
            foreach (string word in Leafy) leafy |= name.Contains(word);
            foreach (string word in Woody) leafy &= !name.Contains(word);
            if (!leafy) return false;
            var foliage = Shader.Find(FoliageName);
            if (!foliage) return false;

            var colour = material.GetColor("_BaseColor");
            float smoothness = material.GetFloat("_Smoothness"), metallic = material.GetFloat("_Metallic");
            float cull = material.HasProperty("_Cull") ? material.GetFloat("_Cull") : 2f;
            bool instancing = material.enableInstancing;
            int queue = material.renderQueue;
            material.shader = foliage;
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Cull", cull);
            material.enableInstancing = instancing;
            if (queue <= 2450) material.renderQueue = -1;
            EditorUtility.SetDirty(material);
            return true;
        }

        // painted before tile, plaster, paver and the bare grounds (earth, sand, rock...) existed: move those whose name says one of them, leave hand-picked maps alone
        static bool Restyle(Material material)
        {
            if (!material.shader || material.shader.name != MapPaint.ShaderName) return false;
            var map = material.GetTexture("_DetailMap");
            if (!map || !map.name.StartsWith("MapPaint_") || PieceKit.Styled(material)) return false;
            if (!MapPaint.TryKind(material.name, out var kind)) return false;
            if (kind != MapPaint.Kind.Tile && kind != MapPaint.Kind.Plaster && kind != MapPaint.Kind.Paver && kind <= MapPaint.Kind.Grass) return false;
            if (map.name == "MapPaint_" + kind) return false;
            MapPaint.Style(material, kind);
            EditorUtility.SetDirty(material);
            return true;
        }

        // Map Track Palette draws its concrete, brick, wood, metal and stone cells with these
        static bool Palette(Material material)
        {
            if (!material.shader || material.shader.name != "CarParty/Map Track Palette") return false;
            bool changed = false;
            foreach (var (property, kind) in new[]
                     {
                         ("_ConcreteMap", MapPaint.Kind.Concrete), ("_BrickMap", MapPaint.Kind.Brick), ("_WoodMap", MapPaint.Kind.Wood),
                         ("_MetalMap", MapPaint.Kind.Metal), ("_StoneMap", MapPaint.Kind.Stone), ("_CorrugatedMap", MapPaint.Kind.Corrugated),
                     })
            {
                if (!material.HasProperty(property) || material.GetTexture(property)) continue;
                material.SetTexture(property, MapPaint.Detail(kind));
                changed = true;
            }
            if (!changed) return false;
            if (material.GetFloat("_CellDetail") <= 0f) material.SetFloat("_CellDetail", 0.6f);
            EditorUtility.SetDirty(material);
            return true;
        }
    }
}
