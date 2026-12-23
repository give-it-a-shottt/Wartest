using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>코드로 화면을 만드는 작은 도구.</summary>
    public static class UiKit
    {
        [NoAutoStaticsCleanup] static Font font;
        /// 프로토타입은 윈도우에 있는 글꼴을 쓴다. 출시 전에 배포 가능한 글꼴을 넣어야 한다.
        public static Font Font => font != null ? font : font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Arial" }, 32);

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.gameObject.layer = parent.gameObject.layer;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Fill(Transform parent, string name, Color color)
        {
            var image = Box(parent, name, Vector2.zero, Vector2.zero, Vector2.zero, color);
            image.rectTransform.anchorMax = Vector2.one;
            return image;
        }

        public static Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var text = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Text>();
            text.font = Font; text.fontSize = fontSize; text.alignment = align; text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Text Shadowed(Text text)
        {
            var s = text.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, .85f); s.effectDistance = new Vector2(2, -2);
            return text;
        }
    }
}
