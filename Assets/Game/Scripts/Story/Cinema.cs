using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 이야기 장면. 플레이어의 카메라를 빌려 컷을 잇고 아래에 대사를 보여 준다.
    /// Space나 왼쪽 버튼을 짧게 누르면 다음 대사로, Space를 길게 누르면 남은 장면 전체를 건너뛴다.
    /// 장면은 IEnumerator로 쓴다. 숫자를 내놓으면 그만큼(초) 기다리고, 다른 IEnumerator를 내놓으면 그것을 먼저 끝낸다.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class Cinema : MonoBehaviour
    {
        [NoAutoStaticsCleanup] public static Cinema I { get; private set; }
        public static bool Playing => I != null && I.playing;
        /// <summary>끝 장면의 마지막 화면을 결과 화면 뒤에 남겨 두었다.</summary>
        public static bool Staying => I != null && I.staying;
        /// <summary>자동 시험에서 이야기 장면을 바로 넘긴다.</summary>
        [NoAutoStaticsCleanup] public static bool Mute;

        public PlayerRig rig;
        [Tooltip("배경을 흐리는 화면 효과")] public VolumeProfile look;

        const float HoldToSkip = .9f;
        static readonly Color Paper = new Color(.93f, .91f, .85f), Amber = new Color(.93f, .72f, .38f);

        struct View { public Vector3 at, look; public float fov, roll; }
        View from, to; float moveStart, moveTime; bool eased; Transform on; Vector3 onOffset; Quaternion onTurn; Transform watch; float watchUp; float hand = 1f;

        bool playing, skipping, talking, staying; Light fill; Action end; readonly Stack<IEnumerator> script = new Stack<IEnumerator>(); float until; Func<bool> ready;
        float held, askUntil, bars, fade, fadeTo, fadeSpeed = 1f, sayUntil, cardUntil, stampUntil, stampAlpha, cardAlpha, lineAt; float quake, light = .35f;
        Volume volume; DepthOfField blur; readonly List<Renderer> hidden = new List<Renderer>();
        Image top, bottom, black, ring; Text line, card, cardRole, stamp, skip; CanvasGroup cardGroup, skipGroup; Canvas canvas;
        public string Line => playing && Time.time < sayUntil ? line.text : "";

        void Awake()
        {
            I = this; var c = gameObject.AddComponent<Canvas>(); canvas = c; c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 40; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; Transform t = transform;
            black = UiKit.Fill(t, "암전", Color.clear);
            top = Bar(t, "위 띠", 1f); bottom = Bar(t, "아래 띠", 0f);
            line = UiKit.Shadowed(UiKit.Label(t, "대사", new Vector2(.5f, 0), new Vector2(0, 46), new Vector2(1500, 90), 34, TextAnchor.LowerCenter, Paper)); line.supportRichText = true; UiKit.Subtitle(line);
            var box = UiKit.Rect(t, "이름표", new Vector2(0, 0), new Vector2(150, 190), new Vector2(700, 110)); cardGroup = box.gameObject.AddComponent<CanvasGroup>(); UiKit.Box(box, "줄", new Vector2(0, .5f), new Vector2(-22, 0), new Vector2(4, 84), Amber);
            card = UiKit.Shadowed(UiKit.Label(box, "이름", new Vector2(0, 1), new Vector2(0, -6), new Vector2(700, 56), 46, TextAnchor.MiddleLeft, Paper)); cardRole = UiKit.Shadowed(UiKit.Label(box, "하는 일", new Vector2(0, 1), new Vector2(0, -66), new Vector2(1180, 84), 27, TextAnchor.UpperLeft, new Color(Paper.r, Paper.g, Paper.b, .8f)));
            stamp = UiKit.Shadowed(UiKit.Label(t, "때와 곳", new Vector2(.5f, .5f), Vector2.zero, new Vector2(1500, 320), 38, TextAnchor.MiddleCenter, Paper)); stamp.supportRichText = true; stamp.lineSpacing = 1.35f;
            var ask = UiKit.Rect(t, "넘기기", new Vector2(1, 0), new Vector2(-60, 40), new Vector2(420, 40)); skipGroup = ask.gameObject.AddComponent<CanvasGroup>(); skipGroup.alpha = 0f; skip = UiKit.Shadowed(UiKit.Label(ask, "글", new Vector2(1, .5f), new Vector2(0, 0), new Vector2(420, 40), 22, TextAnchor.MiddleRight, new Color(Paper.r, Paper.g, Paper.b, .85f))); skip.supportRichText = true; skip.text = "<color=#EDB861>[Space]</color> 길게 눌러 건너뛰기";
            var back = UiKit.Box(ask, "진행 바탕", new Vector2(1, 0), new Vector2(0, -10), new Vector2(250, 4), new Color(1, 1, 1, .16f)); ring = UiKit.Box(back.transform, "진행", new Vector2(0, .5f), Vector2.zero, new Vector2(0, 4), Amber);
            fill = new GameObject("얼굴 보조 조명").AddComponent<Light>(); fill.transform.SetParent(transform); fill.type = LightType.Point; fill.range = 5f; fill.color = new Color(1f, .93f, .84f); fill.shadows = LightShadows.None; fill.enabled = false;
            canvas.enabled = false; volume = new GameObject("장면 흐림").AddComponent<Volume>(); volume.transform.SetParent(transform); volume.isGlobal = true; volume.priority = 50; volume.weight = 0f; if (look != null) { volume.profile = Instantiate(look); volume.profile.TryGet(out blur); }
        }
        static Image Bar(Transform t, string name, float side) { var b = UiKit.Box(t, name, new Vector2(.5f, side), Vector2.zero, new Vector2(6000, 0), Color.black); b.rectTransform.pivot = new Vector2(.5f, side); return b; }
        void OnDestroy() { if (I == this) I = null; }

        // ---------------------------------------------------------------- 시작과 끝
        /// <summary>장면을 튼다. 끝까지 보거나 건너뛰면 end를 부르고 플레이어에게 카메라를 돌려준다.</summary>
        public void Play(IEnumerator scene, Action end = null)
        {
            if (Mute) { end?.Invoke(); return; }
            this.end = end; staying = false; canvas.sortingOrder = 40; script.Clear(); script.Push(scene); playing = true; skipping = false; until = 0f; ready = null; held = 0f; askUntil = Time.time + 5f; rig.Held = true; canvas.enabled = true; Hud.Hide(true); sayUntil = cardUntil = stampUntil = 0f; line.text = ""; hand = 1f; on = watch = null; moveTime = 0f; from = to = new View { at = rig.EyePosition, look = rig.EyePosition + rig.controller.cam.transform.forward * 5f, fov = 50f };
            hidden.Clear(); foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }
        /// <summary>코루틴에서 장면이 끝나기를 기다린다.</summary>
        public IEnumerator Show(IEnumerator scene, Action end = null) { Play(scene, end); while (playing) yield return null; }

        void Finish()
        {
            playing = false; script.Clear(); foreach (var r in hidden) if (r != null) r.forceRenderingOff = false; hidden.Clear(); volume.weight = 0f; Hud.Hide(false); rig.Held = false; rig.inputs.SwallowFire(); fill.enabled = false; var e = end; end = null; e?.Invoke(); fadeTo = 0f; fadeSpeed = 1.1f;
            if (staying) { foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; rig.Held = true; fade = 1f; fadeSpeed = .45f; canvas.sortingOrder = -5; }
        }

        /// <summary>끝난 뒤에도 카메라를 돌려주지 않고 마지막 화면을 남긴다. 장면의 끝(end)에서 부른다.</summary>
        public void Stay() { if (!Mute) staying = true; }

        void Update()
        {
            if (!playing) { if (canvas.enabled) Paint(); return; }
            if (!GameSession.IsPlaying) return;
            var input = rig.inputs;
            if (input.anyDown) askUntil = Time.time + 2.5f;
            held = input.skip && !skipping ? held + Time.deltaTime : 0f;
            if (held > HoldToSkip && !skipping) { skipping = true; fadeTo = 1f; fadeSpeed = 3f; sayUntil = 0f; }
            if (skipping) { if (fade >= .999f) Finish(); Paint(); return; }
            if (talking && (input.skipTap || input.fireDown) && Time.time > lineAt + .35f) { until = 0f; sayUntil = 0f; }
            Step(); Paint();
        }

        void Step()
        {
            for (int guard = 0; guard < 200 && playing; guard++)
            {
                if (Time.time < until) return; talking = false; if (ready != null) { if (!ready()) return; ready = null; }
                if (script.Count == 0) { Finish(); return; }
                var top = script.Peek(); if (!top.MoveNext()) { script.Pop(); continue; }
                switch (top.Current) { case null: return; case float f: until = Time.time + f; break; case int n: until = Time.time + n; break; case IEnumerator e: script.Push(e); break; case Func<bool> w: ready = w; break; default: return; }
            }
        }

        void Paint()
        {
            float dt = Time.unscaledDeltaTime; bars = Mathf.MoveTowards(bars, playing || staying ? 1f : 0f, dt * 2.4f); float tall = 118f * Mathf.SmoothStep(0, 1, bars); top.rectTransform.sizeDelta = bottom.rectTransform.sizeDelta = new Vector2(6000, tall);
            fade = Mathf.MoveTowards(fade, fadeTo, dt * fadeSpeed); black.color = new Color(.015f, .015f, .02f, fade); line.enabled = playing && Time.time < sayUntil;
            cardAlpha = Mathf.MoveTowards(cardAlpha, playing && Time.time < cardUntil ? 1f : 0f, dt * 3f); cardGroup.alpha = cardAlpha; ((RectTransform)cardGroup.transform).anchoredPosition = new Vector2(150 - 26f * (1f - cardAlpha), 190); stampAlpha = Mathf.MoveTowards(stampAlpha, Time.time < stampUntil ? 1f : 0f, dt * 1.6f); stamp.color = new Color(Paper.r, Paper.g, Paper.b, stampAlpha);
            float ask = playing && !skipping && (Time.time < askUntil || held > .05f) ? 1f : 0f; skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, ask, dt * 4f); ring.rectTransform.sizeDelta = new Vector2(250f * Mathf.Clamp01(held / HoldToSkip), 4);
            if (!playing && fade <= 0f && bars <= 0f && stampAlpha <= 0f) canvas.enabled = false;
        }

        // ---------------------------------------------------------------- 카메라
        void LateUpdate()
        {
            if (!playing && !staying) return; float k = moveTime <= 0f ? 1f : Mathf.Clamp01((Time.time - moveStart) / moveTime); if (eased) k = k * k * (3f - 2f * k);
            Vector3 at = Vector3.LerpUnclamped(from.at, to.at, k), eye = Vector3.LerpUnclamped(from.look, to.look, k); float fov = Mathf.Lerp(from.fov, to.fov, k), roll = Mathf.Lerp(from.roll, to.roll, k);
            if (on != null) { Vector3 o = on.position; at = o + onTurn * at; eye = o + onTurn * eye; } if (watch != null) eye = watch.position + Vector3.up * watchUp;
            var cam = rig.controller.cam; float t = Time.time, w = hand * fov / 40f; quake = Mathf.MoveTowards(quake * Mathf.Exp(-1.8f * Time.deltaTime), 0f, .1f * Time.deltaTime);
            float N(float speed, float row) => Mathf.PerlinNoise(t * speed, row) - .5f; Quaternion turn = Quaternion.LookRotation(eye - at) * Quaternion.Euler(N(.55f, 3.1f) * 1.1f * w + N(13f, 5f) * quake * 5f, N(.47f, 9.7f) * 1.3f * w + N(12f, 6f) * quake * 5f, roll + N(.4f, 21f) * .7f * w);
            at += new Vector3(N(.6f, 31f), N(.7f, 41f), N(.5f, 51f)) * .03f * hand; cam.transform.SetPositionAndRotation(at, turn); cam.fieldOfView = fov;
            float near = Vector3.Distance(at, eye); fill.enabled = near < 4f; if (fill.enabled) { fill.transform.position = Vector3.Lerp(at, eye, .55f) + turn * new Vector3(.5f, .45f, 0f); fill.intensity = light * Mathf.Clamp01((4f - near) / 1.5f) * (.45f + near * near * .2f) * 1.1f; }
            if (blur != null) { float d = near; volume.weight = d < 9f ? 1f : 0f; blur.focusDistance.Override(d); blur.focalLength.Override(Mathf.Clamp(24f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * .62f, 20f, 120f)); }
        }

        /// <summary>바로 새 자리로 자른다. on을 주면 그 사람의 발밑과 앞을 기준으로 한 자리이고, 그 사람을 따라간다.</summary>
        public void Cut(Vector3 at, Vector3 look, float fov = 38f, Transform on = null, float roll = 0f) { this.on = on; watch = null; if (on != null) onTurn = Quaternion.Euler(0, on.eulerAngles.y, 0); from = to = new View { at = at, look = look, fov = fov, roll = roll }; moveTime = 0f; hand = 1f; }
        /// <summary>지금 자리에서 seconds 동안 옮겨 간다.</summary>
        public void Glide(Vector3 at, Vector3 look, float seconds, float fov = 0f, bool ease = true, float roll = 0f) { float k = moveTime <= 0f ? 1f : Mathf.Clamp01((Time.time - moveStart) / moveTime); if (eased) k = k * k * (3f - 2f * k); from = new View { at = Vector3.Lerp(from.at, to.at, k), look = Vector3.Lerp(from.look, to.look, k), fov = Mathf.Lerp(from.fov, to.fov, k), roll = Mathf.Lerp(from.roll, to.roll, k) }; to = new View { at = at, look = look, fov = fov > 0f ? fov : from.fov, roll = roll }; moveStart = Time.time; moveTime = seconds; eased = ease; }
        /// <summary>움직이는 것을 계속 본다.</summary>
        public void Watch(Transform t, float up = 0f) { watch = t; watchUp = up; }
        /// <summary>손에 든 듯한 흔들림. 0이면 삼각대에 올린 듯 멈춘다.</summary>
        public void Handheld(float amount) => hand = amount;
        /// <summary>가까운 얼굴을 비추는 약한 빛. 실내에서는 1, 한낮에는 0에 가깝게.</summary>
        public void Fill(float amount) => light = amount;
        public void Quake(float amount) => quake = Mathf.Max(quake, amount);

        // ---------------------------------------------------------------- 글
        /// <summary>대사 한 줄. "이름: 말"이면 이름의 색을 달리한다. 말하는 사람을 주면 입과 고개가 움직인다.</summary>
        public IEnumerator Say(string text, Performer who = null, float extra = 0f)
        {
            int cut = text.IndexOf(": ", StringComparison.Ordinal); line.text = cut > 0 && cut < 12 ? $"<color=#EDB861>{text.Substring(0, cut)}</color>   {text.Substring(cut + 2)}" : text; float time = Hud.ReadingTime(text) + extra; sayUntil = Time.time + time; lineAt = Time.time; if (who != null) who.Talk(Mathf.Max(.8f, text.Length * .085f)); talking = true; yield return time; yield return .12f;
        }
        /// <summary>사람을 소개하는 이름표.</summary>
        public void Card(string name, string role, float seconds = 3.6f) { card.text = name; cardRole.text = role; cardUntil = Time.time + seconds; cardAlpha = 0f; }
        /// <summary>때와 곳. 가운데 줄이 크다.</summary>
        public void Stamp(string when, string where, string left, float seconds = 3.4f) { stamp.text = $"{when}\n<size=66>{where}</size>\n{left}"; stampUntil = Time.time + seconds; }
        /// <summary>화면을 검게(1) 하거나 밝힌다(0).</summary>
        public IEnumerator Fade(float target, float seconds) { fadeTo = target; fadeSpeed = 1f / Mathf.Max(.02f, seconds); if (seconds <= .02f) fade = target; yield return seconds; }
        public void Black() { fade = fadeTo = 1f; }
    }
}
