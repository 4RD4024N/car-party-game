using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The car hats (Resources/Hats, made by ArtSource/Hats/gen_hats.py) as they import: Blender's axes baked into the
    /// meshes (as for the real cars) so a hat's root stays unturned with its base at the origin and its front +Z; no
    /// animation, no cameras or lights; readable meshes (HatJiggle bends them); and no glints or reflections on their materials (a gold crown flared in the bloom under the sun).
    /// </summary>
    public class HatPostprocessor : AssetPostprocessor
    {
        // As the cars' trim (RealCarPostprocessor): no glints. A gold crown or a steel helmet with its highlights on caught
        // the sun past the bloom's threshold and flared; metal without reflections is dark, so less of it.
        const float MaxSmoothness = 0.45f, MaxMetallic = 0.35f;

        static bool IsHat(string path) => path.Replace('\\', '/').Contains("/Resources/Hats/");

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!IsHat(assetPath) || assetImporter is not ModelImporter importer) return;
            importer.bakeAxisConversion = true;
            importer.isReadable = true; // HatJiggle bends the soft hats' meshes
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
