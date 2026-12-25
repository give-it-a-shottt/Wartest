using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 자유 전투와 버티기에서 이따금 생기는 작은 임무. 때 안에 해내면 덤과 물건 하나를 받고, 놓쳐도 잃는 것은 없다.
    /// 같은 자리에서 같은 총만 쏘지 않게 하려는 것이다.
    /// </summary>
    public class Errand : MonoBehaviour
    {
        const int Pay = 120; sealed class Job { public string id, text; public int need; public float time; public Func<int> now; }
        Operation m; PlayerRig rig; Job job; int from, heads, peak, held, turn; float left, next, began, told; readonly Queue<string> past = new(); Text cap, line; Image bar, under, back; CanvasGroup all;
        static readonly Color Paper = new(.93f, .91f, .85f), Amber = new(.96f, .74f, .38f), Quiet = new(.66f, .64f, .60f);

        public static void Begin(Operation m)
        {
            var e = new GameObject("작은 임무").AddComponent<Errand>(); e.m = m; e.rig = m.rig; e.next = Time.time + 34f; e.turn = Random.Range(0, 3); m.battle.PlayerKill += head => { if (head) e.heads++; }; e.Make();
        }
        void Make()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 0; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; all = gameObject.AddComponent<CanvasGroup>(); all.alpha = 0f; var top = new Vector2(0, 1);
            back = UiKit.Box(transform, "바탕", top, new Vector2(40, -146), new Vector2(300, 90), new Color(0, 0, 0, .42f)); cap = UiKit.Shadowed(UiKit.Label(transform, "작은 임무", top, new Vector2(56, -152), new Vector2(500, 30), 21, TextAnchor.MiddleLeft, Amber)); line = UiKit.Shadowed(UiKit.Label(transform, "할 일", top, new Vector2(56, -182), new Vector2(760, 36), 27, TextAnchor.MiddleLeft, Paper)); under = UiKit.Box(transform, "남은 때 바탕", top, new Vector2(56, -222), new Vector2(210, 4), new Color(0, 0, 0, .5f)); bar = UiKit.Box(under.transform, "남은 때", new Vector2(0, .5f), Vector2.zero, new Vector2(210, 4), Amber);
        }

        /// 지금 할 수 있는 것 가운데 최근 셋과 다른 것을 고른다
        Job Draw()
        {
            var can = new List<Job>(); bool afoot = Flow.Free == null || Flow.Free.role != 4; var b = m.battle; can.Add(new Job { id = "ten", text = "적 열을 쓰러뜨린다", need = 10, time = 80f, now = () => m.Kills }); can.Add(new Job { id = "six", text = "여섯을 이어서 쓰러뜨린다", need = 6, time = 80f, now = () => peak });
            if (afoot) { can.Add(new Job { id = "head", text = "머리를 맞혀 셋을 쓰러뜨린다", need = 3, time = 85f, now = () => heads }); can.Add(new Job { id = "butt", text = "개머리판으로 하나를 쓰러뜨린다", need = 1, time = 90f, now = () => b.Butts }); can.Add(new Job { id = "whole", text = "다치지 않고 25초를 버틴다", need = 25, time = 75f, now = () => (int)Mathf.Clamp(Time.time - Mathf.Max(rig.health.LastDamageTime, began), 0f, 25f) }); }
            if (Officer.I != null && Officer.I.Who >= 0) can.Add(new Job { id = "chief", text = "적 지휘관을 쓰러뜨린다", need = 1, time = 90f, now = () => Officer.I.Down }); foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) { can.Add(new Job { id = "steel", text = "전차나 장갑차를 멈춘다", need = 1, time = 110f, now = () => m.Tanks }); break; }
            can.RemoveAll(j => past.Contains(j.id)); return can.Count == 0 ? null : can[Random.Range(0, can.Count)];
        }

        void Update()
        {
            if (all.alpha > 0f) { back.enabled = true; back.rectTransform.sizeDelta = new Vector2(Mathf.Max(242f, line.preferredWidth + 34f), 90f); }
            bool ready = m != null && m.Fighting && GameSession.IsPlaying && !Cinema.Playing && !rig.health.IsDead, rest = m is Endure e && !e.Rushing; bool show = ready && !Roles.Locked && (job != null || Time.time < told); all.alpha = Mathf.MoveTowards(all.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 4f); if (!ready) return;
            if (job == null)
            {
                if (Time.time < next || rest) return; job = Draw(); if (job == null) { next = Time.time + 8f; return; } past.Enqueue(job.id); if (past.Count > 3) past.Dequeue(); began = Time.time; left = job.time; peak = 0; held = Streak.I == null ? 0 : Streak.I.Chain; from = job.id is "six" or "whole" ? 0 : job.now(); cap.text = "작은 임무"; cap.color = Amber; line.color = Paper; under.enabled = bar.enabled = true; SoundBank.Play2D(SoundId.PhoneTap, .5f); Debug.Log($"[임무] {job.text}");
            }
            if (Streak.I != null) { int run = Streak.I.Chain; if (run < held) held = 0; peak = Mathf.Max(peak, run - held); } int got = Mathf.Clamp(job.now() - from, 0, job.need); if (!rest) left -= Time.deltaTime; line.text = job.need > 1 ? $"{job.text}      {got} / {job.need}" : job.text; bar.rectTransform.sizeDelta = new Vector2(210f * Mathf.Clamp01(left / job.time), 4f);
            if (got >= job.need) End(true); else if (left <= 0f) End(false);
        }
        void End(bool won)
        {
            Debug.Log($"[임무] {(won ? "해냄" : "놓침")}: {job.text}, {job.time - left:0}초"); job = null; told = Time.time + 3.5f; next = Time.time + Random.Range(26f, 42f); under.enabled = bar.enabled = false; if (!won) { cap.text = "때를 놓쳤다"; cap.color = line.color = Quiet; return; }
            string gift; turn++; if (turn % 3 == 1 && m.guns != null) { m.guns.Grant(1); gift = "포격 요청 하나"; } else if (turn % 3 == 2 && Drones.I != null) { Drones.I.Grant(); gift = "드론 한 대"; } else { Roles.I.Gift(); gift = "수류탄 하나"; } cap.text = "해냈다"; line.text = $"+{Pay}      {gift}"; Streak.I?.Bonus("작은 임무", Pay); SoundBank.Play2D(SoundId.Pickup, .8f);
        }
    }
}
