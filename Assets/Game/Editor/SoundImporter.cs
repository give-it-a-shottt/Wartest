using UnityEditor;
using UnityEngine;

namespace WayHome.EditorTools
{
    /// <summary>Resources 안의 소리를 불러오는 설정: 음악은 흘려 읽고, 효과음은 한 길로 합쳐 메모리에 둔다.</summary>
    class SoundImporter : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Game/Resources/")) return; var a = (AudioImporter)assetImporter; bool music = assetPath.Contains("/Music/"); var s = a.defaultSampleSettings; a.forceToMono = !music; a.loadInBackground = music;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = music ? .62f : .70f; s.preloadAudioData = !music; a.defaultSampleSettings = s;
        }
    }
}
