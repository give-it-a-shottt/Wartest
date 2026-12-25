using System.Collections;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 자유 전투. 들판, 신도시, 고갯마루의 거점 넷을 양편이 뺏고 되찾는다. 마지막 거점까지 차지하거나 적의 예비대가 바닥나면 이기고, 첫 거점을 잃거나 우리 예비대가 바닥나면 진다.
    /// 쓰러지면 가까운 우리 거점 뒤에서 다시 일어선다. 이야기의 미션을 대신해서 그 자리에 들어선다.
    /// </summary>
    public class Skirmish : Operation
    {
        public static new Skirmish I => Operation.I as Skirmish; static Operation next; Operation host; Ride ride; readonly Tank[] pals = new Tank[2]; readonly int[] stopped = new int[2], drain = new int[2];
        bool done, won, defending, record, greeted; float losing, since, held, stay; int near1, near0; float nextAssault = 1e9f, nextArmor, nextRush, newTank; int taken, kept, gave, final, best;
        static int Level => Mathf.Clamp(Flow.Data.level, 0, 2); static readonly int[,] reserve = { { 850, 800 }, { 780, 1000 }, { 700, 1150 } };
        int Job => Flow.Free == null ? 0 : Flow.Free.role; bool Night => Flow.Free != null && Flow.Free.night; bool Crew => Job == 4;

        int Map => host is Mission4 ? 1 : host is Mission3 ? 2 : 0;

        /// 이야기의 미션이 들고 있던 것을 넘겨받는다
        internal static bool Replace(Operation old) { if (old is not (Mission2 or Mission3 or Mission4)) return false; next = old; old.gameObject.AddComponent<Skirmish>(); return true; }
        protected override void Awake()
        {
            host = next; next = null; rig = host.rig; battle = host.battle; gun = host.gun; guns = host.guns; tanks = host.tanks; battle.mission = this; base.Awake(); Step = Mathf.Max(1, Step); best = Flow.Free == null ? 0 : Flow.Chosen(Flow.Free.Key);
            if (!Night || host is not Mission2 { story: { } story }) return; story.sky.Dark(1.5f, .42f); var stars = new GameObject("조명탄").AddComponent<StarShell>(); stars.sky = story.sky; stars.rig = rig; stars.gap = 9f; stars.last = 30f;
        }

        // ---------------------------------------------------------------- 싸움터
        static Phase Spot(string name, Vector2 at, Vector2 start, params Vector2[] path) => new() { name = name, goal = $"{name}를 빼앗는다", holding = "차지하는 중", task = Task.Take, target = at, start = start, hold = at.y - 34f, foe = at.y, radius = 15f, seconds = 20f, path = path };
        protected override Phase[] Plan() => Map == 1 ? Street() : Map == 2 ? Ridgeway() : new[]
        {
            Spot("논둑 보급소", new(-12, -64), new(-8, -112), new Vector2(-12, -66)),
            Spot("첫 교통호", new(-14, -13), new(-10, -88), new(-16, -78), new(-12, -45), new(-14, -13)),
            Spot("기관총 진지", new(34, 54), new(-14, -42), new(-14, -13), new(-19, 4), new(-7, 18), new(-4, 34), new(16, 46), new(31, 52)),
            Spot("마을 지휘소", new(22, 138), new(22, 22), new(24, 50), new(20, 76), new(24, 96), new(20, 122), new(21, 134)),
        };
        /// 신도시: 대로를 따라 올라가다 상가 뒤로 돌아 중계기 건물까지
        static Phase[] Street() => new[]
        {
            Spot("버스 정류장", new(0, -114), new(1, -156), new(-2, -132), new(-1, -116)),
            Spot("육교 밑", new(14, -53), new(-2, -134), new(-2, -132), new(-2, -112), new(1, -98), new(10, -78), new(14.5f, -55)),
            Spot("상가 뒷마당", new(46, -2), new(13, -72), new(14, -48), new(16.4f, -24), new(17, -10), new(26, -10), new(35, -10), new(44, -4)),
            Spot("중계기 건물 앞", new(-9, 84), new(35, -10), new(26, -10), new(17.5f, -9), new(16.6f, 6), new(16.4f, 16), new(13.4f, 24), new(2, 40), new(-10, 52), new(-9, 82)),
        };
        /// 고갯마루: 숲을 지나 바위 지대를 넘어 능선까지
        static Phase[] Ridgeway() => new[]
        {
            Spot("산 아래 길목", new(4, -126), new(4, -160), new(4, -140), new(6, -128)),
            Spot("비탈 아래 정자", Mission3.Post, new(5, -142), new(6, -120), new(8, -100), new(2, -80), new(-3, -64), new(-9, -52)),
            Spot("바위 지대", Mission3.Rocks, new(-9, -60), new(-11, -40), new(-8, -30), new(0, -16), new(4, -6), new(2, 20)),
            Spot("능선 교통호", Mission3.Top, new(1, 0), new(-2, 12), new(4, 26), new(-6, 40), new(-8, 56), new(-3, 74), new(-3, 86), new(2, 91)),
        };
        static readonly Vector2[][][] cars = { new Vector2[0][], new[] { Mission4.Roads[0], Mission4.Roads[1] }, new[] { Mission4.Roads[0], Mission4.Roads[1] }, new[] { Mission4.Roads[2], new Vector2[] { new(162, 38), new(100, 38.5f), new(58, 38) } } };
        static readonly Vector2[][][] armor = { new Vector2[0][], new[] { Mission2.Roads[0], Mission2.Roads[1] }, new[] { Mission2.Roads[2], new Vector2[] { new(62, 176), new(60, 120), new(58, 94) } }, new[] { Mission2.Roads[3], Mission2.Roads[4], Mission2.Roads[5] } };
        static readonly int[][] halts = { new[] { 2, 4, 7 }, new[] { 2, 4, 6 } }, blocks = { new[] { 2, 3, 4 }, new[] { 2, 3, 5 } }; protected override Vector2[][] Ways => Map == 1 ? Mission4.Roads : Map == 2 ? new Vector2[0][] : Mission2.Roads; protected override float Rest => done && !won ? -150f : 160f; protected override string LogName => "free"; protected override int Entry => 1; public override float Home(int k, int columns, int row) => host.Home(k, columns, row);
        public override bool Fighting => !done && base.Fighting; public override Phase Here => Phases[Mathf.Clamp(defending ? Step - 1 : Step, 0, Fights - 1)]; public override int Stock => Step - 1; public override int Risk => defending ? Step - 1 : -1;

        /// 플레이어가 쓰러뜨린 적은 몇 사람 몫으로 센다. 그래야 내가 싸운 만큼 이긴다
        static readonly int[] worth = { 4, 6, 4, 4, 3 };
        int Left(int team) => Mathf.Max(0, reserve[Level, team] - drain[team] - (team == 0 ? battle.Lost(0) : Mathf.RoundToInt((battle.Lost(1) - battle.Kills) * .5f) + battle.Kills * worth[Job]));
        public override (string tag, int ours, int theirs, float most, float all) Count => (" 예비대", Left(0), Left(1), reserve[Level, 0], reserve[Level, 1]);
        public int Score => done ? final : Mathf.Max(0, Mathf.RoundToInt((Kills * 10 + Tanks * 150 + taken * 400 + kept * 250 - Deaths * 80 + (won ? 1000 + Left(0) : 0)) * (Level == 0 ? .8f : Level == 2 ? 1.3f : 1f)));
        public override string Corner => $"<size=26>처치 {Kills}      </size>{Score:N0}점"; public override (string, string) Fallen => ("쓰러졌다", $"예비대 15명을 잃었다\n{Phases[Mathf.Max(0, Step - 1)].name} 뒤에서 다시 일어선다");
        public override string Told => !defending ? null : losing > .04f ? $"{Here.name}를 빼앗기고 있다" : $"{Here.name}를 지킨다   {Vector3.Distance(rig.transform.position, Field.I.On(Here.target.x, Here.target.y)):0} m";
        public override (string on, Vector3 at, string goal) Sign => Crew && !Ride.On && ride != null && ride.Can ? ("우리 전차", ride.tank.transform.position + Vector3.up * 3.4f, null) : default;
        /// <summary>자동 시험이 적는다</summary>
        public string Note => $"{(defending ? "지킴" : "공격")} {Step} 예비 {Left(0)}/{Left(1)} 점수 {Score} 뺏음 {taken} 지킴 {kept} 내줌 {gave} 습격 {Raiders()} 거점의 적 {near1} 아군 {near0}";

        // ---------------------------------------------------------------- 시작
        protected override IEnumerator Opens(bool first)
        {
            GameSession.Instance.Revive = Rise; rig.health.Died += _ => drain[0] += 15; var all = Roles.I; if (Job == Roles.Bazooka) all.roles[Roles.Bazooka].reserve = 9; all.Refill(); all.Pick(Crew ? 0 : Job, true); if (Crew) { Park(); yield return null; ride.Enter(); }
            if (host is Mission3 pass) { pass.Night(1.6f); pass.Stars.gap = 9f; pass.Stars.last = 30f; pass.Shade(); if (pass.boy != null) pass.boy.Hide(); }
            float wait = 11f; ChargeAt = Time.time + wait; nextArmor = Time.time + (Map == 1 && !Crew ? 100f : 38f); if (guns != null) guns.opening = ChargeAt - 1.5f; Hud.Objective(Here.goal); Tell("박도윤 하사: 거점 넷이다. 하나씩 뺏고, 뺏은 건 내주지 마!", 1f); Tell("박도윤 하사: 예비대가 먼저 바닥나는 쪽이 진다. 헛되이 죽지 마라.", .8f); if (!Crew) Hud.Hint("[1] 소총   [2] 저격   [3] 기관총   [4] 바주카포      주무기는 보급 상자 곁에서 바꾼다", 10f);
            while (Time.time < ChargeAt) yield return null; Charge(26f); Hush(); Tell($"박도윤 하사: 지금이다! {Here.name}까지, 전원 앞으로!", .2f); nextAssault = Time.time + (Map == 1 ? 190f : 125f) - 15f * Level;
        }

        /// 쓰러진 뒤: 우리 거점 뒤에서 다시 선다
        void Rise()
        {
            if (Ride.On) Ride.I.Leave(); rig.health.Set(rig.health.Max); rig.vitals.SetBandages(Mathf.Max(1, rig.vitals.Bandages)); Roles.I.Refill(); Vector2 at = Clear(Phases[Mathf.Clamp(Step, 1, Fights - 1)].start); rig.controller.Teleport(Field.I.On(at.x, at.y, .05f), 0f); Mates.Show(true); battle.Truce(5f);
        }
        /// 물건에 막히지 않은 가까운 자리
        static Vector2 Clear(Vector2 at) { for (int k = 0; k < 40; k++) { float a = k * 2.4f, r = .55f * k; Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; Vector3 w = Field.I.On(p.x, p.y, .1f); if (!Physics.CheckCapsule(w + Vector3.up * .5f, w + Vector3.up * 1.6f, .45f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return p; } return at; }

        /// 전차병: 전차를 세워 둔다. 부서지면 1분쯤 뒤에 새 전차가 온다
        void Park()
        {
            Vector2 at = Step <= 1 ? new(48, -98) : Step == 2 ? new(50, -58) : new(49, 14); var t = Roll(0, new[] { at }); t.limits = new Vector4(-236f, 236f, -240f, 214f); if (ride != null) Destroy(ride.gameObject); ride = Ride.Begin(rig, t); newTank = 0f; var mine = ride;
            ride.Lost += () => { newTank = Time.time + 55f; Hush(); Tell("문태식: 나와! 전차 버려! 새 놈을 끌고 올 테니 1분만 버텨!", .2f); };
        }

        // ---------------------------------------------------------------- 전차
        protected override void Armor(int s, bool fresh)
        {
            if (Map == 2) return; for (int k = Crew ? 1 : 0; k < 2; k++) { if (Crew && k == 1) break; int stop = (Map == 1 ? blocks : halts)[k][Mathf.Clamp(s - 1, 0, 2)]; var way = Map == 1 ? Mission4.Roads[3 + k] : Mission2.Roads[6 + k]; if (pals[k] == null || pals[k].Dead) { pals[k] = Roll(0, way[..(stop + 1)]); stopped[k] = stop; } else if (stop > stopped[k]) { pals[k].Go(way[(stopped[k] + 1)..(stop + 1)]); stopped[k] = stop; } }
        }
        void Column()
        {
            if (Map == 2 || Time.time < nextArmor) return; int most = Crew ? 5 : Map == 1 && Step == 1 ? 1 + Level / 2 : 2 + (Level > 0 ? 1 : 0), alive = FoeTanks; nextArmor = Time.time + Random.Range(62f, 95f) * (Crew ? .5f : 1f); if (alive >= most) return; int n = Mathf.Min(most - alive, Crew ? Random.Range(2, 4) : Random.value < .45f ? 2 : 1); var ways = (Map == 1 ? cars : armor)[Mathf.Clamp(Step, 1, 3)]; int from = Random.Range(0, ways.Length); for (int k = 0; k < Mathf.Min(n, ways.Length); k++) Roll(1, ways[(from + k) % ways.Length]);
        }
        public override void TankDown(Tank t) { base.TankDown(t); if (!done && t.team == 1) drain[1] += 10; }

        // ---------------------------------------------------------------- 양편의 선
        protected override void Lines(Phase p, float dt)
        {
            float own = Phases[Mathf.Max(0, Step - 1)].target.y, to = Phases[Mathf.Min(Step, Fights - 1)].target.y, a, b; if (defending) { a = own - 5f; b = own + 26f; } else if (Inside || Time.time < held) { a = to + 8f; b = to + (Map == 1 ? 54f + (Step == 1 ? 9f * Level : 0f) : 38f); } else { if (Map == 1) to += Step == 1 ? 8f + 6f * Level : 12f; /* 곧은 대로에서는 적이 더 멀찍이 선다 */ a = Mathf.Lerp(own + 8f, to - 24f, Push) - 6f * Mathf.Min(FoeTanks, 2); b = Mathf.Max(Mathf.Lerp(to - 2f, to + 28f, Mathf.Clamp01(Push * 1.25f - .25f)), a + 44f); }
            float me = rig.transform.position.z; bool led = !defending && !rig.health.IsDead && me > battle.line.x + 6f; if (led) a = Mathf.Max(a, Mathf.Min(me - 5f, to + 4f)); /* 앞장서면 아군도 따라붙는다 */ if (Time.time < ChargeAt) a = own - 26f; battle.line.x = Mathf.MoveTowards(battle.line.x, a, dt * (battle.charge ? 3.3f : Inside || led || defending || Time.time < held ? 2.8f : 1.3f)); battle.line.y = Mathf.MoveTowards(battle.line.y, b, dt * (defending ? 3.6f : 2.4f));
        }

        int Allies(Vector3 p, float reach) { int n = 0; var men = battle.Men; for (int i = 0; i < men.Length / 2; i++) if (men[i].alive == 1 && distance(men[i].pos, float2(p.x, p.z)) < reach) n++; return n; }
        void Settle() { var q = battle.Squads; for (int k = q.Length / 2; k < q.Length; k++) if (q[k].raid == 1) { var u = q[k]; u.raid = 0; u.until = Time.time; q[k] = u; } }

        protected override void Judge(float dt)
        {
            if (done || Time.time < ChargeAt) return; if (Left(1) <= 0) { End(true); return; } if (Left(0) <= 0) { End(false); return; }
            Vector3 me = rig.transform.position; var p = Here; Vector3 spot = new(p.target.x, 0, p.target.y); Inside = Entered(me, p); if (Inside || defending) Music.Heat(5f); Column(); if (Crew && newTank > 0f && Time.time > newTank) { Park(); Tell("문태식: 새 전차다! 뒤에 세워 뒀다, 어서 타!", .2f); }
            if (defending) Hold(dt, p, spot); else Seize(dt, p, spot);
        }

        /// 다음 거점을 빼앗는다: 들어가서 남은 적을 치우고 버틴다
        void Seize(float dt, Phase p, Vector3 spot)
        {
            int foes = Foes(spot, 17f, 0f); Contested = Inside && foes > 2; bool steel = false; foreach (var t in Tank.All) steel |= t.team == 1 && !t.Dead && Vector3.Distance(t.transform.position, spot) < (Map == 1 ? 28f : 45f); steel |= Ride.On;
            // 내가 쓰러지거나 물러나도 아군이 스무 남은 초는 거점을 붙들고 있다
            if (Inside) { held = Time.time + 24f; stay += dt; } bool keep = !Inside && Time.time < held; int mates = Inside || keep ? Allies(spot, 19f) + (Inside ? 5 : 0) : 0; near0 = mates; near1 = foes;
            Progress = Mathf.Clamp01(Progress + dt * (keep ? foes <= 2 && mates >= 6 ? .5f / p.seconds : 0f : !Inside ? -.012f : foes == 0 ? 1f / p.seconds : foes <= 2 ? .5f / p.seconds : foes <= 6 && mates > foes * 2 ? .12f / p.seconds : 0f) * (steel ? .5f : 1f) * (1f + Mathf.Clamp01((stay - 80f) / 80f))); if (Inside && !greeted) { greeted = true; Tell($"박도윤 하사: {p.name}에 들어왔다! 남은 놈부터 치워!", .2f); }
            if (Inside && Time.time > nextRush && Raiders() < 6 + (Map == 1 && Step == 1 ? 2 : 5) * Level) { nextRush = Time.time + 14f - 2f * Level + Mathf.Min(10f, Mathf.Max(0f, stay - 60f) * .1f); Raid(spot); } if (Inside || Progress > .3f) nextAssault = Mathf.Max(nextAssault, Time.time + 20f);
            if (Progress >= 1f) Take(); else if (Time.time > nextAssault) Assault();
        }
        void Take()
        {
            var p = Phases[Step]; taken++; Step++; drain[1] += 60; Progress = 0f; held = 0f; stay = 0f; Push = .35f; greeted = false; Inside = Contested = false; Settle(); Music.Sting("won", .42f); if (guns != null) guns.Grant(1); Drones.I?.Grant(); battle.tankTruce = Time.time + 8f; Hush(); FindAnyObjectByType<BattleHud>()?.Tell($"{p.name}를 빼앗았다      적 예비대 60명이 흩어졌다", 5f); if (Step >= Fights) { End(true); return; }
            Charge(24f); Armor(Step, false); Tell($"박도윤 하사: {p.name}를 잡았다! 다음은 {Phases[Step].name}다!", .4f); Tell("이하람: 보급 상자가 올라왔어요. 탄부터 채우세요.", 1f); Hud.Objective(Here.goal); nextAssault = Time.time + Random.Range(34f, 50f);
        }

        /// 적이 뺏긴 거점을 되찾으러 온다
        void Assault()
        {
            defending = true; losing = 0f; held = 0f; stay = 0f; Progress = 0f; since = Time.time; nextRush = 0f; Hush(); Shout($"박도윤 하사: 놈들이 {Here.name}를 되찾으러 온다! 돌아와서 막아!"); if (Step == 1) Tell("박도윤 하사: 여기가 마지막이다! 여기를 잃으면 끝이야!", .3f); Hud.Objective($"{Here.name}를 지킨다"); SoundBank.Play2D(SoundId.Whistle, .5f); if (Random.value < .5f + .2f * Level) nextArmor = Mathf.Min(nextArmor, Time.time + 6f);
        }
        void Hold(float dt, Phase p, Vector3 spot)
        {
            float t = Time.time - since; int foes = Foes(spot, 19f, 0f), ours = Allies(spot, 19f) + (Inside ? 5 : 0); near1 = foes; near0 = ours; Contested = foes >= 4; if (t < 34f && Time.time > nextRush && Raiders() < 28 + 10 * Level) { nextRush = Time.time + 3.5f; Raid(spot); }
            losing = Mathf.Clamp01(losing + dt * (foes >= 4 && foes > ours ? 1f / (Step > 1 ? 16f : 58f - 12f * Level) : -1f / 14f)); Progress = losing; if (losing >= 1f) Give(p); else if (t > 38f && foes < 3 && Raiders() < 8 || t > 80f) Kept(p);
        }
        void Kept(Phase p) { defending = false; kept++; drain[1] += 20; Progress = 0f; Push = .7f; Settle(); if (guns != null) guns.Grant(1); Drones.I?.Grant(); Hush(); FindAnyObjectByType<BattleHud>()?.Tell($"{p.name}를 지켜 냈다", 4f); Tell("박도윤 하사: 막아 냈다! 숨 돌릴 새 없다, 다시 앞으로!", .3f); Hud.Objective(Here.goal); Charge(18f); nextAssault = Time.time + Random.Range(80f, 115f) - 14f * Level; }
        void Give(Phase p) { defending = false; gave++; Step--; drain[0] += 45; Progress = 0f; Push = .35f; Inside = false; Settle(); Music.Sting("fell", .4f); Hush(); FindAnyObjectByType<BattleHud>()?.Tell($"{p.name}를 빼앗겼다      우리 예비대 45명이 흩어졌다", 5f); if (Step <= 0) { End(false); return; } Tell("박도윤 하사: 물러난다! 뒤에서 다시 모인다!", .2f); Hud.Objective(Here.goal); nextAssault = Time.time + Random.Range(70f, 95f); }

        // ---------------------------------------------------------------- 끝
        void End(bool win)
        {
            won = win; final = Score; defending = false; done = Ended = true; Inside = Contested = false; Hud.Objective(""); battle.Truce(20f); record = Flow.Free != null && Flow.Record(Flow.Free.Key, final); if (win) { if (Flow.Free != null) Feats.Won(Flow.Free, Deaths); battle.over = true; Settle(); Charge(14f); Music.Sting("won", .5f); } else Music.Sting("fell", .5f); StartCoroutine(Close_());
        }
        IEnumerator Close_()
        {
            Hush(); Call(won ? "박도윤 하사: 놈들이 물러난다! 사격 중지! 우리가 이겼다!" : "박도윤 하사: 안 되겠다. 물러난다! 전원 뒤로!"); yield return new WaitForSeconds(won ? 8f : 6f); while (!GameSession.IsPlaying) yield return null; if (Ride.On) Ride.I.Leave(); GameSession.Instance.Complete();
        }
        public override (string, string) Words { get { var s = Telemetry.Current; float hit = s.shots == 0 ? 0 : 100f * s.hits / s.shots; return (won ? Flow.Grounds[Map].won : Flow.Grounds[Map].lost, $"\n자유 전투   {Flow.Grounds[Map].name}   {(Map == 1 ? "한낮" : Night ? "달밤" : "아침")}   {Flow.Jobs[Job]}   {Flow.Levels[Level]}\n\n<size=54>{final:N0}점</size>\n{(record ? "새 기록" : $"최고 기록  {best:N0}점")}\n\n빼앗은 거점  {taken}      지켜 낸 거점  {kept}      내준 거점  {gave}\n쓰러뜨린 적  {Kills}명      멈춘 전차  {Tanks}대      쓰러진 횟수  {Deaths}번\n명중률  {hit:0}%      걸린 시간  {Clock(Minutes * 60f)}"); } }
    }
}
