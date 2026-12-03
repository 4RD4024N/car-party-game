using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Music import: streamed, Vorbis 0.6, normalised (MusicPlayer's trims assume the normalise).</summary>
    class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            importer.ambisonic = false;
            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("normalize") ?? so.FindProperty("m_Normalize");
            if (normalize != null && !normalize.boolValue)
            {
                normalize.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
