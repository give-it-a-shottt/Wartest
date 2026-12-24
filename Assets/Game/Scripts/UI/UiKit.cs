using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>코드로 화면을 만드는 작은 도구.</summary>
    public static class UiKit
    {
        [NoAutoStaticsCleanup] static Font font;
        /// 함께 배포해도 되는 글꼴(노토 산스 KR, OFL)을 게임 안에 넣어 쓴다. 없으면 윈도우의 글꼴로 대신한다.
        public static Font Font => font != null ? font : font = Resources.Load<Font>("NotoSansKR-Medium") is { } own ? own : Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32);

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
            var text = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Words>();
            text.font = Font; text.fontSize = fontSize; text.alignment = align; text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>설정의 자막 크기를 따르게 한다.</summary>
        public static Text Subtitle(Text text) { (text as Words)?.Subtitle(); return text; }

        public static Text Shadowed(Text text)
        {
            var s = text.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, .85f); s.effectDistance = new Vector2(2, -2);
            return text;
        }
    }
}
