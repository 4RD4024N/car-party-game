using System.Collections.Generic;
using CarParty.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>Import settings for the menu garage set, and Resources/MenuGarageArt pointing at it and the logo, so a build
    /// finds them. Runs on its own on load and when the FBX is (re)imported; -executeMethod CarParty.EditorTools.MenuGarageLinker.Link does it by hand.</summary>
    [InitializeOnLoad]
    public class MenuGarageLinker : AssetPostprocessor
    {
        public const string ModelPath = "Assets/_Game/Art/MenuGarage/MenuGarage.fbx";
        public const string TrophiesPath = "Assets/_Game/Art/MenuGarage/Trophies.fbx";
        const string LogoPath = "Assets/_Game/UI/Textures/logo.png";
        const string AssetPath = "Assets/_Game/Resources/" + MenuGarageArt.ResourcePath + ".asset";

        static MenuGarageLinker() => EditorApplication.delayCall += LinkQuietly;

        const string ArtFolder = "Assets/_Game/Art/MenuGarage/";

        // The FBX material description carries colour, smoothness, emission and the texture links, but no metallic: the
        // garage's metals get theirs here (MenuGarage_report.json "metallic_materials", written by ArtSource/Menu/_build/MenuGarage.py).
        static readonly Dictionary<string, float> GarageMetallic = new()
        {
            ["M_Aluminium"] = 1f, ["M_Brass"] = 1f, ["M_Chrome"] = 1f, ["M_Galvanised"] = 0.85f, ["M_RollerDoor"] = 0.85f,
            ["M_Steel"] = 1f, ["M_Steel_Dark"] = 0.85f, ["M_Steel_TreadPlate"] = 0.9f,
        };

        // material -> its tangent-space normal map in ArtFolder and how hard it bites ("material_maps" in the report)
        static readonly Dictionary<string, (string file, float scale)> GarageNormals = new()
        {
            ["M_Concrete_Floor"] = ("T_GarageFloor_N.png", 1f), ["M_Wall_Blockwork"] = ("T_GarageWall_N.png", 1f),
            ["M_Cladding_Corrugated"] = ("T_Corrugated_N.png", 1f), ["M_Roof_Corrugated"] = ("T_Corrugated_N.png", 1f),
            ["M_Roof_Underside"] = ("T_Corrugated_N.png", 1f), ["M_Pegboard"] = ("T_Pegboard_N.png", 1f),
            ["M_Steel_TreadPlate"] = ("T_TreadPlate_N.png", 1f), ["M_PaintedMetal_Orange_Tread"] = ("T_TreadPlate_N.png", 1f),
            ["M_Rubber_Tread"] = ("T_TyreTread_N.png", 1f),
        };

        // the floor's sealed sheen, dry tyre lanes and wet oil are painted into its albedo alpha
        const string FloorMaterial = "M_Concrete_Floor";

        // Kept at 2 on purpose: OnPostprocessModel's material pass only touches MenuGarage.fbx, which reimports when it changes; a bump would
        // reimport every model in the project. (For the same reason the textures are set up in ConfigureTextures, not in an
        // OnPreprocessTexture that every texture in the project would then depend on.)
        public override uint GetVersion() => 2;

        /// <summary>Import settings of the garage's own textures: T_*_N as normal maps, the tiling ones with mips and some
        /// anisotropy (the menu cameras see floor and walls at a grazing angle). Only reimports what is not set yet.</summary>
        public static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith("T_Trophy", System.StringComparison.Ordinal) || AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
                bool normal = name.EndsWith("_N", System.StringComparison.Ordinal);
                bool tiling = normal || name is "T_GarageFloor" or "T_GarageWall" or "T_Cladding" or "T_RoofSheet" or "T_RoofUnderside" or "T_WoodPlanks" or "T_WoodDark";
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                int aniso = name.StartsWith("T_Garage", System.StringComparison.Ordinal) ? 8 : tiling ? 4 : importer.anisoLevel;
                var wrap = tiling ? TextureWrapMode.Repeat : importer.wrapMode;
                if (importer.textureType == type && importer.anisoLevel == aniso && importer.wrapMode == wrap && importer.mipmapEnabled
                    && !importer.alphaIsTransparency && (normal || importer.sRGBTexture)) continue;
                importer.textureType = type;
                if (!normal) importer.sRGBTexture = true;
                importer.alphaIsTransparency = false; // T_GarageFloor's alpha is smoothness
                importer.mipmapEnabled = true;
                importer.anisoLevel = aniso;
                importer.wrapMode = wrap;
                importer.SaveAndReimport();
            }
        }

        // after the render pipeline's material-description pass has built the embedded materials (it would overwrite an earlier change)
        void OnPostprocessModel(GameObject root)
        {
            if (assetPath.Replace('\\', '/') != ModelPath) return;
            var seen = new HashSet<Material>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && seen.Add(material)) FinishGarageMaterial(material);
        }

        void FinishGarageMaterial(Material material)
        {
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", GarageMetallic.TryGetValue(material.name, out float metallic) ? metallic : 0f);
            if (GarageNormals.TryGetValue(material.name, out var normal) && material.HasProperty("_BumpMap"))
            {
                if (!material.GetTexture("_BumpMap"))
                {
                    context.DependsOnSourceAsset(ArtFolder + normal.file);
                    var map = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + normal.file);
                    if (map) material.SetTexture("_BumpMap", map);
                }
                if (material.GetTexture("_BumpMap"))
                {
                    material.SetFloat("_BumpScale", normal.scale);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
            if (material.name == FloorMaterial)
            {
                // opaque, whatever the importer made of the alpha channel; smoothness = albedo alpha
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.SetOverrideTag("RenderType", "Opaque");
                material.renderQueue = (int)RenderQueue.Geometry;
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
                material.SetFloat("_SmoothnessTextureChannel", 1f);
                material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                material.SetFloat("_Smoothness", 1f);
                var colour = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                colour.a = 1f;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
            }
        }

        void OnPreprocessModel()
        {
            string path = assetPath.Replace('\\', '/');
            if (path != ModelPath && path != TrophiesPath || assetImporter is not ModelImporter importer) return;
            importer.bakeAxisConversion = true;
            importer.isReadable = true; // screen corners and hotspot colliders are read off the meshes
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.addCollider = false;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
                if (path == ModelPath || path == TrophiesPath) EditorApplication.delayCall += LinkQuietly;
            foreach (var path in deleted)
                if (path == ModelPath || path == TrophiesPath) EditorApplication.delayCall += LinkQuietly;
        }

        static void LinkQuietly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ConfigureTextures();
            Link();
        }

        public static void Link()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var logo = AssetDatabase.LoadAssetAtPath<Texture2D>(LogoPath);
            var trophies = AssetDatabase.LoadAssetAtPath<GameObject>(TrophiesPath);
            var art = AssetDatabase.LoadAssetAtPath<MenuGarageArt>(AssetPath);
            if (!art)
            {
                art = ScriptableObject.CreateInstance<MenuGarageArt>();
                art.model = model;
                art.logo = logo;
                art.trophies = trophies;
                AssetDatabase.CreateAsset(art, AssetPath);
                AssetDatabase.SaveAssets();
                return;
            }
            if (art.model == model && art.logo == logo && art.trophies == trophies) return;
            art.model = model;
            art.logo = logo;
            art.trophies = trophies;
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
        }
    }
}
