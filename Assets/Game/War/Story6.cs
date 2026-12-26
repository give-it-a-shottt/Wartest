using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome.War
{
    /// <summary>미션 6의 이야기 장면: 강변에서 헤어지는 분대, 골목에서 다시 만난 어린 병사, 밥상.</summary>
    public class Story6 : MonoBehaviour
    {
        public Mission6 mission; public Performer hero, sejin, guest, doyun, haram, jiho, taesik, boy, mom; static Cinema C => Cinema.I;
        static Vector3 V(float x, float up, float z) => Hometown.On(x, z, up); static Vector3 R(float x, float up, float z) => Hometown.Room + new Vector3(x, up, z);
        Performer[] All => new[] { hero, sejin, guest, doyun, haram, jiho, taesik, boy, mom };
        void Awake() { Performer.Ground = p => p.x > 100f ? Hometown.Room.y : Hometown.Height(p.x, p.z); Wardrobe.Dress(guest, "ManOhHome"); } void OnDestroy() => Performer.Ground = p => p.y;
        static void Plain(Performer p) { var f = p.figure; f.seat = f.crouch = f.bow = f.recline = f.stretch = 0f; f.left.weight = f.right.weight = 0f; f.aiming = false; f.aimPitch = 0f; p.LookAhead(); }
        void Clear() { foreach (var p in All) if (p != null) { p.Hide(); Plain(p); } }
        void Bare(Performer p) => p.figure.gun.gameObject.SetActive(false);

        /// <summary>총 없이 편히 선 자세: 두 팔을 내린다</summary>
        void Stand(Performer p) { Plain(p); Bare(p); var f = p.figure; f.left = new FigureAnimator.Hand { at = new Vector3(-.25f, .80f, .07f), elbow = new Vector3(-.5f, 0f, -1f), palm = new Vector3(1f, 0, -.35f), weight = 1f }; f.right = new FigureAnimator.Hand { at = new Vector3(.25f, .80f, .07f), elbow = new Vector3(.5f, 0f, -1f), palm = new Vector3(-1f, 0, -.35f), weight = 1f }; }

        // ---------------------------------------------------------------- 강변의 아침
        public IEnumerator Opening()
        {
            var c = C; c.Black(); c.Handheld(.5f); c.Fill(.18f); bool with = mission.Sejin; yield return .4f; c.Stamp("넷째 날 07:30", "우리 동네", "집까지 2 km", 3.4f);
            var line = with ? new[] { doyun, haram, taesik, jiho, hero, sejin } : new[] { doyun, haram, taesik, jiho, hero }; for (int i = 0; i < line.Length; i++) { line[i].Put(V(1.2f + (i % 2) * 1.3f, 0, -12f - i * 2.1f), 356f); line[i].Walk(V(.4f + (i % 2) * 1.1f, 0, 20f - i * 1.6f), 1.2f); }
            c.Cut(V(-9f, 1.3f, 9f), V(18f, 7f, -60f), 44f); c.Glide(V(-6f, 1.5f, 6f), V(14f, 6f, -60f), 11f, ease: false); yield return c.Fade(0f, 2.4f); yield return 2.4f; yield return c.Say("다리는 새벽 네 시에 끊어졌다.", null, .4f); yield return c.Say(with ? "우리는 3시 58분에 건넜다. 여섯 명 다." : "우리는 3시 58분에 건넜다. 다섯 명이.", null, .8f);
            // 둘러선 자리
            foreach (var p in line) Plain(p); hero.Put(V(0f, 0, 22.4f), 186f); doyun.Put(V(-.2f, 0, 20.4f), 6f); haram.Put(V(1.3f, 0, 20.9f), 330f); taesik.Put(V(-1.7f, 0, 20.8f), 38f); jiho.Put(V(2.3f, 0, 22.0f), 292f); if (with) sejin.Put(V(-1.4f, 0, 22.9f), 150f); foreach (var p in line) if (p != doyun) p.Look(doyun); doyun.Look(hero);
            c.Cut(V(5.2f, 1.7f, 25.5f), V(-.4f, 1.15f, 21.2f), 36f); c.Glide(V(4.6f, 1.6f, 25.2f), V(-.4f, 1.2f, 21.2f), 7f); yield return .8f; yield return c.Say("박도윤 하사: 우리는 강을 따라 동쪽으로 간다. 본대가 거기 있어.", doyun, .2f); Two(doyun, hero, 32f); yield return c.Say("현우: 저도…", hero); Two(hero, doyun, 30f); yield return c.Say("박도윤 하사: 정현우.", doyun, .5f); yield return c.Say("박도윤 하사: 훈련 기간, 2박 3일. 오늘이 나흘째다.", doyun, .5f);
            Close(doyun, 16f, 1.35f, 1.55f, 1.52f, 28f); yield return c.Say("박도윤 하사: 예비군 정현우. 귀가를 명한다.", doyun, 1f); Close(hero, -18f, 1.3f, 1.55f, 1.52f, 28f); yield return 1.6f; yield return c.Say("현우: …예. 귀가하겠습니다.", hero, .6f);
            Two(hero, haram, 32f); haram.Look(hero); hero.Look(haram); yield return c.Say("이하람: 붕대는 두 번 감으면 돼요. 세 번은 낭비고.", haram, .1f); Two(hero, taesik, 32f); taesik.Look(hero); hero.Look(taesik); yield return c.Say("문태식: 국밥집 하나 봐 둬. 살아 있는 놈이 사는 거다.", taesik, .2f); Two(hero, jiho, 32f); jiho.Look(hero); hero.Look(jiho); yield return c.Say("한지호: 시장 지붕을 조심해. 나라면 거기 있을 거야.", jiho, .3f);
            if (with)
            {
                sejin.Look(hero); hero.Look(sejin); hero.Face(sejin.transform.position); sejin.Face(hero.transform.position); Two(hero, sejin, 30f); yield return c.Say("세진: 저는 저쪽이에요. 우리 집부터 보고 올게요.", sejin, .1f); Two(sejin, hero, 30f); yield return c.Say("현우: 201호야. 행운빌라. 시장 끝에서 왼쪽 골목.", hero, .1f); Two(hero, sejin, 28f); yield return c.Say("세진: 밥 남겨 놔요. 치킨이면 더 좋고.", sejin, .6f);
            }
            else { hero.Look(V(20f, 6f, -60f)); Close(hero, 30f, 1.5f, 1.55f, 1.5f, 30f); yield return c.Say("세진이는 강 저쪽에 남았다.", null, .4f); yield return c.Say("형 먼저 가요, 하고 손을 흔들던 게 마지막이었다.", null, 1f); }
            // 멀어지는 분대
            foreach (var p in line) p.LookAhead(); doyun.Walk(V(30f, 0, 10f), 1.4f); haram.Walk(V(31f, 0, 11.6f), 1.38f); taesik.Walk(V(30f, 0, 12.6f), 1.36f); jiho.Walk(V(31f, 0, 9f), 1.4f); if (with) sejin.Walk(V(-30f, 0, 34f), 1.5f); hero.Put(V(0f, 0, 23f), 100f); hero.Look(doyun); c.Cut(V(-2.6f, 1.75f, 24.6f), V(9f, 1.0f, 15.5f), 40f); c.Glide(V(-2.2f, 1.7f, 24.4f), V(14f, 1.1f, 13f), 8f); yield return 4.6f; yield return c.Say("나흘 만에 혼자가 되었다.", null, .6f);
            hero.Turn(0f, 120f); hero.LookAhead(); c.Cut(V(1.0f, 1.6f, 19.6f), V(0f, 2.2f, 60f), 46f); c.Glide(V(.2f, 1.62f, 22.0f), V(0f, 1.9f, 60f), 3.2f); yield return 2.4f; hero.Hide(); yield return .8f;
        }
        public void Opened() { Clear(); C?.Fill(1f); var c = mission.rig.controller; if (Checkpoint.Last == null) c.Teleport(Hometown.On(0, 24, .05f), 0f); }

        // ---------------------------------------------------------------- 골목에서 다시 만난 어린 병사
        public IEnumerator Boy()
        {
            var c = C; Vector3 a = V(-30.0f, 0, 275.5f), b = V(Met.x, 0, Met.y); boy.Put(a, Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg); hero.Put(b, Mathf.Atan2(a.x - b.x, a.z - b.z) * Mathf.Rad2Deg); boy.figure.aiming = true; boy.figure.Settle(); hero.Look(boy); boy.Look(hero); c.Handheld(1.1f); c.Fill(.4f); hero.figure.gun.gameObject.SetActive(true);
            c.Cut(b + new Vector3(1.5f, 1.68f, -.35f), a + Vector3.up * 1.35f, 38f); c.Glide(b + new Vector3(1.0f, 1.66f, -.30f), a + Vector3.up * 1.38f, 3f); SoundBank.Play2D(SoundId.Heart, .9f); yield return .7f; yield return c.Say("어린 병사: 움직이지 마십시오!", boy, .4f); Two(boy, hero, 32f); yield return 1.2f; Close(boy, 24f, 1.3f, 1.52f, 1.5f, 28f); yield return 1.0f; yield return c.Say("어린 병사: …고개. 고개 위의 그 사람.", boy, .5f);
            Close(hero, -20f, 1.4f, 1.55f, 1.5f, 30f); yield return c.Say("현우: 열여덟.", hero, .4f); boy.figure.aiming = false; Two(hero, boy, 30f); yield return 1.4f; yield return c.Say("어린 병사: …이 골목은 제 담당입니다.", boy, .3f); yield return c.Say("어린 병사: 아무도 없었다고 보고하겠습니다.", boy, .7f); Two(boy, hero, 30f); yield return c.Say("현우: 너는 집이 어디야.", hero, .3f); Close(boy, -22f, 1.4f, 1.52f, 1.5f, 28f); boy.Look(V(-60f, 30f, 420f)); yield return c.Say("어린 병사: 멉니다. 형씨는 다 온 모양입니다.", boy, .8f);
            boy.LookAhead(); boy.Walk(V(-15f, 0, 274.6f), 1.4f); c.Cut(V(-20.5f, 1.45f, 273.2f), V(-28f, 1.25f, 275.0f), 36f); c.Watch(boy.figure.head); yield return 3.4f; hero.Turn(70f); yield return 1.6f; Close(hero, 14f, 1.4f, 1.55f, 1.5f, 30f); yield return c.Say("이름을 묻지 못했다. 이번에도.", null, .8f);
        }
        static readonly Vector2 Met = new(-26.2f, 273.5f);
        public void BoyGone() { Clear(); C?.Fill(1f); if (mission.Now == Mission6.Step.Alley) mission.rig.controller.Teleport(Hometown.On(Met.x, Met.y, .05f), 292f); }

        // ---------------------------------------------------------------- 밥상
        static readonly Vector3 Seat = CushionAt(120f), Mine = CushionAt(0f), Guest = CushionAt(240f); static Vector3 CushionAt(float a) { var t = new Vector3(-.35f, 0, .45f); return a switch { 0f => t + new Vector3(0, 0, -.84f), 120f => t + new Vector3(.73f, 0, .42f), _ => t + new Vector3(-.73f, 0, .42f) }; }
        void Sit(Performer p, Vector3 at, float yaw, float bow) { Plain(p); Bare(p); p.Put(R(at.x, 0, at.z), yaw); var f = p.figure; f.seat = 1f; f.seatHeight = .10f; f.stretch = .12f; f.bow = bow; f.left = new FigureAnimator.Hand { at = new Vector3(-.17f, .30f, .30f), elbow = new Vector3(-1f, -.4f, -.2f), palm = new Vector3(.25f, -1f, 0f), weight = 1f }; f.right = new FigureAnimator.Hand { at = new Vector3(.17f, .30f, .30f), elbow = new Vector3(1f, -.4f, -.2f), palm = new Vector3(-.25f, -1f, 0f), weight = 1f }; f.Settle(); }
        /// <summary>엄마가 상 앞에서 졸고 있다</summary>
        public void Doze() { Clear(); Sit(mom, Seat, 240f, 26f); mom.Look(R(-.2f, .1f, .5f)); }

        public IEnumerator Closing()
        {
            Music.Ending(); hero.Wear("ManHeroHome"); sejin.Wear("ManOhHome"); var c = C; c.Handheld(.45f); c.Fill(.20f); bool with = mission.Sejin; mission.enemies.SetActive(false); Doze(); Stand(hero); hero.Put(R(-1.25f, 0, -.70f), 46f); hero.figure.Settle(); hero.Look(mom); foreach (var t in mission.things) t.Open(false);
            c.Cut(R(-1.05f, 1.55f, -1.95f), R(-.10f, .72f, .75f), 42f); c.Glide(R(-.92f, 1.48f, -1.70f), R(-.08f, .72f, .75f), 6f); yield return 1.8f; yield return c.Say("현우: 엄마.", hero, 1.2f); Close(mom, 14f, 1.35f, .82f, .86f, 30f); yield return 1.2f; mom.figure.bow = 6f; mom.Look(hero); yield return 2.2f; yield return c.Say("엄마: …왔니.", mom, .8f); Close(hero, -14f, 1.3f, 1.55f, 1.45f, 28f); yield return .8f; yield return c.Say("현우: 응. 나 왔어.", hero, 1f);
            Close(mom, 14f, 1.05f, .84f, .88f, 28f); yield return 1.4f; yield return c.Say("엄마: 밥은 먹었고?", mom, 1.4f); Close(hero, -10f, 1.1f, 1.56f, 1.5f, 26f); yield return 1.6f; yield return c.Say("현우: …아니. 아직.", hero, 1.2f); yield return c.Fade(1f, 1.2f);
            // 셋이, 또는 둘이
            Sit(hero, Mine, 0f, 8f); hero.Look(mom); Stand(mom); mom.Put(R(2.0f, 0, .3f), 90f); mom.figure.left.at = new Vector3(-.16f, .96f, .34f); mom.figure.right.at = new Vector3(.16f, .96f, .34f); mom.figure.Settle(); if (with) { Stand(sejin); sejin.Put(R(-2.35f, 0, -.95f), 60f); sejin.figure.Settle(); }
            c.Cut(R(-1.9f, 1.15f, -1.0f), R(1.4f, .9f, .6f), 44f); yield return c.Fade(0f, 1.2f); yield return .6f; yield return c.Say("엄마: 국만 데우면 돼. 앉아 있어.", mom, .8f);
            if (with)
            {
                SoundBank.Play2D(SoundId.Impact, .35f); yield return .5f; SoundBank.Play2D(SoundId.Impact, .35f); yield return 1f; hero.Look(sejin); Stand(mom); mom.Look(sejin); mom.Turn(250f); c.Cut(R(.2f, 1.2f, .7f), R(-2.35f, 1.35f, -.95f), 38f); yield return .8f; yield return c.Say("세진: 저… 형네 집 맞죠.", sejin, .5f); Close(sejin, 12f, 1.3f, 1.55f, 1.5f, 30f); yield return c.Say("세진: 집에 아무도 없었어요. 동생이 쪽지를 붙여 놨더라고요. 이모네로 간다고.", sejin, .3f); yield return c.Say("세진: …글씨는 여전히 못 써요.", sejin, .8f); Close(mom, -12f, 1.5f, 1.5f, 1.48f, 30f); yield return c.Say("엄마: 숟가락 하나 더 놓으면 되지. 신발 벗고 들어와요.", mom, .8f); yield return c.Fade(1f, 1f); sejin.Hide(); Sit(guest, Guest, 120f, 8f); guest.Look(mom);
            }
            else
            {
                Stand(mom); mom.Put(R(2.0f, 0, .3f), 250f); mom.figure.Settle(); mom.Look(hero); Close(mom, 10f, 1.7f, 1.45f, 1.42f, 32f); yield return .6f; yield return c.Say("엄마: 밥을 세 그릇 펐네. 손이 버릇이 돼서.", mom, .6f); Close(hero, -20f, 1.2f, .86f, .92f, 30f); yield return 1f; yield return c.Say("현우: …놔둬. 같이 오던 애가 있어.", hero, .8f); Close(mom, 10f, 1.4f, 1.48f, 1.45f, 30f); yield return c.Say("엄마: 그럼 식지 않게 덮어 두자.", mom, 1f); yield return c.Fade(1f, 1f);
            }
            Sit(mom, Seat, 240f, 6f); mom.Look(hero); hero.Look(mom); c.Cut(R(-2.3f, 1.35f, -1.55f), R(-.1f, .45f, .7f), 38f); c.Glide(R(-1.9f, 1.55f, -1.75f), R(-.1f, .55f, .8f), 16f); yield return c.Fade(0f, 1.6f); yield return 2.2f; if (with) { yield return c.Say("세진: 잘 먹겠습니다.", guest, .6f); guest.LookAhead(); } else { hero.Look(R(-1.0f, .35f, .8f)); yield return 1.8f; }
            yield return c.Say("41킬로미터. 나흘.", null, .8f); yield return c.Say("먹었다고 쓴 첫날의 거짓말을, 이제야 참말로 고쳤다.", null, 1.6f); yield return c.Fade(1f, 2.4f); yield return .8f;
        }
        public void Closed() { Clear(); Sit(mom, Seat, 240f, 6f); C?.Stay(); }

        /// <summary>벽에 거는 가족사진을 찍는 자리: 훈련소 수료식 날 (그림을 뽑을 때만 쓴다)</summary>
        public IEnumerator Photo()
        {
            var c = C; Clear(); hero.Wear("ManHeroHome"); c.Handheld(0f); c.Fill(.25f); Stand(hero); hero.Put(V(9.0f, 0, 33.92f), 292f); hero.figure.Settle(); Stand(mom); mom.Put(V(9.0f, 0, 33.42f), 298f); mom.figure.Settle(); c.Cut(V(6.3f, 1.52f, 34.8f), V(9.0f, 1.36f, 33.66f), 24f); yield return 9f;
        }

        // ---------------------------------------------------------------- 그 뒤
        /// <summary>한 사람씩, 그 뒤의 일. 앞의 선택에 따라 다르다.</summary>
        public IEnumerator After()
        {
            var c = C; mission.enemies.SetActive(false); Clear(); c.Black(); c.Fill(.3f); c.Handheld(.25f); yield return .6f; IEnumerator One(string who, string what, Vector3 a, Vector3 at, Vector3 b, Vector3 bt, float fov) { c.Cut(a, at, fov); c.Glide(b, bt, 8.6f, ease: false); yield return c.Fade(0f, 1.1f); c.Card(who, what, 6.0f); yield return 6.2f; yield return c.Fade(1f, 1.1f); yield return .25f; }
            yield return One("박도윤", "강 북쪽까지 갔다가 두 해 뒤에 전역했다. 엽서 한 장이 왔다. ‘귀가 완료.’", V(-9f, 1.6f, 4f), V(20f, 6f, -60f), V(-7f, 1.7f, 2f), V(16f, 6f, -60f), 44f); yield return One("이하람 · 문태식 · 한지호", "하람은 간호대학에 다시 갔다. 태식은 국밥집 이야기를 아직도 한다. 지호는 산에서 나무를 심는다.", V(0f, 1.4f, 50f), V(0f, 1.5f, 80f), V(0f, 1.4f, 56f), V(0f, 1.6f, 90f), 46f);
            yield return One("최건우", mission.Geonu ? "봄에 퇴원했다. 지금도 하루에 열한 통씩 문자를 보낸다." : "스물셋. 3분대는 해마다 그날에 모인다. 한 자리는 비워 둔다.", V(-3f, 1.6f, 92f), V(-4f, 1.8f, 124f), V(-2.4f, 1.7f, 96f), V(-4f, 1.9f, 128f), 42f); yield return One("이름을 몰랐던 병사", mission.Boy ? "포로 교환 명단에 열여덟 살이 스물세 명 있었다. 현우는 하나하나 소리 내어 읽었다." : "수용소에서 겨울을 났다. 현우는 두 번 찾아갔다. 이름은 첫날에 물었다.", V(-15f, 1.8f + 0f, 271f), V(-31f, 1.8f, 281f), V(-17f, 1.9f, 272.4f), V(-32f, 1.9f, 283f), 40f);
            yield return One("오세진", mission.Sejin ? "이모네에서 동생을 찾았다. 치킨은 세 마리를 시켰다." : "그해 겨울, 모르는 번호로 문자가 왔다. ‘형, 치킨 안 잊었죠.’", V(0f, 1.5f, 178f), V(0f, 1.9f, 214f), V(0f, 1.6f, 184f), V(0f, 2f, 220f), 44f); yield return One("정지은", "버스는 남쪽 끝까지 갔다. 열이레 뒤에 돌아와 고래를 다시 칠했다.", V(1.6f, 1.5f, 63f), V(-2.6f, 1.6f, 68f), V(1.4f, 1.5f, 66.5f), V(-2.6f, 1.6f, 70f), 48f);
            yield return One("정현우", "매일 저녁 여섯 시 사십일 분에 문자를 한 통 받는다. 이제는 바로 답장한다.", V(-31.2f, 6f, 292f), V(-37f, 6.5f, 312f), V(-31.6f, 6.4f, 294f), V(-37f, 6.7f, 314f), 40f); yield return .6f;
        }
    }
}
