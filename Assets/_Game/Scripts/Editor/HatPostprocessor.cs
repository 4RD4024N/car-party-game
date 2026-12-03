using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Import settings for the car hats in Resources/Hats.</summary>
    public class HatPostprocessor : AssetPostprocessor
    {
        // no glints, as the car trim: a gold crown flared in the bloom under the sun
        const float MaxSmoothness = 0.45f, MaxMetallic = 0.35f;

        static bool IsHat(string path) => path.Replace('\\', '/').Contains("/Resources/Hats/");

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!IsHat(assetPath) || assetImporter is not ModelImporter importer) return;
            importer.bakeAxisConversion = true;
            importer.isReadable = true; // HatJiggle bends the meshes
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.None;
        }

        void OnPostprocessMaterial(Material material)
        {
            if (!IsHat(assetPath)) return;
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);
            if (material.HasProperty("_EnvironmentReflections")) material.SetFloat("_EnvironmentReflections", 0f);
            if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            if (material.HasFloat("_Metallic")) material.SetFloat("_Metallic", Mathf.Min(material.GetFloat("_Metallic"), MaxMetallic));
            if (material.HasFloat("_Smoothness")) material.SetFloat("_Smoothness", Mathf.Min(material.GetFloat("_Smoothness"), MaxSmoothness));
            if (material.HasFloat("_Glossiness")) material.SetFloat("_Glossiness", Mathf.Min(material.GetFloat("_Glossiness"), MaxSmoothness));
        }
    }
}
