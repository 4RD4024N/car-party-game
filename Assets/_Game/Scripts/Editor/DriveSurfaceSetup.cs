using System.IO;
using CarParty.Surfaces;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Writes the game's grounds (<see cref="DriveSurfaceRegistry.CreateDefault"/>) as assets to tune in the inspector:
    /// Resources/DriveSurfaces, one <see cref="DriveSurface"/> each and the registry listing them. Run again after new
    /// defaults are added to the code: only the missing ones are written, tuned ones are left as they are.
    /// </summary>
    public static class DriveSurfaceSetup
    {
        const string Folder = "Assets/_Game/Resources/DriveSurfaces";
        const string DebrisAtlas = "Assets/_Game/Art/Surfaces/Debris/T_GroundBits.png";

        [MenuItem("Car Party/Surfaces/Create Drive Surface Assets")]
        public static void CreateAssets()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            string registryPath = $"{Folder}/DriveSurfaceRegistry.asset";
            var defaults = DriveSurfaceRegistry.CreateDefault(false);
            var registry = AssetDatabase.LoadAssetAtPath<DriveSurfaceRegistry>(registryPath);
            bool fresh = !registry;
            if (fresh)
            {
                registry = ScriptableObject.CreateInstance<DriveSurfaceRegistry>();
                registry.surfaces.Clear();
                AssetDatabase.CreateAsset(registry, registryPath);
            }

            int added = 0;
            for (int i = 0; i < defaults.surfaces.Count; i++)
            {
                var made = defaults.surfaces[i];
                string path = $"{Folder}/{made.name}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<DriveSurface>(path);
                if (!asset)
                {
                    AssetDatabase.CreateAsset(made, path);
                    asset = made;
                    added++;
                }
                else Object.DestroyImmediate(made);
                if (!registry.surfaces.Contains(asset))
                    registry.surfaces.Insert(Mathf.Min(i, registry.surfaces.Count), asset);
            }
            DriveSurface Named(string name) => AssetDatabase.LoadAssetAtPath<DriveSurface>($"{Folder}/{name}.asset");
            if (!registry.fallback) registry.fallback = Named(defaults.fallback.name);
            if (!registry.greenGuess) registry.greenGuess = Named(defaults.greenGuess.name);
            if (!registry.brownGuess) registry.brownGuess = Named(defaults.brownGuess.name);
            Object.DestroyImmediate(defaults);

            EditorUtility.SetDirty(registry);
            GroundBitsMaterial();
            ScuffStrokesImport();
            AssetDatabase.SaveAssets();
            DriveSurfaces.Forget();
            Debug.Log($"[CarParty] Drive surfaces: {(fresh ? "registry created" : "registry kept")}, {added} new ground(s) written to {Folder}.");
            Selection.activeObject = registry;
        }

        /// <summary>
        /// The tyres' debris (Fx.FxBursts.Clods): the atlas drawn by Tools/fx/ground_bits.py (4×4, a row a shape, white so
        /// the ground's colour tints it) on a lit, cutout particle material, so the bits are shaded by the scene's light
        /// and sort like solid things. Mipmaps keep the cutout's coverage: thin blades don't vanish in the distance.
        /// </summary>
        [MenuItem("Car Party/Surfaces/Rebuild Ground Debris Material")]
        public static Material GroundBitsMaterial()
        {
            if (AssetImporter.GetAtPath(DebrisAtlas) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.5f;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DebrisAtlas);
            string path = $"{Folder}/M_GroundBits.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Metallic", 0f);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            return material;
        }

        const string ScuffStrokes = "Assets/_Game/Resources/Impact/T_ScuffStrokes.png";

        /// <summary>
        /// The wall scuffs' stroke strip (Impact.ScuffDecals, drawn by Tools/fx/scuff_strokes.py): read by the game and
        /// tinted per car paint, so it stays readable, linear (its channels are data) and uncompressed.
        /// </summary>
        [MenuItem("Car Party/Surfaces/Reimport Scuff Strokes")]
        public static void ScuffStrokesImport()
        {
            if (AssetImporter.GetAtPath(ScuffStrokes) is not TextureImporter importer) return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        /// <summary>The ground the selected objects' colliders are, as the tyres see it (a quick check in a map).</summary>
        [MenuItem("Car Party/Surfaces/Log Ground Of Selection")]
        static void LogSelection()
        {
            foreach (var go in Selection.gameObjects)
                foreach (var collider in go.GetComponentsInChildren<Collider>())
                {
                    var bounds = collider.bounds;
                    var from = bounds.center + Vector3.up * (bounds.extents.y + 1f);
                    if (!collider.Raycast(new Ray(from, Vector3.down), out var hit, bounds.size.y + 2f))
                    {
                        Debug.Log($"[CarParty] {collider.name}: no top face under its centre", collider);
                        continue;
                    }
                    DriveSurfaces.Resolve(hit, out var looks, out var handling);
                    Debug.Log($"[CarParty] {collider.name}: looks {looks.name}, drives {handling.name}", collider);
                }
        }
    }
}
