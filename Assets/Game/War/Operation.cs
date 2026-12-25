using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 큰 전투 한 판의 공통 규칙: 고비를 차례로 넘고, 넘을 때마다 신호탄이 오르고 아군 전체가 나아간다.
    /// 미션마다 다른 것(자리, 대사, 전차의 길, 이야기)만 물려받은 쪽이 정한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public abstract class Operation : MonoBehaviour
    {
        /// <summary>고비를 푸는 방법: 자리를 차지하고 버틴다, 기관총을 잠재운다, 빼앗아 지킨다, 장갑차나 전차를 부순다, 저격수를 찾아 잡는다, 몰려오는 적을 막아 낸다</summary>
        public enum Task { Hold, Nest, Take, Steel, Hunt, Defend }

        public sealed class Phase
        {
            public string name, goal, holding = "자리를 지킨다", taken; public Task task;
            /// <summary>아군이 버티는 선, 잘 싸우면 밀고 나갈 수 있는 거리, 적의 선, 안에 들어갔을 때 아군이 더 붙는 거리 (모두 z, 미터)</summary>
            public float hold, gain, foe, join = 24f;
            /// <summary>다시 시작하는 자리, 갈 곳, 갈 곳의 땅에서의 높이, 표시를 띄울 높이, 차지했다고 보는 반지름</summary>
            public Vector2 start, target; public float floor, mark = 5f, radius = 14f, yaw;
            /// <summary>지키는 사람의 자리 (x, 땅에서의 높이, z). 앞의 다섯이 기관총을 맡는다</summary>
            public Vector3[] guards = new Vector3[0]; public Func<int, bool> roams = j => j % 3 == 2; /// <summary>지키던 사람이 없어도 그 자리까지 가야 끝난다</summary>
            public bool reach; /// <summary>이만큼은 남아 있어도 차지하는 것으로 친다. 사람이 아주 많은 자리에서 쓴다</summary>
            public int crowd;
            /// <summary>이 고비에 나오는 적 전차의 길, 반쯤 풀었을 때 더 나오는 것(-1 없음)</summary>
            public int[] steel = new int[0]; public int late = -1; public float seconds = 22f;
            /// <summary>막아 내는 고비: 물결마다 몰려오는 사람 수, 물결마다 나오는 전차의 길(-1 없음), 한꺼번에 날아오는 드론, 처음에 숨 돌릴 시간, 물결을 막을 때마다 하는 말</summary>
            public int[] waves = new int[0], rolls = new int[0], darts = new int[0]; public float ready = 20f; public string[] held = new string[0];
            /// <summary>넘었을 때, 처음 들어갔을 때, 다시 시작할 때의 말</summary>
            public string[] won = new string[0], entered = new string[0], again = new string[0];
            /// <summary>자동 시험이 지나가는 길</summary>
            public Vector2[] path = new Vector2[0]; internal List<int> squads = new();
        }

        public static Operation I { get; private set; }
        public PlayerRig rig; public Battle battle; public Transform gun; public Artillery guns; [Tooltip("꺼 둔 전차 본: 아군, 적")] public Tank[] tanks;
        /// <summary>차례대로 하는 중이 아니어도 시작 장면을 튼다. 촬영이 쓴다.</summary>
        public static bool WithStory;
        /// <summary>제목 화면의 배경으로만 쓰이는 중이다.</summary>
        public bool Dormant { get; private set; }

        // ---------------------------------------------------------------- 미션마다 정하는 것
        public Phase[] Phases { get; private set; } protected abstract Phase[] Plan();
        /// <summary>전차가 지나가는 길. 앞쪽이 적, 뒤의 Friends개가 아군이다.</summary>
        protected abstract Vector2[][] Ways { get; } protected virtual int Friends => 0;
        /// <summary>아군 전차가 고비마다 멈추는 자리의 번호</summary>
        protected virtual int Halt(int friend, int phase) => 0;
        /// <summary>마지막 고비 뒤의 아군 선, 걸어온 거리를 재는 끝</summary>
        protected abstract float Rest { get; }
        protected virtual float QuietTime => 17f; protected virtual string LogName => "mission"; protected virtual IEnumerator OpeningScene => null; protected virtual IEnumerator ClosingScene => null; protected virtual void Opened() { } protected virtual void Closed() { }
        /// <summary>첫 고비를 시작할 때 하는 말과 일. first는 다시 시작한 것이 아닐 때</summary>
        protected abstract IEnumerator Opens(bool first);
        /// <summary>고비가 바뀌어 새로 시작할 때 (fresh는 장면을 새로 불러왔을 때)</summary>
        protected virtual void Enters(int step, bool fresh) { } protected virtual void Leaves(int step) { } protected virtual void Over() { }
        /// <summary>결과 화면의 큰 글과 작은 글</summary>
        public abstract (string, string) Words { get; }
        public virtual Rescue Rescue => null;
        /// <summary>지키는 자리의 높이. 다리나 옥상은 한 높이라서 땅의 기복을 뺀다</summary>
        protected virtual float Lift(Vector3 w) => w.y;
        /// <summary>분대가 맡는 세로 줄 (x)</summary>
        public virtual float Home(int k, int columns, int row) => -132f + 264f * (k + (row % 2) * .5f + .25f) / columns;
        /// <summary>아직 넘길 수 없다 (누군가를 기다리는 중)</summary>
        protected virtual bool Waits => false;
        /// <summary>안에 들어왔는가. 보통은 갈 곳에서 radius 안이다</summary>
        protected virtual bool Entered(Vector3 me, Phase p) => distance(float2(me.x, me.z), p.target) < p.radius && Mathf.Abs(me.y - Field.I.Height(me) - p.floor) < 2.6f;

        // ---------------------------------------------------------------- 쓰러져서 장면을 다시 불러와도 남는 것
        static Telemetry run; static int saved, banked, tries, steel; static float spent, total; static float[] took = new float[8]; static int[] fell = new int[8];
        /// <summary>시험할 때 고를 수 있는 시작 고비. 한 번 쓰면 지워진다.</summary>
        public static int? StartAt;

        public int Step { get; protected set; } public int Fights => Phases.Length; public virtual bool Fighting => Step < Fights; public virtual Phase Here => Phases[Mathf.Min(Step, Fights - 1)]; public int Passed => Mathf.Min(Step, Fights); public string Name => Fighting ? Here.name : "";
        /// <summary>지금 고비를 푼 정도 (0~1)</summary>
        public float Progress { get; protected set; }
        /// <summary>플레이어가 전선을 밀고 있는 정도 (0~1)</summary>
        public float Push { get; protected set; } = .35f;
        public int Kills => before + battle.Kills; public int Tanks => steel + battle.Tanks; public int Deaths => Telemetry.Current.deaths; public float Minutes => (total + spent) / 60f; public bool Inside { get; protected set; } public bool Contested { get; protected set; } public bool Ended { get; protected set; }
        /// <summary>처음 시작하는 고비, 열린 보급 상자의 단계, 빼앗길 위험에 놓인 고비(-1 없음)</summary>
        protected virtual int Entry => 0; public virtual int Stock => Passed; public virtual int Risk => Fighting && Here.task == Task.Defend && losing > .06f ? Step : -1;
        /// <summary>갈 곳 표시에 대신 쓸 글, 오른쪽 위의 글, 쓰러졌을 때의 글</summary>
        public virtual string Told => Stand; public virtual string Corner => Kills > 0 ? $"처치 {Kills}" : ""; public virtual (string, string) Fallen => ("쓰러졌다", $"{Name}부터 다시 시작한다");
        /// <summary>화면 위에 보일 양편의 수와 가득 찼을 때의 수</summary>
        public virtual (string tag, int ours, int theirs, float most, float all) Count => ("", battle.Alive(0), battle.Alive(1), battle.squadsPerSide * War.PerSquad, battle.squadsPerSide * War.PerSquad);
        public Nest Nest { get; private set; } public Marksmen Marksmen { get; private set; } /// <summary>저격수의 자리 (x, 땅에서의 높이, z). 한 사람에 네 자리씩</summary>
        [Tooltip("저격수의 자리 (x, 높이, z), 한 사람에 네 자리씩")] public Vector3[] perches = new Vector3[0]; /// <summary>마지막 고비 뒤에 아직 할 일이 남았는가. 남았으면 끝 장면을 미룬다</summary>
        protected virtual bool Busy => false; public Mates Mates { get; private set; } public float ChargeAt { get; protected set; } = -1f;
        public float Walked => Phases[Mathf.Min(Passed, Fights - 1)].hold - Phases[0].hold + (Passed == Fights ? Rest - Phases[Fights - 1].hold : 0);
        public Vector3 Target => Field.I.On(Here.target.x, Here.target.y, Here.floor + Here.mark);
        /// <summary>기관총이 플레이어를 겨누고 있는가</summary>
        public bool Hot => Fighting && Here.task == Task.Nest && Nest != null && Nest.AtPlayer && !Nest.Down;

        int first, before, seen; float lastKill, chargeUntil, nextRaid, quietAt, nextWarn, nextLine; bool warned, cheered, taught, last, offered; Tank[] friends; readonly List<Tank> prey = new(); readonly HashSet<Tank> called = new(); readonly Queue<(string text, float wait)> lines = new();

        protected virtual void Awake()
        {
            if (Flow.Free != null && this is not (Skirmish or Endure) && Skirmish.Replace(this)) { enabled = false; return; }
            I = this; Phases = Plan(); friends = new Tank[Friends]; Dormant = Flow.AtTitle; if (Dormant) StartAt = 1; if (run != Telemetry.Current || Flow.Running && Loading.Busy) { run = Telemetry.Current; saved = Flow.Running ? Mathf.Clamp(Flow.Resume, 0, Fights - 1) : 0; Flow.Resume = 0; banked = tries = steel = 0; spent = total = 0; Array.Clear(took, 0, 8); Array.Clear(fell, 0, 8); stood = 0; }
            string[] a = Environment.GetCommandLineArgs(); int k = Array.IndexOf(a, "-stage"); if (k >= 0 && tries == 0 && saved == 0) saved = Mathf.Clamp(int.Parse(a[k + 1]), 0, Fights - 1); Step = StartAt ?? saved; StartAt = null; tries++; before = banked; Ease();
        }
        protected virtual void OnDestroy() { if (I == this) I = null; }

        /// 전투가 병사를 세우기 전에 묻는다: 양편의 선
        public float2 Begin() { if (Dormant) return Asleep; var p = Here; return new(p.hold + p.gain * Push, p.foe); }
        protected virtual float2 Asleep => new(-52f, 8f);

        /// 진지마다 지키는 분대를 둔다. 이미 지나온 진지는 비운다
        public void Post(Battle b)
        {
            int need = Phases.Sum(p => (p.guards.Length + War.PerSquad - 1) / War.PerSquad), at = first = b.Squads.Length - need; var units = b.Squads; var men = b.Men;
            for (int g = 0; g < Phases.Length; g++)
            {
                var p = Phases[g]; p.squads.Clear(); for (int from = 0; from < p.guards.Length; from += War.PerSquad)
                {
                    int s = at++; p.squads.Add(s); var q = units[s]; float2 mid = p.task == Task.Take || p.guards.Length <= War.PerSquad ? p.target : float2(p.guards[from].x, p.guards[from].z); q.at = q.old = q.mean = mid; q.post = 1; q.home = mid.x; q.order = Order.Fight; q.until = 1e9f; units[s] = q;
                    for (int j = 0; j < War.PerSquad; j++)
                    {
                        int i = s * War.PerSquad + j; var m = men[i]; if (from + j >= p.guards.Length) { m.alive = 0; m.until = 1e9f; men[i] = m; continue; } Vector3 w = p.guards[from + j]; m.pos = m.goal = float2(w.x, w.z); m.lift = Lift(w); m.slot = m.pos - mid; m.nerve = m.lift > 0f || !p.roams(j) ? .9f : .3f; m.guard = 1; if (g < Step) { m.alive = 0; m.until = 1e9f; } men[i] = m;
                    }
                }
            }
            int nest = Array.FindIndex(Phases, p => p.task == Task.Nest); var here = Phases[Mathf.Min(Step, Fights - 1)]; Mates = new Mates(b, rig, here.start); if (nest >= 0) Nest = new Nest(b, rig, Phases[nest].squads[0] * War.PerSquad, gun, new Vector3(Phases[nest].target.x, Phases[nest].floor, Phases[nest].target.y)); int hunt = Array.FindIndex(Phases, p => p.task == Task.Hunt); if (hunt >= 0 && perches.Length > 0) Marksmen = new Marksmen(b, rig, Phases[hunt].squads[0] * War.PerSquad, perches);
        }

        IEnumerator Start()
        {
            var at = Here.start; rig.controller.Teleport(Field.I.On(at.x, at.y, .05f), Here.yaw); lastKill = Time.time + 20f; battle.PlayerKill += _ => { lastKill = Time.time; Push = Mathf.Min(1f, Push + .05f); warned = false; }; rig.health.Died += _ => { banked = Kills; steel = Tanks; if (Fighting) fell[Step]++; };
            if (Dormant) { Sleep(); yield return null; Armor(1, true); yield break; } Weather.Veil = 0f; Officer.Begin(this); Overflight.Begin(this);
            yield return null; Hud.Objective(Here.goal); if (Array.Exists(Environment.GetCommandLineArgs(), a => a == "-perf")) yield break;
            bool fresh = tries <= 1, tale = (Flow.Opening | WithStory) && fresh && Step == Entry && Cinema.I != null && OpeningScene != null; WithStory = false;
            if (tale) { ChargeAt = float.MaxValue; yield return Cinema.I.Show(OpeningScene, Opened); lastKill = Time.time + 20f; battle.tankTruce = Time.time + 14f; }
            Armor(Step, true); Enters(Step, true); battle.Truce(Step == Entry ? 6f : 4f); if (Step == Entry) yield return Opens(fresh); else foreach (string t in Here.again) Tell(t, 1.5f);
        }
        /// 제목 화면의 배경
        protected virtual void Sleep() { }

        protected void Charge(float seconds) { battle.charge = true; chargeUntil = Time.time + seconds; Vector3 me = rig.transform.position; Flare.Launch(Field.I.On(Mathf.Clamp(me.x + 14f, -60, 60), me.z + 24f)); SoundBank.Play2D(SoundId.Whistle, .7f); }
        /// <summary>이어서 할 말</summary>
        public void Radio(params string[] said) { foreach (string t in said) Tell(t, .3f); }
        /// <summary>급한 말: 바로 외친다.</summary>
        public void Shout(string text) { if (rig.health.IsDead || !Fighting) return; Hud.Say(text); nextLine = Time.time + 2.2f; }
        /// <summary>싸움이 끝난 뒤에도 들리는 말</summary>
        public void Call(string text) { if (rig.health.IsDead) return; Hud.Say(text); nextLine = Time.time + Hud.ReadingTime(text); }
        /// <summary>화면에 따로 띄울 자리: 이름과 자리</summary>
        public virtual (string on, Vector3 at, string goal) Sign => default;
        protected void Tell(string text, float wait = .4f) { if (lines.Count == 0) nextLine = Mathf.Max(nextLine, Time.time); lines.Enqueue((text, wait)); }
        protected void Hush() { lines.Clear(); nextLine = Time.time; }

        // ---------------------------------------------------------------- 전차
        public int FoeTanks { get { int n = 0; foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) n++; return n; } }
        protected Tank Roll(int team, Vector2[] way, int from = 0) { var t = Instantiate(tanks[team]); t.name = team == 0 ? "아군 전차" : "적 전차"; t.gameObject.SetActive(true); t.Begin(way[from], way[(from + 1)..]); return t; }
        /// 고비마다 나오는 전차
        protected virtual void Armor(int s, bool fresh)
        {
            if (!fresh) battle.Reinforce(); prey.Clear(); if (s >= Fights || tanks == null || tanks.Length < 2) return; foreach (int w in Phases[s].steel) prey.Add(Roll(1, Ways[w])); int own = Ways.Length - Friends;
            for (int k = 0; k < Friends; k++) { int stop = Halt(k, s), from = s == 0 ? 0 : Halt(k, s - 1); var way = Ways[own + k]; if (fresh) friends[k] = Roll(0, way[..(stop + 1)], from); else if (friends[k] != null && !friends[k].Dead && stop > from) friends[k].Go(way[(from + 1)..(stop + 1)]); }
        }
        public virtual void TankDown(Tank t)
        {
            if (!Fighting) return; if (t.team == 0) { Tell("박도윤 하사: 우리 전차가 맞았다! 연기 뒤로 붙어!"); return; } Push = Mathf.Min(1f, Push + .22f); Hush(); Tell(FoeTanks > 0 ? "문태식: 한 대 잡았다! 아직 더 있어!" : "문태식: 잡았다! 길이 열렸다, 붙어서 나가자!", .2f); if (battle.guns != null && battle.guns.Calls > 0 && !Ride.On) Hud.Hint("[T] 겨눈 곳에 포격 부르기", 7f);
        }
        void Watch()
        {
            if (!Fighting) return; Vector3 me = rig.transform.position; foreach (var t in Tank.All)
            {
                if (t.team == 0 || t.Dead) continue; float d = Vector3.Distance(t.transform.position, me); if (d < 135f && called.Add(t)) { Shout($"문태식: {t.Label}다! {Mates.Hour(t.transform.position - me)} 방향, {Mathf.RoundToInt(d / 10f) * 10}미터! {(Ride.On ? "포 돌려!" : "바주카포!")}"); if (!taught && !Ride.On) { taught = true; Hud.Hint("[4] 또는 [Q]  바주카포      옆과 뒤는 한 발, 앞은 두 발", 12f); } }
                else if (t.Threat > .3f && Time.time > nextWarn) { nextWarn = Time.time + 22f; Shout(Ride.On ? "문태식: 저놈 포신이 우리를 본다! 움직여, 옆 보이지 말고!" : "문태식: 포신이 이쪽을 본다! 멈추지 말고 움직여!"); }
            }
        }

        protected virtual void Update()
        {
            if (Dormant) { if (Time.deltaTime > 0f) Nest?.Tick(Time.deltaTime, false, false); return; }
            if (Cinema.Playing) { } else if (lines.Count > 0 && Time.time > nextLine + lines.Peek().wait) { var l = lines.Dequeue(); Hud.Say(l.text); nextLine = Time.time + Hud.ReadingTime(l.text); }
            else if (Fighting && !rig.health.IsDead) { string say = Mates.Speak(Time.time > nextLine + 1.5f); if (say != null) { Hud.Say(say); nextLine = Time.time + 2.6f; } }
            float dt = Time.deltaTime; if (dt <= 0f) return; Watch(); if (Fighting && !offered && spent > 34f && !rig.inputs.simulated && lines.Count == 0 && Time.time > nextLine) { offered = true; if (Flow.Chosen("note_send") == 0) Hud.Hint("[X] 보는 곳으로 분대를 보낸다. 다시 누르면 돌아온다", 10f); } if (Fighting && rig.CanAct && !Ride.On && !rig.inputs.simulated && rig.inputs.sendDown) { string yes = Mates.Send(); Flow.Record("note_send", 1); if (yes != null) { Hud.Say(yes); nextLine = Time.time + 2.4f; } } bool act = GameSession.IsPlaying && !rig.health.IsDead && !Cinema.Playing;
            // 양편의 선: 플레이어가 잘 싸우면 앞으로, 오래 숨어 있으면 뒤로
            if (Fighting)
            {
                var p = Here; if (act) spent += dt; Vector3 me = rig.transform.position; bool ahead = me.z > battle.line.x + 6f; if (ahead) Push = Mathf.Min(1f, Push + dt * .006f); else if (Time.time - lastKill > 45f) { Push = Mathf.Max(0f, Push - dt / 150f); if (Push < .12f && !warned) { warned = true; Tell("박도윤 하사: 우리 쪽이 밀린다! 앞으로 나와서 쏴!"); } }
                Lines(p, dt);
            }
            else battle.line.x = Mathf.MoveTowards(battle.line.x, Rest, dt * 2f);
            if (battle.charge && Time.time > chargeUntil) battle.charge = false;
            Nest?.Tick(dt, Fighting && Here.task == Task.Nest && Time.time > ChargeAt, act); Marksmen?.Tick(dt, Fighting && Here.task == Task.Hunt, act); if (act) Judge(dt);
        }
        /// 양편의 선을 옮긴다
        protected virtual void Lines(Phase p, float dt)
        {
                float to = p.hold + p.gain * Push + (Inside ? p.join : 0f) - 8f * Mathf.Min(FoeTanks, 2) - (Time.time < ChargeAt ? 22f : 0f), me = rig.transform.position.z; bool led = Time.time > ChargeAt && !rig.health.IsDead && me > battle.line.x + 6f;
                if (led) to = Mathf.Max(to, Mathf.Min(me - 5f, p.hold + p.gain + p.join * .5f));      // 플레이어가 앞장서면 아군도 따라붙는다. 혼자 두지 않는다
                battle.line.x = Mathf.MoveTowards(battle.line.x, to, dt * (battle.charge ? 3.3f : Inside || led ? 2.8f : 1.2f)); battle.line.y = Mathf.MoveTowards(battle.line.y, p.foe, dt * 4.4f);
        }

        /// 이 고비를 지키던 사람 가운데 가까이 살아 있는 수
        protected int Near(int g, Vector3 p, float reach) { int n = 0; foreach (int s in Phases[g].squads) for (int j = 0; j < War.PerSquad; j++) { var m = battle.Men[s * War.PerSquad + j]; if (m.alive == 1 && distance(m.pos, float2(p.x, p.z)) < reach) n++; } return n; }
        /// 되찾으러 온 적까지 센다
        protected int Foes(Vector3 p, float reach, float floor) { int n = 0; var men = battle.Men; for (int i = men.Length / 2; i < men.Length; i++) if (men[i].alive == 1 && Mathf.Abs(men[i].lift - floor) < 3f && distance(men[i].pos, float2(p.x, p.z)) < reach) n++; return n; }
        /// <summary>지금 고비를 바로 넘긴다. 촬영과 시험이 쓴다.</summary>
        public void Skip()
        {
            if (!Fighting) return; if (Here.task == Task.Steel) { foreach (var t in prey) if (t != null && !t.Dead) for (int k = 0; k < 6 && !t.Dead; k++) t.Strike(t.transform.position + Vector3.up, Vector3.forward, -1); return; } if (Step == Fights - 1) { Win(); return; } if (Here.task == Task.Hunt) { Marksmen.Clear(); return; }
            if (Here.task == Task.Defend) { Win(); return; } foreach (int s in Here.squads) for (int j = 0; j < (Here.task == Task.Nest ? Nest.Hands : War.PerSquad); j++) battle.Fall(s * War.PerSquad + j, Vector3.forward, -1, 1e9f); if (Here.task == Task.Take) Win();
        }

        protected virtual void Judge(float dt)
        {
            Vector3 me = rig.transform.position; if (Contested || Inside && Progress > .5f) Music.Heat(5f); Inside = Contested = false; Last = null; if (!Fighting) { if (!Ended && !Busy && Time.time - quietAt > QuietTime) { Ended = true; StartCoroutine(Finish()); } return; }
            var p = Here; Vector3 spot = new(p.target.x, 0, p.target.y);
            switch (p.task)
            {
                case Task.Hold:
                    Inside = Entered(me, p); First(p); int close = Inside ? Near(Step, me, 15f) : 0; Contested = close > 0; Point(p, me, close, true); Progress = Mathf.Clamp01(Progress + dt * (!Inside ? -.05f : close == 0 ? .2f : close <= 2 ? .07f : close <= 4 ? .03f : 0f)); if (Waits) Progress = 0f; else if (Progress >= 1f || !p.reach && Near(Step, spot, 40f) == 0) Win(); break;
                case Task.Nest:
                    Progress = Nest.Press; if (Nest.AtPlayer && seen < 1) { seen = 1; Tell("한지호: 기관총이 이쪽으로 돈다! 숙여!"); } if (Nest.Down && !cheered) { cheered = true; Tell("박도윤 하사: 사수가 고개를 숙였다! 계속 쏴, 우리가 붙는다!"); } if (Nest.Crew == 0) Win(); break;
                case Task.Take:
                    Inside = Entered(me, p); int left = Inside ? Mathf.Max(0, Foes(spot, p.radius * .8f, p.floor) - p.crowd) : 0; bool longer = p.seconds > 40f; Contested = left > (longer ? 5 : 2); Point(p, me, left); bool armor = false; foreach (var t in Tank.All) armor |= t.team == 1 && !t.Dead && Vector3.Distance(t.transform.position, spot) < 62f;
                    Progress = Mathf.Clamp01(Progress + dt * (!Inside ? -.012f : left == 0 ? 1f / p.seconds : left <= 2 ? (longer ? .85f : .44f) / p.seconds : longer ? (left <= 5 ? .5f : .25f) / p.seconds : 0f) * (armor ? .45f : 1f)); if (!last && p.late >= 0 && Progress > .4f && tanks != null && tanks.Length > 1) { last = true; Roll(1, Ways[p.late]); }
                    if (Inside && p.floor <= 0f && Time.time > nextRaid && Raiders() < (longer ? 10 : 5)) { if (seen < 1) Push = Mathf.Max(Push, .8f); nextRaid = Time.time + (longer ? 9f : 14f); Raid(spot); } First(p); if (Progress >= 1f) Win(); break;
                case Task.Defend:
                    Stem(dt, p, spot, me); break;
                case Task.Hunt:
                    Progress = 1f - Marksmen.Left / (float)Marksmen.Count; if (Marksmen.Left == 0) Win(); break;
                case Task.Steel:
                    int down = 0; foreach (var t in prey) if (t == null || t.Dead) down++; float worn = 0f; foreach (var t in prey) if (t != null && !t.Dead) worn = Mathf.Max(worn, 1f - t.Armor / 100f); Progress = (down + worn) / Mathf.Max(1, prey.Count); if (prey.Count > 0 && down == prey.Count) Win(); break;
            }
        }
        // ---------------------------------------------------------------- 몰려오는 적을 막아 낸다
        /// 쓰러져 다시 시작해도 막아 낸 물결은 남는다
        static int stood; int sent; float waveAt, since, rushNext, losing; bool rushing, shelled;
        protected virtual int Waves => Here.waves.Length; protected virtual int Swell(int w) => Mathf.RoundToInt(Here.waves[w] * (Flow.Data.level == 0 ? .8f : Flow.Data.level == 2 ? 1.2f : 1f));
        /// <summary>몇 번째 물결인가 (0부터), 지금 몰려오는 중인가, 빼앗길 뻔한 정도</summary>
        public int Wave => stood; public bool Rushing => rushing; public float Losing => losing; protected float Break = 15f;
        /// <summary>물결이 시작할 때와 막아 냈을 때</summary>
        protected virtual void WaveStarts(int w) { var p = Here; if (w < p.rolls.Length && p.rolls[w] >= 0 && tanks != null && tanks.Length > 1) Roll(1, Ways[p.rolls[w]]); if (w < p.darts.Length && p.darts[w] > 0) Drones.I?.Swarm(p.darts[w]); }
        protected virtual void WaveEnds(int w) { var p = Here; if (w < p.held.Length) Tell(p.held[w], .3f); }
        /// 다음 물결까지 기다린다 (이야기가 끼어들 때 늘린다)
        protected virtual bool Pause => false;
        protected virtual void Overrun() { Hush(); Shout("박도윤 하사: 밀렸다! 뒤로 모여! 한 번 더 막는다!"); Charge(16f); battle.Truce(3f); }
        void Stem(float dt, Phase p, Vector3 spot, Vector3 me)
        {
            float now = Time.time; Inside = Entered(me, p); if (guns != null) guns.calm = Mathf.Max(guns.calm, now); /* 여느 포격은 쉬고, 물결 앞에만 떨어진다 */ if (waveAt == 0f) { if (!Inside) return; waveAt = now + p.ready; First(p); } if (Pause) waveAt = Mathf.Max(waveAt, now + 9f); int foes = Foes(spot, 19f, p.floor), ours = Allies(spot, 19f) + (Inside ? 5 : 0), left = rushing ? Raiders() : 0, crowd = Swell(stood); Contested = rushing && foes >= 4; if (rushing) Music.Heat(5f);
            if (!rushing)
            {
                // 물결 앞에 포탄이 먼저 온다
                losing = Mathf.MoveTowards(losing, 0f, dt / 10f); if (!shelled && now > waveAt - 6.5f) { shelled = true; if (guns != null) { guns.Rain(Vector3.Lerp(spot, me, .5f), 2 + Mathf.Min(3, stood), 2.4f); Shout("박도윤 하사: 포탄 온다! 엎드려!"); } }
                if (now >= waveAt) { rushing = true; sent = 0; since = now; rushNext = 0f; SoundBank.Play2D(SoundId.Whistle, .5f); Shout(stood == Waves - 1 && Waves < 90 ? "박도윤 하사: 온다! 이번이 마지막이다, 여기서 막아!" : "박도윤 하사: 온다! 자리 지켜!"); WaveStarts(stood); } return;
            }
            float t = now - since; if (sent < crowd && now > rushNext) { rushNext = now + 2.4f; int come = Raid(spot); sent = come > 0 ? sent + come : battle.Finite && sent > 0 ? crowd : sent; } bool all = sent >= crowd || t > 48f;
            losing = Mathf.Clamp01(losing + dt * (foes >= 4 && foes > ours ? 1f / 20f : foes < 3 ? -1f / 8f : -1f / 30f)); if (losing >= 1f) { losing = 0f; rushing = shelled = false; waveAt = now + Break; Settle(); battle.Reinforce(); Overrun(); return; }
            float done = Mathf.Clamp01(.35f * sent / Mathf.Max(1f, crowd) + (all ? .65f * (1f - left / (float)Mathf.Max(8, crowd)) : 0f)); Progress = Waves > 90 ? done : (stood + done) / Waves;
            if (all && left <= 4 && foes < 3 || t > 100f && foes < 6) { rushing = shelled = false; Settle(); int w = stood; stood++; waveAt = now + Break; if (guns != null) guns.Grant(1); Drones.I?.Grant(); if (stood >= Waves) { Win(); return; } battle.Reinforce(); Hush(); Music.Sting("won", .3f); WaveEnds(w); }
        }
        /// 표시에 대신 쓸 글
        string Stand
        {
            get
            {
                if (!Fighting || Here.task != Task.Defend || waveAt == 0f) return null; if (!Inside) return $"자리로 돌아가 막는다   {Vector3.Distance(rig.transform.position, Target):0} m"; if (!rushing) return Pause ? null : $"{stood + 1}차 공격까지  {Mathf.CeilToInt(Mathf.Max(0f, waveAt - Time.time))}초"; return losing > .06f ? $"자리를 빼앗기고 있다   남은 적 {Raiders()}명" : $"{stood + 1}차 공격   남은 적 {Raiders()}명";
            }
        }
        protected int Allies(Vector3 p, float reach) { int n = 0; var men = battle.Men; for (int i = 0; i < men.Length / 2; i++) if (men[i].alive == 1 && distance(men[i].pos, float2(p.x, p.z)) < reach) n++; return n; }
        /// 되찾으러 오던 분대가 제 싸움으로 돌아간다
        protected void Settle() { var q = battle.Squads; for (int k = q.Length / 2; k < q.Length; k++) if (q[k].raid == 1) { var u = q[k]; u.raid = 0; u.until = Time.time; q[k] = u; } }

        void First(Phase p) { if (!Inside || seen >= 1) return; seen = 1; foreach (string t in p.entered) Tell(t, .4f); }
        /// 촬영용: 시작이나 끝의 장면
        internal (IEnumerator scene, System.Action then) Tale(bool end) => end ? (ClosingScene, Closed) : (OpeningScene, Opened);
        IEnumerator Finish() { var s = ClosingScene; if (s != null && Cinema.I != null) yield return Cinema.I.Show(s, Closed); GameSession.Instance.Complete(); }

        /// <summary>옥상처럼 좁은 곳에 몇 명만 남았을 때 가장 가까운 적의 자리와 남은 수. 표시가 이 적을 가리킨다</summary>
        public Vector3? Last { get; private set; } public int LastFew { get; private set; }
        void Point(Phase p, Vector3 me, int left, bool open = false)
        {
            Last = null; LastFew = left; if (!Inside || left == 0 || left > 5 || p.floor < 8f && !open) return; var men = battle.Men; float near = 1e9f; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || Mathf.Abs(m.lift - p.floor) > 3f || distance(m.pos, float2(p.target.x, p.target.y)) > p.radius * .8f + (open ? 8f : 0f)) continue; Vector3 at = Field.I.On(m.pos.x, m.pos.y, m.lift + 2.5f); float d = Vector3.Distance(at, me); if (d < near) { near = d; Last = at; } }
        }
        /// <summary>높은 곳에 남은 적의 자리. 자동 시험이 적는다</summary>
        public string Left { get { if (Here.floor < 8f) return ""; string s = ""; var men = battle.Men; for (int i = men.Length / 2; i < men.Length; i++) if (men[i].alive == 1 && Mathf.Abs(men[i].lift - Here.floor) < 3f && distance(men[i].pos, float2(Here.target.x, Here.target.y)) < 13f) s += $"({men[i].pos.x:0.0},{men[i].pos.y:0.0})"; return s; } }
        /// <summary>갈 곳에 있는 적의 수와 그 가운데 처음부터 지키던 수. 자동 시험이 적는다.</summary>
        public string Close { get { Vector3 y = new(Here.target.x, 0, Here.target.y); return $"{Foes(y, 13f, Here.floor)}({Near(Mathf.Min(Step, Fights - 1), y, 13f)})"; } }

        /// 되찾으러 온 사람 가운데 아직 서 있는 수
        protected int Raiders() { int n = 0; for (int k = battle.Squads.Length / 2; k < first; k++) if (battle.Squads[k].raid == 1) n += battle.Squads[k].alive; return n; }
        /// 가까운 분대 하나가 되찾으러 온다
        protected int Raid(Vector3 yard)
        {
            battle.prize = float2(yard.x, yard.z); var q = battle.Squads; int best = -1; float near = 1e9f; for (int k = q.Length / 2; k < first; k++) { if (q[k].raid == 1 || q[k].alive < (battle.Finite ? 3 : 5) || q[k].mean.y < yard.z + 6f) continue; float d = distance(q[k].mean, battle.prize); if (d < near) { near = d; best = k; } } if (best < 0) return 0; var u = q[best]; u.raid = 1; u.until = Time.time; q[best] = u; return u.alive;
        }

        /// 이 고비에서 쓰러진 만큼 덜 아프게 한다. 자유 전투는 되살아나는 싸움이라 그대로 둔다
        void Ease() => Flow.Mercy = this is Skirmish or Endure ? 1f : Flow.Ease(fell[Mathf.Min(Step, 7)]);
        /// 고비를 넘었다. 마지막이면 적 전체가 물러난다
        void Win()
        {
            int s = Step; bool end = s == Fights - 1; if (end) foreach (var p in Phases) foreach (int k in p.squads) for (int j = 0; j < War.PerSquad; j++) { int i = k * War.PerSquad + j; var m = battle.Men[i]; m.guard = 0; if (m.lift > 0f) { m.alive = 0; m.until = 1e9f; } var men = battle.Men; men[i] = m; }
            took[s] = spent; total += spent; Write(s); spent = 0; Step = s + 1; Ease(); if (Flow.Scaled) rig.health.hurt = Flow.Hurt * Today.Harsh; saved = end ? 0 : Step; Progress = 0; Push = .35f; seen = 0; warned = cheered = last = false; nextRaid = 0; lastKill = Time.time + 15f;
            Mates.Call(); stood = sent = 0; waveAt = losing = 0f; rushing = shelled = false; Settle(); bool stay = !end && Phases[s + 1].task == Task.Defend; Music.Sting("won", .42f); if (stay) battle.Truce(6f); else Charge(26f); battle.tankTruce = Time.time + 8f; if (guns != null) guns.Grant(1); Drones.I?.Grant(); Armor(Step, false); Hush(); foreach (string t in Phases[s].won) Tell(t, .6f); Leaves(s); if (!end) { Enters(Step, false); Hud.Objective(Here.goal); Hud.Saved(); Flow.Mark(Step); } else Hud.Objective(""); banked = Kills;
            if (!end) return; battle.over = true; quietAt = Time.time; for (int q = battle.Squads.Length / 2; q < battle.Squads.Length; q++) { var u = battle.Squads[q]; u.raid = u.post = 0; var all = battle.Squads; all[q] = u; } Over();
        }

        /// 균형을 고치려고 이 PC에만 적어 둔다: 고비마다 걸린 시간, 쓰러진 횟수, 명중률
        void Write(int s) { if (rig.inputs.simulated) return; try { Directory.CreateDirectory(Telemetry.Folder); string p = Path.Combine(Telemetry.Folder, LogName + ".csv"); if (!File.Exists(p)) File.WriteAllText(p, "언제,고비,초,쓰러짐,무기,쏜 탄(누적),맞은 탄(누적),처치(누적)\n", new System.Text.UTF8Encoding(true)); File.AppendAllText(p, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{Phases[s].name},{took[s]:0},{fell[s]},{Roles.I.roles[Roles.I.Current].name},{Telemetry.Current.shots},{Telemetry.Current.hits},{Kills}\n"); } catch (IOException e) { Debug.LogWarning($"미션 기록을 적지 못했습니다: {e.Message}"); } }
        public string Report => string.Join("   ", Phases.Select((p, i) => $"{p.name} {Clock(took[i])}")); public static string Clock(float s) => $"{(int)s / 60}분 {(int)s % 60:00}초"; public string Trace => string.Join("/", Phases.Select((_, i) => $"{took[i]:0}")) + " s, 쓰러짐 " + string.Join("/", Phases.Select((_, i) => $"{fell[i]}"));
        /// <summary>결과 화면에 공통으로 적는 줄</summary>
        protected string Tally { get { var s = Telemetry.Current; float hit = s.shots == 0 ? 0 : 100f * s.hits / s.shots; return $"넘은 고비  {Passed} / {Fights}      걸린 시간  {Clock(Minutes * 60f)}\n쓰러뜨린 적  {Kills}명      멈춘 전차  {Tanks}대\n쓰러진 횟수  {s.deaths}번      명중률  {hit:0}%"; } }
    }
}
