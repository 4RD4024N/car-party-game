using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Import settings for the crash test dummy in Resources/Driver.</summary>
    public class DriverPostprocessor : AssetPostprocessor
    {
        static bool IsDriver(string path) => path.Replace('\\', '/').Contains("/Resources/Driver/");

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!IsDriver(assetPath) || assetImporter is not ModelImporter importer) return;
            importer.bakeAxisConversion = true;
            importer.isReadable = true; // CarDriver joins the parts into one skinned mesh
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.None;
        }

        // a palette, one swatch a face
        void OnPreprocessTexture()
        {
            if (!IsDriver(assetPath) || assetImporter is not TextureImporter importer) return;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
        }

        void OnPostprocessMaterial(Material material)
        {
            if (!IsDriver(assetPath)) return;
            if (material.HasFloat("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasFloat("_Smoothness")) material.SetFloat("_Smoothness", material.name.Contains("Paint") ? 0.5f : 0.25f);
        }
    }
}
