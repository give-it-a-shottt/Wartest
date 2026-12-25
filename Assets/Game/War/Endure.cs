using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 버티기. 한 자리를 점점 거세지는 물결에게서 지킨다. 물결을 하나 막을 때마다 셋 가운데 하나를 골라 강해진다.
    /// 자리를 빼앗기거나 기회 셋을 다 쓰면 끝난다. 끝이 없는 싸움이고, 막아 낸 물결과 점수가 기록으로 남는다.
    /// </summary>
    public class Endure : Operation
    {
        public static new Endure I => Operation.I as Endure; internal static Operation next; Operation host; bool done, record, picking; int chances = 3, final, best, mostWave; float quietHeal; Choice choice; readonly Dictionary<string, int> owned = new(); static int Level => Mathf.Clamp(Flow.Data.level, 0, 2);
        int Map => host is Mission4 ? 1 : host is Mission3 ? 2 : 0; int Job => Flow.Free == null ? 0 : Mathf.Min(3, Flow.Free.role); bool Night => Flow.Free != null && Flow.Free.night;

        internal static bool Replace(Operation old) { next = old; old.gameObject.AddComponent<Endure>(); return true; }
        protected override void Awake()
        {
            host = next; next = null; rig = host.rig; battle = host.battle; gun = host.gun; guns = host.guns; tanks = host.tanks; battle.mission = this; base.Awake(); best = Flow.Free == null ? 0 : Flow.Chosen(Flow.Free.Key); mostWave = Flow.Free == null ? 0 : Flow.Chosen(Flow.Free.Key + "w");
            if (!Night || host is not Mission2 { story: { } story }) return; story.sky.Dark(1.5f, .42f); var stars = new GameObject("조명탄").AddComponent<StarShell>(); stars.sky = story.sky; stars.rig = rig; stars.gap = 9f; stars.last = 30f;
        }
        protected override Phase[] Plan() => new[] { Map == 1
            ? Post_("교차로", new(6, 32), new(12, 14), 34f, 86f, 17f, new Vector2(13.4f, 24), new Vector2(11, 31))
            : Map == 2 ? Post_("능선 교통호", Mission3.Top, new(-1, 84), 84f, 132f, 19f, new Vector2(2, 93), new Vector2(5, 95))
            : Post_("마을 지휘소", new(Field.Yard.x, Field.Yard.y), new(22, 131), 136f, 184f, 17f, new Vector2(21, 134), new Vector2(20, 146)) };
        static Phase Post_(string name, Vector2 at, Vector2 start, float hold, float foe, float radius, params Vector2[] path) => new() { name = name, goal = $"{name}에서 버틴다", holding = "다음 공격을 기다린다", task = Task.Defend, target = at, start = start, hold = hold, gain = 6f, foe = foe, join = 0f, radius = radius, mark = 5.5f, ready = 24f, path = path };

        protected override Vector2[][] Ways => Map == 1 ? Mission4.Roads : Map == 2 ? new Vector2[0][] : Mission2.Roads; protected override float Rest => Phases[0].hold; protected override string LogName => "stand"; public override float Home(int k, int columns, int row) => host.Home(k, columns, row);
        public override bool Fighting => !done; public override int Stock => 9; public int Chances => Mathf.Max(0, chances);
        // ---------------------------------------------------------------- 공격의 성격
        sealed class Turn { public string name, advice; public float men = 1f; }
        static readonly Turn Buzz = new() { name = "드론 떼", advice = "하늘을 보고, 지붕 밑에 붙는다", men = .65f }, Barrage = new() { name = "포격 뒤 돌격", advice = "엎드려서 포격을 넘긴다" }, Smoke = new() { name = "연막 속 공격", advice = "가까이 올 때까지 보이지 않는다", men = .95f }, Steel = new() { name = "기갑 공격", advice = "바주카포를 채우고 길을 본다", men = .75f };
        static readonly Turn[] AllTurns = { Buzz, Barrage, Smoke, Steel }; int cast = -1;
        /// 셋째 공격부터 성격이 하나씩 붙는다. 총공격에는 없고, 같은 것이 잇달아 오지 않는다. 전차 길이 없는 고개에는 기갑 공격이 없다
        Turn Of(int w) { if (cast < 0) cast = Random.Range(0, 12); return w < 2 || Big(w) ? null : AllTurns[(w + cast) % (Map == 2 ? 3 : 4)]; }
        IEnumerator Shelling()
        {
            for (int i = 0; i < 9 + 2 * Level && !done; i++) { Vector2 s = Random.insideUnitCircle * 25f; if (i % 4 == 3) { Vector3 me = rig.transform.position; s = new Vector2(me.x - Here.target.x, me.z - Here.target.y) + Random.insideUnitCircle.normalized * (Level == 2 ? 4f : 6.5f); } guns.Rain(Field.I.On(Here.target.x + s.x, Here.target.y + s.y, 0f), 1, 0f); yield return new WaitForSeconds(Random.Range(.45f, .85f)); } yield return new WaitForSeconds(1.5f); if (!done && Rushing) { Charge(1f); Tell("박도윤 하사: 포격 끝났다! 온다!", .1f); }
        }
        IEnumerator Fogging()
        {
            const float Last = 46f; if (GetComponent<Mist>() == null) gameObject.AddComponent<Mist>(); float t0 = Time.time, puff = 0f; Color grey = Night || Map == 2 ? new(.40f, .41f, .43f, .80f) : new(.80f, .80f, .78f, .85f); Phase p = Here; while (Time.time - t0 < Last && !done)
            {
                float t = Time.time - t0; Weather.Veil = .75f * Mathf.Clamp01(t / 5f) * Mathf.Clamp01((Last - t) / 9f); if (t < Last - 9f && Time.time > puff) { puff = Time.time + .09f; Vector3 me = rig.transform.position; float wide = Map == 1 ? 15f : 40f; Fx.Smoke(Field.I.On((Map == 1 ? Here.target.x : me.x) + Random.Range(-wide, wide), Mathf.Max(me.z + 13f, p.hold + Random.Range(9f, 34f)), 2.2f), new Vector3(Random.Range(-.5f, .5f), Random.Range(.15f, .5f), Random.Range(-1.1f, -.3f)), Random.Range(8f, 13f), Random.Range(7f, 10f), grey); }
                yield return null;
            }
            Weather.Veil = 0f;
        }
        IEnumerator Foretell(int w) { var turn = Of(w); if (turn == null) yield break; yield return new WaitForSeconds(4.4f); if (!done && !Rushing) { FindAnyObjectByType<BattleHud>()?.Tell($"다음 공격      {turn.name}      {turn.advice}", 6f); } }

        /// 물결마다 몰려오는 사람. 다섯 번째마다 총공격이다
        static bool Big(int w) => w % 5 == 4; protected override int Waves => 999; protected override int Swell(int w) => Mathf.Min(90, Mathf.RoundToInt((15f + 6.5f * w) * (Map == 0 ? .85f : 1.2f) * (Of(w)?.men ?? 1f) * (Big(w) ? 1.45f : 1f) * (Level == 0 ? .75f : Level == 2 ? 1.25f : 1f)));
        public int Score => done ? final : Mathf.Max(0, Mathf.RoundToInt((Kills * 10 + Streak.Sum + Tanks * 150 + Drones.Downed * 40 + Wave * 300 + Wave * Wave * 20) * (Level == 0 ? .8f : Level == 2 ? 1.3f : 1f) * Today.Pay));
        public override string Corner => $"<size=26>처치 {Kills}      </size>{Score:N0}점"; public override (string, string) Fallen => ("쓰러졌다", chances > 0 ? $"남은 기회  {chances}번\n자리 뒤에서 다시 일어선다" : "더는 일어설 기회가 없다"); public override string Told => picking ? "하나를 고른다" : base.Told;
        /// <summary>자동 시험이 적는다</summary>
        public string Note => $"물결 {Wave + 1} {(Rushing ? "싸움" : picking ? "고르는 중" : "쉼")} 몰려온 적 {Raiders()} 잃을 뻔 {Losing * 100:0} 기회 {chances} 점수 {Score} 덤 {Streak.Sum} 연속 {Streak.Longest} 가진 것 {string.Join(",", owned.Select(o => o.Key + o.Value))}";

        protected override IEnumerator Opens(bool first)
        {
            GameSession.Instance.Revive = Rise; rig.health.Died += _ => chances--; var all = Roles.I; all.Refill(); all.Pick(Job, true); if (Job == 3) all.Tune(r => { if (r.magazine == 1) r.reserve = 9; }); if (host is Mission3 pass) { pass.Night(1.7f); pass.Stars.gap = 8f; pass.Stars.last = 30f; pass.Shade(); if (pass.boy != null) pass.boy.Hide(); }
            rig.controller.Teleport(Field.I.On(Here.start.x, Here.start.y, .05f), 0f); if (Level < 2) rig.health.hurt *= .8f; yield return null; global::WayHome.War.Mount.Ready(this); Weather.Begin(this); Today.Begin(this); Streak.Begin(this); Errand.Begin(this); if (guns != null) guns.calm = Time.time + 20f; Hud.Objective(Here.goal); Tell("박도윤 하사: 여기서 버틴다. 물러설 데는 없다!", .8f); Tell("문태식: 상자 열어서 탄 채우고, 모래주머니 뒤로!", .6f); Hud.Hint("공격을 막을 때마다 셋 가운데 하나를 골라 강해진다", 10f);
        }
        /// 쓰러진 뒤: 자리 뒤에서 다시 선다
        void Rise()
        {
            rig.health.Set(rig.health.Max); if (chances <= 0) { End(); return; } rig.vitals.SetBandages(Mathf.Max(1, rig.vitals.Bandages)); Roles.I.Refill(); Vector2 at = Here.start; rig.controller.Teleport(Field.I.On(at.x, at.y, .05f), 0f); Mates.Show(true); battle.Truce(8f);
        }

        // ---------------------------------------------------------------- 물결
        protected override void Lines(Phase p, float dt) { battle.line.x = Mathf.MoveTowards(battle.line.x, p.hold + (Inside ? 3f : 0f), dt * 2f); battle.line.y = Mathf.MoveTowards(battle.line.y, p.foe, dt * 4f); }
        protected override void WaveStarts(int w)
        {
            FindAnyObjectByType<BattleHud>()?.Tell(Big(w) ? $"{w + 1}차 공격      총공격" : Of(w) is { } turn ? $"{w + 1}차 공격      {turn.name}" : $"{w + 1}차 공격", 4f); var kind = Of(w); if (kind == Barrage && guns != null) StartCoroutine(Shelling()); if (kind == Smoke) { StartCoroutine(Fogging()); Tell("이하람: 연막이에요! 앞이 안 보여요!", .2f); } if (Big(w)) { Charge(1f); Tell("한지호: 끝이 안 보여! 다 몰려온다!", .2f); }
            if (Map != 2 && w >= 2 && kind != Buzz && (kind == Steel || Big(w) || w % 2 == 0 && kind != Smoke)) { var way = Map == 1 ? new[] { 2, 0 } : new[] { 5, 3, 4 }; int n = Mathf.Min(way.Length, 1 + w / 5 + (kind == Steel ? 1 : 0)); for (int k = 0; k < n; k++) Roll(1, Ways[way[(w / 2 + k) % way.Length]]); } if (w >= 1) Drones.I?.Swarm(kind == Buzz ? Mathf.Min(10, w + 3) : Mathf.Min(6, (w + 1) / 2 + (Big(w) ? 2 : 0))); Mines(); if (w % 2 == 1) StartCoroutine(Fly());
        }
        protected override void WaveEnds(int w) { if (guns != null) guns.calm = Mathf.Max(guns.calm, Time.time + 16f); Tell(w % 3 == 0 ? "박도윤 하사: 막았다! 숨 돌려, 금방 또 온다." : w % 3 == 1 ? "이하람: 다친 데 봐요. 지금 아니면 못 봐요." : "문태식: 탄 채워요, 탄!", .3f); if (w >= 4) Feats.Earn("stand5"); if (w >= 9) Feats.Earn("stand10"); StartCoroutine(Pick()); }
        protected override bool Pause => picking; protected override void Overrun() => End();
        protected override void Update()
        {
            base.Update(); if (done || rig == null || !GameSession.IsPlaying) return; if (Has("medic") > 0 && Time.time - rig.health.LastDamageTime > 5f) rig.health.Heal((2f + 2.5f * Has("medic")) * Time.deltaTime); Watch_();
        }

        // ---------------------------------------------------------------- 고르기
        int Has(string id) => owned.TryGetValue(id, out int n) ? n : 0;
        sealed class Boon { public string id, name, text; public int most = 3; public Action<Endure> give; }
        static readonly Boon[] boons =
        {
            new() { id = "vest", name = "두꺼운 방탄조끼", text = "체력이 20 늘어난다", give = e => { float hp = e.rig.health.Current; e.rig.health.Init(e.rig.health.Max + 20f); e.rig.health.Set(hp + 20f); } },
            new() { id = "hands", name = "빠른 손", text = "재장전이 25% 빨라진다", give = _ => Roles.I.Tune(r => r.reload *= .75f) },
            new() { id = "mag", name = "큰 탄창", text = "탄창과 예비 탄이 35% 늘어난다", give = _ => Roles.I.Tune(r => { if (r.magazine > 1) { r.magazine = Mathf.RoundToInt(r.magazine * 1.35f); r.reserve = Mathf.RoundToInt(r.reserve * 1.35f); } }) },
            new() { id = "power", name = "센 탄", text = "총알의 피해가 20% 커진다", give = _ => Roles.I.Tune(r => r.damage *= 1.2f) },
            new() { id = "calm", name = "차분한 손", text = "반동과 흔들림이 30% 줄어든다", give = _ => Roles.I.Tune(r => { r.up *= .7f; r.side *= .7f; r.hip *= .7f; r.aim *= .8f; }) },
            new() { id = "legs", name = "가벼운 군화", text = "10% 빨리 움직인다", most = 2, give = _ => Roles.I.Tune(r => r.pace *= 1.1f) },
            new() { id = "pouch", name = "수류탄 주머니", text = "수류탄을 두 개 더 넣고 다닌다", most = 2, give = _ => { Roles.I.pouch += 2; Roles.I.Refill(); } },
            new() { id = "rocket", name = "로켓 배낭", text = "바주카포 탄을 세 발 더 가지고 다닌다", most = 2, give = _ => Roles.I.Tune(r => { if (r.magazine == 1) r.reserve += 3; }) },
            new() { id = "shell", name = "포병 연락", text = "포격 요청이 둘 늘어난다", most = 9, give = e => { if (e.guns != null) { e.guns.most = 6; e.guns.Grant(2); } } },
            new() { id = "drone", name = "드론 상자", text = "드론 두 대를 더 받고, 세 대까지 가지고 다닌다", most = 9, give = _ => { if (Drones.I != null) { Drones.I.most = 3; Drones.I.Grant(); Drones.I.Grant(); } } },
            new() { id = "mine", name = "지뢰밭", text = "공격 때마다 앞길에 지뢰를 다섯 개 묻는다", give = _ => { } },
            new() { id = "medic", name = "하람의 응급 처치", text = "맞지 않고 있으면 체력이 조금씩 돌아온다", most = 2, give = _ => { } },
            new() { id = "pals", name = "증원", text = "아군 분대 둘이 이 자리로 온다", most = 4, give = e => e.Join() },
        };
        IEnumerator Pick()
        {
            picking = true; yield return new WaitForSeconds(1.6f); var pool = boons.Where(b => Has(b.id) < b.most).OrderBy(_ => Random.value).Take(3).ToArray(); if (done || pool.Length == 0) { picking = false; yield break; } SoundBank.Play2D(SoundId.Pickup, .5f); choice = Choice.Show("다음 공격 전에 하나를 고른다", pool.Select(b => (b.name, b.text, Has(b.id))).ToArray()); Roles.Locked = true; float until = Time.time + 30f, robot = Time.time + 2f; int k = -1;
            while (k < 0 && !done) { k = choice.Answer; if (rig.inputs.simulated && Time.time > robot || Time.time > until) k = Random.Range(0, pool.Length); yield return null; }
            Destroy(choice.gameObject); choice = null; if (!done) Take(pool[k]); yield return null; Roles.Locked = false; picking = false; StartCoroutine(Foretell(Wave));
        }
        void Take(Boon b) { owned[b.id] = Has(b.id) + 1; b.give(this); SoundBank.Play2D(SoundId.MagazineIn, .7f); FindAnyObjectByType<BattleHud>()?.Tell($"{b.name}      {b.text}", 4f); }

        /// 두 번에 한 번, 싸우는 가운데 앞쪽에 보급이 떨어진다
        IEnumerator Fly()
        {
            Drum.Stand(Field.I.map, rig.transform.position); yield return new WaitForSeconds(Random.Range(9f, 15f)); if (done || !Rushing) yield break; var a = Airdrop.Drop(this); if (a == null) yield break; Tell("한지호: 하늘 봐요! 보급이 떨어져요, 앞쪽이에요!", .1f); FindAnyObjectByType<BattleHud>()?.Tell("보급 낙하      나가서 열면 강화 하나를 그냥 얻는다", 6f); a.Opened = Bonus;
        }
        void Bonus() { var pool = boons.Where(b => Has(b.id) < b.most).ToArray(); if (pool.Length > 0 && !done) Take(pool[Random.Range(0, pool.Length)]); }
        public override (string on, Vector3 at, string goal) Sign => Airdrop.I != null && Airdrop.I.Waiting && !done ? ("보급", Airdrop.I.Place + Vector3.up * 1.2f, null) : default;

        /// 멀리 있던 분대 둘이 이 자리로 뛰어온다
        void Join()
        {
            var q = battle.Squads; Vector2 at = Here.target; int half = q.Length / 2; for (int n = 0; n < 2; n++) { int far = -1; float most = 30f; for (int k = 0; k < half - 1; k++) { if (q[k].mate == 1 || q[k].post == 1) continue; float d = Mathf.Abs(q[k].home - at.x); if (d > most) { most = d; far = k; } } if (far < 0) return; var u = q[far]; u.home = at.x + (n == 0 ? -9f : 9f); u.depth = 1f; u.old = u.at; u.at = float2(u.home, at.y - 24f); u.order = Order.March; u.until = Time.time + 6f; u.stay = 0f; q[far] = u; var men = battle.Men; for (int j = 0; j < War.PerSquad; j++) { int i = far * War.PerSquad + j; var m = men[i]; m.alive = 1; m.hp = 1f; m.until = 0f; m.target = -1; m.pos = m.goal = float2(u.home + (j - 4.5f) * 1.6f, at.y - 34f - (j % 2) * 2f); m.lift = 0f; m.basis = 9999f; men[i] = m; } }
        }

        // ---------------------------------------------------------------- 지뢰
        readonly List<Transform> mines = new(); float nextMine; static Mesh plate;
        void Mines()
        {
            int n = Has("mine") * 5 - mines.Count; for (int i = 0; i < n; i++) { Vector2 at = Here.target + new Vector2(Random.Range(-15f, 15f), Random.Range(17f, 34f)); Vector3 p = Field.I.On(at.x, at.y, .03f); if (Physics.CheckSphere(p + Vector3.up * .6f, .4f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(g.GetComponent<Collider>()); g.name = "지뢰"; g.transform.position = p; g.transform.localScale = new Vector3(.34f, .045f, .34f); if (battle.grenade != null) g.GetComponent<Renderer>().sharedMaterial = battle.grenade; mines.Add(g.transform); }
        }
        void Watch_()
        {
            if (mines.Count == 0 || Time.time < nextMine) return; nextMine = Time.time + .1f; var men = battle.Men; for (int k = mines.Count - 1; k >= 0; k--)
            {
                Vector3 p = mines[k].position; bool on = false; for (int i = men.Length / 2; i < men.Length && !on; i++) on = men[i].alive == 1 && Mathf.Abs(men[i].pos.x - p.x) < 1.7f && Mathf.Abs(men[i].pos.y - p.z) < 1.7f; if (!on) continue; Destroy(mines[k].gameObject); mines.RemoveAt(k); Fx.Explosion(p, .7f, .8f); battle.Boom(p, .7f, SoundId.Boom); battle.Blast(p, 5f, War.Me); return;
            }
        }

        // ---------------------------------------------------------------- 끝
        void End()
        {
            if (done) return; final = Score; done = Ended = true; Inside = Contested = false; Hud.Objective(""); battle.Truce(20f); if (Flow.Free != null) { record = Flow.Record(Flow.Free.Key, final); Flow.Record(Flow.Free.Key + "w", Wave); Today.Done(); } Settle(); Music.Sting("fell", .5f); StartCoroutine(Close_());
        }
        IEnumerator Close_() { if (global::WayHome.War.Mount.I != null) global::WayHome.War.Mount.I.Leave(); Hush(); Call("박도윤 하사: 여기까지다! 살아 있는 사람은 다 물러나!"); yield return new WaitForSeconds(5f); while (!GameSession.IsPlaying) yield return null; GameSession.Instance.Complete(); }
        public override (string, string) Words { get { var s = Telemetry.Current; float hit = s.shots == 0 ? 0 : 100f * s.hits / s.shots; return (Wave == 0 ? "첫 공격을 막지 못했다" : $"공격을 {Wave}번 막아 냈다", $"\n{Today.Mode}   {Flow.Grounds[Map].name}   {(Map == 1 ? "한낮" : Night ? "달밤" : "아침")}{Today.Air}   {Flow.Levels[Level]}\n\n<size=54>{final:N0}점</size>\n{(record ? "새 기록" : $"최고 기록  {best:N0}점")}\n\n막아 낸 공격  {Wave}번      가장 많이 막은 때  {Mathf.Max(mostWave, Wave)}번\n쓰러뜨린 적  {Kills}명      멈춘 전차  {Tanks}대      떨어뜨린 드론  {Drones.Downed}대\n가장 길게 이은 연속 처치  {Streak.Longest}번      덤  {Streak.Sum:N0}점\n명중률  {hit:0}%      걸린 시간  {Clock(Minutes * 60f)}"); } }
    }

    /// <summary>셋 가운데 하나를 고르는 판. 1, 2, 3 (게임패드는 ◀ ▲ ▶)</summary>
    public class Choice : MonoBehaviour
    {
        public int Answer { get; private set; } = -1; CanvasGroup all; float born; readonly List<Text> keys = new(); static readonly string[] pads = { "◀", "▲", "▶" };
        public static Choice Show(string what, (string name, string text, int have)[] ways)
        {
            var g = new GameObject("고르기"); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30; var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var v = g.AddComponent<Choice>(); v.all = g.AddComponent<CanvasGroup>(); v.all.alpha = 0f; v.born = Time.time;
            var mid = new Vector2(.5f, .5f); Color paper = new(.93f, .91f, .85f), amber = new(.93f, .72f, .38f), ink = new(.03f, .03f, .035f, .78f); var title = UiKit.Shadowed(UiKit.Label(g.transform, "물음", mid, new Vector2(0, 178), new Vector2(1200, 44), 28, TextAnchor.MiddleCenter, paper)); title.text = what;
            for (int i = 0; i < ways.Length; i++)
            {
                float x = (i - (ways.Length - 1) / 2f) * 424f; var box = UiKit.Box(g.transform, "답", mid, new Vector2(x, 58), new Vector2(404, 176), ink); UiKit.Box(box.transform, "줄", new Vector2(.5f, 1f), new Vector2(0, -2), new Vector2(404, 4), amber); var key = UiKit.Label(box.transform, "글쇠", new Vector2(0, 1), new Vector2(20, -18), new Vector2(120, 32), 24, TextAnchor.UpperLeft, amber); v.keys.Add(key);
                if (ways[i].have > 0) { var had = UiKit.Label(box.transform, "가진 수", new Vector2(1, 1), new Vector2(-20, -18), new Vector2(200, 32), 20, TextAnchor.UpperRight, new Color(paper.r, paper.g, paper.b, .6f)); had.text = $"{ways[i].have}번 골랐다"; }
                var name = UiKit.Label(box.transform, "이름", mid, new Vector2(0, 8), new Vector2(372, 44), 30, TextAnchor.MiddleCenter, paper); name.text = ways[i].name; var text = UiKit.Label(box.transform, "설명", mid, new Vector2(0, -42), new Vector2(368, 60), 20, TextAnchor.MiddleCenter, new Color(.78f, .76f, .70f)); text.text = ways[i].text;
            }
            return v;
        }
        void Update()
        {
            all.alpha = Mathf.MoveTowards(all.alpha, GameSession.IsPlaying ? 1f : 0f, Time.unscaledDeltaTime * 4f); for (int i = 0; i < keys.Count; i++) keys[i].text = $"[{(Keys.Pad ? pads[i] : (i + 1).ToString())}]"; var hand = PlayerRig.Instance != null ? PlayerRig.Instance.inputs : null; if (hand == null || hand.simulated || !GameSession.IsPlaying || Time.time - born < .5f) return; if (hand.choice >= 0 && hand.choice < keys.Count) Answer = hand.choice;
        }
        /// <summary>촬영이 대신 고른다</summary>
        public void Press(int k) => Answer = k;
    }
}
