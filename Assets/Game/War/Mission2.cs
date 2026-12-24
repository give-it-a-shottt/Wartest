using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Random = UnityEngine.Random;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 미션 2 "들판". 고비 세 곳을 넘을 때마다 신호탄이 오르고 아군 전체가 함께 나아간다.
    /// 교통호까지 간다 → 기관총 진지를 잠재운다 → 지휘소를 차지한다 → 적이 물러나고 조용해진다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class Mission2 : MonoBehaviour
    {
        public enum Stage { Trench, Nest, Post, Quiet, End }
        public static Mission2 I { get; private set; }

        public PlayerRig rig; public Battle battle; public Transform gun; public Artillery guns; [Tooltip("꺼 둔 전차 본: 아군, 적")] public Tank[] tanks; public Story2 story;
        /// <summary>차례대로 하는 중이 아니어도 시작 장면을 튼다. 촬영이 쓴다.</summary>
        public static bool WithStory;
        /// <summary>제목 화면의 배경으로만 쓰이는 중이다.</summary>
        public bool Dormant { get; private set; }

        /// <summary>전차가 나타나서 지나가는 길: 적 여섯 대, 아군 두 대. 전장을 만들 때 이 길 위에는 물건을 두지 않는다.</summary>
        public static readonly Vector2[][] Ways =
        {
            new Vector2[] { new(-58, 150), new(-54, 100), new(-49, 40), new(-46, 15) }, new Vector2[] { new(62, 176), new(60, 120), new(56, 60), new(55, 24) }, new Vector2[] { new(-66, 178), new(-58, 128), new(-46, 84), new(-38, 56) },
            new Vector2[] { new(66, 246), new(58, 190), new(47, 165) }, new Vector2[] { new(-62, 246), new(-36, 194), new(-6, 172) }, new Vector2[] { new(12, 250), new(18, 205), new(15, 180) },
            new Vector2[] { new(-74, -152), new(-72, -100), new(-70, -60), new(-72, -24), new(-68, 16), new(-62, 48), new(-52, 88), new(-42, 118) }, new Vector2[] { new(47, -152), new(48, -100), new(50, -64), new(49, -20), new(49, 20), new(52, 70), new(51, 108) },
        };
        static readonly int[][] halts = { new[] { 2, 4, 7 }, new[] { 2, 4, 6 } }; readonly Tank[] friends = new Tank[2]; readonly System.Collections.Generic.HashSet<Tank> called = new(); float nextWarn; bool taught, last; public float ChargeAt { get; private set; } = -1f;

        // 고비마다: 아군이 버티는 선, 잘 싸우면 밀고 나갈 수 있는 거리, 적의 선, 다시 시작하는 자리 (모두 z, 미터)
        static readonly float[] hold = { -84, -20, 48, 150 }, gain = { 40, 34, 44, 0 }, foe = { 7, 64, 164, 400 };
        static readonly Vector2[] start = { new(-8, -146), new(-16, -13), new(30, 60), new(22, 132) };
        public static readonly Vector3 Gun = new(34, 0, 54);
        static readonly string[] names = { "첫 교통호", "기관총 진지", "마을 어귀 지휘소", "", "" };
        static readonly string[] goals = { "논둑을 따라 첫 교통호까지 간다", "도로 옆 기관총 진지를 잠재운다", "마을 어귀의 지휘소를 차지한다", "", "" };
        public const float QuietSeconds = 17f;

        // 쓰러져서 장면을 다시 불러와도 남는 것
        static Telemetry run; static Stage saved; static int banked, tries; static float spent, total; static readonly float[] took = new float[3]; static readonly int[] fell = new int[3];

        public Stage Now { get; private set; } public int Passed => Mathf.Min((int)Now, 3); public string Name => names[(int)Now]; public Rescue Rescue { get; private set; } public Nest Nest { get; private set; } public Mates Mates { get; private set; }
        /// <summary>지금 고비를 푼 정도 (0~1). 교통호와 지휘소는 버틴 시간, 기관총 진지는 아군이 다가간 정도.</summary>
        public float Progress { get; private set; }
        /// <summary>플레이어가 전선을 밀고 있는 정도 (0~1)</summary>
        public float Push { get; private set; } = .35f;
        public int Kills => before + battle.Kills; public int Tanks => steel + battle.Tanks; static int steel; public int Deaths => Telemetry.Current.deaths; public float Minutes => (total + spent) / 60f; public bool Inside { get; private set; } public bool Contested { get; private set; }
        public float Walked => hold[Mathf.Min(Passed, 2)] - hold[0] + (Passed == 3 ? 150 - hold[2] : 0);
        public Vector3 Target => Now == Stage.Trench ? Field.I.On(-14, -13, 5f) : Now == Stage.Nest ? Field.I.On(Gun.x, Gun.z, 5f) : Field.I.On(Field.Yard.x, Field.Yard.y, 6.5f);

        int guards, before; float lastKill, chargeUntil, nextRaid, quietAt; int seen; bool warned, cheered; readonly System.Collections.Generic.Queue<(string text, float wait)> lines = new(); float nextLine;

        void Awake()
        {
            I = this; Dormant = Flow.AtTitle; if (Dormant) From = Stage.Nest; if (run != Telemetry.Current || Flow.Running && Loading.Busy) { run = Telemetry.Current; saved = Flow.Running ? (Stage)Mathf.Clamp(Flow.Resume, 0, 2) : Stage.Trench; Flow.Resume = 0; banked = tries = steel = 0; spent = total = 0; Array.Clear(took, 0, 3); Array.Clear(fell, 0, 3); }
            string[] a = Environment.GetCommandLineArgs(); int k = Array.IndexOf(a, "-stage"); if (k >= 0 && tries == 0 && saved == Stage.Trench) saved = (Stage)Mathf.Clamp(int.Parse(a[k + 1]), 0, 2); Now = From ?? saved; From = null; tries++; before = banked;
        }
        /// <summary>시험할 때 고를 수 있는 시작 고비. 한 번 쓰면 지워진다.</summary>
        public static Stage? From;
        void OnDestroy() { if (I == this) I = null; }

        /// 전투가 병사를 세우기 전에 묻는다: 양편의 선
        public Unity.Mathematics.float2 Begin() { if (Dormant) return new(-52f, 8f); int s = Mathf.Min((int)Now, 2); return new(hold[s] + gain[s] * Push, foe[s]); }

        /// 세 진지에 지키는 분대를 둔다. 이미 지나온 진지는 비운다
        public void Post(Battle b)
        {
            guards = b.Squads.Length - 3; var trench = new Unity.Mathematics.float2[] { new(-41, -9.6f), new(-31, -11), new(-22, -12.6f), new(-14, -13.6f), new(-6, -12.2f), new(3, -10.4f), new(12, -9.4f), new(-19, 4), new(-7, 18), new(-12, 32) };
            var nest = new Unity.Mathematics.float2[] { new(34, 54.6f), new(36.3f, 56.6f), new(31.6f, 56.8f), new(34.2f, 58.4f), new(27, 55.5f), new(41.5f, 55), new(24, 58), new(45, 58), new(30, 62), new(39, 62) };
            var post = new Unity.Mathematics.float2[] { new(12, 129), new(18, 127.5f), new(27, 127.5f), new(33, 130), new(9, 137), new(36, 138), new(17, 137), new(28, 140), new(20, 146), new(25, 133) };
            for (int g = 0; g < 3; g++)
            {
                var place = g == 0 ? trench : g == 1 ? nest : post; var q = b.Squads[guards + g]; q.at = q.old = q.mean = g == 0 ? new(-14, -12) : g == 1 ? new(34, 56) : Field.Yard; q.post = 1; q.home = q.at.x; q.order = Order.Fight; q.until = 1e9f; var units = b.Squads; units[guards + g] = q; var men = b.Men;
                for (int j = 0; j < War.PerSquad; j++) { int i = (guards + g) * War.PerSquad + j; var m = men[i]; m.pos = m.goal = place[j]; m.slot = place[j] - q.at; m.nerve = g == 0 || j % 3 != 2 ? .9f : .3f; m.guard = 1; if (g < (int)Now) { m.alive = 0; m.until = 1e9f; } men[i] = m; }
            }
            Mates = new Mates(b, rig, start[Mathf.Min((int)Now, 3)]); Nest = new Nest(b, rig, (guards + 1) * War.PerSquad, gun);
        }

        IEnumerator Start()
        {
            var at = start[Mathf.Min((int)Now, 3)]; rig.controller.Teleport(Field.I.On(at.x, at.y, .05f), 0f); lastKill = Time.time + 20f; battle.PlayerKill += _ => { lastKill = Time.time; Push = Mathf.Min(1f, Push + .05f); warned = false; }; rig.health.Died += _ => { banked = Kills; steel = Tanks; if (Now <= Stage.Post) fell[(int)Now]++; };
            if (Dormant) { TitleScreen.Begin(this); yield return null; Armor(1, true); yield break; }
            yield return null; Hud.Objective(goals[(int)Now]); bool test = Array.Exists(Environment.GetCommandLineArgs(), a => a == "-perf"); if (test) yield break;
            bool first = tries <= 1, tale = (Flow.Opening | WithStory) && first && Now == Stage.Trench && story != null && Cinema.I != null; WithStory = false;
            if (tale) { ChargeAt = float.MaxValue; yield return Cinema.I.Show(story.Opening(), story.Opened); lastKill = Time.time + 20f; battle.tankTruce = Time.time + 14f; }
            Armor((int)Now, true);
            if (Now == Stage.Trench)
            {
                // 우리 포병이 먼저 두드린다. 그치면 호루라기와 함께 뛰어나간다
                float wait = first ? 17f : 6f; ChargeAt = Time.time + wait; if (guns != null) guns.opening = ChargeAt - 1.5f; Tell("박도윤 하사: 우리 포가 먼저 친다! 그칠 때까지 머리 숙이고 있어!", 1.2f); if (first) { Tell("문태식: 들판이라 전차가 꼭 나온다. 바주카포 챙겼지?", 1f); Hud.Hint("[1] 소총   [2] 저격   [3] 기관총   [4] 바주카포      주무기는 보급 상자 곁에서 바꾼다", 11f); }
                while (Time.time < ChargeAt) yield return null; Charge(26f); lines.Clear(); nextLine = Time.time; Tell("박도윤 하사: 지금이다! 저 앞 교통호까지, 전원 앞으로!", .2f); Tell("박도윤 하사: 볏짚에 붙어서 뛰다가, 포탄 소리가 나면 엎드려!", 3f); Hud.Hint("[Z] 엎드리기   [C] 앉기   [Space] 넘기      [T] 겨눈 곳에 포격 부르기", 14f);
            }
            else if (Now == Stage.Nest) { Rescue = Rescue.Begin(this); Tell("박도윤 하사: 다시 간다. 총구가 이쪽을 볼 때는 숨고, 돌아가면 뛰어.", 1.5f); }
            if (Now == Stage.Post) Rescue.Absent(this); if (Now == Stage.Post) Tell("박도윤 하사: 지휘소만 잡으면 끝난다. 숨 고르고, 다시.", 1.5f);
        }

        void Charge(float seconds) { battle.charge = true; chargeUntil = Time.time + seconds; Vector3 me = rig.transform.position; Flare.Launch(Field.I.On(Mathf.Clamp(me.x + 14f, -60, 60), me.z + 24f)); SoundBank.Play2D(SoundId.Whistle, .7f); }
        /// <summary>이어서 할 말</summary>
        public void Radio(params string[] said) { foreach (string t in said) Tell(t, .3f); }
        /// <summary>급한 말: 바로 외친다.</summary>
        public void Shout(string text) { if (rig.health.IsDead || Now > Stage.Post) return; Hud.Say(text); nextLine = Time.time + 2.2f; }

        // ---------------------------------------------------------------- 전차
        public int FoeTanks { get { int n = 0; foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) n++; return n; } }
        Tank Roll(int team, Vector2[] way, int from = 0) { var t = Instantiate(tanks[team]); t.name = team == 0 ? "아군 전차" : "적 전차"; t.gameObject.SetActive(true); t.Begin(way[from], way[(from + 1)..]); return t; }
        /// 고비마다 나오는 전차
        void Armor(int s, bool fresh)
        {
            if (s > 2 || tanks == null || tanks.Length < 2) return; foreach (int w in new[] { new[] { 0, 1 }, new[] { 2 }, new[] { 3, 4 } }[s]) Roll(1, Ways[w]);
            for (int k = 0; k < 2; k++) { int stop = halts[k][s], from = s == 0 ? 0 : halts[k][s - 1]; var way = Ways[6 + k]; if (fresh) friends[k] = Roll(0, way[..(stop + 1)], from); else if (friends[k] != null && !friends[k].Dead) friends[k].Go(way[(from + 1)..(stop + 1)]); }
        }
        public void TankDown(Tank t)
        {
            if (Now > Stage.Post) return; if (t.team == 0) { Tell("박도윤 하사: 우리 전차가 맞았다! 연기 뒤로 붙어!"); return; } Push = Mathf.Min(1f, Push + .22f); lines.Clear(); nextLine = Time.time; Tell(FoeTanks > 0 ? "문태식: 한 대 잡았다! 아직 더 있어!" : "문태식: 잡았다! 길이 열렸다, 붙어서 나가자!", .2f); if (battle.guns.Calls > 0) Hud.Hint("[T] 겨눈 곳에 포격 부르기", 7f);
        }
        void Watch()
        {
            if (Now > Stage.Post) return; Vector3 me = rig.transform.position; foreach (var t in Tank.All)
            {
                if (t.team == 0 || t.Dead) continue; float d = Vector3.Distance(t.transform.position, me); if (d < 135f && called.Add(t)) { Shout($"문태식: 전차다! {Mates.Hour(t.transform.position - me)} 방향, {Mathf.RoundToInt(d / 10f) * 10}미터! 바주카포!"); if (!taught) { taught = true; Hud.Hint("[4] 또는 [Q]  바주카포      옆과 뒤는 한 발, 앞은 두 발", 12f); } }
                else if (t.Threat > .3f && Time.time > nextWarn) { nextWarn = Time.time + 22f; Shout("문태식: 포신이 이쪽을 본다! 멈추지 말고 움직여!"); }
            }
        }

        void Tell(string text, float wait = .4f) { if (lines.Count == 0) nextLine = Mathf.Max(nextLine, Time.time); lines.Enqueue((text, wait)); }

        void Update()
        {
            if (Dormant) { if (Time.deltaTime > 0f) Nest.Tick(Time.deltaTime, false, false); return; }
            if (Cinema.Playing) { } else if (lines.Count > 0 && Time.time > nextLine + lines.Peek().wait) { var l = lines.Dequeue(); Hud.Say(l.text); nextLine = Time.time + Hud.ReadingTime(l.text); }
            else if (Now <= Stage.Post && !rig.health.IsDead) { string say = Mates.Speak(Time.time > nextLine + 1.5f); if (say != null) { Hud.Say(say); nextLine = Time.time + 2.6f; } }
            float dt = Time.deltaTime; if (dt <= 0f) return; Watch(); int s = (int)Now; bool act = GameSession.IsPlaying && !rig.health.IsDead && !Cinema.Playing;
            // 양편의 선: 플레이어가 잘 싸우면 앞으로, 오래 숨어 있으면 뒤로
            if (Now <= Stage.Post)
            {
                if (act) spent += dt; Vector3 me = rig.transform.position; bool ahead = me.z > battle.line.x + 6f; if (ahead) Push = Mathf.Min(1f, Push + dt * .006f); else if (Time.time - lastKill > 45f) { Push = Mathf.Max(0f, Push - dt / 150f); if (Push < .12f && !warned) { warned = true; Tell("박도윤 하사: 우리 쪽이 밀린다! 앞으로 나와서 쏴!"); } }
                battle.line.x = Mathf.MoveTowards(battle.line.x, hold[s] + gain[s] * Push + (Inside ? s == 2 ? 36f : 24f : 0f) - 8f * Mathf.Min(FoeTanks, 2) - (Time.time < ChargeAt ? 22f : 0f), dt * (battle.charge ? 3.3f : Inside ? 2.6f : 1.2f)); battle.line.y = Mathf.MoveTowards(battle.line.y, foe[s], dt * 4.4f);
            }
            else { battle.line.x = Mathf.MoveTowards(battle.line.x, hold[3], dt * 2f); }
            if (battle.charge && Time.time > chargeUntil) battle.charge = false;
            Nest.Tick(dt, Now == Stage.Nest, act); if (act) Judge(dt);
        }

        int Near(int g, Vector3 p, float reach) { int n = 0; for (int j = 0; j < War.PerSquad; j++) { var m = battle.Men[(guards + g) * War.PerSquad + j]; if (m.alive == 1 && distance(m.pos, float2(p.x, p.z)) < reach) n++; } return n; }
        /// <summary>지금 고비를 바로 넘긴다. 촬영과 시험이 쓴다.</summary>
        public void Skip() { if (Now == Stage.Nest) for (int j = 0; j < Nest.Hands; j++) battle.Fall((guards + 1) * War.PerSquad + j, Vector3.forward, -1, 1e9f); else if (Now == Stage.Trench) for (int j = 0; j < War.PerSquad; j++) battle.Fall(guards * War.PerSquad + j, Vector3.forward, -1, 1e9f); else Won(); }
        /// 되찾으러 온 적까지 센다
        int Foes(Vector3 p, float reach) { int n = 0; var men = battle.Men; for (int i = men.Length / 2; i < men.Length; i++) if (men[i].alive == 1 && distance(men[i].pos, float2(p.x, p.z)) < reach) n++; return n; }

        void Judge(float dt)
        {
            Vector3 me = rig.transform.position; Inside = Contested = false;
            if (Now == Stage.Trench)
            {
                Inside = me.x > -62f && me.x < 36f && me.z < 0f && Field.Trench(float2(me.x, me.z)) < 2f; if (Inside && seen < 1) { seen = 1; Tell("박도윤 하사: 교통호다! 남은 놈들부터 쫓아내!"); }
                Contested = Inside && Near(0, me, 15f) > 0; Progress = Mathf.Clamp01(Progress + dt * (Inside && !Contested ? .2f : Inside ? 0f : -.05f)); if (Progress >= 1f || Near(0, Field.I.On(-14, -12), 40f) == 0) Solve("박도윤 하사: 교통호를 잡았다! 전원 앞으로!", "박도윤 하사: 다음은 도로 옆 기관총이다. 저게 살아 있으면 한 발짝도 못 나간다.");
            }
            else if (Now == Stage.Nest)
            {
                Progress = Nest.Press; if (Nest.AtPlayer && seen < 1) { seen = 1; Tell("한지호: 기관총이 이쪽으로 돈다! 숙여!"); } if (Nest.Down && !cheered) { cheered = true; Tell("박도윤 하사: 사수가 고개를 숙였다! 계속 쏴, 우리가 붙는다!"); }
                if (Nest.Crew == 0) Solve("박도윤 하사: 기관총이 멎었다! 지금이다, 앞으로!", "이하람: 보급 상자가 올라왔어요. 탄부터 채우세요.");
            }
            else if (Now == Stage.Post)
            {
                Vector3 yard = new(Field.Yard.x, 0, Field.Yard.y); Inside = distance(float2(me.x, me.z), Field.Yard) < 14f; int left = Inside ? Foes(yard, 11f) : 0; Contested = left > 2; bool armor = false; foreach (var t in Tank.All) armor |= t.team == 1 && !t.Dead && Vector3.Distance(t.transform.position, yard) < 62f; Progress = Mathf.Clamp01(Progress + dt * (!Inside ? -.012f : left == 0 ? 1f / 22f : left <= 2 ? 1f / 50f : 0f) * (armor ? .45f : 1f)); if (!last && Progress > .4f && tanks != null && tanks.Length > 1) { last = true; Roll(1, Ways[5]); }
                if (Inside && Time.time > nextRaid && Raiders() < 5) { if (seen < 1) { seen = 1; Tell("박도윤 하사: 지휘소에 들어갔다! 놈들이 되찾으러 온다, 버텨!"); Push = Mathf.Max(Push, .8f); } nextRaid = Time.time + 14f; Raid(yard); }
                if (Progress >= 1f) Won();
            }
            else if (Now == Stage.Quiet && Time.time - quietAt > QuietSeconds) { Now = Stage.End; StartCoroutine(Finish()); }
        }
        IEnumerator Finish() { if (story != null && Cinema.I != null) yield return Cinema.I.Show(story.Closing(), story.Closed); GameSession.Instance.Complete(); }

        /// <summary>마당에 있는 적의 수와 그 가운데 처음부터 지키던 수. 자동 시험이 적는다.</summary>
        public string Close { get { Vector3 y = new(Field.Yard.x, 0, Field.Yard.y); return $"{Foes(y, 13f)}({Near(2, y, 13f)})"; } }
        /// 마지막 고비: 적 전체가 능선 너머로 물러난다
        void Won()
        {
            foreach (int k in new[] { 0, 1, 2 }) for (int j = 0; j < War.PerSquad; j++) { int i = (guards + k) * War.PerSquad + j; var m = battle.Men[i]; m.guard = 0; var men = battle.Men; men[i] = m; } Solve("박도윤 하사: 적이 물러난다. 사격 중지… 사격 중지!", "이하람: 다친 사람 없어요? 손 들어 봐요.", "세진: …조용하네."); battle.over = true; quietAt = Time.time; for (int q = battle.Squads.Length / 2; q < battle.Squads.Length; q++) { var u = battle.Squads[q]; u.raid = u.post = 0; var all = battle.Squads; all[q] = u; }
        }

        /// 되찾으러 온 사람 가운데 아직 서 있는 수
        int Raiders() { int n = 0; for (int k = battle.Squads.Length / 2; k < guards; k++) if (battle.Squads[k].raid == 1) n += battle.Squads[k].alive; return n; }
        /// 가까운 분대 하나가 지휘소를 되찾으러 온다
        void Raid(Vector3 yard)
        {
            battle.prize = float2(yard.x, yard.z); var q = battle.Squads; for (int n = 0; n < 1; n++) { int best = -1; float near = 1e9f; for (int k = q.Length / 2; k < guards; k++) { if (q[k].raid == 1 || q[k].alive < 5 || q[k].mean.y < yard.z + 6f) continue; float d = distance(q[k].mean, battle.prize); if (d < near) { near = d; best = k; } } if (best < 0) return; var u = q[best]; u.raid = 1; u.until = Time.time; q[best] = u; }
        }

        void Solve(params string[] said)
        {
            int s = (int)Now; took[s] = spent; total += spent; Write(s); spent = 0; Now = (Stage)(s + 1); saved = Now <= Stage.Post ? Now : Stage.Trench; Progress = 0; Push = .35f; seen = 0; warned = cheered = false; nextRaid = 0; lastKill = Time.time + 15f;
            Charge(26f); battle.tankTruce = Time.time + 8f; if (guns != null) guns.Grant(1); Armor((int)Now, false); lines.Clear(); nextLine = Time.time; foreach (string t in said) Tell(t, .6f); if (Now == Stage.Nest) Rescue = Rescue.Begin(this); else if (Rescue != null && Now == Stage.Post) { string word = Rescue.End(); if (word != null) Tell(word, .6f); } Hud.Objective(goals[(int)Now]); if (Now < Stage.Quiet) { Hud.Saved(); Flow.Mark((int)Now); } banked = Kills;
        }

        /// 균형을 고치려고 이 PC에만 적어 둔다: 고비마다 걸린 시간, 쓰러진 횟수, 명중률
        void Write(int s) { if (rig.inputs.simulated) return; try { Directory.CreateDirectory(Telemetry.Folder); string p = Path.Combine(Telemetry.Folder, "mission2.csv"); if (!File.Exists(p)) File.WriteAllText(p, "언제,고비,초,쓰러짐,무기,쏜 탄(누적),맞은 탄(누적),처치(누적)\n", new System.Text.UTF8Encoding(true)); File.AppendAllText(p, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss},{names[s]},{took[s]:0},{fell[s]},{Roles.I.roles[Roles.I.Current].name},{Telemetry.Current.shots},{Telemetry.Current.hits},{Kills}\n"); } catch (IOException e) { Debug.LogWarning($"미션 기록을 적지 못했습니다: {e.Message}"); } }
        public string Report => $"교통호 {Clock(took[0])}   기관총 진지 {Clock(took[1])}   지휘소 {Clock(took[2])}"; public static string Clock(float s) => $"{(int)s / 60}분 {(int)s % 60:00}초"; public string Trace => $"{took[0]:0}/{took[1]:0}/{took[2]:0} s, 쓰러짐 {fell[0]}/{fell[1]}/{fell[2]}";
    }
}
