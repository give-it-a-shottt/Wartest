using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 미션 4 "신도시". 육교의 기관총을 잠재운다 → 상가를 지나 뒷마당을 친다 → 교차로의 장갑차를 멈춘다 → 피란 차가 빠져나갈 때까지 교차로를 지킨다 → 중계기가 있는 옥상을 차지한다.
    /// 옥상에 전기가 들어오면 밀린 메시지가 쏟아지고, 싸우던 거리가 조용해진다.
    /// </summary>
    public class Mission4 : Operation
    {
        public static readonly Vector2 Begin4 = new(1, -150), Bridge = new(0, -60), Yard = new(46, -2), Crossing = new(0, 38), Hall = new(-26, 92), Relay = new(-27.5f, 92); public const float Deck = 5.4f, Roof = 14.55f;
        public Story4 story; public City city; [Tooltip("포탄에 뚫린 방의 창가 (x, 땅에서의 높이, z)")] public Vector3[] windows = new Vector3[0];

        /// <summary>장갑차와 아군 전차의 길. 이 위에는 물건을 두지 않는다.</summary>
        public static readonly Vector2[][] Roads =
        {
            new Vector2[] { new(3, 132), new(3, 92), new(3, 52) }, new Vector2[] { new(162, 38), new(100, 38.5f), new(21, 38) }, new Vector2[] { new(3, 250), new(3, 176), new(3, 116) },
            new Vector2[] { new(9.5f, -190), new(9.5f, -128), new(9.5f, -94), new(9.5f, -32), new(9.5f, 8), new(9.5f, 62), new(9.5f, 100) }, new Vector2[] { new(-66, -190), new(-66, -130), new(-66, -86), new(-66, -22), new(-66, 14), new(-66, 70), new(-66, 106) },
        };
        static readonly int[] halts = { 2, 3, 4, 4, 6 }; [Tooltip("흰 천을 단 피란 차의 본")] public GameObject van; Convoy convoy; bool calm;
        protected override Vector2[][] Ways => Roads; protected override int Friends => 2; protected override int Halt(int friend, int phase) => halts[phase]; protected override float Rest => 100f; protected override float QuietTime => Cinema.Mute ? 12f : 27f; protected override string LogName => "mission4";

        static Vector3 D(float x, float z) => new(x, Deck, z); static Vector3 G(float x, float z) => new(x, 0, z); static Vector3 R(float x, float z) => new(x, Roof, z);
        /// 대로를 내려다보는 창가 가운데 서로 떨어진 곳을 고른다
        Vector3[] Pick(float from, float to, int most) { var list = new List<Vector3>(); foreach (var w in windows.Where(w => Mathf.Abs(w.x) < 40f && w.z > from && w.z < to).OrderBy(w => Mathf.Abs(w.x)).ThenBy(w => w.y)) { if (list.Count >= most) break; if (list.All(o => Vector3.Distance(o, w) > 2.4f)) list.Add(w); } return list.ToArray(); }

        protected override Phase[] Plan() => new[]
        {
            new Phase
            {
                name = "육교의 기관총", goal = "육교의 기관총을 잠재운다", task = Task.Nest, hold = -112, gain = 32, foe = -42, start = Begin4, target = Bridge, floor = Deck, mark = 3.4f,
                guards = new[] { D(0, -59.4f), D(2.3f, -60.3f), D(-2.3f, -60.3f), D(4.6f, -59.6f), D(-4.6f, -59.6f), D(7.4f, -60.4f), D(-7.4f, -60.4f), D(10.6f, -60.2f), D(-10.6f, -60.2f), D(0, -58.9f) }.Concat(Pick(-74, -14, 10)).ToArray(),
                again = new[] { "박도윤 하사: 다시 간다. 차 사이로 붙어서 가. 총구가 돌아가면 뛴다." }, won = new[] { "박도윤 하사: 육교가 조용해졌다! 밑으로 지나가, 빨리!", "박도윤 하사: 대로는 저놈들 앞마당이다. 오른쪽 상가를 뚫고 뒤로 돈다." }, path = new Vector2[] { new(-2, -132), new(-2, -112), new(1, -98) }
            },
            new Phase
            {
                name = "상가 뒷마당", goal = "상가를 지나 뒷마당으로 돈다", holding = "뒷마당을 지킨다", task = Task.Hold, hold = -56, gain = 30, foe = 14, join = 18f, start = new(13, -72), target = Yard, radius = 13f, mark = 4.5f, roams = j => j % 4 == 3,
                guards = new[] { G(38.5f, -8), G(39, 6), G(46, 8), G(51, 3), G(50, -10), G(44, -3), G(43, -17), G(53, -8), G(41, 1), G(47, 12) }.Concat(Pick(-14, 34, 10)).ToArray(),
                entered = new[] { "박도윤 하사: 마당에 들어왔다! 차 뒤를 봐, 다 훑어!" }, again = new[] { "박도윤 하사: 상가 가운데가 뚫려 있다. 거기로 들어가서 뒤로 나온다." }, won = new[] { "이하람: 마당 정리됐어요! 보급 상자도 있어요.", "문태식: 잠깐, 조용히. …바퀴 소리다. 장갑차야. 두 대." }, path = new Vector2[] { new(14, -48), new(16.4f, -24), new(17, -10), new(26, -10), new(35, -10), new(44, -4) }
            },
            new Phase
            {
                name = "교차로의 장갑차", goal = "장갑차 두 대를 멈춘다", task = Task.Steel, hold = -8, gain = 26, foe = 66, start = new(44, -6), target = Crossing, steel = new[] { 0, 1 },
                guards = Pick(34, 80, 10), again = new[] { "문태식: 기관포는 벽도 뚫어. 한자리에서 두 번 쏘지 말고, 쏘고 옮겨." }, won = new[] { "한지호: 잠깐. 북쪽에서 차가 내려와. …흰 천을 달았어. 주민들이야!", "박도윤 하사: 교차로를 잡고 있어야 저 차들이 빠져나간다. 전원 교차로로!" }, path = new Vector2[] { new(35, -10), new(26, -10), new(17.5f, -9), new(16.6f, 6), new(16.4f, 16), new(13.4f, 24) }
            },
            new Phase
            {
                name = "교차로 지키기", goal = "피란 차가 지나갈 때까지 교차로를 지킨다", holding = "교차로를 지킨다", task = Task.Defend, hold = 34, gain = 6, foe = 86, join = 0f, start = new(12, 14), target = new(6, 32), radius = 17f, mark = 5f, waves = new[] { 20, 28, 34 }, rolls = new[] { -1, 2, -1 }, darts = new[] { 0, 0, 2 }, ready = 16f,
                entered = new[] { "이하람: 저 차에 아이들이 탔어요. 창에 다 붙어 있어요." }, held = new[] { "한지호: 차들이 서 있어. 총소리 때문에 못 오는 거야!", "" }, again = new[] { "박도윤 하사: 교차로에서 물러서지 마. 저 차들이 아직 안 지나갔다." }, won = new[] { "박도윤 하사: 됐다. 교차로는 우리 거다!", "한지호: 왼쪽 앞, 4층 건물. 옥상에 안테나 보이지? 저기를 잡으면 거리가 다 보여." }, path = new Vector2[] { new(16.4f, 16), new(13.4f, 24), new(11f, 31) }
            },
            new Phase
            {
                name = "중계기 옥상", goal = "쇠 계단으로 옥상에 오른다", holding = "옥상을 지킨다", task = Task.Take, hold = 50, gain = 30, foe = 138, join = 20f, start = new(-12, 46), target = new(-25f, 92), floor = Roof, mark = 4f, radius = 16f, late = 2, seconds = 26f, roams = j => j % 3 == 0,
                guards = new[] { R(-21.4f, 87), R(-21.4f, 95), R(-23.4f, 85), R(-24, 100), R(-22.4f, 103), R(-30.4f, 88), R(-31, 96), R(-24, 91.5f), R(-22, 99), R(-29, 99) }.Concat(Pick(80, 170, 10)).ToArray(),
                entered = new[] { "박도윤 하사: 현우, 옥상 먼저 치워! 밑은 우리가 막는다!" }, again = new[] { "박도윤 하사: 건물 남쪽 벽에 쇠 계단이 있다. 그걸로 올라가." }, won = new[] { "박도윤 하사: 놈들이 물러난다. …사격 중지.", "오세진: 형, 거기 발전기 있죠? 노란 거. 줄 한번 당겨 봐요." }, path = Climb()
            },
        };
        /// 비상계단은 층마다 두 번 꺾인다: 바깥 줄로 올라갔다가 안쪽 줄로 돌아온다
        static Vector2[] Climb() { var p = new List<Vector2> { new(-14, 60), new(-17.4f, 72), new(-18.2f, 75.6f) }; for (int e = 0; e < 4; e++) p.AddRange(new Vector2[] { new(-25.9f, 75.6f), new(-25.9f, 77.2f), new(-19.7f, 77.2f), new(-19.7f, e < 3 ? 75.6f : 79.6f) }); p.Add(new(-22.4f, 83)); p.Add(new(-24, 90)); return p.ToArray(); }

        /// 거리의 줄: 대로에 둘, 옆길에 하나씩. 다음 줄은 그 사이와 안마당
        static readonly float[] lanes = { -66, -10, 5, 66 }, between = { -39, -4, 11, 40 };
        public override float Home(int k, int columns, int row) => (row % 2 == 0 ? lanes : between)[Mathf.Clamp(k * lanes.Length / columns, 0, lanes.Length - 1)];
        /// 옥상은 한 높이다. 땅의 기복을 빼서 발이 바닥에 닿게 한다
        protected override float Lift(Vector3 w) => w.y == Roof ? Field.I.Height(new Vector3(Hall.x, 0, Hall.y)) + Roof - Field.I.Height(w) : w.y == Deck ? Field.I.Height(new Vector3(Bridge.x, 0, Bridge.y)) + Deck - Field.I.Height(w) : w.y;

        protected override void Awake() { base.Awake(); SoundBank.Hard = true; if (tanks != null && tanks.Length > 1) tanks[1].pace = 5.4f; }
        protected override IEnumerator OpeningScene => story != null ? story.Opening() : null; protected override void Opened() => story.Opened(); protected override IEnumerator ClosingScene => story != null ? story.Closing() : null; protected override void Closed() => story.Closed();
        protected override IEnumerator Opens(bool first)
        {
            float wait = first ? 13f : 6f; ChargeAt = Time.time + wait; battle.Truce(wait - 1f); Tell("박도윤 하사: 3분대, 버려진 차 뒤에 붙어. 전차가 앞장선다.", 1.0f); if (first) { Tell("한지호: 육교 위에 하나, 창가에도 있어. 벽에 구멍 난 집을 봐.", .8f); Hud.Hint("차와 버스, 건물 모퉁이가 몸을 가려 준다", 9f); }
            while (Time.time < ChargeAt) yield return null; Charge(24f); Hush(); Tell("박도윤 하사: 육교까지, 앞으로! 길 한가운데 서지 마!", .2f);
        }
        protected override void Enters(int step, bool fresh)
        {
            if (fresh) { Rescue.Absent(this); rig.phone.Restore(.04f, new PhoneMessage[0]); rig.phone.Signal = "신호 없음"; } if (step == 2) StartCoroutine(Advice());
            if (step == 3) Mount.Ready(this); if (step == 4 && !fresh) Hud.Hint("옥상으로 가는 쇠 계단은 건물의 남쪽 벽에 있다", 12f);
        }
        // ---------------------------------------------------------------- 피란 차가 지나가는 동안 두 편이 총을 멈춘다
        protected override bool Pause => calm;
        protected override void WaveEnds(int w) { if (w == 1 && van != null) StartCoroutine(Pass()); else base.WaveEnds(w); }
        IEnumerator Pass()
        {
            calm = true; yield return new WaitForSeconds(1.2f); Hush(); Shout("한지호: 온다. 차가 움직여!"); convoy = Convoy.Send(this, van, new Vector2(3f, 168f), new Vector2(3f, -128f), 3); if (convoy == null) { calm = false; yield break; }
            float until = Time.time + 70f; Tell("박도윤 하사: 사격 중지! 차 지나간다, 쏘지 마!", 1f); yield return new WaitForSeconds(2.5f); battle.hush = true; while (convoy.Head > 104f && Time.time < until) { yield return null; } if (Step != 3) yield break; Tell("이하람: …저쪽도 안 쏘네요.", .2f); while (convoy.Head > 44f && Time.time < until) yield return null; Tell("세진: 형. 포장 사이로 애가 내다봐요. 손을 흔들어요.", .2f); Tell("박도윤 하사: …그냥 보내. 고개만 숙이고 있어.", .8f);
            while (!convoy.Gone && convoy.Tail > -18f && Time.time < until) yield return null; Tell("박도윤 하사: 다 지나갔다. …이제 다시 시작이다. 마지막까지 버틴다!", .4f); yield return new WaitForSeconds(4f); battle.hush = false; calm = false;
        }
        IEnumerator Advice() { yield return new WaitForSeconds(9f); if (Step == 2) Hud.Hint("[4] 또는 [Q]  바주카포      장갑차는 어디를 맞혀도 한 발이면 멈춘다", 12f); }
        /// 지나온 창가의 적은 방 안으로 물러난다
        protected override void Leaves(int step)
        {
            battle.hush = false; calm = false; foreach (int s in Phases[step].squads) for (int j = 0; j < War.PerSquad; j++) { int i = s * War.PerSquad + j; var men = battle.Men; var m = men[i]; if (m.alive == 0 || m.lift <= 0f) continue; if (step == 0 && m.lift < Deck + 1f && Mathf.Abs(m.pos.x) < 18f) battle.Fall(i, Vector3.back, -1, 1e9f); else { m.alive = 0; m.until = 1e9f; men[i] = m; } }
        }
        protected override void Over() => StartCoroutine(Flood());

        /// <summary>사흘 치 메시지. 살아 있다는 것과 떠났다는 것이 한꺼번에 온다.</summary>
        public static IEnumerable<(string who, string when, string what, bool alert, float wait)> Letters()
        {
            yield return ("지은", "첫날 18:52", "오빠 뉴스 봤어? 거기 어디야", false, 1.5f); yield return ("엄마", "첫날 19:10", "현우야 전화가 안 된다", false, .8f); yield return ("엄마", "첫날 19:11", "현우야", false, .5f); yield return ("지은", "첫날 23:40", "읽었으면 점 하나라도 찍어", false, .9f);
            yield return ("안전 안내", "둘째 날 07:10", "강 남쪽 주민은 버스로 대피하십시오", true, 1.3f); yield return ("지은", "둘째 날 15:32", "나 버스 탔어. 엄마가 안 탄대. 오빠가 말 좀 해 봐", false, 1.8f);
            if (Flow.Chosen("geonu", 1) == 1) yield return ("최건우", "셋째 날 09:05", "형 저 건우예요 병원이에요 어머니랑 통화했어요 형 덕분에", false, 1.8f);
            yield return ("엄마", "둘째 날 21:05", "지은이는 보냈다. 엄마는 집에 있을게. 다 가 버리면 네가 어디로 오니", false, 3.2f); yield return ("안전 안내", "셋째 날 17:30", "한강 다리는 내일 04시에 모두 끊습니다", true, 2.4f); yield return ("엄마", "셋째 날 18:02", "저녁 해 놨다. 식어도 되니까 천천히 와", false, 2f);
        }
        IEnumerator Flood()
        {
            yield return new WaitForSeconds(5.5f); SoundBank.Play2D(SoundId.PhoneTap, .8f); if (city != null) city.Light(Field.I.On(Relay.x, Relay.y, Roof)); rig.phone.Charge(.2f); rig.phone.Signal = "신호 좋음"; yield return new WaitForSeconds(2.4f); if (Cinema.Mute) yield break;
            foreach (var l in Letters()) { if (Cinema.Playing) break; Inbox.Add(l.who, l.when, l.what, l.alert); yield return new WaitForSeconds(l.wait); } Inbox.Clear(3f);
        }

        public override (string, string) Words => ("거리가 조용해졌다", $"\n미션 4   신도시   끝\n\n함께 나아간 거리  {Walked:0} m\n집까지  12 km\n{Tally}");
    }
}
