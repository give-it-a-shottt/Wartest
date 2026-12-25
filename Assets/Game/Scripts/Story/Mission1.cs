using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>미션 1의 단계. 저장은 단계가 바뀔 때 한다.</summary>
    public enum MissionStep { Barracks, Range, Attack, Yard, Hill }

    /// <summary>
    /// 미션 1 "동원훈련장"의 진행: 생활관 → 연병장에서 쉬는 시간 → 사이렌과 정전 → 실탄 배급, 정문 지키기 → 사격장으로 물러남, 포격 → 연병장 → 뒷산.
    /// 장면에는 전쟁 전과 후의 물건이 모두 있고, 단계에 따라 켜고 끈다.
    /// </summary>
    [DefaultExecutionOrder(-120)]   // 길 계산(-200)이 끝난 뒤, 다른 물건이 깨어나기 전
    public class Mission1 : MonoBehaviour
    {
        /// <summary>포탄 한 발이 바꾸는 것</summary>
        [Serializable] public class Change { public GameObject[] before, after; }

        [NoAutoStaticsCleanup] public static Mission1 Instance { get; private set; }
        /// <summary>저장이 없을 때 시작할 단계. 비우면 처음부터. 시험과 에디터 메뉴가 쓴다.</summary>
        [NoAutoStaticsCleanup] public static MissionStep? StartAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            StartAt = null;
#if UNITY_EDITOR
            // 에디터 메뉴에서 고른 시작 지점. 한 번 쓰고 지운다
            int step = UnityEditor.SessionState.GetInt(StartKey, -1);
            UnityEditor.SessionState.EraseInt(StartKey);
            if (step >= 0) StartAt = (MissionStep)step;
#endif
        }
        public const string StartKey = "wayhome.startStep";

        public PlayerRig rig;
        public PhoneView phoneView;
        [Header("생활관")]
        public PowerLine power;
        public RingingPhone[] phones;
        public GameObject rifle;
        public Light windowFlash;
        public Transform[] windows;
        public Actor sejin;
        [Header("사격장")]
        public AmmoCrate crate;
        public RangeTarget[] targets;
        public Transform radio;
        [Header("전쟁")]
        public DistantWar war;
        public Change secondBarracks, rangeWall;
        public Transform firstShell, secondShell;
        public GameObject enemies;
        [Header("저장과 목적지")]
        public Transform destination;
        public Component[] once;            // 한 번만 쓰는 물건과 적. 저장할 때 번호로 기억한다
        public Vector3 hill = new Vector3(0, 1.5f, 106);

        [Header("이야기 장면")]
        public Story1 scenes;
        /// <summary>차례대로 하는 중이 아니어도 시작 장면을 튼다. 촬영이 쓴다.</summary>
        [NoAutoStaticsCleanup] public static bool WithStory;

        public MissionStep Step { get; private set; }
        /// <summary>지금 이야기를 진행하고 있는가. 시험에서 멈출 수 있다.</summary>
        public bool Running => story != null;

        /// <summary>연병장의 사람들과 정문을 지키는 전투. 포격이 떨어지기 전에만 있다.</summary>
        public global::WayHome.Yard Grounds { get; private set; }
        Coroutine story;
        AudioSource siren, wind;
        Phone phone;
        Weapon weapon;

        static WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);
        /// 한 문장을 들려주고, 읽을 시간만큼 기다린다
        IEnumerator Say(string text, float extra = 0f) { Hud.Say(text); yield return Wait(Hud.ReadingTime(text) + extra); }

        void Awake()
        {
            Instance = this;
            phone = rig.phone; weapon = rig.weapon;
            Step = Checkpoint.Last != null ? Checkpoint.Last.step : StartAt ?? MissionStep.Barracks;
            bool attacked = Step >= MissionStep.Attack;
            Apply(secondBarracks, attacked, false); Apply(rangeWall, attacked, false);
            enemies.SetActive(false); int face = 0; foreach (var e in enemies.GetComponentsInChildren<EnemyAI>(true)) Wardrobe.Dress(e, Wardrobe.Foes[face++ % Wardrobe.Foes.Length]);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (Checkpoint.Last != null) Checkpoint.Last.Restore(rig, once);
            else Prepare();
            bool peace = Step == MissionStep.Barracks;
            rifle.SetActive(peace && !weapon.Armed);
            if (sejin != null) sejin.gameObject.SetActive(peace);
            power.Set(peace);
            Grounds = global::WayHome.Yard.Open(this); hill = global::WayHome.Yard.Meeting + Vector3.up * 1.6f;
            war.enabled = !peace;
            wind = SoundBank.Loop(SoundId.Wind, transform, .10f, 1f, 0f);
            if (Step == MissionStep.Range) StartSiren(.20f);
            if (Step >= MissionStep.Attack) { ClearRespawn(); enemies.SetActive(true); }
            phone.Signal = Step switch { MissionStep.Barracks => "신호 좋음", MissionStep.Hill => "신호 한 칸", MissionStep.Yard => "신호 없음", _ => "신호 약함" };
            story = StartCoroutine(Story());
        }

        /// 저장 없이 중간부터 시작할 때의 상태. 앞 단계를 끝낸 것처럼 맞춘다.
        void Prepare()
        {
            MissionClock.Seconds = Step switch { MissionStep.Barracks => 0f, MissionStep.Range => 210f, MissionStep.Attack => 380f, MissionStep.Yard => 640f, _ => 900f };
            if (Step == MissionStep.Barracks) { weapon.TakeAway(); return; }
            if (Step == MissionStep.Range) { weapon.Give(0, 0); rig.controller.Teleport(new Vector3(12f, .05f, 51f), 300f); }
            if (Step == MissionStep.Attack) { weapon.Give(30, 0); rig.controller.Teleport(new Vector3(0, .05f, -2), 0f); }
            if (Step == MissionStep.Yard) { weapon.Give(24, 10); rig.controller.Teleport(new Vector3(10, .05f, 50.5f), 330f); }
            if (Step == MissionStep.Hill) { weapon.Give(24, 10); rig.controller.Teleport(new Vector3(0, .05f, 104f), 0f); }
        }

        void Update()
        {
            if (rig.CanAct) MissionClock.Seconds += Time.deltaTime; if (!sighted && weapon.Armed && weapon.TotalRounds > 0) { sighted = true; Optic.On(rig).Fit(Optic.Kind.Rifle, rig.GetComponentInChildren<WeaponView>(true).transform.Find("Rifle")); }
        }
        bool sighted;       // 실탄과 함께 받은 조준경을 소총에 끼웠다

        /// <summary>이야기를 멈춘다. 세상의 상태는 그대로 둔다. 시험에서 쓴다.</summary>
        public void StopStory()
        {
            if (story != null) StopCoroutine(story);
            story = null; rig.Held = false; Hud.Title(null); Hud.Objective(null); Hud.Hint(null);
        }

        // ---------- 세상 바꾸기 ----------
        static void Apply(Change change, bool attacked, bool live)
        {
            foreach (var g in change.before) g.SetActive(!attacked);
            foreach (var g in change.after)
            {
                if (live)       // 방금 붙은 불은 연기가 서서히 피어오른다
                    foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.prewarm = false; }
                g.SetActive(attacked);
            }
        }

        void Aim(Transform at) => Aim(at.position);
        void Aim(Vector3 at) { destination.position = at; phoneView.destination = destination; }

        void Enter(MissionStep step)
        {
            Step = step;
            Save();
        }

        void Save() { if (rig.health.IsDead) return; Checkpoint.Capture(Step, rig, once); Flow.Mark((int)Step, Checkpoint.Last); Hud.Saved(); }

        /// 저장 지점 바로 옆에 서 있던 적은 순찰로의 먼 쪽 끝에서 다시 시작한다
        void ClearRespawn()
        {
            foreach (var c in once)
            {
                if (!(c is EnemyAI e) || e == null || e.patrolPoints == null) continue;
                if ((e.transform.position - rig.transform.position).magnitude > 16f) continue;
                Vector3 best = e.transform.position;
                foreach (var p in e.patrolPoints) if ((p - rig.transform.position).sqrMagnitude > (best - rig.transform.position).sqrMagnitude) best = p;
                e.transform.position = best;
            }
        }

        void StartSiren(float volume) { siren = SoundBank.Loop(SoundId.Siren, transform, 0f, 60f, 0f); StartCoroutine(FadeSiren(volume, 5f, 1f)); }

        IEnumerator FadeSiren(float volume, float seconds, float pitch)
        {
            if (siren == null) yield break;
            float v = siren.volume, p = siren.pitch;
            for (float t = 0; t < seconds; t += Time.deltaTime) { siren.volume = Mathf.Lerp(v, volume, t / seconds); siren.pitch = Mathf.Lerp(p, pitch, t / seconds); yield return null; }
            siren.volume = volume; siren.pitch = pitch;
            if (volume <= 0f) siren.Stop();
        }

        /// 포탄이 떨어지는 순간. 가까울수록 크게 흔들리고 귀가 울린다.
        void Blast(Vector3 at, float amount, float scale = 1f)
        {
            float far = Vector3.Distance(at, rig.transform.position), near = Mathf.InverseLerp(70f, 6f, far);
            Fx.Explosion(at, amount, scale);
            SoundBank.Play2D(SoundId.Boom, Mathf.Lerp(.55f, 1f, near));
            rig.controller.Shake(Mathf.Lerp(.35f, 1.15f, near));
            if (far < 32f) SoundBank.Play2D(SoundId.Ringing, Mathf.Lerp(.05f, .22f, near));
        }

        // ---------- 이야기 ----------
        IEnumerator Story()
        {
            if (Step == MissionStep.Barracks) { yield return Barracks(); Enter(MissionStep.Range); }
            if (Step == MissionStep.Range) { yield return Defend(); yield return Shelling(); }
            if (Step == MissionStep.Attack) { yield return Attack(); Enter(MissionStep.Yard); }
            if (Step == MissionStep.Yard) yield return Yard();
            yield return Hill();
            story = null;
        }

        IEnumerator Barracks()
        {
            bool tale = (Flow.Opening | WithStory) && scenes != null && Cinema.I != null && !Cinema.Mute; WithStory = false;
            if (tale) yield return Cinema.I.Show(scenes.Opening(), scenes.Opened);
            else
            {
                rig.Held = true;
                Hud.Title("18:40\n<size=62>동원훈련장</size>\n집까지 41km");
                yield return Wait(4.2f);
                Hud.Title(null); rig.Held = false;
            }
            yield return Wait(.6f);

            // 할 일을 처음부터 보여 준다. 세진의 말은 움직이면서 듣는다
            Guide.Straight = false; Hud.Objective("침대 위의 총을 챙긴다"); Aim(rifle.transform); Coroutine learn = StartCoroutine(Learn());
            if (sejin != null)
            {
                sejin.LookAt(rig);
                yield return Say("세진: 형, 사격은 일곱 시래요. 저 연병장에 나가 있을게요.", -.3f);
                sejin.Leave();
                yield return Say("세진: 총 챙겨서 나와요. 안에만 있으면 답답하잖아요.", -.2f);
            }
            phone.Receive("엄마", "훈련 잘 받고 있니. 밥은 먹었고?");
            while (!weapon.Armed) yield return null;
            StopCoroutine(learn); Hud.Hint(null);
            Hud.Say("나보다 나이가 많은 총이다. 탄약은 사격할 때 준다.");

            // 쉬는 시간: 연병장을 마음대로 돌아다닌다. 두 사람과 이야기하거나 시간이 지나면 사이렌이 울린다
            Hud.Objective("연병장으로 나간다"); float armed = Time.time, outside = 0f; bool ran = false;
            while (true)
            {
                Vector3 me = rig.transform.position; bool there = me.z > 47.5f; Aim(Grounds.Sejin);
                if (there && outside == 0f) { outside = Time.time; Hud.Hint(phone.Unread > 0 ? "[Tab] 휴대폰 보기" : "[E] 말 걸기", 9f); }
                if (!there && !ran && Time.time - armed > 4f) { ran = true; Hud.Hint("[Shift] 달리기", 7f); }
                if (there) { Hud.Objective(Grounds.Talked == 0 ? "세진에게 말을 건다" : "사격 시간까지 쉬어 간다"); if (Grounds.Talked > 0) phoneView.destination = null; }
                float free = outside > 0f ? Time.time - outside : 0f;
                if (Grounds.Talked >= 2 && free > 9f || free > 38f || Time.time - armed > 75f) break;
                yield return null;
            }
            Hud.Hint(null); yield return Wait(1.6f); Hud.Objective(null); phoneView.destination = null;
            yield return Outbreak();
        }

        /// 처음 한 번: 둘러보고 걸을 때까지, 그리고 총 앞에서 무엇을 누르는지 알려 준다
        IEnumerator Learn()
        {
            Vector3 from = rig.transform.position; float turned = 0f, yaw = rig.transform.eulerAngles.y; Hud.Hint("[마우스] 둘러보기   [W A S D] 움직이기");
            while (turned < 50f || (rig.transform.position - from).magnitude < 1.2f) { float now = rig.transform.eulerAngles.y; turned += Mathf.Abs(Mathf.DeltaAngle(yaw, now)); yaw = now; yield return null; }
            Hud.Hint("노란 표시가 있는 곳으로 간다   가까이에서 [E]");
        }

        /// 휴대폰이 한꺼번에 울리고, 하늘이 번쩍이고, 몇 초 뒤 소리가 온다
        IEnumerator Outbreak()
        {
            for (int i = 0; i < phones.Length; i++) phones[i].Ring(6, i * .13f + UnityEngine.Random.value * .2f);
            yield return Wait(.7f);
            phone.Receive("긴급재난문자", "[공습경보] 실제 상황입니다. 가까운 지하나 건물 안으로 즉시 대피하십시오.", SoundId.Alert);
            Hud.Say("전부 한꺼번에 울린다."); yield return Wait(2.6f);

            yield return SkyFlash();
            Hud.Say("천둥인가. 하늘은 맑은데.");
            yield return Wait(2.4f);

            // 빛보다 늦게 도착한 소리
            SoundBank.Play2D(SoundId.Boom, .95f);
            foreach (var w in windows) SoundBank.PlayAt(SoundId.Rattle, w.position, .8f);
            rig.controller.Shake(.85f);
            Fx.CeilingDust(power.transform.position + Vector3.up * 2.65f, new Vector2(10f, 18f), 36);
            power.Fail();
            phone.Signal = "신호 약함";
            war.enabled = true; StartSiren(.20f); Grounds.Muster();
            yield return Wait(1.6f);
        }

        IEnumerator SkyFlash()
        {
            foreach (var (level, hold) in new[] { (1f, .09f), (.15f, .08f), (.8f, .13f), (.1f, .20f), (.55f, .10f) })
            {
                windowFlash.enabled = true; windowFlash.intensity = 60000f * level; war.Glow(level * 1.2f);
                yield return Wait(hold);
            }
            for (float t = 0; t < .5f; t += Time.deltaTime) { windowFlash.intensity = 33000f * (1f - t / .5f); yield return null; }
            windowFlash.enabled = false; war.Glow(0f);
        }

        /// 사격장 담장 안쪽인가
        bool InRange() { Vector3 p = rig.transform.position; return p.x < 7.6f && p.x > -12f && p.z < 32f && p.z > -10f; }

        /// 실탄을 받고, 모래주머니 뒤에서 정문을 지키다가, 밀려나 사격장으로 물러난다
        IEnumerator Defend()
        {
            var y = Grounds; if (!y.Alarm) { y.Muster(true); war.enabled = true; } Guide.Straight = false; float began = Time.time;
            if (weapon.TotalRounds < 40)
            {
                Hud.Objective("실탄을 받는다"); Aim(y.Crate.transform); y.Voice(1, "조교: 실제 상황이다! 훈련 아니다! 전원 실탄 받아라!"); float nag = Time.time + 9f;
                while (weapon.TotalRounds == 0) { if (Time.time > nag) { nag = Time.time + 12f; y.Voice(0, "세진: 형, 이쪽이에요! 탄부터 받아요!"); Hud.Hint("노란 표시가 있는 상자에서 [E]", 9f); } yield return null; }
            }
            if (weapon.RoundsInMagazine == 0) { Hud.Objective("총을 장전한다"); Hud.Hint("[R] 짧게 눌러 재장전"); phoneView.destination = null; while (weapon.RoundsInMagazine == 0) yield return null; Hud.Hint(null); }

            Hud.Objective("모래주머니 뒤에 붙는다"); Aim(global::WayHome.Yard.Line); y.Voice(1, "조교: 조준경 끼웠으면 모래주머니 뒤에 붙어! 정문만 본다!");
            for (float until = Time.time + 14f; Time.time < until && Vector3.Distance(rig.transform.position, new Vector3(4f, rig.transform.position.y, 55.6f)) > 3.4f;) yield return null;
            phoneView.destination = null; Hud.Objective("정문을 지킨다"); Hud.Hint("[C] 앉기   [오른쪽 버튼] 조준경 보기   [휠] 배율   [왼쪽 버튼] 쏘기", 14f); y.Voice(0, "세진: 형, 이거 진짜예요? 진짜 쏘는 거예요?"); yield return Wait(2.6f);

            // 정문이 터진다
            SoundBank.Play2D(SoundId.Whistle, .8f); yield return Wait(1.3f); Blast(global::WayHome.Yard.Gate + Vector3.up * .6f, 1.1f, 1.4f); y.Breach(); yield return Wait(1.2f); y.Wave(4); y.Voice(1, "조교: 들어온다! 쏴!");
            yield return Hold(y, 1, 40f); if (Telemetry.Current.kills > 0) { yield return Say("표적이 아니었다. 사람이었다.", .2f); } else yield return Wait(1f);
            y.Voice(0, "세진: 또 와요! 형, 탄창 갈아요!"); Hud.Hint("탄이 모자라면 뒤의 상자에서 다시 채운다", 9f); y.Wave(5); yield return Wait(5f); y.Lose(3, new Vector3(.2f, 0, -1f)); Hud.Say("예비군: 맞았다! 한 명 맞았어!");
            yield return Hold(y, 2, 42f); y.Wave(6); yield return Wait(2f); y.Voice(1, "조교: 너무 많다! 못 막는다!"); yield return Wait(4f); y.Lose(4, new Vector3(-.3f, 0, -1f)); yield return Hold(y, 5, 14f);

            // 물러난다
            Hud.Objective("사격장으로 물러난다"); Aim(crate.transform); y.Voice(1, "조교: 물러나! 막사 옆으로 빠져서 사격장으로 가! 뒷산에서 다시 모인다!"); y.Retreat(); Hud.Hint("[Shift] 달리기   노란 표시를 따라간다", 10f); float left = Time.time + 24f;
            while (!InRange()) { if (Time.time > left) { left = Time.time + 16f; Hud.Say("세진: 형! 거기 있으면 죽어요! 사격장으로 와요!"); } yield return null; }
            Hud.Hint(null); y.Voice(1, "조교: 다 왔나! 머리 숙여, 여기서 잠깐 숨 돌린다!"); Debug.Log($"[이야기] 정문을 지킨 시간 {Time.time - began:0}초, 쓰러진 적 {y.Down}/{y.Sent}"); yield return Wait(1f);
        }
        /// 남은 적이 few명 이하가 되거나 시간이 다 될 때까지
        IEnumerator Hold(global::WayHome.Yard y, int few, float most) { for (float until = Time.time + most; Time.time < until && y.Alive > few;) yield return null; }

        /// 무전 한 토막, 그리고 포탄 두 발
        IEnumerator Shelling()
        {
            Hud.Objective(null); phoneView.destination = null;
            StartCoroutine(FadeSiren(0f, 3.2f, .45f));      // 사이렌이 힘없이 꺼진다
            SoundBank.PlayAt(SoundId.RadioStatic, radio.position, 1f, 1f);
            yield return Wait(.8f);
            yield return Say("무전기: …정문이 뚫렸다. 전 인원 뒷산 집결지로 이동하라.", -.2f);
            SoundBank.PlayAt(SoundId.RadioStatic, radio.position, 1f, .92f);
            yield return Wait(.5f);
            Hud.Say("무전기: 반복한다. 뒷산—");
            yield return Wait(.7f);

            SoundBank.PlayAt(SoundId.Whistle, firstShell.position + Vector3.up * 12f, 1f, 1f);
            yield return Wait(1.75f);
            Blast(firstShell.position, 1.3f, 2f); Apply(secondBarracks, true, true);      // 사대에서는 흙 둔덕 너머라 크게 솟아야 보인다
            yield return Wait(.5f);
            SoundBank.Play2D(SoundId.Whistle, .9f);
            yield return Wait(1.7f);
            Blast(secondShell.position, 1f); Apply(rangeWall, true, true);
            Fx.Explosion(secondShell.position + Vector3.up * .8f, .6f);
            if (Grounds != null) Grounds.Close();
            phoneView.DrawMap(); Hud.Resurvey();
            yield return Wait(2.6f);
            Grounds.Voice(1, "조교: 서쪽 벽이 뚫렸다! 한꺼번에 가면 다 죽는다. 흩어져서 뒷산으로 뛰어! 거기서 다시 모인다!"); Grounds.Scatter();
            yield return Wait(3.4f); Grounds.Voice(0, "세진: 형, 뒷산에서 봐요! 꼭 와요!"); yield return Wait(2.2f); ClearRespawn(); enemies.SetActive(true);
            Enter(MissionStep.Attack);
        }

        IEnumerator Attack()
        {
            Guide.Straight = true; Hud.Objective("뒷산 집결지로 간다"); Aim(hill);
            yield return Wait(1.6f);
            if (rig.transform.position.z < 33f)
            {
                yield return Say("오른쪽은 막사, 왼쪽은 무너진 담. 어느 쪽이든 조용히 가야 한다.", .2f);
                Hud.Hint("[Ctrl] 숙이기   [Z] 엎드려 기기   낮출수록 발소리가 줄고 덜 들킨다", 12f);
            }
            while (rig.transform.position.z < 50.5f) { if (rig.controller.IsCrouching || rig.controller.IsProne) Hud.Hint(null); yield return null; }
            Hud.Hint(null);
        }

        IEnumerator Yard()
        {
            Guide.Straight = true; Hud.Objective("뒷산 집결지로 간다"); Aim(hill);
            yield return Wait(.8f);
            bool told = false; foreach (var m in phone.Messages) told |= m.sender == "지은";
            if (!told) phone.Receive("지은", "오빠 뉴스 봤어?? 전화가 안 돼. 이거 보면 답장해.");
            yield return Wait(4f);
            phone.Signal = "신호 없음";
            while (rig.transform.position.z < 92.5f) yield return null;
            Hud.Hint("[Ctrl] 숙이기   비탈의 덤불에서 숙이면 멀리서는 보이지 않는다", 9f);
            Hud.Say("정문을 지났다. 총소리가 멀어진다.");
            Grounds.Voice(0, "세진: 형! 이쪽이에요! 위로 올라와요!");
            while (rig.transform.position.z < 121.5f) yield return null;
        }

        IEnumerator Hill()
        {
            foreach (var e in EnemyAI.All.ToArray()) e.LoseTrack();
            Step = MissionStep.Hill;
            Hud.Objective(null); phoneView.destination = null;
            phone.Signal = "신호 한 칸";
            if (rig.transform.position.z < 121.5f) { Hud.Objective("뒷산 집결지로 간다"); Aim(hill); while (rig.transform.position.z < 121.5f) yield return null; Hud.Objective(null); phoneView.destination = null; }
            Grounds.Gather(); yield return Wait(.5f); IEnumerator Tell(int who, string text, float extra = 0f) { Grounds.Voice(who, text); yield return Wait(Hud.ReadingTime(text) + extra); }
            yield return Tell(0, "세진: 형! 왔네요. 진짜 왔네.", .2f);
            yield return Tell(1, "조교: 하나, 둘, 셋… 여섯. 나온 건 이게 다다.", .3f);
            yield return Tell(2, "예비군: 둘은… 정문에서 못 나왔어.", .5f);
            yield return Tell(1, "조교: 남쪽 들판에 본대가 모인다. 숨 돌리고, 다 같이 산을 넘는다.", .2f);
            bool power = phone.Battery > 0f;
            if (power)
            {
                yield return Say("여기까지는 신호가 한 칸 잡힌다.");
                Hud.Objective("엄마에게 답장한다");
                float until = Time.time + 30f;
                while (!phone.IsOpen && Time.time < until && phone.Battery > 0f) { Hud.Hint("[Tab] 휴대폰 보기"); yield return null; }
                Hud.Hint(null);
                if (!phone.IsOpen) phone.Toggle();
                phone.ShowMessages(true);
                yield return Write("밥 먹었어. 걱정 마. 집으로 갈게.");
                yield return Say("가지 않는다.", 1f);
                if (phone.IsOpen) phone.Toggle();
            }
            else yield return Say("배터리가 다 됐다. 답장도 할 수 없다.", .6f);
            Hud.Objective(null);
            yield return Say("…걸어가면 된다. 41킬로미터.", 1.2f);
            Checkpoint.Last = null;
            if (scenes != null && Cinema.I != null) yield return Cinema.I.Show(scenes.Closing(), scenes.Closed);
            GameSession.Instance.Complete();
        }

        /// 한 글자씩 써 내려간 메시지가 끝내 보내지지 않는다
        IEnumerator Write(string body)
        {
            phone.Write("엄마", "", "쓰는 중", false);
            yield return Wait(.8f);
            for (int i = 1; i <= body.Length; i++)
            {
                phone.Write("엄마", body.Substring(0, i), "쓰는 중", true);
                if (body[i - 1] != ' ') SoundBank.Play2D(SoundId.PhoneTap, .10f);
                yield return Wait(body[i - 1] == '.' ? .55f : UnityEngine.Random.Range(.07f, .15f));
            }
            yield return Wait(.5f);
            phone.Write("엄마", body, "보내는 중…", true);
            yield return Wait(2.6f);
            phone.Write("엄마", body, "전송 안 됨", true);
            SoundBank.Play2D(SoundId.PhoneBuzz, .5f);
            yield return Wait(1f);
        }
    }
}
