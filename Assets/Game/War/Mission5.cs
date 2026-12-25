using System.Collections;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 미션 5 "한강 다리". 새벽 네 시에 모든 다리가 끊긴다. 태식의 전차에 올라 강변 벌판의 적 전차를 부순다 → 다리 어귀의 검문소를 빼앗는다
    /// → 내려서 다리를 걷는다. 트러스 위의 저격수 셋 → 끊어져 내려앉은 곳 너머의 기관총 → 남쪽 끝.
    /// 끊어진 곳에서 세진이 발목을 다친다. 뒤에서는 적이 쫓아온다. 기다릴 것인가, 먼저 건널 것인가.
    /// </summary>
    public class Mission5 : Operation
    {
        public static readonly Vector2 Begin5 = new(0, -196), Garage = new(9, -186), Gate = new(0, -20), Gun5 = new(0, 209.1f), End5 = new(0, 240);
        /// <summary>전차의 길: 적 셋, 나중에 둑길로 오는 적 하나, 우리 편 하나</summary>
        public static readonly Vector2[][] Roads =
        {
            new Vector2[] { new(-60, -26), new(-55, -60), new(-50, -98) }, new Vector2[] { new(72, -26), new(62, -66), new(55, -102) }, new Vector2[] { new(14, -32), new(10, -62), new(12, -108) },
            new Vector2[] { new(210, -18), new(120, -18), new(46, -18) }, new Vector2[] { new(-112, -232), new(-106, -190), new(-98, -150), new(-92, -104), new(-90, -58) }
        };
        static readonly Vector2[][] ways = { Roads[0], Roads[1], Roads[2], Roads[3], new Vector2[] { new(-205, -18), new(-118, -18), new(-100, -40), new(-88, -86) }, new Vector2[] { new(236, -18), new(128, -18), new(108, -44), new(92, -90) }, Roads[4] };
        [Tooltip("강 건너의 먼 도시와 밤에 입힐 검은 재질")] public Renderer town; public Material shadow; public Story5 story; public Daylight sky; Material[] lit; bool shaded; StarShell stars; Ride ride; Performer sejin; bool settled = true, told; int[] deck = new int[0]; float nextSweep; internal Verdict Panel { get; private set; }
        const float Moon = 1.55f, Glow = .10f;

        protected override Vector2[][] Ways => ways; protected override int Friends => 1; protected override int Halt(int friend, int phase) => phase == 0 ? 2 : phase == 1 ? 3 : 4; protected override float Rest => 246f; protected override float QuietTime => Cinema.Mute ? 5f : 9f; protected override string LogName => "mission5"; protected override bool Waits => !settled;
        internal static bool Bot => PlayerRig.Instance != null && PlayerRig.Instance.inputs.simulated && !Mission3.Manual;
        static Vector3 G(float x, float z) => new(x, 0, z);

        protected override Phase[] Plan() => new[]
        {
            new Phase
            {
                name = "강변 벌판", goal = "전차에 올라 적 전차 다섯 대를 부순다", task = Task.Steel, hold = -166, gain = 34, foe = -92, start = Begin5, target = new(8, -112), mark = 9f, steel = new[] { 0, 1, 2, 4, 5 },
                again = new[] { "문태식: 전차는 고쳐 놨다! 어서 타!" }, won = new[] { "문태식: 다섯 대! 다 섰다! 둑까지 그대로 밀어!", "박도윤 하사: 다리 앞에 검문소가 있다. 사람부터 쓸고, 그다음에 내려!" }, path = new Vector2[] { new(8, -168), new(2, -148), new(-2, -128), new(0, -112) }
            },
            new Phase
            {
                name = "다리 어귀", goal = "둑 위의 검문소로 간다", holding = "검문소를 빼앗는다", task = Task.Take, hold = -90, gain = 42, foe = -34, join = 30f, start = new(0, -104), target = Gate, radius = 15f, mark = 7f, seconds = 26f, crowd = 9, late = 3,
                guards = new[] { G(-7.4f, -23.2f), G(7.6f, -23f), G(-12, -22.4f), G(12.4f, -22.2f), G(-3, -21), G(3.4f, -20.4f), G(-18, -21.6f), G(18.6f, -21.2f), G(0, -17), G(10.8f, -17), G(-9.8f, -18.2f), G(-5, -16.4f), G(6, -16.8f), G(-26, -22), G(27, -21.8f), G(-15, -18), G(15, -18), G(-1.6f, -14.4f), G(22, -18), G(-22, -18) },
                entered = new[] { "문태식: 바퀴로 막아! 여기서 못 나오게 해!" }, again = new[] { "문태식: 다시 간다. 둑 위에서 쏘는 놈들부터 치워!" }, won = new[] { "박도윤 하사: 검문소는 우리 거다!" }, path = new Vector2[] { new(0, -90), new(-1.5f, -72), new(-1.6f, -54), new(-1, -38), new(0, -24) }
            },
            new Phase
            {
                name = "다리 위의 저격수", goal = "트러스 위의 저격수 셋을 잡는다", task = Task.Hunt, hold = 26, gain = 56, foe = 98, start = new(-2, -9), target = new(0, 118), mark = 10f, roams = j => j % 2 == 0,
                guards = new[] { G(-9, 65), G(9, 74), G(3.4f, 112.6f), G(-6.6f, 89.4f), G(3.4f, 112.4f), G(-5.4f, 125.8f), G(1, 132.4f), G(5.8f, 139), G(-1.6f, 146.8f), G(-6.8f, 145) },
                again = new[] { "이하람: 위를 봐요, 위! 쇠기둥 꼭대기에서 반짝여요!" }, won = new[] { "이하람: 셋 다예요! 위에는 이제 아무도 없어요!", "박도윤 하사: 앞에… 다리가 없다. 끊어졌어. 내려갔다가 올라간다!" }, path = new Vector2[] { new(-1, 4), new(1.5f, 14), new(1, 25), new(-2, 36), new(2.4f, 44), new(.5f, 62), new(2f, 74), new(-1, 88), new(-1.4f, 104) }
            },
            new Phase
            {
                name = "끊어진 곳 너머", goal = "끊어진 곳을 건너 기관총을 잠재운다", task = Task.Nest, hold = 112, gain = 34, foe = 207, start = new(0, 126), target = Gun5, mark = 4.6f,
                guards = new[] { new Vector3(0, 0, 209.3f), G(-1.8f, 209.7f), G(1.8f, 209.7f), G(3.4f, 211.6f), G(-3.4f, 211.4f), G(-6.8f, 210.6f), G(6.8f, 210), G(-5, 214), G(5, 214.6f), G(0, 216) },
                again = new[] { "박도윤 하사: 덩어리에서 덩어리로 내려가. 바닥까지만 가면 안 보인다!" }, won = new[] { "박도윤 하사: 기관총이 조용하다! 올라와, 올라와!" }, path = new Vector2[] { new(1, 136), new(1.4f, 146), new(-2.4f, 150.4f), new(-3.4f, 160), new(.8f, 170), new(1, 182), new(-3, 192), new(-3.4f, 199), new(-4.8f, 203.4f) }
            },
            new Phase
            {
                name = "다리의 끝", goal = "불빛이 있는 남쪽 끝까지 간다", holding = "남쪽 끝에 닿았다", task = Task.Hold, hold = 206, gain = 14, foe = 233, join = 10f, start = new(2.4f, 212.5f), target = End5, radius = 8f, mark = 4.5f, reach = true,
                guards = new[] { G(-5.6f, 233.6f), G(4.8f, 234.2f), G(.4f, 237.4f), G(-3, 235), G(3.4f, 236), G(-7, 230), G(7, 231), G(1.8f, 230), G(-2, 239), G(6, 238) },
                won = new[] { "박도윤 하사: 다 왔다! 우리 편이다, 쏘지 마! 3분대다!", "박도윤 하사: 몇 시야. …3시 58분." }, path = new Vector2[] { new(1, 136), new(1.4f, 146), new(-2.4f, 150.4f), new(-3.4f, 160), new(.8f, 170), new(1, 182), new(-3, 192), new(-3.4f, 199), new(-4.8f, 206.6f), new(-4.6f, 213), new(-2, 224), new(0, 232), new(0, 240) }
            },
        };

        protected override void Awake() { base.Awake(); stars = new GameObject("조명탄").AddComponent<StarShell>(); stars.sky = sky; stars.rig = rig; stars.gap = 9f; stars.last = 30f; }
        protected override void OnDestroy() { base.OnDestroy(); Roles.Locked = false; }
        void LateUpdate() { SoundBank.Hard = rig != null && rig.transform.position.z > -14f; if (town == null || sky == null || shaded == sky.Night) return; shaded = sky.Night; lit ??= town.sharedMaterials; town.sharedMaterials = shaded ? dim ??= System.Array.ConvertAll(lit, Dim) : lit; }
        /// 불 꺼진 아파트: 가까이 가도 벽과 창이 보이게 제 재질을 어둡게만 한다
        Material[] dim; static Material Dim(Material m) { var c = new Material(m); if (c.HasProperty("_TintAll")) { c.SetFloat("_TintAll", 1f); c.SetColor("_Tint", new Color(.20f, .22f, .26f)); } return c; }
        internal void Night(float how = Moon) => sky.Dark(how, Glow); internal StarShell Stars => stars; internal Ride MyRide => ride;

        protected override IEnumerator OpeningScene => story != null ? story.Opening() : null; protected override void Opened() => story.Opened(); protected override IEnumerator ClosingScene => story != null ? story.Closing() : null; protected override void Closed() => story.Closed();

        // ---------------------------------------------------------------- 시작: 태식의 전차에 포수 자리가 비어 있다
        protected override IEnumerator Opens(bool first)
        {
            float wait = first ? 10f : 6f; ChargeAt = Time.time + wait; battle.Truce(wait); battle.tankTruce = Time.time + (first ? 24f : 14f); Tell("문태식: 현우! 이쪽이야, 올라타! 포는 네가 쏴!", .8f); Hud.Hint("전차 가까이에서 [E]  전차에 탄다", 12f); while (Time.time < ChargeAt) yield return null; Charge(26f); Tell("박도윤 하사: 벌판을 건넌다! 전차 뒤에 붙어!", .2f);
            float nag = Time.time + 16f; while (Step == 0 && !Ride.On && ride != null && !ride.tank.Dead) { if (Time.time > nag) { nag = Time.time + 24f; Tell("문태식: 현우, 전차로 와! 걸어서는 저 전차들 못 이겨!"); Hud.Hint("전차 가까이에서 [E]  전차에 탄다", 9f); } yield return null; }
        }
        void Park(Vector2 at)
        {
            var t = Roll(0, new[] { at }); t.limits = new Vector4(-236f, 236f, -240f, -17.6f); ride = Ride.Begin(rig, t); ride.auto = Bot && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-foot") < 0; bool shown = false;
            ride.Entered += () => { Gone(4); if (shown) return; shown = true; Hush(); Tell("문태식: 운전은 내가 한다. 너는 갈 데를 말하고, 쏘기만 해.", .3f); Tell("문태식: 앞이 두꺼워. 놈들 쪽으로 늘 앞을 보여 줘. 옆을 맞으면 아프다.", .6f); Tell("문태식: 옆이나 뒤를 쏘면 한 발이야. 앞이면 두 발이고.", 2f); };
            ride.Left += () => { if (ride.tank != null && !ride.tank.Dead || Step >= 2) Mates.Back(4); }; ride.Lost += () => { Mates.Back(4); Hush(); Tell("문태식: 나와! 전차 버려! 다리는 걸어서도 건너!", .2f); if (Step == 0) Hud.Hint("[4] 또는 [Q]  바주카포로 남은 전차를 부순다", 10f); };
        }

        protected override void Enters(int step, bool fresh)
        {
            MissionClock.Seconds = Mathf.Max(MissionClock.Seconds, 60f * step); if (step <= 1) battle.rear = new float2(-268f, -4f); if (step == 1) Dikeside();
            if (fresh)
            {
                Night(); Rescue.Absent(this); rig.phone.Restore(.12f, new PhoneMessage[0]); rig.phone.Signal = "신호 약함"; var q = battle.Squads; int half = q.Length / 2, guards = Phases.SelectMany(p => p.squads).Min(); deck = Enumerable.Range(guards - 5, 5).ToArray();
                for (int k = 0; k < deck.Length; k++) Set(deck[k], (k % 2 == 0 ? -3.4f : 3.4f), Lanes[k], 1, k % 2 == 0 ? 0f : 9f + k * 6f, true); if (step <= 1) { Park(step == 0 ? Garage : new Vector2(-1.4f, -94f)); if (step == 1) Hud.Hint("전차 가까이에서 [E]  전차에 탄다", 9f); } else Cross(true);
            }
            if (step == 2 && !fresh) StartCoroutine(Dismount()); if (step >= 2) foreach (int s in deck) { var q = battle.Squads; var u = q[s]; u.post = 0; q[s] = u; } if (step == 3) Hud.Hint("끊어진 곳의 바닥은 기관총에서 보이지 않는다. 덩어리 뒤로 숨으며 내려간다", 13f); if (step == 4) StartCoroutine(Ankle(fresh));
        }
        static readonly float[] Lanes = { 66f, 88f, 108f, 128f, 222f };
        /// 둑 위는 좁다: 적의 줄을 둑마루까지로 좁힌다
        void Dikeside() { var q = battle.Squads; int guards = Phases.SelectMany(p => p.squads).Min(); for (int s = q.Length / 2; s < guards; s++) { var u = q[s]; u.depth *= .28f; q[s] = u; } }
        /// 분대 하나를 다리 위에 세운다. 좁은 길에 맞춰 두 줄로 선다
        void Set(int s, float x, float z, byte post, float depth, bool move)
        {
            var units = battle.Squads; var u = units[s]; u.at = u.old = u.mean = float2(x, z); u.home = x; u.depth = depth; u.post = post; u.raid = u.hunt = 0; u.order = Order.Fight; u.until = post == 1 ? 1e9f : Time.time + Random.Range(0f, 3f); units[s] = u; var men = battle.Men; for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var m = men[i]; m.slot = float2((j % 5 - 2) * 1.5f + Random.Range(-.4f, .4f), (j / 5) * 4f - 2f + Random.Range(-1f, 1f)); if (move) { m.pos = m.goal = War.Lane(float3(River.Half, River.From, River.To), u.at + m.slot, 1f); m.basis = 9999f; m.cover = -1; } men[i] = m; }
        }
        void Gone(int mate) { int i = Mates.First + mate; var men = battle.Men; var m = men[i]; m.size = 0f; m.alive = 0; m.until = 1e9f; men[i] = m; }

        // ---------------------------------------------------------------- 다리 앞에서 내린다
        IEnumerator Dismount()
        {
            Tell("문태식: 여기까지다. 다리가 이 무게를 못 버텨. 내려!", .4f); if (ride != null) ride.shut = true; Cross(false); battle.Truce(9f); StartCoroutine(Clear()); yield return new WaitForSeconds(Ride.On ? 4.5f : 1f); if (Ride.On) ride.Leave(); if (ride != null && ride.tank != null && ride.tank.TryGetComponent<Handle>(out var h)) h.enabled = false; Tell("문태식: 잘 있어라, 이 고물. …진짜로 고마웠다.", 1.2f); Tell("한지호: 다리 위 쇠기둥에 반짝이는 거. 저격수야. 셋.", .8f); Hud.Hint("버려진 차 뒤에서 뒤로 옮겨 간다. 트러스 위에서 반짝이면 곧 총알이 온다", 13f);
        }
        /// 검문소에 남은 적은 밀고 올라온 우리 편에게 쓰러진다
        IEnumerator Clear() { for (int n = 0; n < 24; n++) { var men = battle.Men; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 1 && m.lift <= 0f && m.pos.y < 44f && distance(m.pos, float2(0, -16)) < 46f && Random.value < .16f) battle.Fall(i, Vector3.forward, -1, 1e9f); } yield return new WaitForSeconds(.12f); } }
        /// 넓은 벌판의 싸움이 좁은 다리의 싸움으로 바뀐다: 여섯 분대만 다리에 오르고, 나머지는 둑에 남아 지킨다. 적은 둑을 따라 흩어진다
        void Cross(bool fresh)
        {
            battle.rear = new float2(-60f, 236f); var q = battle.Squads; int half = q.Length / 2, guards = Phases.SelectMany(p => p.squads).Min(), mates = Mates.First / War.PerSquad; var near = Enumerable.Range(0, half).Where(s => s != mates).OrderBy(s => distance(battle.Squads[s].mean, float2(0, -24))).Take(6).ToArray(); float[] homes = { -5.4f, 0f, 5.4f, -3f, 3f, 0f }, depths = { 0f, 6f, 0f, 14f, 14f, 24f };
            for (int s = 0; s < half; s++) { if (s == mates) continue; int k = System.Array.IndexOf(near, s); if (k >= 0) { Set(s, homes[k], fresh ? -20f - 4f * k : -20f, (byte)(fresh ? 0 : 1), depths[k], fresh); continue; } var u = q[s]; u.at.y = u.old.y = min(u.mean.y, -28f); u.post = 1; u.until = 1e9f; q[s] = u; }
            for (int s = half; s < guards; s++) { if (System.Array.IndexOf(deck, s) >= 0) continue; if (fresh) { Erase(s); continue; } var u = q[s]; u.raid = u.hunt = 0; u.post = 1; u.old = u.at; u.at = float2(u.mean.x < 0f ? -326f : 326f, -10f); u.order = Order.Back; u.until = 1e9f; q[s] = u; }
            if (!fresh) StartCoroutine(After(near)); foreach (var t in Tank.All) if (fresh && t.team == 1) t.gameObject.SetActive(false);
        }
        void Erase(int s) { var men = battle.Men; for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var m = men[i]; m.alive = 0; m.until = 1e9f; men[i] = m; } }
        IEnumerator After(int[] ours) { yield return new WaitForSeconds(15f); var q = battle.Squads; foreach (int s in ours) { var u = q[s]; u.post = 0; u.until = Time.time; q[s] = u; } yield return new WaitForSeconds(15f); int guards = Phases.SelectMany(p => p.squads).Min(); for (int s = q.Length / 2; s < guards; s++) if (System.Array.IndexOf(deck, s) < 0) Erase(s); }

        // ---------------------------------------------------------------- 세 번째 선택: 발목을 다친 세진
        IEnumerator Ankle(bool fresh)
        {
            settled = false; Gone(5); sejin = story.sejin; sejin.Put(V(-2.6f, 153.2f), 30f); Sit(true); if (rig.transform.position.z < 196f) Hud.Objective("끊어진 곳을 건너 남쪽으로 올라간다"); while (rig.transform.position.z < 196f && Step == 4) yield return null; Hud.Objective("세진이 뒤처졌다"); if (fresh || Vector2.Distance(new(rig.transform.position.x, rig.transform.position.z), Here.start) < 3f) rig.controller.LookAt(sejin.transform.position + Vector3.up * 3f); yield return new WaitForSeconds(2.5f); if (Step != 4 || rig.health.IsDead) yield break;
            Call("세진: 형! 형… 발목이요. 못 뛰겠어요."); yield return new WaitForSeconds(3.4f); if (rig.health.IsDead) yield break; Call("한지호: 북쪽에서 온다. 쫓아오는 놈들이야. 스물, 아니 더."); yield return new WaitForSeconds(3.2f); if (rig.health.IsDead) yield break; int pick = -1;
            if (Bot) pick = Pick >= 0 ? Pick : Random.value < .6f ? 0 : 1; else { Roles.Locked = true; Panel = Verdict.Show("다리는 네 시에 끊긴다. 세진은 끊어진 곳 저쪽에 있다.", "세진을 기다린다", "먼저 건넌다"); while (Panel != null && Panel.Answer < 0) { if (rig.health.IsDead || Step != 4) { Destroy(Panel.gameObject); Roles.Locked = false; yield break; } yield return null; } pick = Panel.Answer; Destroy(Panel.gameObject); Panel = null; Roles.Locked = false; }
            Flow.Choose("sejin", pick == 0 ? 1 : 0); if (pick == 0) yield return Escort(); else { Call("세진: 형, 먼저 가요! 저 헤엄 잘 쳐요. 알죠?"); yield return new WaitForSeconds(2.8f); Call("현우: …동네에서 보자. 꼭 와."); Hud.Objective(Here.goal); settled = true; sejin.Face(V(-6f, 120f)); yield return new WaitForSeconds(16f); if (sejin != null) sejin.Hide(); }
        }
        /// <summary>자동 시험이 고를 답 (0 기다린다, 1 먼저 건넌다)</summary>
        public static int Pick = System.Environment.GetCommandLineArgs() is var a && System.Array.IndexOf(a, "-pick") is var k and >= 0 ? int.Parse(a[k + 1]) : -1; static Vector3 V(float x, float z) => Field.I.On(x, z);
        void Sit(bool down) { var f = sejin.figure; f.crouch = down ? 1f : 0f; f.bow = down ? 8f : 15f; f.aiming = false; }

        IEnumerator Escort()
        {
            Call("현우: 천천히 와! 뒤는 내가 막을게!"); Hud.Objective("세진이 건너올 때까지 뒤를 막는다"); yield return new WaitForSeconds(1.5f); Vector3[] way = { V(-3.4f, 161f), V(.6f, 171f), V(1.2f, 183f), V(-2.8f, 192f), V(-2.4f, 204f) }; int leg = 0, wave = 0; float next = 0f, cry = Time.time + 8f, held = 0f; var idle = Enumerable.Range(battle.Squads.Length / 2, Phases.SelectMany(p => p.squads).Min() - battle.Squads.Length / 2).Where(s => System.Array.IndexOf(deck, s) < 0).ToArray(); int waves = 4;
            while (leg < way.Length)
            {
                if (rig.health.IsDead || Step != 4) yield break; Vector3 p = sejin.transform.position; battle.prize = float2(p.x, max(p.z - 6f, 150f)); if (wave < waves && Time.time > next) { Chase(idle[wave], wave); wave++; next = Time.time + 13f; }
                float foe = Closest(p); bool stop = foe < 13f && held < 9f; if (stop) { held += Time.deltaTime; if (!sejin.Arrived) sejin.Stop(); Sit(true); if (Time.time > cry) { cry = Time.time + 9f; Call(new[] { "세진: 형! 뒤에! 뒤에 있어요!", "세진: 못 움직이겠어요, 저 앞에…!", "이하람: 세진 씨 옆이에요! 쏴요!" }[Random.Range(0, 3)]); } } else { held = Mathf.Max(0f, held - Time.deltaTime * .3f); Sit(false); if (sejin.Arrived) { if (Vector2.Distance(new(p.x, p.z), new(way[leg].x, way[leg].z)) < .6f) { leg++; if (leg == 2) Call("세진: 바닥이에요! 올라갈게요!"); if (leg >= way.Length) break; } sejin.Walk(way[leg], 1.28f); } }
                yield return null;
            }
            sejin.Hide(); Plain(); Mates.Back(5); settled = true; Call("세진: …왔어요. 저 왔어요. 치킨, 두 마리예요."); Radio("박도윤 하사: 전원 남쪽으로! 5분 남았다!"); Hud.Objective(Here.goal);
        }
        void Plain() { var f = sejin.figure; f.crouch = f.bow = 0f; }
        float Closest(Vector3 p) { float best = 1e9f; var men = battle.Men; for (int i = men.Length / 2; i < men.Length; i++) if (men[i].alive == 1) best = min(best, distance(men[i].pos, float2(p.x, p.z))); return best; }
        /// 북쪽에서 쫓아오는 한 분대: 트러스의 어둠에서 나온다
        void Chase(int s, int wave)
        {
            Set(s, wave % 2 == 0 ? -3f : 3f, 84f - wave * 3f, 0, 0f, true); var men = battle.Men; for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var m = men[i]; bool on = j < 5 + wave; m.alive = (byte)(on ? 1 : 0); m.hp = 1; m.until = on ? m.until : 1e9f; m.yaw = m.face = 0f; m.target = -1; m.fear = 0; m.flat = 0; m.sit = 0; m.held = 0; m.moving = 1; m.clip = Clip.Run; m.guard = 0; m.lift = 0; m.nerve = Random.Range(0f, .6f); men[i] = m; } var q = battle.Squads; var u = q[s]; u.raid = 1; u.until = Time.time; u.alive = 5 + wave; q[s] = u;
        }
        public override (string on, Vector3 at, string goal) Sign => Step == 4 && !settled && sejin != null && sejin.gameObject.activeSelf ? ("세진", sejin.transform.position + Vector3.up * 2.2f, null) : default;

        protected override void Update()
        {
            base.Update(); if (Dormant || Cinema.Playing) return; if (rig.CanAct) MissionClock.Seconds += Time.deltaTime; if (Step < 1 || Time.time < nextSweep) return; nextSweep = Time.time + .8f; if (Step == 1) { Thin(); return; }
            // 다리 위의 적은 더 오지 않는다
            var men = battle.Men; foreach (int s in deck) for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var m = men[i]; if (m.alive == 1 || m.until > 1e8f) continue; m.until = 1e9f; men[i] = m; }
        }
        /// 검문소 앞의 적은 쓰러지면 다시 채워지지 않는다: 길이 조금씩 열린다
        void Thin() { var men = battle.Men; var q = battle.Squads; int guards = Phases.SelectMany(p => p.squads).Min(); for (int s = q.Length / 2; s < guards; s++) { if (abs(q[s].home) > 52f || q[s].raid == 1) continue; for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var m = men[i]; if (m.alive == 1 || m.until > 1e8f) continue; m.until = 1e9f; men[i] = m; } } }
        protected override void Over() { stars.gap = 999f; StartCoroutine(Silence()); }
        /// 남쪽 둑의 우리 편이 남은 적을 막는다
        IEnumerator Silence() { for (int n = 0; n < 60; n++) { var men = battle.Men; int left = 0; for (int i = men.Length / 2; i < men.Length; i++) if (men[i].alive == 1) { left++; if (Random.value < .16f) battle.Fall(i, Vector3.back, -1, 1e9f); } if (left == 0) yield break; yield return new WaitForSeconds(.12f); } }

        /// 벌판의 줄: 길 둘레에 조금 더 모인다
        public override float Home(int k, int columns, int row) { float t = (k + (row % 2) * .5f + .25f) / columns * 2f - 1f; return 128f * (t * .74f + t * t * t * .26f); }
        protected override float2 Asleep => new(-120f, -60f);
        public override (string, string) Words => ("강을 건넜다", $"\n미션 5   한강 다리   끝\n\n함께 나아간 거리  {Walked:0} m\n집까지  3 km\n{Tally}");
    }
}
