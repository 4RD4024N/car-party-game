using UnityEditor;

namespace CarParty.EditorTools
{
    /// <summary>Import settings for the garage's modelled rims in Resources/Rims (KitRims reads the meshes).</summary>
    public class RimPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Rims/") || assetImporter is not ModelImporter importer) return;
            importer.isReadable = true;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.None;
        }
    }
}
