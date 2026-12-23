using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>글 뒤에 까는 어두운 판. 밝은 하늘이나 흰 담 앞에서도 글이 읽힌다. 크기는 글이 바뀔 때만 다시 잰다.</summary>
    public class Plate
    {
        const float Side = 24f, Rim = 13f;      // 글 둘레로 더 까는 폭
        const int Soft = 22;                    // 가장자리가 흐려지는 폭
        [NoAutoStaticsCleanup] static Sprite soft;

        readonly Text text;
        readonly Image image;
        readonly float above;
        string shown; float scale;

        /// <param name="above">글 위로 더 덮을 높이 (제목 줄)</param>
        public Plate(Text text, float alpha = .62f, float above = 0f)
        {
            this.text = text; this.above = above;
            var at = text.rectTransform;
            image = Area(at.parent, text.name + " 바탕", at.pivot, at.anchoredPosition, Vector2.zero, alpha);
            image.transform.SetSiblingIndex(at.GetSiblingIndex());      // 글보다 먼저 그린다
        }

        /// <summary>글과 함께 켜고 끄고, 글이 바뀌면 크기를 맞춘다.</summary>
        public void Follow()
        {
            bool on = text.enabled && text.text.Length > 0;
            if (image.enabled != on) image.enabled = on;
            if (!on || (text.text == shown && scale == text.pixelsPerUnit)) return;      // 창 크기가 바뀌어도 다시 잰다
            shown = text.text; scale = text.pixelsPerUnit;
            var at = text.rectTransform; Vector2 pivot = at.pivot;
            float width = Mathf.Min(text.preferredWidth, at.rect.width);
            image.rectTransform.sizeDelta = new Vector2(width + Side * 2f, text.preferredHeight + above + Rim * 2f);
            image.rectTransform.anchoredPosition = at.anchoredPosition + new Vector2((pivot.x * 2f - 1f) * Side, (pivot.y * 2f - 1f) * Rim + above);
        }

        /// <summary>크기가 정해진 판.</summary>
        public static Image Area(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float alpha = .62f)
        {
            var image = UiKit.Box(parent, name, anchor, position, size, new Color(.012f, .015f, .018f, alpha));
            image.sprite = soft != null ? soft : soft = SoftSprite();
            image.type = Image.Type.Sliced;
            return image;
        }

        static Sprite SoftSprite()
        {
            const int n = Soft * 2 + 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "글 바탕" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - n * .5f) - 2f), dy = Mathf.Max(0f, Mathf.Abs(y + .5f - n * .5f) - 2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Sqrt(dx * dx + dy * dy) / Soft)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * Soft);
        }
    }
}
