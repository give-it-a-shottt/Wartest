using System.Collections;
using UnityEngine;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 미션 2 "들판". 교통호까지 간다 → 기관총 진지를 잠재운다 → 지휘소를 차지한다 → 되찾으러 온 적을 막아 낸다 → 적이 물러나고 조용해진다.
    /// </summary>
    public class Mission2 : Operation
    {
        public static new Mission2 I => Operation.I as Mission2; public Story2 story; Rescue rescue; public override Rescue Rescue => rescue;
        public static readonly Vector3 Gun = new(34, 0, 54);

        /// <summary>전차가 나타나서 지나가는 길: 적 여섯 대, 아군 두 대. 전장을 만들 때 이 길 위에는 물건을 두지 않는다.</summary>
        public static readonly Vector2[][] Roads =
        {
            new Vector2[] { new(-58, 150), new(-54, 100), new(-49, 40), new(-46, 15) }, new Vector2[] { new(62, 176), new(60, 120), new(56, 60), new(55, 24) }, new Vector2[] { new(-66, 178), new(-58, 128), new(-46, 84), new(-38, 56) },
            new Vector2[] { new(66, 246), new(58, 190), new(47, 165) }, new Vector2[] { new(-62, 246), new(-36, 194), new(-6, 172) }, new Vector2[] { new(12, 250), new(18, 205), new(15, 180) },
            new Vector2[] { new(-74, -152), new(-72, -100), new(-70, -60), new(-72, -24), new(-68, 16), new(-62, 48), new(-52, 88), new(-42, 118) }, new Vector2[] { new(47, -152), new(48, -100), new(50, -64), new(49, -20), new(49, 20), new(52, 70), new(51, 108) },
        };
        static readonly int[][] halts = { new[] { 2, 4, 7, 7 }, new[] { 2, 4, 6, 6 } };
        protected override Vector2[][] Ways => Roads; protected override int Friends => 2; protected override int Halt(int friend, int phase) => halts[friend][phase]; protected override float Rest => 150f; protected override string LogName => "mission2";

        static Vector3 P(float x, float z) => new(x, 0, z);
        protected override Phase[] Plan() => new[]
        {
            new Phase
            {
                name = "첫 교통호", goal = "논둑을 따라 첫 교통호까지 간다", holding = "교통호를 지킨다", task = Task.Hold, hold = -84, gain = 40, foe = 7, start = new(-8, -146), target = new(-14, -13), steel = new[] { 0, 1 }, roams = _ => false,
                guards = new[] { P(-41, -9.6f), P(-31, -11), P(-22, -12.6f), P(-14, -13.6f), P(-6, -12.2f), P(3, -10.4f), P(12, -9.4f), P(-19, 4), P(-7, 18), P(-12, 32) },
                entered = new[] { "박도윤 하사: 교통호다! 남은 놈들부터 쫓아내!" }, won = new[] { "박도윤 하사: 교통호를 잡았다! 전원 앞으로!", "박도윤 하사: 다음은 도로 옆 기관총이다. 저게 살아 있으면 한 발짝도 못 나간다." }, path = new Vector2[] { new(-12, -110), new(-16, -78), new(-12, -45), new(-14, -13) }
            },
            new Phase
            {
                name = "기관총 진지", goal = "도로 옆 기관총 진지를 잠재운다", task = Task.Nest, hold = -20, gain = 34, foe = 64, start = new(-16, -13), target = new(Gun.x, Gun.z), steel = new[] { 2 },
                guards = new[] { P(34, 54.6f), P(36.3f, 56.6f), P(31.6f, 56.8f), P(34.2f, 58.4f), P(27, 55.5f), P(41.5f, 55), P(24, 58), P(45, 58), P(30, 62), P(39, 62) },
                again = new[] { "박도윤 하사: 다시 간다. 총구가 이쪽을 볼 때는 숨고, 돌아가면 뛰어." }, won = new[] { "박도윤 하사: 기관총이 멎었다! 지금이다, 앞으로!", "이하람: 보급 상자가 올라왔어요. 탄부터 채우세요." }, path = new Vector2[] { new(-14, -13), new(-19, 4), new(-7, 18), new(-12, 33) }
            },
            new Phase
            {
                name = "마을 어귀 지휘소", goal = "마을 어귀의 지휘소를 차지한다", holding = "지휘소를 지킨다", task = Task.Take, hold = 48, gain = 44, foe = 164, join = 36f, start = new(30, 60), target = new(Field.Yard.x, Field.Yard.y), mark = 6.5f, steel = new[] { 3, 4 }, seconds = 12f,
                guards = new[] { P(12, 129), P(18, 127.5f), P(27, 127.5f), P(33, 130), P(9, 137), P(36, 138), P(17, 137), P(28, 140), P(20, 146), P(25, 133) },
                entered = new[] { "박도윤 하사: 지휘소에 들어갔다! 남은 놈부터 치워!" }, again = new[] { "박도윤 하사: 지휘소만 잡으면 된다. 숨 고르고, 다시." }, won = new[] { "박도윤 하사: 지휘소를 잡았다! 모래주머니 뒤로 붙어, 놈들이 되찾으러 온다!", "문태식: 상자부터 열어. 탄 채우고, 비어 있는 기관총 하나 잡고." }, path = new Vector2[] { new(20, 76), new(24, 96), new(20, 122), new(21, 134) }
            },
            new Phase
            {
                name = "지휘소 지키기", goal = "되찾으러 오는 적을 막는다", holding = "지휘소를 지킨다", task = Task.Defend, hold = 136, gain = 6, foe = 184, join = 0f, start = new(22, 131), target = new(Field.Yard.x, Field.Yard.y), mark = 6.5f, radius = 17f, waves = new[] { 26, 36, 48 }, rolls = new[] { -1, 5, 3 }, darts = new[] { 0, 0, 3 }, ready = 22f,
                held = new[] { "문태식: 첫 놈들은 물러갔다. 전차 소리가 난다, 바주카포 챙겨!", "한지호: 하늘 조심해. 드론이 떼로 뜬다." }, again = new[] { "박도윤 하사: 지휘소는 아직 우리 거다. 다시 막는다." }, won = new[] { "박도윤 하사: 적이 물러난다. 사격 중지… 사격 중지!", "이하람: 다친 사람 없어요? 손 들어 봐요.", "세진: …조용하네." }, path = new Vector2[] { new(21, 134), new(20, 146) }
            },
        };
        protected override bool Entered(Vector3 me, Phase p) => p.task == Task.Hold ? me.x > -62f && me.x < 36f && me.z < 0f && Field.Trench(float2(me.x, me.z)) < 2f : base.Entered(me, p);

        protected override void Sleep() => TitleScreen.Begin(this);
        protected override IEnumerator OpeningScene => story != null ? story.Opening() : null; protected override void Opened() => story.Opened(); protected override IEnumerator ClosingScene => story != null ? story.Closing() : null; protected override void Closed() => story.Closed();
        protected override IEnumerator Opens(bool first)
        {
            // 우리 포병이 먼저 두드린다. 그치면 호루라기와 함께 뛰어나간다
            float wait = first ? 17f : 6f; ChargeAt = Time.time + wait; if (guns != null) guns.opening = ChargeAt - 1.5f; Tell("박도윤 하사: 우리 포가 먼저 친다! 그칠 때까지 머리 숙이고 있어!", 1.2f); if (first) { Tell("문태식: 들판이라 전차가 꼭 나온다. 바주카포 챙겼지?", 1f); Hud.Hint("[1] 소총   [2] 저격   [3] 기관총   [4] 바주카포      총은 어디서나 바꾼다. 탄은 초록 표시가 있는 보급 상자에서 채운다", 11f); }
            while (Time.time < ChargeAt) yield return null; Charge(26f); Hush(); Tell("박도윤 하사: 지금이다! 저 앞 교통호까지, 전원 앞으로!", .2f); Tell("박도윤 하사: 볏짚에 붙어서 뛰다가, 포탄 소리가 나면 엎드려!", 3f); Hud.Hint("[Z] 엎드리기   [C] 앉기   [Space] 넘기      [T] 겨눈 곳에 포격 부르기", 14f);
        }
        protected override void Enters(int step, bool fresh) { if (step == 1) rescue = Rescue.Begin(this); else if (step >= 2 && fresh) Rescue.Absent(this); if (step == 3) Mount.Ready(this); }
        protected override void Leaves(int step) { if (step != 1 || rescue == null) return; string word = rescue.End(); if (word != null) Tell(word, .6f); }
        public override (string, string) Words => ("마을을 되찾았다", $"\n미션 2   들판   끝\n\n함께 나아간 거리  {Walked:0} m\n집까지  36 km\n{Tally}");
    }
}
