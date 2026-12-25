using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>글줄로 된 메뉴. 마우스, 키보드(위아래, Enter), 게임패드로 고른다. 제목 화면과 일시정지, 결과 화면이 함께 쓴다.</summary>
    public class Menu : MonoBehaviour
    {
        public class Item { public Func<string> text, value; public Action pick; public Action<int> change; public bool dim; public Item(string t, Action p) { text = () => t; pick = p; } public Item(Func<string> t, Action<int> c) { text = t; change = c; } /* 이름과 값을 줄 맞춰 적는다 */ public Item(string t, Func<string> v, Action<int> c) { text = () => t; value = v; change = c; } }

        static readonly Color Paper = new Color(.93f, .91f, .85f), Amber = new Color(.96f, .74f, .38f);
        readonly List<Item> items = new List<Item>(); readonly List<Text> rows = new List<Text>(), values = new List<Text>(); Action<string> grab; float column; Vector2 home;
        /// <summary>줄들이 쓸 수 있는 높이. 줄이 아주 많으면 lift만큼 위로 올라가 자리를 더 얻는다.</summary>
        public float room = 620f, lift; public bool Raised { get; private set; } readonly Stack<(List<Item>, string)> above = new Stack<(List<Item>, string)>(); Text heading; Image mark; RectTransform box; float step, born; int at; TextAnchor align; Vector2 anchor; Vector2 lastMouse; int size; public CanvasGroup Group { get; private set; }

        public static Menu Open(Transform canvas, Vector2 anchor, Vector2 position, TextAnchor align, int size = 38)
        {
            var r = UiKit.Rect(canvas, "메뉴", anchor, position, new Vector2(900, 700)); var m = r.gameObject.AddComponent<Menu>(); m.box = r; m.align = align; m.anchor = anchor; m.size = size; m.step = size * 1.62f; m.home = position; m.Group = r.gameObject.AddComponent<CanvasGroup>();
            m.heading = UiKit.Shadowed(UiKit.Label(r, "제목", new Vector2(anchor.x, 1), new Vector2(0, 0), new Vector2(900, 50), Mathf.RoundToInt(size * .66f), align, new Color(Paper.r, Paper.g, Paper.b, .65f))); m.mark = UiKit.Box(r, "고른 줄", new Vector2(anchor.x, 1), Vector2.zero, new Vector2(4, size * 1.05f), Amber); return m;
        }

        /// <summary>줄을 채운다. sub이면 뒤로 가기로 앞의 메뉴로 돌아온다.</summary>
        public void Set(string title, List<Item> list, bool sub = false)
        {
            if (sub) above.Push((new List<Item>(items), heading.text)); else above.Clear(); Fill(title, list);
        }
        void Fill(string title, List<Item> list) { items.Clear(); items.AddRange(list); heading.text = title; at = Mathf.Max(0, items.FindIndex(i => !i.dim)); foreach (var r in rows) Destroy(r.gameObject); foreach (var r in values) if (r != null) Destroy(r.gameObject); rows.Clear(); values.Clear(); grab = null;
            // 줄이 많으면 화면을 넘지 않게 줄인다
            Raised = lift > 0f && items.Count > 9; box.anchoredPosition = home + new Vector2(0, Raised ? lift : 0f); step = Mathf.Min(size * 1.62f, (Raised ? room + lift : room) / (items.Count + 1.2f)); int tall = Mathf.RoundToInt(step / 1.62f); column = tall * 9.5f;
            for (int i = 0; i < items.Count; i++)
            {
                rows.Add(UiKit.Shadowed(UiKit.Label(box, "줄", new Vector2(anchor.x, 1), new Vector2(0, -(i + 1.15f) * step), new Vector2(1500, step), tall, align, Paper)));
                values.Add(items[i].value == null ? null : UiKit.Shadowed(UiKit.Label(box, "값", new Vector2(anchor.x, 1), new Vector2(column, -(i + 1.15f) * step), new Vector2(900, step), tall, align, Paper)));
            }
            born = Time.unscaledTime;
        }
        /// <summary>다음에 누르는 키 하나를 받는다.</summary>
        public void Grab(Action<string> give) { grab = give; born = Time.unscaledTime; }
        public bool Back() { if (above.Count == 0) return false; var (list, title) = above.Pop(); Fill(title, list); return true; }

        void Update()
        {
            if (items.Count == 0 || Loading.Busy || LetterView.On) return; if (grab != null) { string path = Time.unscaledTime - born > .1f ? Keys.Pressed() : null; if (path != null) { var give = grab; grab = null; born = Time.unscaledTime; SoundBank.Play2D(SoundId.PhoneTap, .4f); give(path); } Draw(); return; } var mouse = Mouse.current; var key = Keyboard.current; var pad = Gamepad.current; int side = 0; bool pick = false, click = false;
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue(); bool over = false; for (int i = 0; i < rows.Count; i++) if (!items[i].dim && RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, p) && Reach(rows[i], values[i], p)) { over = true; if ((p - lastMouse).sqrMagnitude > 1f || mouse.leftButton.wasPressedThisFrame) Select(i); } lastMouse = p; if (over && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - born > .15f) click = true; if (over && mouse.rightButton.wasPressedThisFrame) side = -1;
            }
            if (key != null) { if (key.downArrowKey.wasPressedThisFrame || key.sKey.wasPressedThisFrame) Step(1); if (key.upArrowKey.wasPressedThisFrame || key.wKey.wasPressedThisFrame) Step(-1); if (key.leftArrowKey.wasPressedThisFrame || key.aKey.wasPressedThisFrame) side = -1; if (key.rightArrowKey.wasPressedThisFrame || key.dKey.wasPressedThisFrame) side = 1; pick |= key.enterKey.wasPressedThisFrame || key.numpadEnterKey.wasPressedThisFrame; }
            if (pad != null) { if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) Step(1); if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) Step(-1); if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) side = -1; if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) side = 1; pick |= pad.buttonSouth.wasPressedThisFrame; if (pad.buttonEast.wasPressedThisFrame) Back(); }
            var it = items[at]; if (Time.unscaledTime - born > .15f) { if (click && it.change != null) side = Side(at, lastMouse); else if (pick && it.change != null) side = 1; if (side != 0 && it.change != null) { SoundBank.Play2D(SoundId.PhoneTap, .3f); it.change(side); } else if ((click || pick) && it.pick != null && !it.dim) { SoundBank.Play2D(SoundId.PhoneTap, .4f); it.pick(); if (this == null || items.Count == 0) return; } }
            Draw();
        }
        void Draw()
        {
            for (int i = 0; i < rows.Count && i < items.Count; i++) { bool on = i == at; var t = rows[i]; t.text = items[i].text(); var c = items[i].dim ? new Color(Paper.r, Paper.g, Paper.b, .28f) : on ? Amber : new Color(Paper.r, Paper.g, Paper.b, .82f); t.color = Color.Lerp(t.color, c, Time.unscaledDeltaTime * 14f); float x = on && align == TextAnchor.MiddleLeft ? 14f : 0f; var rt = t.rectTransform; rt.anchoredPosition = new Vector2(Mathf.Lerp(rt.anchoredPosition.x, x, Time.unscaledDeltaTime * 14f), rt.anchoredPosition.y); if (values[i] != null) { values[i].text = items[i].value(); values[i].color = t.color; } }
            mark.enabled = align == TextAnchor.MiddleLeft; mark.rectTransform.anchoredPosition = new Vector2(-14f, Mathf.Lerp(mark.rectTransform.anchoredPosition.y, -(at + 1.15f) * step - (step - mark.rectTransform.sizeDelta.y) * .5f, Time.unscaledDeltaTime * 18f));
        }
        /// 글자가 있는 쪽 가까이에 있을 때만 고른다
        bool Reach(Text t, Text v, Vector2 p) { RectTransformUtility.ScreenPointToLocalPointInRectangle(t.rectTransform, p, null, out var l); float w = Mathf.Max(260f, v != null ? column + v.preferredWidth + 60f : t.preferredWidth + 60f); var r = t.rectTransform.rect; return align == TextAnchor.MiddleLeft ? l.x < r.xMin + w : align == TextAnchor.MiddleCenter ? Mathf.Abs(l.x - r.center.x) < w * .5f : l.x > r.xMax - w; }
        /// <summary>값의 왼쪽(‹)을 누르면 줄고, 오른쪽(›)이나 이름을 누르면 는다.</summary>
        public int Side(int i, Vector2 p)
        {
            var v = values[i]; if (v == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(v.rectTransform, p, null, out var l)) return 1; var r = v.rectTransform.rect; float w = v.preferredWidth, left = align == TextAnchor.MiddleLeft ? r.xMin : align == TextAnchor.MiddleCenter ? r.center.x - w * .5f : r.xMax - w; return l.x > left - 30f && l.x < left + w * .5f ? -1 : 1;
        }
        void Select(int i) { if (i == at) return; at = i; SoundBank.Play2D(SoundId.PhoneTap, .08f); }
        void Step(int d) { for (int k = 0; k < items.Count; k++) { at = (at + d + items.Count) % items.Count; if (!items[at].dim) break; } SoundBank.Play2D(SoundId.PhoneTap, .08f); }

        // ---------------------------------------------------------------- 설정
        /// <summary>제목 화면과 일시정지에서 함께 쓰는 설정.</summary>
        public static List<Item> Settings(Menu m, PlayerInputs inputs)
        {
            static string Bar(float v) { int n = Mathf.RoundToInt(v * 10f); return new string('■', n) + new string('□', 10 - n); }
            return new List<Item>
            {
                new Item("난이도", () => $"‹  {Flow.Levels[Flow.Data.level]}  ›", d => { Flow.Data.level = (Flow.Data.level + d + 3) % 3; Flow.Write(); }),
                new Item("언어 / Language", () => $"‹  {Lang.Names[Lang.Now]}  ›", d => Lang.Now += d),
                new Item("소리", () => Bar(Options.Volume), d => Options.Volume += d * .1f),
                new Item("음악", () => Bar(Options.Music), d => Options.Music += d * .1f),
                new Item("마우스 감도", () => $"‹  {Options.Sensitivity * 100f:0.0}  ›", d => { Options.Sensitivity *= d > 0 ? 1.12f : 1f / 1.12f; if (inputs != null) inputs.mouseSensitivity = Options.Sensitivity; }),
                new Item("마우스 위아래", () => Options.Flip ? "‹  반대로  ›" : "‹  그대로  ›", _ => Options.Flip = !Options.Flip),
                new Item("내다보기", () => Options.Peek ? "‹  겨누면 저절로  ›" : "‹  끔  ›", _ => Options.Peek = !Options.Peek),
                new Item("길 안내", () => Options.Guide ? "‹  켬  ›" : "‹  끔  ›", _ => Options.Guide = !Options.Guide),
                new Item("시야각", () => $"‹  {Options.Fov:0}°  ›", d => { Options.Fov += d * 3f; if (inputs != null) inputs.GetComponent<PlayerController>().baseFov = Options.Fov; }),
                new Item("화면 흔들림", () => $"‹  {Mathf.RoundToInt(Options.Shake * 100f)}%  ›", d => Options.Shake += d * .25f),
                new Item("자막 크기", () => Options.Subtitle > 1.3f ? "‹  아주 크게  ›" : Options.Subtitle > 1.1f ? "‹  크게  ›" : "‹  보통  ›", d => Options.Subtitle += d * .2f),
                Finish.Row(),
                new Item("그림 품질", () => $"‹  {Options.QualityName}  ›", d => Options.Quality += d),
                new Item("화면", () => Screen.fullScreen ? "‹  전체 화면  ›" : "‹  창  ›", _ => Options.ToggleWindow()),
                new Item("키 바꾸기", () => m.Set("바꿀 줄을 고르고 새 키를 누른다.", Bindings(m), true)),
                new Item("뒤로", () => m.Back()),
            };
        }

        /// <summary>키 바꾸기: 줄을 고르면 다음에 누르는 키가 그 일을 맡는다. 이미 쓰는 키면 서로 맞바뀐다.</summary>
        static List<Item> Bindings(Menu m)
        {
            Keys.Key wait = null; var list = new List<Item>(); foreach (var key in Keys.All) { var k = key; list.Add(new Item(k.label, () => wait == k ? "‹  새 키를 누르세요  ›" : k.Tag, null) { pick = () => { wait = k; m.Grab(path => { wait = null; Keys.Give(k, path); }); } }); }
            list.Add(new Item("처음 키로 되돌린다", Keys.Reset)); list.Add(new Item("뒤로", () => m.Back())); return list;
        }
    }

    /// <summary>어두운 바탕 위의 메뉴 한 장. 일시정지와 미션 결과가 쓴다.</summary>
    public class Panel : MonoBehaviour
    {
        public Menu menu; Image back; float dim, alpha; Text title;
        public static Panel Open(string name, float dim, Vector2 anchor, Vector2 position, TextAnchor align, int size = 38)
        {
            var g = new GameObject("메뉴 화면"); var p = g.AddComponent<Panel>(); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 60; var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; p.dim = dim;
            p.back = UiKit.Fill(g.transform, "바탕", Color.clear); if (!string.IsNullOrEmpty(name)) { p.title = UiKit.Shadowed(UiKit.Label(g.transform, "제목", anchor, position + new Vector2(0, 110), new Vector2(900, 90), 58, align, new Color(.93f, .91f, .85f))); } p.menu = Menu.Open(g.transform, anchor, position, align, size); if (anchor.y > .4f) p.menu.room = 860f; return p;
        }
        void Update() { alpha = Mathf.MoveTowards(alpha, dim, Time.unscaledDeltaTime * 6f); back.color = new Color(.02f, .02f, .025f, alpha); }
        public void Close() { Destroy(gameObject); }
    }

    /// <summary>이 PC에 기억하는 설정.</summary>
    public static class Options
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Apply() { AudioListener.volume = Volume; ApplyQuality(); }
        public static float Volume { get => PlayerPrefs.GetFloat("wayhome.volume", 1f); set { PlayerPrefs.SetFloat("wayhome.volume", Mathf.Round(Mathf.Clamp01(value) * 10f) / 10f); AudioListener.volume = Volume; } }
        public static float Music { get => PlayerPrefs.GetFloat("wayhome.music", .8f); set => PlayerPrefs.SetFloat("wayhome.music", Mathf.Round(Mathf.Clamp01(value) * 10f) / 10f); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("wayhome.sensitivity", .08f); set => PlayerPrefs.SetFloat("wayhome.sensitivity", Mathf.Clamp(value, .01f, .5f)); }
        public static float Fov { get => PlayerPrefs.GetFloat("wayhome.fov", 72f); set => PlayerPrefs.SetFloat("wayhome.fov", Mathf.Clamp(value, 60f, 96f)); }
        /// <summary>0 낮음, 1 보통, 2 높음: 그리는 해상도의 비율</summary>
        public static int Quality { get => PlayerPrefs.GetInt("wayhome.quality", 2); set { PlayerPrefs.SetInt("wayhome.quality", (value + 3) % 3); ApplyQuality(); } }
        /// <summary>자막 크기 (1, 1.2, 1.4배)</summary>
        public static float Subtitle { get => PlayerPrefs.GetFloat("wayhome.subtitle", 1f); set { PlayerPrefs.SetFloat("wayhome.subtitle", value > 1.5f ? 1f : value < .9f ? 1.4f : Mathf.Round(value * 5f) / 5f); Lang.Refresh(); } }
        /// <summary>폭발에 화면이 흔들리는 정도 (0~1)</summary>
        public static float Shake { get => PlayerPrefs.GetFloat("wayhome.shake", 1f); set => PlayerPrefs.SetFloat("wayhome.shake", value > 1.1f ? 0f : value < -.1f ? 1f : value); }
        public static bool Flip { get => PlayerPrefs.GetInt("wayhome.flip", 0) == 1; set => PlayerPrefs.SetInt("wayhome.flip", value ? 1 : 0); }
        /// <summary>엄폐물 옆에서 겨누면 몸을 저절로 기울인다</summary>
        public static bool Peek { get => PlayerPrefs.GetInt("wayhome.peek", 1) == 1; set => PlayerPrefs.SetInt("wayhome.peek", value ? 1 : 0); }
        /// <summary>목적지와 가까운 물건을 화면에 표시한다</summary>
        public static bool Guide { get => PlayerPrefs.GetInt("wayhome.guide", 1) == 1; set => PlayerPrefs.SetInt("wayhome.guide", value ? 1 : 0); }
        public static string QualityName => Quality == 0 ? "가볍게" : Quality == 1 ? "보통" : "선명하게";
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] static float native = -1f;
        static void ApplyQuality() { var a = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; if (a == null) return; if (native < 0f) native = a.renderScale; if (Application.isEditor) return; a.renderScale = native * (Quality == 0 ? .70f : Quality == 1 ? .85f : 1f); }
        /// <summary>창으로 하기를 골랐는가</summary>
        public static bool Window { get => PlayerPrefs.GetInt("wayhome.window", 0) == 1; private set => PlayerPrefs.SetInt("wayhome.window", value ? 1 : 0); }
        public static void ToggleWindow() { Window = Screen.fullScreen; if (Screen.fullScreen) Screen.SetResolution(Display.main.systemWidth * 3 / 4, Display.main.systemHeight * 3 / 4, false); else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow); }
    }
}
