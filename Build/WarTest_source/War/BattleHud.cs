using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>시험 전투의 화면 정보: 양편의 남은 병력, 전선의 자리, 내가 쓰러뜨린 수, 고른 무기, 저격 조준경.</summary>
    public class BattleHud : MonoBehaviour
    {
        static readonly Color Paper = new Color(.93f, .91f, .85f), Dim = new Color(.93f, .91f, .85f, .62f), Blue = new Color(.42f, .70f, .95f), Red = new Color(.90f, .33f, .22f), Amber = new Color(.96f, .70f, .30f);
        Text ours, theirs, kills, note; Text[] roles; Image ourBar, theirBar; RectTransform front; CanvasGroup scope; float mark, noteUntil; int shown = -1;

        void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -1; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            Scope(); var top = new Vector2(.5f, 1); Plate.Area(transform, "바탕", top, new Vector2(0, -22), new Vector2(800, 118), .5f);
            UiKit.Shadowed(UiKit.Label(transform, "아군 이름", top, new Vector2(-300, -36), new Vector2(120, 34), 24, TextAnchor.MiddleLeft, Dim)).text = "아군"; UiKit.Shadowed(UiKit.Label(transform, "적 이름", top, new Vector2(300, -36), new Vector2(120, 34), 24, TextAnchor.MiddleRight, Dim)).text = "적";
            ours = UiKit.Shadowed(UiKit.Label(transform, "아군", top, new Vector2(-116, -32), new Vector2(200, 46), 40, TextAnchor.MiddleRight, Paper)); theirs = UiKit.Shadowed(UiKit.Label(transform, "적", top, new Vector2(116, -32), new Vector2(200, 46), 40, TextAnchor.MiddleLeft, Paper));
            Color back = new Color(0, 0, 0, .5f); var a = UiKit.Box(transform, "아군 바탕", top, new Vector2(-186, -84), new Vector2(340, 10), back); ourBar = UiKit.Box(a.transform, "아군 막대", new Vector2(1, .5f), Vector2.zero, new Vector2(340, 10), Blue); var b = UiKit.Box(transform, "적 바탕", top, new Vector2(186, -84), new Vector2(340, 10), back); theirBar = UiKit.Box(b.transform, "적 막대", new Vector2(0, .5f), Vector2.zero, new Vector2(340, 10), Red);
            var line = UiKit.Box(transform, "전선", top, new Vector2(0, -108), new Vector2(712, 4), back); front = UiKit.Box(line.transform, "전선 자리", new Vector2(.5f, .5f), Vector2.zero, new Vector2(6, 18), Paper).rectTransform;
            kills = UiKit.Shadowed(UiKit.Label(transform, "처치", Vector2.one, new Vector2(-60, -44), new Vector2(360, 60), 40, TextAnchor.MiddleRight, Paper)); note = UiKit.Shadowed(UiKit.Label(transform, "안내", top, new Vector2(0, -150), new Vector2(1100, 40), 28, TextAnchor.MiddleCenter, Amber));
            var all = Roles.I.roles; roles = new Text[all.Length]; for (int i = 0; i < all.Length; i++) roles[i] = UiKit.Shadowed(UiKit.Label(transform, "무기 " + all[i].name, new Vector2(1, 0), new Vector2(-60, 208 + (all.Length - 1 - i) * 38), new Vector2(260, 36), 26, TextAnchor.MiddleRight, Dim)); Roles.I.Changed += Choose; Choose();
            // 레이더의 지도는 미션 1의 것이라 이 싸움터에서는 감춘다
            foreach (var r in FindFirstObjectByType<Hud>().GetComponentsInChildren<RectTransform>(true)) if (r.name == "레이더") r.gameObject.SetActive(false);
            Battle.I.PlayerKill += _ => { mark = 1; if (Battle.I.Kills % 5 == 0) Tell($"{Battle.I.Kills}명째. 곁의 분대가 힘을 얻어 앞으로 나아갑니다", 4f); };
            if (!System.Linq.Enumerable.Contains(System.Environment.GetCommandLineArgs(), "-perf")) Hud.Hint("[1] 소총   [2] 저격   [3] 기관총      앞쪽 골짜기가 전선입니다", 14f);
        }

        public void Tell(string text, float seconds) { note.text = text; noteUntil = Time.time + seconds; }
        void Choose() { for (int i = 0; i < roles.Length; i++) { bool on = i == Roles.I.Current; roles[i].text = $"{Roles.I.roles[i].name}   {i + 1}"; roles[i].color = on ? Paper : new Color(Dim.r, Dim.g, Dim.b, .42f); roles[i].fontSize = on ? 30 : 24; } }

        /// 조준경: 가운데만 뚫린 검은 막과 십자선
        void Scope()
        {
            var root = UiKit.Rect(transform, "조준경", Vector2.zero, Vector2.zero, Vector2.zero); root.anchorMax = Vector2.one; scope = root.gameObject.AddComponent<CanvasGroup>(); scope.alpha = 0; const int N = 512; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float r = new Vector2(x + .5f - N / 2, y + .5f - N / 2).magnitude / (N / 2); px[y * N + x] = new Color32(3, 3, 4, (byte)(255 * Mathf.Clamp01(Mathf.SmoothStep(0, 1, (r - .80f) / .16f) * .55f + Mathf.Clamp01((r - .955f) * 60f)))); } tex.SetPixels32(px); tex.Apply();
            var mid = new Vector2(.5f, .5f); UiKit.Box(root, "구멍", mid, Vector2.zero, new Vector2(1080, 1080), Color.white).sprite = Sprite.Create(tex, new Rect(0, 0, N, N), mid); Color ink = new Color(.02f, .02f, .02f, .92f);
            UiKit.Box(root, "왼쪽 막", mid, new Vector2(-540 - 700, 0), new Vector2(1402, 1100), new Color32(3, 3, 4, 255)); UiKit.Box(root, "오른쪽 막", mid, new Vector2(540 + 700, 0), new Vector2(1402, 1100), new Color32(3, 3, 4, 255));
            foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.down, Vector2.up }) { bool flat = d.x != 0; UiKit.Box(root, "가는 선", mid, d * 100, flat ? new Vector2(180, 1.6f) : new Vector2(1.6f, 180), ink); if (d != Vector2.up) UiKit.Box(root, "굵은 선", mid, d * 355, flat ? new Vector2(330, 5) : new Vector2(5, 330), ink); }
            for (int k = 1; k <= 4; k++) UiKit.Box(root, "눈금", mid, new Vector2(0, -k * 38), new Vector2(22 - k * 2, 1.6f), ink);
        }

        void LateUpdate()
        {
            var w = Battle.I; if (w == null) return; int a = w.Alive(0), b = w.Alive(1); if (Time.frameCount % 6 == 0) { ours.text = a.ToString("N0"); theirs.text = b.ToString("N0"); } float full = w.squadsPerSide * War.PerSquad;
            ourBar.rectTransform.sizeDelta = new Vector2(340 * a / full, 10); theirBar.rectTransform.sizeDelta = new Vector2(340 * b / full, 10); front.anchoredPosition = new Vector2(Mathf.Lerp(front.anchoredPosition.x, Mathf.Clamp(w.Front / 150f, -1, 1) * 350f, .02f), 0);
            mark = Mathf.MoveTowards(mark, 0, Time.deltaTime * 1.5f); if (shown != w.Kills) { shown = w.Kills; kills.text = shown > 0 ? $"처치 {shown}" : ""; } kills.color = Color.Lerp(Dim, new Color(1f, .74f, .36f), mark); kills.transform.localScale = Vector3.one * (1f + mark * .16f);
            scope.alpha = Roles.I.Scoped ? 1 : 0; note.enabled = Time.time < noteUntil;
        }
    }
}
