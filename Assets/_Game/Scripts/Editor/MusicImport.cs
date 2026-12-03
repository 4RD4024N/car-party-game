using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The music tracks (Resources/Music) import the same way as they arrive: streamed from disk (loaded in the
    /// background, not preloaded), Vorbis at 0.6, peak-normalised. MusicPlayer's per-track trims are measured against
    /// that normalise, so a new track dropped in the folder needs no hand settings.
    /// </summary>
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
            var normalize = so.FindProperty("normalize") ?? so.FindProperty("m_Normalize"); // on by default
            if (normalize != null && !normalize.boolValue)
            {
                normalize.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
