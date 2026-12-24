using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome.War
{
    /// <summary>미션 3의 이야기 장면: 달빛 아래의 비탈을 올려다보는 분대, 해가 뜬 능선에서 내려다본 불 꺼진 도시.</summary>
    public class Story3 : MonoBehaviour
    {
        public Mission3 mission; public Daylight sky; public Performer hero, sejin, doyun, haram, geonu, jiho, taesik; public GameObject phone; static Cinema C => Cinema.I;
        static Vector3 V(float x, float up, float z) => Field.I.On(x, z, up);
        Performer[] All => new[] { hero, sejin, doyun, haram, geonu, jiho, taesik };
        void Awake() => Performer.Ground = p => Field.I.Height(p); void OnDestroy() => Performer.Ground = p => p.y;
        void Clear() { foreach (var p in All) if (p != null) { p.Hide(); Plain(p); } if (phone != null) phone.SetActive(false); }
        static void Plain(Performer p) { var f = p.figure; f.seat = f.crouch = f.bow = f.recline = f.stretch = 0f; f.left.weight = f.right.weight = 0f; f.aiming = false; f.gun.gameObject.SetActive(true); p.LookAhead(); }

        // ---------------------------------------------------------------- 시작
        public IEnumerator Opening()
        {
            var c = C; c.Black(); mission.Mates.Show(false); Battle.I.hush = true; var stars = mission.Stars; stars.auto = false; stars.Clear(); mission.Night(1.7f); sky.Calm = true; c.Handheld(.55f); c.Fill(.45f); yield return .4f; bool kept = Flow.Chosen("geonu", 1) == 1;
            // 숲 위로 보이는 검은 능선
            c.Stamp("23:10", "고갯마루 아래", "집까지 27 km", 3.4f); c.Cut(V(-26f, 21f, -188f), V(4f, 12f, 80f), 42f); c.Glide(V(-14f, 24f, -170f), V(4f, 10f, 80f), 11f); yield return c.Fade(0f, 2.2f); yield return 2.6f; yield return c.Say("하루 종일 걸었는데 산이 나왔다.", null, .4f); yield return c.Say("이 고개만 넘으면 내리막이라고 했다.", null, .8f);
            // 나무 사이로 한 줄
            var line = new[] { doyun, jiho, hero, sejin, haram, taesik }; for (int i = 0; i < line.Length; i++) { line[i].Put(V(Ridge.Trail(-190f + i * -2.7f) + (i % 2) * .7f, 0, -186f - i * 2.7f), 2f); line[i].Walk(V(4.4f + (i % 2) * .8f, 0, -160f - i * 2.7f), 1.15f); }
            c.Cut(V(6.6f, 1.15f, -174f), V(4f, 1.3f, -188f), 36f); c.Glide(V(7.2f, 1.25f, -170f), V(4.4f, 1.2f, -180f), 9f, ease: false); yield return 1.4f; haram.Look(hero); yield return c.Say(kept ? "이하람: 건우 씨, 아까 병원 차 탔대요. 형한테 꼭 말해 달래요." : "이하람: 건우 씨요… 병원 차는 탔는데, 아직 못 깨어났대요.", haram, .2f); hero.Look(haram); yield return c.Say(kept ? "현우: 다행이다. 말은 안 많았고?" : "현우: …그래. 알려 줘서 고마워.", hero, .2f); if (kept) yield return c.Say("이하람: 엄청 많았대요.", haram, .3f);
            // 숲 끝에서
            foreach (var p in line) Plain(p); doyun.Put(V(4.2f, 0, -155.4f), 200f); hero.Put(V(2.8f, 0, -158.2f), 28f); jiho.Put(V(6.2f, 0, -154.2f), 350f); sejin.Put(V(1.5f, 0, -157.2f), 44f); taesik.Put(V(6.2f, 0, -157.6f), 300f); haram.Put(V(4.6f, 0, -159.4f), 0f); foreach (var p in line) { p.figure.crouch = 1f; p.figure.Settle(); if (p != doyun) p.Look(doyun); } doyun.Look(hero); jiho.LookAhead();
            Two(hero, doyun, 32f); yield return .4f; yield return c.Say("박도윤 하사: 이 위가 고갯마루다. 넘어가는 길은 저거 하나고.", doyun); yield return c.Say("박도윤 하사: 벙커 하나, 기관총 하나. 해 뜨기 전에 우리 것이 돼야 한다.", doyun, .2f);
            Close(jiho, -52f, 1.5f, 1.12f, 1.16f, 30f); jiho.Look(hero); yield return c.Say("한지호: 조명탄이 뜨면 멈춰. 꺼지면 움직여.", jiho); yield return c.Say("한지호: 그것만 지키면 살아. 못 지킨 애들을 많이 봤거든.", jiho, .3f);
            // 조명탄이 뜨고 비탈이 드러난다
            jiho.LookAhead(); foreach (var p in line) p.Look(V(6f, 60f, 60f)); stars.Launch(V(26f, 0, 6f), 30f, true); c.Cut(V(1.0f, 1.0f, -160.6f), V(5.4f, 7f, -120f), 46f); yield return 1.5f; Two(hero, sejin, 30f); yield return c.Say("세진: …저 위에 몇 명이나 있는 거예요?", sejin, .2f); Two(sejin, taesik, 30f); yield return c.Say("문태식: 우리만큼.", taesik, .4f);
            c.Cut(V(-30f, 26f, -96f), V(6f, 4f, 74f), 40f); c.Glide(V(-18f, 30f, -70f), V(6f, 2f, 80f), 7f); yield return 4.4f;
            Close(doyun, 26f, 1.4f, 1.10f, 1.14f, 30f); yield return c.Say("박도윤 하사: 꺼진다. …지금.", doyun, .2f); var cam = c.rig.controller; c.Glide(cam.transform.position + Vector3.up * 1.56f, cam.transform.position + new Vector3(0f, 2.4f, 14f), 1.4f, cam.baseFov); yield return .4f; hero.Hide(); yield return 1f;
        }
        public void Opened() { Clear(); Battle.I.hush = false; sky.Calm = false; var s = mission.Stars; s.Clear(); s.auto = true; mission.Night(1.45f); mission.Mates.Show(true); C.Fill(1f); var c = PlayerRig.Instance.controller; c.Teleport(c.transform.position, 0f); }

        // ---------------------------------------------------------------- 싸움 중에: 다친 지호와 하람
        public void Hurt(Vector3 at)
        {
            jiho.Put(at, 170f); var f = jiho.figure; f.gun.gameObject.SetActive(false); f.seat = 1f; f.seatHeight = .06f; f.recline = 18f; f.stretch = .7f; f.right = new FigureAnimator.Hand { at = new Vector3(-.16f, 1.02f, .16f), elbow = new Vector3(.9f, -.4f, .1f), weight = 1f }; f.left = new FigureAnimator.Hand { at = new Vector3(-.22f, .22f, .22f), elbow = new Vector3(-1f, -.3f, -.2f), weight = 1f }; f.Settle();
            Vector3 side = Field.I.On(at.x - .85f, at.z - .55f); haram.Put(side, Mathf.Atan2(at.x - side.x, at.z - side.z) * Mathf.Rad2Deg); var h = haram.figure; h.gun.gameObject.SetActive(false); h.crouch = 1f; h.bow = 12f; h.right = new FigureAnimator.Hand { at = new Vector3(.10f, .84f, .48f), weight = 1f }; h.left = new FigureAnimator.Hand { at = new Vector3(-.12f, .80f, .46f), weight = 1f }; h.Settle(); haram.Look(jiho); jiho.Look(haram);
        }
        public void Treated() { foreach (var p in new[] { jiho, haram }) { p.Hide(); Plain(p); } }

        // ---------------------------------------------------------------- 끝
        /// <summary>해가 뜬 능선. 어린 병사는 내려갔거나 끌려갔고, 저 아래에 불 꺼진 도시가 있다.</summary>
        public IEnumerator Closing()
        {
            var c = C; var boy = mission.boy; bool freed = Flow.Chosen("soldier", 1) == 1; yield return c.Fade(1f, 1.4f); mission.stage = new Unity.Mathematics.float3[] { new(-5.5f, 90.5f, 7.5f), new(-3f, 106f, 9f), new(-7f, 120f, 6f), new(Ridge.Bunker.x, Ridge.Bunker.y, 4.1f) }; Clear(); boy.Hide(); Plain(boy); boy.figure.gun.gameObject.SetActive(false); Quiet(); c.Handheld(.5f); c.Fill(.6f);
            // 도시
            c.Cut(V(-20f, 5.5f, 98f), V(24f, -34f, 330f), 46f); c.Glide(V(-8f, 6.5f, 103f), V(26f, -28f, 330f), 14f); yield return c.Fade(0f, 2.6f); c.Stamp("06:50", "고갯마루", "집까지 21 km", 3.4f); yield return 3.6f; yield return c.Say("해가 뜨자 도시가 보였다.", null, .5f); yield return c.Say("굴뚝에도, 창문에도, 아무것도 없었다.", null, 1f);
            // 어린 병사
            sejin.Put(V(-2.9f, 0, 104.6f), 344f); hero.Put(V(-1.5f, 0, 104.1f), 342f);
            if (freed)
            {
                boy.Put(V(-2.8f, 0, 117f), 335f); boy.Walk(V(-8f, 0, 165f), 1.5f); sejin.Look(boy); hero.Look(boy); c.Cut(V(.1f, 2.3f, 101.4f), V(-7f, 1.2f, 121f), 34f); c.Glide(V(-.1f, 2.35f, 101.7f), V(-9.5f, 1.6f, 130f), 9f); yield return 2.2f; yield return c.Say("세진: 보내도 되는 거였어요?", sejin, .2f); Two(sejin, hero, 30f); yield return c.Say("현우: 모르겠어. 열여덟이래.", hero, .4f); yield return c.Say("세진: …제 동생이랑 같네.", sejin, .8f);
            }
            else
            {
                boy.Put(V(-4.0f, 0, 90.6f), 214f); Captive.Sit(boy); boy.figure.Settle(); taesik.Put(V(-2.8f, 0, 91.8f), 232f); boy.Look(hero); hero.Put(V(-6.0f, 0, 88.0f), 40f); sejin.Put(V(-7.0f, 0, 88.8f), 52f); hero.Look(boy); sejin.Look(boy); Close(boy, 18f, 1.9f, 1.05f, .92f, 32f); yield return 1.2f; yield return c.Say("어린 병사: …제 이름은 안 물어보십니까.", boy, .5f); Close(hero, 20f, 1.9f, 1.52f, 1.46f, 30f); yield return c.Say("현우: 뒤에 가면 물어볼 거야. 밥부터 달라고 해.", hero, .5f); yield return c.Say("이름을 묻지 않은 것이, 산을 내려가는 내내 걸렸다.", null, .8f);
            }
            // 보조 배터리와 지호의 팔
            Clear(); boy.Hide(); haram.Put(V(-7.0f, 0, 90.4f), 100f); jiho.Put(V(-6.1f, 0, 90.2f), 200f); jiho.figure.gun.gameObject.SetActive(false); jiho.figure.seat = 1f; jiho.figure.seatHeight = .10f; Rest(jiho); haram.figure.gun.gameObject.SetActive(false); haram.figure.crouch = 1f; haram.figure.right = new FigureAnimator.Hand { at = new Vector3(.08f, .92f, .48f), weight = 1f }; haram.figure.left = new FigureAnimator.Hand { at = new Vector3(-.10f, .88f, .46f), weight = 1f }; haram.Look(jiho); jiho.Look(haram); haram.figure.Settle(); jiho.figure.Settle();
            Side(haram, jiho, 2.3f); yield return .8f; yield return c.Say("이하람: 뼈는 괜찮아요. 며칠만 총 들지 마요.", haram); yield return c.Say("한지호: 며칠이면 끝나 있을까.", jiho, .7f);
            hero.Put(V(-9.4f, 0, 90.6f), 12f); var h = hero.figure; h.gun.gameObject.SetActive(false); h.bow = 14f; h.left = new FigureAnimator.Hand { at = new Vector3(-.05f, 1.22f, .34f), elbow = new Vector3(-.8f, -.9f, -.2f), roll = -50f, weight = 1f }; h.Settle(); if (phone != null) phone.SetActive(true); hero.Look(h.armL.end.position); taesik.Put(V(-7.0f, 0, 89.6f), 290f); taesik.Walk(V(-8.35f, 0, 90.2f), 1.1f); taesik.Look(hero);
            Side(hero, taesik, 2.5f); yield return .9f; yield return c.Say("문태식: 벙커에서 주웠다. 보조 배터리. 네 전화기에 맞냐?", taesik, .3f); hero.Look(taesik); yield return c.Say("현우: …맞아요. 고맙습니다.", hero, .3f); Close(hero, 24f, 1.35f, 1.42f, 1.5f, 30f); hero.Look(h.armL.end.position); yield return 1.2f; yield return c.Say("보조 배터리는 1퍼센트를 채워 주고 죽었다.", null, .4f); yield return c.Say("그래도 켜졌다. 신호는 없었다.", null, .8f);
            // 하사와 도시
            Clear(); doyun.Put(V(-5.6f, 0, 91.4f), 10f); hero.Put(V(-4.2f, 0, 91.0f), 6f); c.Cut(V(-4.4f, 1.9f, 86.6f), V(-4.4f, 6.6f, 116f), 38f); c.Glide(V(-4.6f, 1.95f, 87.2f), V(-4.0f, 6.0f, 116f), 10f); yield return 1f; doyun.Look(hero); yield return c.Say("박도윤 하사: 저 도시를 지나면 강이다.", doyun, .2f); hero.Look(doyun); yield return c.Say("현우: 저희 집은 강 건너예요.", hero, .2f); Two(hero, doyun, 28f); yield return c.Say("박도윤 하사: 누가 기다리나.", doyun, .2f); Two(doyun, hero, 28f); yield return c.Say("현우: 엄마요. 동생이랑.", hero, .4f); Two(hero, doyun, 27f); yield return c.Say("박도윤 하사: …그럼 걸어야지.", doyun, .8f);
            yield return c.Fade(1f, .8f); March(); yield return c.Fade(0f, 1.2f); yield return 2.6f; yield return c.Say("내리막은 정말로 내리막이었다.", null, .5f); yield return c.Say("집까지, 스물한 킬로미터.", null, 1.8f); yield return c.Fade(1f, 1.8f);
        }
        void Quiet() { mission.Mates.Show(false); Battle.I.hush = true; var s = mission.Stars; s.auto = false; s.Clear(); sky.Calm = true; sky.Day(); }
        void March()
        {
            Clear(); mission.stage = new Unity.Mathematics.float3[] { new(-3f, 110f, 14f) }; var c = C; var line = new[] { doyun, jiho, taesik, hero, sejin, haram }; for (int i = 0; i < line.Length; i++) { line[i].Put(V(-4f + (i % 2) * 1.1f, 0, 121f - i * 3f), 356f); line[i].Walk(V(-9f + (i % 2) * .8f, 0, 230f), 1.3f); } jiho.figure.gun.gameObject.SetActive(false);
            c.Cut(V(2.4f, 2.0f, 101.8f), V(-6f, .5f, 140f), 42f); c.Glide(V(3.6f, 6.0f, 103f), V(-4f, -4f, 200f), 15f);
        }
        public void Closed() { Clear(); mission.boy.Hide(); if (Cinema.Mute) return; Quiet(); March(); C.Stay(); }
    }
}
