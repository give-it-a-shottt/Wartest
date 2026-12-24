using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>해낸 일을 알리는 작은 띠. 오른쪽에서 들어와 몇 초 머물다 나간다. 여럿이면 아래로 쌓인다.</summary>
    public class FeatBanner : MonoBehaviour
    {
        RectTransform box; CanvasGroup group; float born; const float Stay = 6f;

        public static void Show(Feats.Feat feat)
        {
            int below = FindObjectsByType<FeatBanner>(FindObjectsInactive.Exclude).Length; var b = new GameObject("기록 알림").AddComponent<FeatBanner>(); DontDestroyOnLoad(b.gameObject); b.Fill(feat, below);
        }

        void Fill(Feats.Feat feat, int below)
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 90; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            var paper = new Color(.93f, .91f, .85f); var amber = new Color(.96f, .74f, .38f); born = Time.unscaledTime + below * .35f;
            box = UiKit.Rect(transform, "띠", new Vector2(1, 1), new Vector2(0, -150 - below * 104), new Vector2(620, 92)); group = box.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; UiKit.Fill(box, "바탕", new Color(.05f, .05f, .05f, .78f)); UiKit.Box(box, "줄", new Vector2(0, .5f), Vector2.zero, new Vector2(5, 92), amber);
            UiKit.Label(box, "이름", new Vector2(0, 1), new Vector2(28, -10), new Vector2(570, 36), 28, TextAnchor.MiddleLeft, amber).text = feat.name; UiKit.Label(box, "설명", new Vector2(0, 1), new Vector2(28, -48), new Vector2(570, 32), 21, TextAnchor.MiddleLeft, paper).text = feat.text; SoundBank.Play2D(SoundId.PhoneTap, .5f);
        }

        void Update()
        {
            float t = Time.unscaledTime - born; if (t > Stay + .6f) { Destroy(gameObject); return; } float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .45f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((Stay + .5f - t) / .5f)); group.alpha = k; box.anchoredPosition = new Vector2(Mathf.Lerp(80f, -36f, k), box.anchoredPosition.y);
        }
    }
}
