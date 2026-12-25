using System.Collections;
using System.Linq;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 미션 3 "고갯마루". 밤의 소나무 숲을 지나 비탈 아래 정자까지 간다 → 바위 지대의 저격수 셋을 찾는다 → 벙커의 기관총을 잠재운다 → 능선을 아침까지 지킨다.
    /// 조명탄이 떠 있을 때는 서로가 보이고, 꺼지면 몸을 감추고 움직일 수 있다. 끝나면 벙커에 어린 병사가 남아 있다.
    /// </summary>
    public class Mission3 : Operation
    {
        public static readonly Vector2 Begin3 = new(4, -160), Post = new(Ridge.Pavilion.x, Ridge.Pavilion.y), Rocks = new(2, 24), Gun3 = new(Ridge.Bunker.x, Ridge.Bunker.y - 2.15f), Top = new(4, 93);
        [Tooltip("능선 너머의 먼 도시와 밤에 입힐 검은 재질")] public Renderer town; public Material shadow; Material[] lit; bool shaded; public Story3 story; public Daylight sky; [Tooltip("벙커에 숨은 어린 병사")] public Performer boy; Captive captive; StarShell stars; float bright = Moon, want = Moon, nextShade; const float Moon = 1.45f, Glow = .05f; bool swapped;

        protected override Vector2[][] Ways => new Vector2[0][]; protected override float Rest => 100f; protected override float QuietTime => Cinema.Mute ? 6f : 12f; protected override string LogName => "mission3"; protected override bool Busy => captive != null && captive.Open;

        static Vector3 G(float x, float z) => new(x, 0, z);
        protected override Phase[] Plan() => new[]
        {
            new Phase
            {
                name = "비탈 아래 정자", goal = "숲을 지나 정자까지 간다", holding = "정자를 지킨다", task = Task.Hold, hold = -124, gain = 34, foe = -34, join = 26f, start = Begin3, target = Post, radius = 13f, mark = 5.2f,
                guards = new[] { G(-9, -52), G(-4, -51), G(-14, -51), G(0, -47), G(-18, -46), G(-7, -43), G(-12, -42), G(3, -52), G(-22, -51), G(-9, -47), G(8, -48), G(12, -52), G(-28, -48), G(-32, -52), G(16, -46), G(-2, -40), G(-16, -39), G(5, -42), G(-24, -42), G(20, -51) },
                entered = new[] { "박도윤 하사: 정자에 닿았다! 기둥 뒤로 붙어, 남은 놈부터!" }, again = new[] { "박도윤 하사: 다시 간다. 조명탄이 꺼지면 움직여." }, won = new[] { "박도윤 하사: 정자는 우리 거다. 숨 돌려.", "한지호: …조용히 해 봐요. 저 바위 위, 뭐가 있어요." }, path = new Vector2[] { new(4, -140), new(6, -120), new(8, -100), new(2, -80), new(-3, -64), new(-9, -52) }
            },
            new Phase
            {
                name = "바위 지대의 저격수", goal = "바위 지대의 저격수 셋을 찾아 잡는다", task = Task.Hunt, hold = -52, gain = 26, foe = 24, start = new(-9, -56), target = Rocks, mark = 9f, roams = j => j % 2 == 0,
                guards = new[] { G(-36, 22), G(4, 26), G(40, 22), G(-20, 30), G(-10, 24), G(16, 28), G(26, 24), G(-46, 28), G(52, 30), G(2, 34) },
                again = new[] { "이하람: 반짝이면 숨어요. 저 사람들, 두 번은 안 놓쳐요." }, won = new[] { "이하람: 셋 다예요! 이제 안 반짝여요!", "박도윤 하사: 바위를 타고 올라간다! 위에 벙커가 있다!" }, path = new Vector2[] { new(-11, -40), new(-8, -30), new(0, -16), new(4, -6) }
            },
            new Phase
            {
                name = "능선의 벙커", goal = "벙커의 기관총을 잠재운다", task = Task.Nest, hold = 6, gain = 42, foe = 86, start = new(1, 0), target = Gun3, mark = 4.6f,
                guards = new[] { G(6, 81), G(7.7f, 81.4f), G(4.3f, 81.4f), G(8.6f, 83.4f), G(3.4f, 83.4f), G(-3, 79), G(15, 79), G(-14, 78), G(26, 78), G(-20, 80), G(-27, 78), G(33, 80), G(39, 78), G(-34, 80), G(-42, 79), G(46, 80) },
                again = new[] { "박도윤 하사: 바위에서 바위로. 총구가 돌아가면 그때 뛰어." }, won = new[] { "박도윤 하사: 벙커가 조용하다! 전원 위로!", "문태식: 놈들이 저쪽 비탈에서 다시 모여요. 되찾으러 올 겁니다!" }, path = new Vector2[] { new(-2, 12), new(4, 26), new(-6, 40), new(7, 48.5f) }
            },
            new Phase
            {
                name = "능선 지키기", goal = "능선의 교통호로 들어간다", holding = "날이 밝을 때까지 능선을 지킨다", task = Task.Defend, hold = 84, gain = 8, foe = 132, join = 4f, start = new(-1, 66), target = Top, radius = 19f, mark = 4f, waves = new[] { 20, 28, 38 }, darts = new[] { 0, 2, 3 }, ready = 14f, roams = j => j % 2 == 0,
                guards = new[] { G(-6, 96.6f), G(2, 95.6f), G(10, 94.8f), G(18, 94.9f), G(-14, 96.6f), G(6, 98), G(-2, 99), G(14, 97), G(24, 96), G(-20, 95) },
                entered = new[] { "박도윤 하사: 교통호로! 총구는 저쪽 비탈이다!", "문태식: 모인다, 모여. 저 밑에 까맣게 모였어요!" }, held = new[] { "이하람: 하늘 끝이 조금 파래졌어요. 조금만 더요.", "문태식: 또 온다. 드론 소리도 나요!" }, again = new[] { "박도윤 하사: 벙커 옆을 돌아서 교통호로 들어가. 거기서 버틴다." }, won = new[] { "박도윤 하사: …물러난다. 사격 중지. 사격 중지!", "오세진: 형. 하늘 봐요. 날 새요." }, path = new Vector2[] { new(-3, 74), new(-3, 86), new(2, 93), new(5, 95) }
            },
        };

        protected override void Awake()
        {
            base.Awake(); stars = new GameObject("조명탄").AddComponent<StarShell>(); stars.sky = sky; stars.rig = rig;
        }
        /// 조명탄은 먼 도시까지 비추지 않는다. 밤에는 검은 모양만 남긴다
        void LateUpdate() => Shade();
        internal void Shade() { if (town == null || sky == null || shaded == sky.Night) return; shaded = sky.Night; lit ??= town.sharedMaterials; town.sharedMaterials = shaded ? System.Array.ConvertAll(lit, _ => shadow) : lit; }
        /// 이야기의 때에 맞춰 밤을 만든다
        internal void Night(float how) { bright = want = how; sky.Dark(how, Glow); }
        internal StarShell Stars => stars; /// <summary>이야기 장면이 병사들을 비켜 세우는 자리</summary>
        internal Unity.Mathematics.float3[] stage; static readonly Unity.Mathematics.float3[] none = new Unity.Mathematics.float3[0], bunker = { new(Ridge.Bunker.x, Ridge.Bunker.y, 4.1f) };
        internal static bool Bot => PlayerRig.Instance != null && PlayerRig.Instance.inputs.simulated && !Manual; /// <summary>촬영이 직접 고를 때</summary>
        public static bool Manual;

        protected override IEnumerator OpeningScene => story != null ? story.Opening() : null; protected override void Opened() => story.Opened(); protected override IEnumerator ClosingScene => story != null ? story.Closing() : null; protected override void Closed() => story.Closed();
        protected override IEnumerator Opens(bool first)
        {
            float wait = first ? 11f : 5f; ChargeAt = Time.time + wait; if (guns != null) guns.calm = ChargeAt; battle.Truce(wait - 1f); Tell("박도윤 하사: 소리 죽여. 나무 사이로 붙어서 간다.", 1f); Hud.Hint("조명탄이 꺼지면 적도 잘 못 본다. 어두울 때 움직이고, 밝을 때 숨어서 쏜다", 12f);
            while (Time.time < ChargeAt) yield return null; Charge(24f); Hush(); Tell("박도윤 하사: 들켰다! 정자까지 뛰어!", .2f);
        }
        protected override void Enters(int step, bool fresh)
        {
            if (fresh) { Night(Moon); Rescue.Absent(this); rig.phone.Restore(.03f, new PhoneMessage[0]); rig.phone.Signal = "신호 없음"; if (step >= 2) Gone(3); }
            if (step == 1) StartCoroutine(Wounded(fresh)); if (step == 2) { if (story != null) story.Treated(); if (!fresh) { Mates.Back(2); } } if (step == 3) { stars.gap = 7f; stars.last = 30f; Mount.Ready(this); }
        }
        void Gone(int mate) { int i = Mates.First + mate; var men = battle.Men; var m = men[i]; m.size = 0f; m.alive = 0; m.until = 1e9f; men[i] = m; }

        /// 지호가 팔을 맞고 저격총을 넘긴다
        IEnumerator Wounded(bool fresh)
        {
            yield return new WaitForSeconds(fresh ? 4f : 9f); if (Step != 1 || rig.health.IsDead) yield break; var m = battle.Men[Mates.First + 3]; Vector3 at = Field.I.On(m.pos.x, m.pos.y); Marksmen.Hit(at + Vector3.up * 1.2f); Gone(3); Gone(2); story?.Hurt(at);
            SoundBank.PlayAt(SoundId.Hurt, at, .9f); Hush(); Shout("한지호: 윽…! 팔, 팔 맞았어!"); Tell("이하람: 지호 씨, 움직이지 마요. 제가 묶을게요.", .2f); Tell("한지호: 현우. 내 총 가져가. 난 이제 못 당겨.", .3f); yield return new WaitForSeconds(6.5f); if (Step != 1 || rig.health.IsDead) yield break;
            if (Roles.I.Current != Roles.Sniper) Roles.I.Pick(Roles.Sniper); var r = Roles.I.roles[Roles.Sniper]; rig.weapon.Give(r.magazine, r.reserve); SoundBank.Play2D(SoundId.Pickup, .8f); FindAnyObjectByType<BattleHud>()?.Tell("지호의 저격총을 받았다", 4f); Hud.Hint("조준경의 빛이 반짝이면 곧 총알이 온다. 바위 뒤로 숨거나 뛴다      [Shift] 숨 참기", 13f); Tell("한지호: 반짝이는 데를 봐. 쏘고 나면 자리를 옮길 거야.", .4f);
        }

        protected override void Update()
        {
            base.Update(); battle.shut = stage ?? (Step >= 3 ? bunker : none); if (Dormant || Cinema.Playing || sky == null || !sky.Night) return; if (Step == 3) want = Mathf.Lerp(Moon, 2.1f, Progress); if (Mathf.Abs(bright - want) < .01f || Time.time < nextShade) return; nextShade = Time.time + .15f; bright = Mathf.MoveTowards(bright, want, .02f); if (stars.Power <= 0f) sky.Dark(bright, Glow);
        }
        protected override void Over() { want = 2.6f; stars.gap = 999f; if (boy != null) captive = Captive.Begin(this); }

        /// 능선의 줄: 가운데에 조금 더 모인다
        public override float Home(int k, int columns, int row) { float t = (k + (row % 2) * .5f + .25f) / columns * 2f - 1f; return 118f * (t * .72f + t * t * t * .28f); }
        public override (string on, Vector3 at, string goal) Sign => captive != null && captive.Unmet ? ("벙커 안", captive.Mark, "벙커 안을 확인한다") : default;
        public override (string, string) Words => ("해가 떴다", $"\n미션 3   고갯마루   끝\n\n함께 나아간 거리  {Walked:0} m\n집까지  21 km\n{Tally}");
    }
}
