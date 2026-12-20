using UnityEditor;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>The recorded music is streamed from disk: a track held in memory would cost 20 MB and more.</summary>
    public sealed class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("Audio/Resources/Music/")) return;
            var im = (AudioImporter)assetImporter;
            im.loadInBackground = true;
            var s = im.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            im.defaultSampleSettings = s;
        }
    }
}
