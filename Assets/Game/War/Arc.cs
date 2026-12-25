using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>수류탄을 겨누는 동안 날아갈 길을 점으로, 터질 자리를 고리로 보여 준다.</summary>
    [DefaultExecutionOrder(200)]
    public class Arc : MonoBehaviour
    {
        const int Path = 46, Ring = 30; static readonly Color Amber = new(1f, .90f, .46f), Red = new(.98f, .32f, .22f);
        readonly Image[] dots = new Image[Path + Ring]; Text far; Canvas canvas; PlayerRig rig; Vector3 from, speed; bool on;

        public static Arc Make(PlayerRig rig)
        {
            var a = new GameObject("던질 길").AddComponent<Arc>(); a.rig = rig; a.canvas = a.gameObject.AddComponent<Canvas>(); a.canvas.renderMode = RenderMode.ScreenSpaceOverlay; a.canvas.sortingOrder = -4; var s = a.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            var disc = Disc(); for (int i = 0; i < a.dots.Length; i++) { a.dots[i] = UiKit.Box(a.transform, "점", Vector2.zero, Vector2.zero, new Vector2(8, 8), Amber); a.dots[i].sprite = disc; var edge = a.dots[i].gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0, 0, 0, .55f); edge.effectDistance = new Vector2(1.5f, 1.5f); } a.far = UiKit.Shadowed(UiKit.Label(a.transform, "거리", Vector2.zero, Vector2.zero, new Vector2(200, 30), 22, TextAnchor.MiddleCenter, Amber)); a.canvas.enabled = false; return a;
        }
        static Sprite Disc() { const int n = 32; var t = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((15f - new Vector2(x - 15.5f, y - 15.5f).magnitude) * .7f))); t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f)); }

        public void Show(Vector3 from, Vector3 speed) { this.from = from; this.speed = speed; on = true; }
        public void Hide() { on = false; canvas.enabled = false; }

        void LateUpdate()
        {
            if (!on) return; canvas.enabled = true; var cam = rig.controller.cam; Vector3 p = from, v = speed; bool landed = false, still = false; int n = 0;
            // 실제로 던졌을 때와 같은 셈으로 터질 때까지 미리 굴려 본다
            for (int i = 0; i < 165 && !still; i++) { if (Grenade.Move(ref p, ref v, .02f, ref still, out _)) landed = true; if (!landed && i % 2 == 1 && i > 4 && n < Path) Put(n++, p, .055f, Amber, .92f); }
            while (n < Path) dots[n++].enabled = false; float d = Vector3.Distance(p, rig.transform.position); bool near = d < Grenade.Radius; Color c = near ? Red : Amber;
            for (int k = 0; k < Ring; k++) { float a = k * Mathf.PI * 2f / Ring; Vector3 q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Grenade.Reach; if (Field.I != null) { float h = Field.I.Height(q); if (Mathf.Abs(h - p.y) < 2.5f) q.y = h + .05f; } Put(Path + k, q, .13f, c, .75f); }
            Vector3 s = cam.WorldToViewportPoint(p); far.enabled = s.z > .3f; if (far.enabled) { far.rectTransform.anchorMin = far.rectTransform.anchorMax = new Vector2(s.x, s.y); far.rectTransform.anchoredPosition = new Vector2(0f, 26f); far.text = near ? $"너무 가깝다  {d:0} m" : $"{d:0} m"; far.color = c; }

            void Put(int k, Vector3 at, float wide, Color tint, float alpha)
            {
                Vector3 w = cam.WorldToViewportPoint(at); var dot = dots[k]; dot.enabled = w.z > .3f; if (!dot.enabled) return; float px = Mathf.Clamp(wide / w.z / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 540f, 7f, 15f); dot.rectTransform.sizeDelta = new Vector2(px, px); dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(w.x, w.y); tint.a = alpha; dot.color = tint;
            }
        }
    }
}
