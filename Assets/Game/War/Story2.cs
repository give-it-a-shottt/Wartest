using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome.War
{
    /// <summary>미션 2의 이야기 장면: 밤의 능선, 3분대와의 만남, 전투가 끝난 뒤. 배우는 장면에 꺼 둔 채로 있다.</summary>
    public class Story2 : MonoBehaviour
    {
        public Mission2 mission; public Daylight sky; public Performer hero, sejin, doyun, haram, geonu, jiho, taesik; [Tooltip("쉴 때 앉는 상자")] public Transform[] seats = new Transform[0];
        static Cinema C => Cinema.I;
        /// 땅에서 up만큼 위의 자리
        static Vector3 V(float x, float up, float z) => Field.I.On(x, z, up);

        void Awake() { Performer.Ground = p => Field.I.Height(p); }
        void OnDestroy() { Performer.Ground = p => p.y; }
        void Clear() { foreach (var p in new[] { hero, sejin, doyun, haram, geonu, jiho, taesik }) if (p != null) p.Hide(); foreach (var s in seats) if (s != null) s.gameObject.SetActive(false); }

        // ---------------------------------------------------------------- 시작
        /// <summary>밤새 걸어온 현우가 능선에서 전장을 내려다보고, 아침에 세진을 다시 만난다.</summary>
        public IEnumerator Opening()
        {
            var c = C; var b = Battle.I; c.Black(); mission.Mates.Show(false); sky.Dark(1.15f); b.hush = false; c.Handheld(.7f); yield return .3f;
            // 산길
            hero.Put(V(-34f, 0, -192f), 12f); hero.figure.bow = 9f; hero.Walk(V(-29f, 0, -158f), 1.25f); c.Cut(new Vector3(.55f, 1.75f, -2.9f), new Vector3(.1f, 1.45f, 3f), 40f, hero.transform); c.Glide(new Vector3(-.5f, 1.55f, -2.3f), new Vector3(0f, 1.5f, 3f), 10f); yield return c.Fade(0f, 2.2f);
            yield return c.Say("밤새 산길을 걸었다. 포탄이 떨어질 때마다 한 사람씩 흩어졌다.", null, .4f); yield return c.Say("언덕 너머가 밝았다. 해가 뜨는 줄 알았다.", null, .6f);
            // 능선에 서면 골짜기 전체가 번쩍인다
            hero.Put(V(-30f, 0, -157f), 4f); hero.figure.bow = 0f; c.Cut(V(-31.4f, 1.9f, -163.5f), V(-24f, -1f, -60f), 46f); c.Glide(V(-28.4f, 3.4f, -162f), V(-10f, -2f, -30f), 11f); Flare.Launch(V(20f, 0, -30f)); yield return 2.2f; Flare.Launch(V(-70f, 0, 10f)); yield return 1.4f; yield return c.Say("해가 아니었다.", null, 1.6f); Flare.Launch(V(70f, 0, 30f));
            yield return c.Say("저 가운데 어딘가에 집으로 가는 길이 있다.", null, .8f); yield return c.Fade(1f, 1.4f); hero.Hide();

            // 아침, 아군 진지
            sky.Day(); b.hush = true; yield return .2f; c.Stamp("06:40", "포위된 아군 진지", "집까지 38 km", 3f); c.Cut(V(-46f, 7f, -172f), V(-20f, 1f, -130f), 46f); c.Glide(V(-34f, 3.2f, -160f), V(-10f, 1f, -120f), 7.5f); yield return .5f; yield return c.Fade(0f, 1.6f); yield return 3.4f;
            yield return Reunion(); yield return Squad3(); yield return Orders();
        }

        IEnumerator Reunion()
        {
            var c = C; hero.Put(V(-22f, 0, -153f), 60f); hero.Walk(V(-18.6f, 0, -151f), 1.2f); sejin.Put(V(-9f, 0, -146.5f), 235f); sejin.Walk(V(-16.9f, 0, -150.1f), 3.4f); sejin.Look(hero); c.Cut(V(-21.6f, 1.75f, -153.6f), V(-14f, 1.25f, -149f), 40f); c.Glide(V(-20.6f, 1.7f, -152.9f), V(-15f, 1.4f, -149.6f), 4f); yield return c.Say("세진: 형! 현우 형!", sejin); 
            hero.Look(sejin); hero.Face(sejin.transform.position); sejin.Face(hero.transform.position); yield return .3f;
            Two(hero, sejin, 34f); yield return c.Say("세진: 살아 있었네요. 산에서 형을 놓치고… 죽은 줄 알았어요.", sejin); Side(hero, sejin); yield return c.Say("현우: 나도 그런 줄 알았어.", hero, .3f);
            Two(hero, sejin, 28f); yield return c.Say("세진: 여기 사람들이 주워 줬어요. 예비군도 총은 쏠 줄 아니까요.", sejin);
            doyun.Put(V(-12.2f, 0, -149.4f), 262f); doyun.Walk(V(-15.5f, 0, -151.3f), 1.5f); doyun.Look(hero); Side(sejin, hero, 5.2f); yield return c.Say("박도윤 하사: 인사는 걸으면서 해. 오늘부터 둘 다 3분대다.", doyun);
            doyun.Face(hero.transform.position); hero.Face(doyun.transform.position); hero.Look(doyun); sejin.Look(doyun); Two(hero, doyun, 30f); c.Card("박도윤 하사", "3분대장   스물넷", 4.5f); yield return c.Say("현우: 저는… 집에 가야 합니다. 강 건너요.", hero); yield return c.Say("박도윤 하사: 잘됐네. 우리도 그쪽이야.", doyun, .3f);
        }

        IEnumerator Squad3()
        {
            var c = C; Vector3 crate = V(-14.6f, 0, -145.4f);
            haram.Put(V(-9.6f, 0, -147.6f), 205f); haram.figure.crouch = 1f; haram.figure.Settle(); haram.figure.bow = 16f; Close(haram, -28f, 1.75f, .98f, 1.12f, 30f); c.Card("이하람", "의무병   스물둘"); yield return .7f; haram.figure.bow = 0f; haram.Look(c.rig.controller.cam.transform.position); yield return c.Say("이하람: 다치면 저 부르세요. 안 부르는 게 제일 좋고요.", haram);
            seats[0].gameObject.SetActive(true); seats[0].position = V(-20.4f, 0, -147.2f); geonu.Put(V(-20.4f, 0, -147.0f), 160f); geonu.figure.seat = 1f; geonu.figure.seatHeight = .44f; geonu.figure.Settle(); Close(geonu, 30f, 2.1f, .98f, 1.15f, 32f); c.Card("최건우", "기관총 사수   스물셋"); yield return .5f; geonu.Look(c.rig.controller.cam.transform.position); yield return c.Say("최건우: 제 오른쪽에 서지 마세요. 탄피가 뜨거워요.", geonu);
            jiho.Put(V(-5.2f, 0, -143.2f), 4f); jiho.figure.crouch = 1f; jiho.figure.aiming = true; jiho.figure.Settle(); Close(jiho, -62f, 1.7f, 1.12f, 1.2f, 30f); c.Card("한지호", "저격수   스물다섯"); yield return c.Say("한지호: 마흔둘, 마흔셋… 말 시키지 마. 세는 중이야.", jiho);
            taesik.Put(V(-24.5f, 0, -150.5f), 140f); Close(taesik, 22f, 2.1f, 1.45f, 1.5f, 32f); c.Card("문태식", "전차 조종수 출신   스물여덟"); yield return .4f; taesik.Look(c.rig.controller.cam.transform.position); yield return c.Say("문태식: 어제까지는 전차를 몰았지. 오늘은 전차를 잡는다.", taesik);
        }

        IEnumerator Orders()
        {
            // 하사가 골짜기를 가리킨다
            var c = C; haram.Hide(); jiho.Hide(); geonu.Hide(); taesik.Hide(); seats[0].gameObject.SetActive(false); doyun.Put(V(-9.4f, 0, -144.4f), 10f); hero.Put(V(-11f, 0, -145.6f), 18f); sejin.Put(V(-12.6f, 0, -145.2f), 14f); doyun.LookAhead(); hero.LookAhead(); sejin.LookAhead(); doyun.figure.right = new FigureAnimator.Hand { at = new Vector3(.16f, 1.52f, .66f), elbow = new Vector3(.7f, -1f, 0f), weight = 1f };
            c.Cut(V(-11.6f, 1.95f, -150.4f), V(-4f, 0f, -90f), 44f); c.Glide(V(-11.2f, 2.7f, -149.6f), V(2f, -4f, -40f), 9f); yield return .6f; yield return c.Say("박도윤 하사: 저 들판을 건너야 남쪽 길이 열린다. 길을 막고 있는 게 저놈들이고.", doyun, .3f); yield return c.Say("박도윤 하사: 사백 명쯤 된다. 우리도 그쯤이다. 하늘의 드론도 조심해라.", doyun, .3f); doyun.figure.right.weight = 0f;
            hero.Put(V(-8f, 0, -146f), 2f); doyun.Put(V(-7.3f, 0, -144.4f), 200f); doyun.Look(hero); sejin.Hide(); Two(hero, doyun, 27f); yield return c.Say("박도윤 하사: 이름.", doyun); yield return c.Say("현우: 정현우입니다.", hero); yield return c.Say("박도윤 하사: 현우. 뛰라면 뛰고, 엎드리라면 엎드려. 그러면 집에 간다.", doyun, .2f);
            var cam = c.rig.controller; c.Glide(cam.transform.position + Vector3.up * 1.56f, cam.transform.position + new Vector3(.3f, 1.2f, 9f), 1.5f, cam.baseFov); yield return .5f; hero.Hide(); yield return 1f;
        }
        /// <summary>끝까지 봤거나 건너뛰었다: 전장을 전투 전의 모습으로 돌린다.</summary>
        public void Opened() { Clear(); sky.Day(); Battle.I.hush = false; mission.Mates.Show(true); doyun.figure.right.weight = 0f; var c = PlayerRig.Instance.controller; c.Teleport(c.transform.position, 0f); }

        // ---------------------------------------------------------------- 끝
        /// <summary>지휘소 마당에서 숨을 고른다.</summary>
        public IEnumerator Closing()
        {
            var c = C; float x = Field.Yard.x, z = Field.Yard.y; bool saved = Flow.Chosen("geonu", 1) == 1; yield return c.Fade(1f, 1.2f); Clear(); mission.Mates.Show(false); Battle.I.hush = true; Vector3 Y(float dx, float up, float dz) => V(x + dx, up, z + dz);
            for (int i = 0; i < 3; i++) { seats[i].gameObject.SetActive(true); seats[i].position = i == 0 ? Y(-5.2f, 0, -4.4f) : i == 1 ? Y(-3.4f, 0, -5.3f) : Y(-6.6f, 0, -2.6f); }
            geonu.Put(Y(-1.2f, 0, -2.4f), 215f); var g = geonu.figure; g.seat = 1f; g.seatHeight = .05f; g.recline = 26f; g.stretch = 1f; g.gun.gameObject.SetActive(false); g.left = new FigureAnimator.Hand { at = new Vector3(.02f, .34f, .26f), elbow = new Vector3(-.9f, -.2f, -.3f), roll = 170f, weight = 1f }; g.right = new FigureAnimator.Hand { at = new Vector3(.42f, .05f, -.16f), elbow = new Vector3(.8f, .2f, -.9f), weight = 1f }; g.Settle(); haram.figure.gun.gameObject.SetActive(false); haram.Put(Y(-.42f, 0, -3.02f), 318f); haram.figure.crouch = 1f; haram.figure.right = new FigureAnimator.Hand { at = new Vector3(.12f, .62f, .55f), weight = 1f }; haram.figure.left = new FigureAnimator.Hand { at = new Vector3(-.10f, .60f, .50f), weight = 1f }; haram.figure.bow = 14f; haram.figure.Settle();
            hero.Put(Y(-5.2f, 0, -4.2f), 60f); hero.figure.seat = 1f; hero.figure.seatHeight = .44f; Rest(hero); sejin.Put(Y(-3.4f, 0, -5.1f), 350f); sejin.figure.seat = 1f; sejin.figure.seatHeight = .44f; Rest(sejin); sejin.Look(hero); hero.Look(geonu); jiho.Put(Y(4.5f, 0, -7.5f), 20f); taesik.Put(Y(-6.6f, 0, -2.4f), 120f); taesik.figure.seat = 1f; taesik.figure.seatHeight = .44f; Rest(taesik); doyun.Put(Y(2.2f, 0, -5.6f), 330f);
            c.Cut(Y(-9.5f, 4.2f, -12f), Y(-1f, .6f, -2f), 42f); c.Glide(Y(-7.5f, 2.4f, -9.4f), Y(-2f, .8f, -2.5f), 7f); yield return c.Fade(0f, 1.8f); c.Stamp("", "마을 어귀", "집까지 36 km", 3f); yield return 3.4f;
            Close(geonu, 34f, 1.9f, .62f, .95f, 34f); geonu.Look(haram); yield return c.Say("이하람: 움직이지 마요. 움직이면 더 아파요.", haram); geonu.Look(hero);
            if (saved) { yield return c.Say("최건우: 형이 먼저 와 줘서 살았어요. 기관총이 바로 앞이었는데.", geonu, .3f); hero.Look(geonu); Close(hero, -30f, 1.7f, 1.12f, 1.2f, 32f); }
            else { yield return c.Say("최건우: …괜찮아요. 기관총부터 잡는 게 맞았어요.", geonu, .5f); Close(geonu, 20f, 1.4f, .66f, .9f, 28f); yield return c.Say("최건우: 그래도 좀 무서웠어요.", geonu, .6f); }
            Two(hero, sejin, 32f); yield return c.Say("세진: 형은 집에 가면 뭐부터 할 거예요?", sejin); hero.Look(sejin); Side(hero, sejin, 2.6f); yield return c.Say("현우: 치킨 사야지. 두 마리.", hero); yield return c.Say("세진: 한 마리는 내 거 맞죠?", sejin); yield return c.Say("현우: …그래. 네 거 맞아.", hero, .5f); Close(hero, -34f, 1.5f, 1.16f, 1.2f, 30f); hero.Look(V(x + 6f, 1f, z + 20f)); yield return c.Say("현우: 엄마가 밥은 먹었냐고 물어봤거든. 아직 대답을 못 했어.", hero, .9f);
            doyun.Turn(20f); doyun.LookAhead(); Close(doyun, 150f, 3.2f, 1.6f, 1.75f, 38f); yield return c.Say("박도윤 하사: 해 지기 전에 저 고개까지 간다. 거기서 하룻밤만 버티면 반은 온 거다.", doyun, .4f);
            // 한 줄로 걸어 나간다
            yield return c.Fade(1f, .7f); March(); yield return c.Fade(0f, 1f); yield return 2.2f; yield return c.Say("집까지, 서른여섯 킬로미터.", null, 1.4f); yield return c.Fade(1f, 1.8f);
        }
        /// <summary>한 줄로 걸어 나가는 분대. 결과 화면 뒤에도 남는다.</summary>
        void March()
        {
            var c = C; float x = Field.Yard.x, z = Field.Yard.y; foreach (var s in seats) s.gameObject.SetActive(false); var line = new[] { doyun, jiho, taesik, hero, sejin, haram }; geonu.Hide(); for (int i = 0; i < line.Length; i++) { var f = line[i].figure; f.seat = f.crouch = f.bow = f.recline = f.stretch = 0f; f.left.weight = f.right.weight = 0f; f.aiming = false; f.gun.gameObject.SetActive(true); line[i].LookAhead(); line[i].Put(V(x + 14f - i * .5f + (i % 2) * .8f, 0, z + 38f - i * 3.1f), 8f); line[i].Walk(V(x + 26f, 0, z + 120f), 1.3f); }
            c.Cut(V(x + 9f, 1.2f, z + 14f), V(x + 17f, 3.5f, z + 60f), 40f); c.Glide(V(x + 9.4f, 3.4f, z + 15f), V(x + 18f, 5f, z + 70f), 14f);
        }
        public void Closed() { Clear(); if (Cinema.Mute) return; mission.Mates.Show(false); March(); C.Stay(); }
    }
}
