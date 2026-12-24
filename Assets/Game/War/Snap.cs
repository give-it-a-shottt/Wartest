using System;
using System.IO;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>실행 파일에 -snap 초 를 붙이면 그 간격으로 화면을 그대로 찍어 snap 폴더에 모은다. 상점에 올릴 그림을 고를 때 쓴다.</summary>
    public class Snap : MonoBehaviour
    {
        float every, next; int count; string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Go()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-snap"); if (i < 0 || i + 1 >= a.Length || !float.TryParse(a[i + 1], out float seconds)) return;
            var s = new GameObject("화면 찍기").AddComponent<Snap>(); DontDestroyOnLoad(s.gameObject); s.every = Mathf.Max(.5f, seconds); s.folder = Path.Combine(Application.dataPath, "../snap"); Directory.CreateDirectory(s.folder); s.next = Time.unscaledTime + 4f;
        }

        void Update()
        {
            if (Time.unscaledTime < next || Loading.Busy) return; next = Time.unscaledTime + every;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}_{count++:000}.png"));
        }
    }
}
