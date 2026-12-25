using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 미션 6 "우리 동네": 강변 공원 → 상가 거리 → 시장 → 빌라 골목 → 집. 혼자 걷는다. 한 발도 쏘지 않고 끝낼 수 있다.
    /// 앞에서 한 세 가지 선택(건우, 어린 병사, 세진)이 하나씩 돌아온다.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    public class Mission6 : MonoBehaviour
    {
        public enum Step { Street, Market, Alley, Inside }
        [NoAutoStaticsCleanup] public static Mission6 I { get; private set; }
        /// <summary>저장이 없을 때 시작할 단계. 시험이 쓴다</summary>
        [NoAutoStaticsCleanup] public static int StartAt; [NoAutoStaticsCleanup] public static bool WithStory;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { StartAt = 0; WithStory = false; }

        public PlayerRig rig; public DistantWar war; public Story6 story; public Transform destination; public Component[] once;
        [Header("거리")] public GameObject gateShut; public GameObject gateOpen, enemies, guard; public Watchman watchman;
        [Header("집")] public Handle door; public Handle pot, mother; public GameObject key, doorShut; public Handle[] things; public AudioSource kettle;

        public Step Now { get; private set; } public bool Finished { get; private set; } public bool Running => run != null;
        /// <summary>앞에서 한 선택</summary>
        public bool Geonu => Flow.Chosen("geonu", 1) == 1; public bool Boy => Flow.Chosen("soldier", 1) == 1; public bool Sejin => Flow.Chosen("sejin", 1) == 1;
        Coroutine run; bool haveKey; Phone phone; AudioSource wind; Vector3 Me => rig.transform.position;
        static WaitForSeconds Wait(float s) => new(s); static IEnumerator Say(string text, float extra = 0f) { Hud.Say(text); yield return Wait(Hud.ReadingTime(text) + extra); }

        void Awake()
        {
            I = this; Shader.SetGlobalVector("_TownWave", Vector4.zero); phone = rig.phone; Now = Checkpoint.Last != null ? (Step)(int)Checkpoint.Last.step : (Step)StartAt; gateOpen.SetActive(Geonu); gateShut.SetActive(!Geonu); guard.SetActive(!Boy); key.SetActive(false); pot.Open(false); mother.Open(false);
        }
        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            if (Flow.AtTitle) return; bool fresh = Checkpoint.Last == null; if (!fresh) Checkpoint.Last.Restore(rig, once);
            else
            {
                MissionClock.Seconds = 46200f + 900f * (int)Now; rig.weapon.Give(18, 12); Optic.On(rig).Fit(Optic.Kind.Rifle, rig.GetComponentInChildren<WeaponView>(true).transform.Find("Rifle")); var past = new List<PhoneMessage> { new() { sender = "엄마", time = "첫날 18:41", body = "훈련 잘 받고 있니. 밥은 먹었고?" }, new() { sender = "나 → 엄마", time = "전송 안 됨", body = "밥 먹었어. 걱정 마. 집으로 갈게." }, new() { sender = "지은", time = "둘째 날 15:32", body = "나 버스 탔어. 엄마가 안 탄대. 오빠가 말 좀 해 봐" }, new() { sender = "엄마", time = "둘째 날 21:05", body = "지은이는 보냈다. 엄마는 집에 있을게. 다 가 버리면 네가 어디로 오니" }, new() { sender = "엄마", time = "셋째 날 18:02", body = "저녁 해 놨다. 식어도 되니까 천천히 와" } }; phone.Restore(.05f, past);
                Vector3 at = Now switch { Step.Market => Hometown.Market, Step.Alley => Hometown.Alley, _ => Hometown.Start }; if (Now != Step.Inside) rig.controller.Teleport(at + Vector3.up * .05f, 0f);
            }
            phone.Signal = "신호 약함"; wind = SoundBank.Loop(SoundId.Wind, transform, .12f, 1f, 0f); foreach (var h in things) { var t = h; string line = t.prompt.Split('|')[1]; t.prompt = t.prompt.Split('|')[0]; t.use = () => line; } door.use = Door; pot.use = Lift; run = StartCoroutine(Play());
        }

        void Update() { SoundBank.Hard = true; if (rig.CanAct) MissionClock.Seconds += Time.deltaTime; }
        void Save(Step s) { if (Now == s && Checkpoint.Last != null) return; Now = s; if (Finished) return; var c = Checkpoint.Capture((MissionStep)(int)s, rig, once); Flow.Mark((int)s, c); Hud.Saved(); }
        /// <summary>이야기를 멈춘다. 시험과 촬영이 쓴다</summary>
        public void Halt() { if (run != null) StopCoroutine(run); run = null; rig.Held = false; Hud.Objective(null); Hud.Hint(null); Hud.Title(null); }

        IEnumerator Play()
        {
            bool open = Flow.Opening || WithStory; WithStory = false;
            if (Now == Step.Street)
            {
                if (open && Cinema.I != null) yield return Cinema.I.Show(story.Opening(), story.Opened); else story.Opened(); if (Checkpoint.Last == null) { var c = Checkpoint.Capture((MissionStep)0, rig, once); Flow.Mark(0, c); } destination.position = Hometown.On(0, 90);
                Hud.Objective("굴다리를 지나 동네로 들어간다"); yield return Wait(1f); yield return Say("이 굴다리를 지나면 우리 동네다.", .4f); while (Me.z < 66f) yield return null; yield return Say("벽화는 그대로다. 지은이가 저기 고래를 칠했다.", .2f); while (Me.z < 87f) yield return null;
                destination.position = Hometown.On(0, 176); Hud.Objective("시장까지 간다"); yield return Say("상가에 놈들이 있다. 굳이 싸울 필요는 없다.", .2f); Hud.Hint("[C] 앉아서 걸으면 발소리가 거의 나지 않는다", 8f);
                if (Geonu) { yield return Wait(.6f); phone.Receive("건우", "형 저 건우요. 폰 빌렸어요. 여기 병원에 그 동네 살던 아저씨가 있는데, 상가 왼쪽 철문 뒤가 시장까지 이어진대요. 문고리가 원래 고장이래요. 조심히 가요"); yield return Wait(5f); yield return Say("왼쪽 철문. …고맙다, 건우야.", .2f); destination.position = Hometown.On(-5.6f, 103.5f); while (Me.x > -20f && Me.z < 168f) yield return null; destination.position = Hometown.On(0, 206); if (Me.x < -20f) yield return Say("발소리가 없다. 여기로는 아무도 안 다닌다.", 0f); }
                else { yield return Wait(.6f); yield return Say("휴대폰은 조용했다. 건우라면 벌써 세 통은 보냈을 텐데.", .2f); }
                while (Me.z < 172f) yield return null; Save(Step.Market);
            }
            if (Now == Step.Market)
            {
                destination.position = Hometown.On(-14.2f, 246); Hud.Objective("시장을 지나 빌라 골목으로 간다"); yield return Wait(.5f); yield return Say("토요일마다 엄마랑 오던 시장이다.", .2f); float told = 0f; while (Me.z < 245.5f || Me.x > -11f) { if (Me.z > 206f && told == 0f) { told = 1f; if (!watchman.Dead) Hud.Hint("좌판 뒤에 앉으면 지붕 위에서 보이지 않는다", 8f); } yield return null; }
                foreach (var e in EnemyAI.All) if (e != null && e.transform.position.z < 250f) e.LoseTrack(); Save(Step.Alley);
            }
            if (Now == Step.Alley)
            {
                destination.position = Hometown.On(-33f, 309f); Hud.Objective("집으로 간다"); yield return Wait(.4f); yield return Say("이 골목은 눈을 감고도 걷는다.", .2f); while (Me.z < 268.5f) yield return null;
                if (Boy) { if (Cinema.I != null) yield return Cinema.I.Show(story.Boy(), story.BoyGone); } else Hud.Say("골목 위에 한 명이 서 있다. 하필 우리 집 앞이다.");
                while (Me.y < Hometown.HomeBase + 2.6f || Me.z < 311f) yield return null; Hud.Objective(null); yield return Porch(); while (!entered) yield return null; yield return Black(1f, 1.2f); Enter();
            }
            else Enter(); yield return Black(0f, 1.6f); yield return Room();
        }

        IEnumerator Porch()
        {
            rig.Held = true; yield return Wait(.6f); yield return Say("불 켜진 창은 없다. 2층, 201호.", .3f); if (phone.Battery <= 0f) phone.Charge(.01f); phone.Restore(.01f, new List<PhoneMessage>(phone.Messages)); if (!phone.IsOpen) phone.Toggle(); phone.ShowMessages(true); yield return Wait(.8f); phone.Write("엄마", "", "쓰는 중", false); const string body = "엄마 나 왔어"; for (int i = 1; i <= body.Length; i++) { phone.Write("엄마", body.Substring(0, i), "쓰는 중", true); if (body[i - 1] != ' ') SoundBank.Play2D(SoundId.PhoneTap, .10f); yield return Wait(Random.Range(.10f, .22f)); }
            yield return Wait(.6f); phone.Write("엄마", body, "보내는 중…", true); yield return Wait(2.2f); phone.Write("엄마", body, "전송됨", true); SoundBank.Play2D(SoundId.PhoneBuzz, .5f); yield return Wait(1.8f); phone.Drain(9999f); yield return Wait(1.4f); if (phone.IsOpen) phone.Toggle(); rig.Held = false; yield return Say("처음으로 갔다. 그리고 꺼졌다.", .2f); Hud.Objective("문 앞에 선다");
        }

        bool entered;
        string Door()
        {
            if (haveKey) { entered = true; door.Open(false); SoundBank.Play2D(SoundId.Bolt, .5f); return null; } pot.Open(true); Hud.Objective("늘 두던 곳에서 열쇠를 찾는다"); return "‘현우야. 열쇠는 늘 두던 데 있다. 두드려도 된다. 안 잔다. 밥부터 먹자. 엄마’";
        }
        string Lift() { haveKey = true; pot.Open(false); key.SetActive(true); door.prompt = "열쇠로 문 열기"; SoundBank.Play2D(SoundId.Pickup, .6f); Hud.Objective("문을 연다"); return "고추 화분 밑. 고등학교 때부터 여기였다."; }

        void Enter() { rig.weapon.TakeAway(); if (phone.IsOpen) phone.Toggle(); rig.controller.Stance(false, false); rig.controller.Teleport(Hometown.Inside, 62f); war.enabled = false; wind.volume = .02f; enemies.SetActive(false); destination.position = Vector3.down * 500f; story.Doze(); Save(Step.Inside); }
        IEnumerator Black(float to, float seconds) { Hud.Title(to > .5f ? " " : null); yield return Wait(seconds); }

        IEnumerator Room()
        {
            bool called = false; mother.use = () => { called = true; return null; }; rig.controller.walkSpeed = 1.7f; rig.controller.sprintSpeed = 1.7f; yield return Wait(.8f); yield return Say("총은 신발장 옆에 세워 두었다.", .3f); yield return Say("된장국 냄새가 났다.", .4f); mother.Open(true); Hud.Objective("엄마에게 간다"); while (!called) yield return null; mother.Open(false); Hud.Objective(null); Finished = true; if (Cinema.I != null) yield return Cinema.I.Show(story.Closing(), story.Closed);
            Telemetry.Current.Finish("complete", rig); if (Ending.Skip || rig.inputs.simulated && !Ending.Test) { run = null; yield break; } yield return Ending.Roll(this); run = null; if (Flow.Running) Flow.Next(); else GameSession.Instance.Complete();
        }
    }
}
