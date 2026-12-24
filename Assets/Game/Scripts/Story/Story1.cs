using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome
{
    /// <summary>미션 1의 이야기 장면: 전쟁이 나기 한 시간 전의 생활관, 그리고 뒷산에서 혼자 걸어 나가는 끝.</summary>
    public class Story1 : MonoBehaviour
    {
        public Mission1 mission; public Performer hero, sejin, first, second; [Tooltip("손에 든 휴대폰")] public GameObject phone; [Tooltip("전쟁이 나기 전의 하늘")] public Material calm;
        static Cinema C => Cinema.I; static readonly Vector3 Bed = new Vector3(24.05f, .0f, 34.35f);
        /// <summary>전장이 아닌 곳에서는 발밑의 물건이 땅이다.</summary>
        static float Floor(Vector3 p) => Physics.Raycast(new Vector3(p.x, p.y + 2.2f, p.z), Vector3.down, out var h, 12f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? h.point.y : p.y;

        void Awake() { Performer.Ground = Floor; }
        void OnDestroy() { Performer.Ground = p => p.y; }
        void Clear() { foreach (var p in new[] { hero, sejin, first, second }) if (p != null) p.Hide(); }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public IEnumerator Opening()
        {
            var c = C; c.Black(); if (calm != null) RenderSettings.skybox = calm; if (mission.sejin != null) mission.sejin.gameObject.SetActive(false); yield return .4f;
            // 해 지는 훈련장
            c.Cut(V(-9f, 7.5f, -7f), V(14f, 1.5f, 34f), 44f); c.Glide(V(-5f, 5.2f, -2f), V(15f, 1.8f, 34f), 10f); c.Stamp("18:32", "동원훈련장", "집까지 41 km", 3.6f); yield return c.Fade(0f, 2.4f); yield return 2.2f;
            yield return c.Say("예비군 4년 차. 2박 3일 동원훈련.", null, .3f); yield return c.Say("모레 다섯 시면 집에 가는 버스를 탄다.", null, .4f);
            // 사격장으로 내려가는 사람들
            first.Put(V(18.6f, 0, 23.6f), 250f); second.Put(V(19.8f, 0, 24.4f), 250f); first.Walk(V(9f, 0, 19.8f), 1.25f); second.Walk(V(10f, 0, 20.4f), 1.25f); second.Look(first); c.Cut(V(11.4f, 1.35f, 17.6f), V(17.6f, 1.35f, 23f), 34f); c.Glide(V(10.6f, 1.45f, 17.9f), V(14.4f, 1.4f, 21.6f), 7f);
            yield return c.Say("예비군: 저녁 또 카레래.", first); first.Look(second); yield return c.Say("예비군: 이틀만 참아. 이틀.", second, .3f); first.Hide(); second.Hide();

            // 생활관. 침대에 앉아 동생의 문자를 본다
            hero.Put(Bed, 270f); var h = hero.figure; h.gun.gameObject.SetActive(false); h.seat = 1f; h.seatHeight = .47f; h.bow = 13f; Rest(hero); h.left = new FigureAnimator.Hand { at = V(-.05f, .92f, .33f), elbow = V(-.8f, -.9f, -.2f), roll = -50f, weight = 1f }; h.Settle(); phone.SetActive(true); c.Fill(1f); hero.Look(hero.transform.TransformPoint(V(0f, .99f, .43f)));
            Vector3 b = hero.transform.position; c.Cut(b + V(.62f, 1.62f, .62f), b + V(-.44f, .96f, .0f), 34f); c.Glide(b + V(.52f, 1.56f, .52f), b + V(-.44f, .97f, .0f), 7f); yield return .8f; yield return c.Say("지은(문자): 오빠 언제 와? 치킨 사 오기로 한 거 안 잊었지?", null, .2f);
            Close(hero, 30f, 1.7f, 1.08f, 1.02f, 32f); yield return c.Say("현우(문자): 모레 저녁. 한 마리면 되지?", null, .1f); yield return c.Say("지은(문자): 두 마리.", null, .5f);

            // 세진이 들어온다
            sejin.Put(V(20.4f, 0, 29.5f), 30f); sejin.Walk(V(22.35f, 0, 33.7f), 1.5f); sejin.Look(hero); c.Cut(b + V(.35f, 1.5f, 1.9f), b + V(-2.6f, 1.25f, -2.4f), 40f); c.Glide(b + V(.15f, 1.48f, 1.7f), b + V(-1.9f, 1.25f, -1.3f), 5f); yield return c.Say("세진: 뭘 보고 웃어요? 여자 친구?", sejin);
            hero.Look(sejin); h.bow = 2f; phone.SetActive(false); Rest(hero); sejin.Face(b); yield return .2f; Two(hero, sejin, 32f); yield return c.Say("현우: 동생. 치킨 사 오래. 두 마리나.", hero); yield return c.Say("세진: 좋겠다. 나는 기다리는 사람도 없는데.", sejin, .3f);
            Close(hero, -26f, 1.6f, 1.16f, 1.2f, 32f); yield return c.Say("현우: 그럼 너도 와. 한 마리는 네 거다.", hero, .3f); Two(hero, sejin, 25f); yield return c.Say("세진: 진짜죠? 나 진짜 가요.", sejin, .5f);
            sejin.LookAhead(); sejin.Walk(V(20.4f, 0, 28.6f), 1.5f); c.Cut(b + V(.4f, 1.6f, 1.5f), b + V(-3f, 1.1f, -4.6f), 44f); c.Glide(b + V(.2f, 1.6f, 1.2f), b + V(-3.2f, 1.1f, -5f), 4f); yield return 1.3f; yield return c.Fade(1f, .9f);
        }
        public void Opened() { Clear(); if (phone != null) phone.SetActive(false); if (mission.sejin != null) mission.sejin.gameObject.SetActive(true); C.Black(); }

        public IEnumerator Closing()
        {
            var c = C; c.Fill(.35f); yield return c.Fade(1f, 1f); Vector3 at = V(-.6f, 0, 103.2f); hero.Put(at, 176f); var h = hero.figure; h.gun.gameObject.SetActive(true); h.seat = h.bow = h.crouch = 0f; h.left.weight = h.right.weight = 0f; h.Settle(); hero.LookAhead(); at = hero.transform.position;
            // 불타는 부대를 내려다본다
            c.Cut(at + V(1.5f, 1.75f, 3.4f), at + V(-1.2f, 1.1f, -12f), 40f); c.Glide(at + V(.9f, 1.85f, 2.7f), at + V(-1.6f, .9f, -14f), 9f); yield return c.Fade(0f, 1.8f); yield return .6f; yield return c.Say("세진은 없었다. 발자국만 산 너머로 이어져 있었다.", null, .5f);
            Close(hero, 24f, 1.9f, 1.58f, 1.55f, 28f); yield return .5f; yield return c.Say("치킨을 사 가기로 했다. 두 마리.", null, .7f);
            // 돌아서서 걷는다
            hero.Turn(8f, 120f); c.Cut(at + V(-2.6f, .75f, -4.2f), at + V(.3f, 1.6f, 6f), 42f); c.Glide(at + V(-2.2f, 1.1f, -3.6f), at + V(.4f, 2.2f, 9f), 10f); yield return .9f; hero.Walk(at + V(1.4f, 0, 26f), 1.15f); yield return c.Say("걸어서 하루 반. 평소라면 그렇다.", null, .8f); yield return c.Fade(1f, 1.8f); yield return .5f; c.Stamp("", "귀가", "THE WAY HOME", 4f); yield return 5.2f;
        }
        /// <summary>산길을 혼자 걸어가는 뒷모습을 결과 화면 뒤에 남긴다.</summary>
        public void Closed()
        {
            Clear(); if (Cinema.Mute) return; var c = C; Vector3 at = V(-.6f, 0, 103.2f); at.y = Floor(at); hero.Put(at + V(.3f, 0, 5f), 4f); var h = hero.figure; h.gun.gameObject.SetActive(true); h.seat = h.bow = h.crouch = 0f; h.left.weight = h.right.weight = 0f; h.Settle(); hero.LookAhead(); hero.Walk(at + V(1.4f, 0, 30f), .9f);
            c.Cut(at + V(-2.6f, .75f, -4.2f), at + V(.3f, 1.6f, 6f), 42f); c.Glide(at + V(-2.2f, 1.1f, -3.6f), at + V(.4f, 2.2f, 9f), 20f); c.Stay();
        }
    }
}
