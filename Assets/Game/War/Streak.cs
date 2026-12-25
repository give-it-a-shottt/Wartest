using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>
    /// 점수를 겨루는 싸움(자유 전투, 버티기)에서만 도는 연속 처치. 다섯 숨 안에 이어서 쓰러뜨리면 점수가 붙고, 다섯 번을 이을 때마다 쓸 것이 하나 생긴다.
    /// 머리를 맞히거나, 멀리서 맞히거나, 쓰러지기 직전에 쓰러뜨려도 덤이 붙는다. 이야기에서는 쓰지 않는다.
    /// </summary>
    public class Streak : MonoBehaviour
    {
        public static Streak I { get; private set; } public int Extra { get; private set; } public int Best { get; private set; } public int Chain { get; private set; }
        /// <summary>점수에 더할 덤. 도는 것이 없으면 0</summary>
        public static int Sum => I == null ? 0 : I.Extra; public static int Longest => I == null ? 0 : I.Best;
        const float Far = 110f; float until, window = 5f, lit; PlayerRig rig; Battle battle; Text add, run; Image bar; CanvasGroup all; readonly List<(string text, float time)> lines = new();
        static readonly Color Paper = new(.93f, .91f, .85f), Amber = new(.96f, .74f, .38f);

        public static void Begin(Operation m)
        {
            if (I != null) return; var g = new GameObject("연속 처치"); I = g.AddComponent<Streak>(); I.rig = m.rig; I.battle = m.battle; I.Make(); m.battle.PlayerKill += I.Down;
        }
        void Make()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 0; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; all = gameObject.AddComponent<CanvasGroup>(); var mid = new Vector2(.5f, .5f);
            run = UiKit.Shadowed(UiKit.Label(transform, "이은 수", mid, new Vector2(300, 66), new Vector2(360, 44), 34, TextAnchor.MiddleLeft, Amber)); var under = UiKit.Box(transform, "남은 때 바탕", mid, new Vector2(195, 38), new Vector2(150, 4), new Color(0, 0, 0, .5f)); bar = UiKit.Box(under.transform, "남은 때", new Vector2(0, .5f), Vector2.zero, new Vector2(150, 4), Amber); add = UiKit.Shadowed(UiKit.Label(transform, "덤", mid, new Vector2(300, -26), new Vector2(360, 110), 25, TextAnchor.UpperLeft, Paper)); add.lineSpacing = 1.12f;
        }
        /// 나 또는 내가 던진 것에 한 명이 쓰러졌다
        void Down(bool head)
        {
            bool slow = Roles.I.Current is Roles.Sniper or Roles.Bazooka; window = slow ? 9f : 5f; Chain = Time.time < until ? Chain + 1 : 1; until = Time.time + window; Best = Mathf.Max(Best, Chain); lit = 1f; int more = 0; if (head) more += Note("머리", 10); if (battle.LastFar > Far) more += Note("먼 거리", 10); if (rig.health.Current < rig.health.Max * .3f) more += Note("벼랑 끝", 15); if (Chain > 1) more += Mathf.Min(50, 5 * (Chain - 1)); Extra += more; if (Chain % 5 == 0) Gift();
        }
        /// <summary>다른 곳에서 붙이는 덤</summary>
        public void Bonus(string what, int n) => Extra += Note(what, n);
        int Note(string what, int n) { lines.Add(($"{what}  +{n}", Time.time)); if (lines.Count > 3) lines.RemoveAt(0); return n; }
        /// 다섯 번을 이을 때마다: 수류탄, 드론, 포격 요청이 차례로 생긴다
        void Gift()
        {
            if (Chain % 20 == 0 && Jet.Strike(battle, rig)) { Feats.Earn("strike"); SoundBank.Play2D(SoundId.RadioStatic, .5f); lines.Add(($"{Chain}번을 이었다  공습", Time.time)); return; }
            int k = Chain / 5; string what; if (k % 3 == 1 || k % 3 == 2 && Drones.I == null || k % 3 == 0 && battle.guns == null) { Roles.I.Gift(); what = "수류탄 하나"; } else if (k % 3 == 2) { Drones.I.Grant(); what = "드론 한 대"; } else { battle.guns.Grant(1); what = "포격 요청 하나"; } SoundBank.Play2D(SoundId.MagazineIn, .7f); lines.Add(($"{Chain}번을 이었다  {what}", Time.time + 1.5f)); if (lines.Count > 3) lines.RemoveAt(0); if (Chain >= 10) Feats.Earn("chain");
        }
        void Update()
        {
            if (Chain > 0 && Time.time > until) Chain = 0; lit = Mathf.MoveTowards(lit, 0f, Time.deltaTime * 3f); all.alpha = GameSession.IsPlaying && !Cinema.Playing && !Roles.Locked ? 1f : 0f; bool on = Chain > 1; run.enabled = bar.enabled = on; bar.transform.parent.GetComponent<Image>().enabled = on; if (on) { run.text = $"{Chain}연속  <size=24>+{Mathf.Min(50, 5 * (Chain - 1))}</size>"; run.transform.localScale = Vector3.one * (1f + lit * .18f); bar.rectTransform.sizeDelta = new Vector2(150f * Mathf.Clamp01((until - Time.time) / window), 4); }
            lines.RemoveAll(l => Time.time - l.time > 2.2f); string now = string.Join("\n", lines.Select(l => l.text)); if (add.text != now) add.text = now;
        }
        void OnDestroy() { if (I == this) I = null; }
    }
}
