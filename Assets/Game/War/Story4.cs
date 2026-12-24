using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome.War
{
    /// <summary>미션 4의 이야기 장면: 불 꺼진 신도시로 들어가는 분대, 전기가 돌아온 옥상의 저녁.</summary>
    public class Story4 : MonoBehaviour
    {
        public Mission4 mission; public Daylight sky; public Performer hero, sejin, doyun, haram, geonu, jiho, taesik; [Tooltip("손에 든 휴대폰")] public GameObject phone; bool high; static Cinema C => Cinema.I;
        static Vector3 V(float x, float up, float z) => Field.I.On(x, z, up);
        float Top => Field.I.Height(new Vector3(Mission4.Hall.x, 0, Mission4.Hall.y)) + Mission4.Roof;
        /// 옥상의 자리: 건물 가운데에서 x, z만큼
        Vector3 R(float x, float up, float z) => new(Mission4.Hall.x + x, Top + up, Mission4.Hall.y + z);

        void Awake() { Performer.Ground = p => high && Mathf.Abs(p.x - Mission4.Hall.x) < 7.2f && Mathf.Abs(p.z - Mission4.Hall.y) < 14.2f ? Top : Field.I.Height(p); }
        void OnDestroy() { Performer.Ground = p => p.y; }
        void Clear() { foreach (var p in new[] { hero, sejin, doyun, haram, geonu, jiho, taesik }) if (p != null) p.Hide(); if (phone != null) phone.SetActive(false); }

        // ---------------------------------------------------------------- 시작
        /// <summary>고개를 내려온 분대가 아무도 없는 신도시로 들어선다.</summary>
        public IEnumerator Opening()
        {
            var c = C; var b = Battle.I; c.Black(); mission.Mates.Show(false); b.hush = true; c.Handheld(.6f); c.Fill(.35f); yield return .4f;
            c.Stamp("12:20", "신도시", "집까지 14 km", 3.4f); c.Cut(V(-7f, 15f, -214f), V(0f, 13f, -60f), 44f); c.Glide(V(-3f, 7f, -190f), V(0f, 9f, -60f), 10f); yield return c.Fade(0f, 2f); yield return 2.6f; yield return c.Say("고개를 내려오니 도시가 있었다.", null, .4f); yield return c.Say("창이 몇천 개인데, 불 켜진 창은 하나도 없었다.", null, .8f);
            // 버려진 차 사이로 걸어 들어온다
            doyun.Put(V(3.4f, 0, -164f), 4f); jiho.Put(V(.4f, 0, -166.4f), 2f); hero.Put(V(1.9f, 0, -169f), 3f); sejin.Put(V(3.0f, 0, -169.6f), 3f); haram.Put(V(5.0f, 0, -172f), 2f); taesik.Put(V(.2f, 0, -173f), 2f); foreach (var p in new[] { doyun, jiho, hero, sejin, haram, taesik }) p.Walk(p.transform.position + new Vector3(-.4f, 0, 24f), 1.25f); sejin.Look(V(26f, 24f, -140f));
            c.Cut(V(2.6f, 1.55f, -163.2f), V(2.4f, 1.45f, -171f), 38f); c.Glide(V(2.2f, 1.6f, -145.4f), V(2.2f, 1.42f, -153f), 14f, ease: false); yield return .8f; yield return c.Say("세진: 저기 804동이요. 친구 집이에요. 봄에 집들이 갔었는데.", sejin); hero.Look(sejin); yield return c.Say("현우: 연락은 돼?", hero); yield return c.Say("세진: …이 도시에서 전화 되는 사람 있으면 제가 절할게요.", sejin, .2f);
            haram.Put(V(13.2f, 0, -152f), 88f); haram.Look(V(19.2f, 1.7f, -152f)); Close(haram, -112f, 2.5f, 1.5f, 1.62f, 40f); yield return .5f; yield return c.Say("이하람: 여기 식당… 상이 그대로 차려져 있어요. 국까지 떠 놓고.", haram, .5f);
            // 버스 뒤의 작전
            doyun.Put(V(3.0f, 0, -146.6f), 206f); hero.Put(V(1.2f, 0, -149.4f), 26f); sejin.Put(V(.1f, 0, -148.6f), 40f); taesik.Put(V(4.7f, 0, -148.6f), 300f); jiho.Put(V(3.9f, 0, -144.6f), 356f); jiho.figure.crouch = 1f; jiho.figure.aiming = true; jiho.figure.Settle(); doyun.Look(hero); hero.Look(doyun); sejin.Look(doyun); taesik.Look(doyun);
            Two(hero, doyun, 32f); yield return c.Say("박도윤 하사: 강까지 14킬로. 곧은 길은 이 대로 하나다.", doyun); yield return c.Say("박도윤 하사: 저 앞 육교에 기관총이 있다. 길 한가운데로 걸으면 열 걸음도 못 가.", doyun); Close(jiho, -58f, 1.7f, 1.12f, 1.2f, 30f); yield return c.Say("한지호: 창문도 조심해. 나라면 저기 있을 거야.", jiho);
            Two(hero, taesik, 32f); yield return c.Say("문태식: 바퀴 소리도 들려. 장갑차면 로켓 한 발이다. 두 발 쏘게 되면 우리가 죽은 거고.", taesik); Two(doyun, hero, 28f); yield return c.Say("박도윤 하사: 현우. 집이 몇 동이라고 했지.", doyun); yield return c.Say("현우: 아파트 아니에요. 빌라 2층이요.", hero); yield return c.Say("박도윤 하사: 그럼 여기서 헤매지 마. 네 집은 저 건너야.", doyun, .4f);
            var cam = c.rig.controller; c.Glide(cam.transform.position + Vector3.up * 1.56f, cam.transform.position + new Vector3(0f, 1.9f, 12f), 1.5f, cam.baseFov); yield return .5f; hero.Hide(); yield return 1f;
        }
        public void Opened() { Clear(); jiho.figure.crouch = 0f; jiho.figure.aiming = false; high = false; Battle.I.hush = false; mission.Mates.Show(true); C.Fill(1f); var c = PlayerRig.Instance.controller; c.Teleport(c.transform.position, 0f); }

        // ---------------------------------------------------------------- 끝
        /// <summary>전기가 돌아온 저녁의 옥상. 어머니는 집에 남았고, 다리는 새벽에 끊긴다.</summary>
        public IEnumerator Closing()
        {
            var c = C; Inbox.Clear(); yield return c.Fade(1f, 1.4f); Clear(); high = true; mission.Mates.Show(false); Battle.I.hush = true; sky.Dark(1.5f, .03f); sky.Calm = true; mission.city.Light(R(0, 0, 0), true); c.Fill(.8f); c.Handheld(.5f); bool kept = Flow.Chosen("geonu", 1) == 1;
            // 빈 도시에 불이 들어온다
            c.Cut(R(9f, 10f, -44f), V(6f, 3f, 150f), 50f); c.Glide(R(15f, 6.5f, -30f), V(2f, 4f, 170f), 13f); yield return c.Fade(0f, 2.4f); c.Stamp("18:40", "중계기 옥상", "집까지 12 km", 3.2f); yield return 3.6f; yield return c.Say("빈집마다 불이 들어왔다.", null, .4f); yield return c.Say("누가 곧 돌아올 것처럼.", null, 1.2f);
            // 현우와 휴대폰
            hero.Put(R(5.3f, 0, -2.4f), 262f); var h = hero.figure; h.gun.gameObject.SetActive(false); h.seat = 1f; h.seatHeight = .12f; h.bow = 21f; h.stretch = .35f; Rest(hero); h.left = new FigureAnimator.Hand { at = new Vector3(-.05f, .60f, .36f), elbow = new Vector3(-.8f, -.9f, -.2f), roll = -50f, weight = 1f }; h.Settle(); if (phone != null) phone.SetActive(true); hero.Look(h.armL.end.position);
            Close(hero, 30f, 1.75f, .74f, 1.06f, 33f); yield return 1f; Inbox.Add("지은", "둘째 날 15:32", "나 버스 탔어. 엄마가 안 탄대. 오빠가 말 좀 해 봐"); yield return 3.4f; Inbox.Add("엄마", "둘째 날 21:05", "지은이는 보냈다. 엄마는 집에 있을게. 다 가 버리면 네가 어디로 오니"); yield return 4.6f; Inbox.Add("엄마", "셋째 날 18:02", "저녁 해 놨다. 식어도 되니까 천천히 와"); yield return 4.2f; Inbox.Clear();
            sejin.Put(R(2.0f, 0, -4.6f), 40f); sejin.Walk(R(3.7f, 0, -3.2f), 1.1f); sejin.Look(hero); Side(hero, sejin, 2.7f); yield return 1f; yield return c.Say("세진: 형. …뭐래요?", sejin, .3f); hero.Look(sejin); Close(hero, 30f, 1.4f, .88f, 1.0f, 28f); yield return c.Say("현우: 동생은 버스 탔대.", hero, .5f); yield return c.Say("현우: 엄마는 남았대. 나 오면 집에 아무도 없을까 봐.", hero, 1f);
            // 하사가 무전을 듣고 온다
            hero.figure.seat = 0f; hero.figure.bow = 0f; hero.figure.stretch = 0f; if (phone != null) phone.SetActive(false); hero.figure.left.weight = hero.figure.right.weight = 0f; hero.figure.gun.gameObject.SetActive(true); hero.Put(R(3.6f, 0, -2.2f), 262f); sejin.Put(R(3.9f, 0, -3.7f), 280f); doyun.Put(R(-1.6f, 0, -1.2f), 100f); doyun.Walk(R(1.4f, 0, -2.0f), 1.2f); haram.Put(R(1.2f, 0, -4.4f), 52f); taesik.Put(R(.2f, 0, .4f), 118f); jiho.Put(R(5.6f, 0, 4.4f), 60f); foreach (var p in new[] { hero, sejin, haram, taesik }) p.Look(doyun); doyun.Look(hero);
            Two(hero, doyun, 34f); yield return .6f; yield return c.Say("박도윤 하사: 본대 무전이다. 새벽 네 시에 한강 다리를 끊는다.", doyun, .3f); Two(doyun, hero, 30f); yield return c.Say("현우: …전부요?", hero); Two(hero, doyun, 28f); yield return c.Say("박도윤 하사: 전부. 네 시가 넘으면 우리는 강 북쪽 사람이 되는 거야.", doyun, .3f);
            haram.LookAhead(); Close(haram, -30f, 1.7f, 1.5f, 1.55f, 30f); if (kept) { haram.Look(hero); yield return c.Say("이하람: 건우한테도 문자 왔어요? 저한테는 병원 밥 맛없대요.", haram, .4f); }
            else { yield return c.Say("이하람: …야전병원에서도 왔어요.", haram, .6f); yield return c.Say("이하람: 건우가 오늘 새벽에 갔대요. 자다가요. 안 아팠을 거래요.", haram, 1.3f); Close(doyun, 26f, 1.6f, 1.56f, 1.6f, 28f); yield return c.Say("박도윤 하사: …스물셋이었는데.", doyun, 1.2f); }
            Two(taesik, hero, 32f); yield return c.Say("문태식: 강까지 열두 킬로. 지금 걸으면 닿아. 자면 못 닿고.", taesik); Two(doyun, hero, 28f); yield return c.Say("현우: 저는 가야 합니다. 혼자라도요.", hero, .3f); Close(doyun, -24f, 1.6f, 1.56f, 1.6f, 28f); yield return c.Say("박도윤 하사: 뛰라면 뛰고 엎드리라면 엎드리라고 했지.", doyun, .2f); yield return c.Say("박도윤 하사: 이번에는 뛰라는 거다. 3분대, 짐 싸.", doyun, .5f); Side(sejin, hero, 2.6f); sejin.Look(hero); hero.Look(sejin); yield return c.Say("세진: 치킨 한 마리는 내 거예요. 잊지 마요.", sejin, .6f);
            // 가로등 아래로 걸어 나간다
            yield return c.Fade(1f, .8f); March(); yield return c.Fade(0f, 1.2f); yield return 2.4f; yield return c.Say("새벽 네 시까지, 열두 킬로미터.", null, 1.8f); yield return c.Fade(1f, 1.8f);
        }
        void March()
        {
            var c = C; high = false; foreach (var t in Tank.All.ToArray()) if ((t.transform.position - V(6f, 0, 108f)).magnitude < 34f) t.gameObject.SetActive(false); var line = new[] { doyun, jiho, taesik, hero, sejin, haram }; geonu.Hide(); if (phone != null) phone.SetActive(false); for (int i = 0; i < line.Length; i++) { var f = line[i].figure; f.seat = f.crouch = f.bow = f.recline = f.stretch = 0f; f.left.weight = f.right.weight = 0f; f.aiming = false; f.gun.gameObject.SetActive(true); line[i].LookAhead(); line[i].Put(V(8.6f + (i % 2) * 1.2f, 0, 116f - i * 3f), 2f); line[i].Walk(V(9.4f + (i % 2) * .8f, 0, 230f), 1.35f); }
            c.Cut(V(6.4f, 1.3f, 90f), V(9f, 4.4f, 140f), 40f); c.Glide(V(6.6f, 4.6f, 91f), V(8f, 6.5f, 150f), 15f);
        }
        public void Closed() { Clear(); Inbox.Clear(); if (Cinema.Mute) return; mission.Mates.Show(false); if (!sky.Night) sky.Dark(1.5f, .03f); sky.Calm = true; mission.city.Light(R(0, 0, 0), true); March(); C.Stay(); }
    }
}
