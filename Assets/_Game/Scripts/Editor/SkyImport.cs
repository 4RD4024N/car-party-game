using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The photographed skies (Fx.PhotoSky): HDR kept, round the horizon without a seam, one mip chain for reflections.</summary>
    sealed class SkyImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Game/Resources/Sky/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            // a grey blanket has nothing to show at full size
            importer.maxTextureSize = assetPath.Contains("Overcast") ? 4096 : 8192;
            var pc = importer.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = importer.maxTextureSize;
            pc.format = TextureImporterFormat.BC6H;
            importer.SetPlatformTextureSettings(pc);
        }
    }
}
