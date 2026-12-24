using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>밀린 메시지가 쏟아지는 화면: 오른쪽에 알림이 하나씩 쌓이고, 오래된 것은 위로 밀려 옅어진다.</summary>
    public class Inbox : MonoBehaviour
    {
        const float Wide = 560f; static Inbox live; readonly List<(RectTransform at, CanvasGroup group, float high, float born)> cards = new(); float fade = 1f, gone = float.MaxValue;
        static Inbox I { get { if (live != null) return live; live = new GameObject("밀린 메시지").AddComponent<Inbox>(); var c = live.gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 45; var s = live.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; return live; } }

        /// <summary>알림 하나를 띄운다. 휴대폰의 메시지 목록에도 남는다.</summary>
        public static void Add(string sender, string time, string body, bool alert = false)
        {
            var i = I; i.gone = float.MaxValue; int lines = 0; foreach (string l in body.Split('\n')) lines += 1 + (l.Length - 1) / 23; float high = 62f + 31f * lines; var root = UiKit.Rect(i.transform, "알림", new Vector2(1, 0), new Vector2(-64, 190), new Vector2(Wide, high)); root.pivot = new Vector2(1, 0); var g = root.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f;
            UiKit.Fill(root, "바탕", alert ? new Color(.20f, .10f, .07f, .92f) : new Color(.07f, .085f, .10f, .90f)); var bar = UiKit.Box(root, "띠", new Vector2(0, .5f), Vector2.zero, new Vector2(5, high), alert ? new Color(.95f, .45f, .25f) : new Color(.93f, .72f, .38f)); bar.rectTransform.pivot = new Vector2(0, .5f);
            var from = UiKit.Label(root, "보낸 사람", new Vector2(0, 1), new Vector2(24, -12), new Vector2(330, 32), 23, TextAnchor.MiddleLeft, alert ? new Color(1f, .66f, .46f) : new Color(.93f, .72f, .38f)); from.text = sender; var when = UiKit.Label(root, "때", new Vector2(1, 1), new Vector2(-20, -12), new Vector2(220, 32), 20, TextAnchor.MiddleRight, new Color(.62f, .66f, .67f)); when.text = time;
            var text = UiKit.Label(root, "글", new Vector2(0, 1), new Vector2(24, -46), new Vector2(Wide - 44, high - 50), 25, TextAnchor.UpperLeft, new Color(.93f, .93f, .90f)); text.text = body; text.horizontalOverflow = HorizontalWrapMode.Wrap; i.cards.Add((root, g, high, Time.time)); PlayerRig.Instance.phone.Receive(new PhoneMessage { sender = sender, time = time, body = body });
        }
        /// <summary>모두 거둔다.</summary>
        public static void Clear(float after = 0f) { if (live != null) live.gone = Mathf.Min(live.gone, Time.time + after); }

        void Update()
        {
            if (Time.time > gone) { fade = Mathf.MoveTowards(fade, 0f, Time.deltaTime / .9f); if (fade <= 0f) { Destroy(gameObject); return; } }
            float y = 170f; for (int k = cards.Count - 1; k >= 0; k--)
            {
                var c = cards[k]; float t = Mathf.Clamp01((Time.time - c.born) / .32f), ease = 1f - Mathf.Pow(1f - t, 3f); int age = cards.Count - 1 - k; Vector2 want = new(-64f + 46f * (1f - ease), y); c.at.anchoredPosition = t < 1f && age == 0 ? want : Vector2.Lerp(c.at.anchoredPosition, want, 1f - Mathf.Exp(-11f * Time.deltaTime)); c.group.alpha = ease * fade * Mathf.Clamp01((900f - y) / 190f); y += c.high + 12f; if (y > 1100f && age > 6) { Destroy(c.at.gameObject); cards.RemoveAt(k); }
            }
        }
        void OnDestroy() { if (live == this) live = null; }
    }
}
