using UnityEditor;
using UnityEngine;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Import settings for the audio that scripts/unity/sync.ps1 copies under Audio/Resources: music streams
    /// from disk as Vorbis, effects decompress when loaded. Sample settings stay at the defaults.
    /// </summary>
    sealed class AudioImport : AssetPostprocessor
    {
        const string MusicFolder = "Audio/Resources/Music/";
        const string SfxFolder = "Audio/Resources/Sfx/";

        void OnPreprocessAudio()
        {
            var importer = (AudioImporter)assetImporter;
            if (assetPath.Contains(MusicFolder))
            {
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.preloadAudioData = false;
                importer.defaultSampleSettings = settings;
            }
            else if (assetPath.Contains(SfxFolder))
            {
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = settings;
            }
        }
    }
}
