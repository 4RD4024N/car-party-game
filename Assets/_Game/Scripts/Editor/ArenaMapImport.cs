using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Slope, roughness and mask pictures of the party arenas (ArtSource/Maps/_build/SpleefTempleMaps.py): data, not colour.</summary>
    class ArenaMapImport : AssetPostprocessor
    {
        // the bomb arenas' lands: their Col_ meshes become colliders as the map is built, so they stay readable
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Party/BombLand_")) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.isReadable = true;
        }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Resources/Party/") || !(path.EndsWith("Shape.png") || path.EndsWith("Kinds.png"))) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var desktop = importer.GetPlatformTextureSettings("Standalone");
            desktop.overridden = true;
            desktop.maxTextureSize = 4096;
            desktop.format = TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(desktop);
        }
    }
}
