using System.Collections;
using UnityEngine;
using static WayHome.Frames;

namespace WayHome.War
{
    /// <summary>미션 5의 이야기 장면: 새벽 두 시 사십 분의 강변, 포수 자리가 빈 전차. 그리고 네 시에 끊어지는 다리.</summary>
    public class Story5 : MonoBehaviour
    {
        public Mission5 mission; public Daylight sky; public Performer hero, sejin, doyun, haram, jiho, taesik; public GameObject phone; [Tooltip("네 시에 떨어지는 다리 토막, 북쪽부터")] public Transform[] spans = new Transform[0]; static Cinema C => Cinema.I;
        static Vector3 V(float x, float up, float z) => Field.I.On(x, z, up); Performer[] All => new[] { hero, sejin, doyun, haram, jiho, taesik };
        void Awake() => Performer.Ground = p => Field.I.Height(p); void OnDestroy() => Performer.Ground = p => p.y;
        void Clear() { foreach (var p in All) if (p != null) { p.Hide(); Plain(p); } if (phone != null) phone.SetActive(false); }
        static void Plain(Performer p) { var f = p.figure; f.seat = f.crouch = f.bow = f.recline = f.stretch = 0f; f.left.weight = f.right.weight = 0f; f.aiming = false; f.gun.gameObject.SetActive(true); p.LookAhead(); }

        // ---------------------------------------------------------------- 시작
        public IEnumerator Opening()
        {
            var c = C; c.Black(); mission.Mates.Show(false); Battle.I.hush = true; var stars = mission.Stars; stars.auto = false; stars.Clear(); mission.Night(1.75f); c.Handheld(.55f); c.Fill(.45f); yield return .4f; var prop = Instantiate(mission.tanks[0]); prop.name = "이야기 전차"; prop.gameObject.SetActive(true); prop.idle = true; prop.Begin(Mission5.Garage, new Vector2[0]); prop_ = prop;
            // 강과 다리
            stars.Launch(V(40f, 0, -60f), 30f, true); c.Stamp("02:40", "한강", "집까지 5 km", 3.4f); c.Cut(V(-46f, 26f, -92f), V(6f, 6f, 90f), 46f); c.Glide(V(-22f, 22f, -70f), V(4f, 6f, 110f), 12f); yield return c.Fade(0f, 2.2f); yield return 2.4f; yield return c.Say("강이 보였다. 강 건너가 우리 동네다.", null, .4f); yield return c.Say("다리는 네 시에 끊긴다. 한 시간 이십 분이 남았다.", null, .7f);
            // 벌판의 뒤: 전차 한 대
            Vector3 t = prop.transform.position; taesik.Put(V(t.x - 3.0f, 0, t.z + 1.4f), 70f); hero.Put(V(t.x - 5.4f, 0, t.z - 2.6f), 40f); doyun.Put(V(t.x - 6.4f, 0, t.z + .2f), 70f); sejin.Put(V(t.x - 6.8f, 0, t.z - 2.8f), 50f); jiho.Put(V(t.x - 8.2f, 0, t.z + 1.8f), 60f); haram.Put(V(t.x - 8.0f, 0, t.z - 1.2f), 60f); foreach (var p in All) p.Look(taesik); taesik.figure.gun.gameObject.SetActive(false); taesik.figure.right = new FigureAnimator.Hand { at = new Vector3(.24f, 1.22f, .46f), elbow = new Vector3(.9f, -.3f, 0f), weight = 1f }; taesik.figure.Settle();
            c.Cut(V(t.x - 10.6f, 1.9f, t.z - 5.8f), V(t.x - .5f, 1.5f, t.z + 1f), 40f); c.Glide(V(t.x - 9.4f, 1.8f, t.z - 5.2f), V(t.x - .4f, 1.5f, t.z + 1f), 9f); yield return 1.2f; yield return c.Say("문태식: 시동은 걸려. 포도 멀쩡하고. …포수가 없어.", taesik, .3f); taesik.Look(doyun); taesik.Face(doyun.transform.position);
            Two(taesik, doyun, 32f); yield return c.Say("박도윤 하사: 앞에는 적 전차가 다섯 대다. 걸어서는 못 건너, 이 벌판은.", doyun, .2f); Two(doyun, taesik, 30f); yield return c.Say("문태식: 저 전차병이었습니다. 운전은 됩니다. 쏠 사람 하나만 주십시오.", taesik, .3f);
            taesik.Look(hero); taesik.Face(hero.transform.position); hero.Face(sejin.transform.position); sejin.Face(hero.transform.position); sejin.Look(hero); Two(hero, sejin, 30f); yield return c.Say("세진: 형 군대에서 포 쏴 봤다면서요.", sejin); hero.Look(sejin); Two(sejin, hero, 30f); yield return c.Say("현우: 구경했다고 했지. 쏴 봤다고는 안 했어.", hero, .2f); Two(hero, taesik, 30f); hero.Look(taesik); yield return c.Say("문태식: 보고, 맞추고, 누르면 돼. 나머지는 내가 할게.", taesik, .5f);
            // 다리 쪽의 하늘
            Close(jiho, -36f, 1.5f, 1.56f, 1.56f, 30f); jiho.Look(V(0, 12f, 100f)); yield return c.Say("한지호: 다리도 가운데가 주저앉았어. 그래도 사람은 건널 수 있을 거야.", jiho, .2f); Two(hero, doyun, 30f); doyun.Look(hero); hero.Look(doyun); yield return c.Say("박도윤 하사: 네 시 전에, 여섯이 다 건넌다. 그게 오늘 임무다.", doyun, .6f);
            var cam = c.rig.controller; c.Glide(cam.transform.position + Vector3.up * 1.56f, cam.transform.position + new Vector3(1f, 1.9f, 12f), 1.5f, cam.baseFov); yield return .5f; hero.Hide(); yield return 1f;
        }
        Tank prop_;
        public void Opened() { Clear(); if (prop_ != null) Destroy(prop_.gameObject); Battle.I.hush = false; var s = mission.Stars; s.Clear(); s.auto = true; mission.Night(); mission.Mates.Show(true); C.Fill(1f); var c = PlayerRig.Instance.controller; c.Teleport(c.transform.position, 0f); }

        // ---------------------------------------------------------------- 끝
        /// <summary>3시 58분에 건넜고, 4시에 다리가 끊어진다.</summary>
        public IEnumerator Closing()
        {
            var c = C; bool six = Flow.Chosen("sejin", 1) == 1; yield return c.Fade(1f, 1.2f); Clear(); mission.Mates.Show(false); Battle.I.hush = true; Battle.I.Vanish(1, p => p.y > 40f); Battle.I.Vanish(0, p => p.y > 236f && p.y < 262f && Mathf.Abs(p.x) < 9f); sky.Dark(1.6f, .12f); sky.Calm = true; var stars = mission.Stars; stars.auto = false; stars.Clear(); c.Handheld(.5f); c.Fill(.55f); foreach (var t in Tank.All.ToArray()) if (t.transform.position.z > -30f) t.gameObject.SetActive(false);
            // 남쪽 둑에서 돌아본다
            var line = six ? new[] { doyun, haram, hero, sejin, taesik, jiho } : new[] { doyun, haram, hero, taesik, jiho }; float[] xs = { -3.8f, -2.4f, -.6f, .6f, 2.2f, 3.6f }; for (int i = 0; i < line.Length; i++) { float x = xs[i] + (six ? 0f : i > 2 ? 1.4f : 0f); line[i].Put(V(x, 0, 241f + (i % 2) * .8f), 6f); line[i].Walk(V(x * .9f, 0, 248.5f + (i % 2) * .9f), 1.5f); }
            c.Cut(V(1.8f, 1.5f, 254f), V(-.2f, 1.5f, 243f), 40f); c.Glide(V(1.4f, 1.55f, 255.6f), V(-.2f, 1.5f, 247f), 7f); yield return c.Fade(0f, 1.6f); c.Stamp("03:58", "한강 남쪽", "집까지 3 km", 3.2f); yield return 2.8f; foreach (var p in line) p.Stop(); yield return c.Say("무전: 다리 위 확인. 폭파 2분 전. 모두 떨어져라.", null, .3f);
            if (six) { hero.Face(sejin.transform.position); sejin.Face(hero.transform.position); hero.Look(sejin); sejin.Look(hero); Two(hero, sejin, 30f); yield return c.Say("세진: 형. 안 기다렸으면 저, 지금 저기 있었어요.", sejin, .3f); Two(sejin, hero, 30f); yield return c.Say("현우: 그러니까 치킨은 한 마리로 하자.", hero, .3f); Two(hero, sejin, 28f); yield return c.Say("세진: 두 마리라니까요.", sejin, .5f); }
            else { hero.Turn(180f); Close(hero, 16f, 1.6f, 1.56f, 1.56f, 30f); yield return 1f; yield return c.Say("현우: 세진이가 아직 저쪽에 있습니다. 2분만, 2분만 더 주십시오.", hero, .3f); Two(hero, doyun, 30f); doyun.Look(hero); yield return c.Say("박도윤 하사: …나한테 줄 2분이 없다. 없어, 현우야.", doyun, .8f); }
            // 네 시
            foreach (var p in line) { p.LookAhead(); p.Turn(180f, 120f); } c.Cut(V(-6.4f, 2.6f, 259f), V(0f, 1.6f, 235f), 44f); c.Glide(V(-4.2f, 2.9f, 258f), V(0f, 2f, 230f), 6f); yield return 1.2f; stars.Launch(V(-46f, 0, 96f), 30f, true); yield return c.Say("박도윤 하사: 네 시다.", doyun, .6f); StartCoroutine(Blow()); stars.Launch(V(34f, 0, 60f), 30f, true); c.Cut(new Vector3(74f, 6.5f, 158f), new Vector3(0f, 10f, 82f), 48f); c.Glide(new Vector3(66f, 8.5f, 160f), new Vector3(0f, 5f, 92f), 11f); yield return 8.6f;
            c.Cut(V(-3.2f, 1.2f, 243.6f), V(.2f, 1.45f, 249.6f), 38f); c.Glide(V(-2.6f, 1.25f, 244.2f), V(.2f, 1.45f, 249.6f), 9f); yield return 1.6f; yield return c.Say("아무도 말하지 않았다. 돌아갈 길이 없어지는 소리였다.", null, .8f);
            if (!six) { var h = hero.figure; h.gun.gameObject.SetActive(false); h.bow = 14f; h.left = new FigureAnimator.Hand { at = new Vector3(-.05f, 1.22f, .34f), elbow = new Vector3(-.8f, -.9f, -.2f), roll = -50f, weight = 1f }; h.Settle(); if (phone != null) phone.SetActive(true); hero.Look(h.armL.end.position); c.Fill(.34f); Close(hero, 30f, 1.7f, 1.42f, 1.62f, 34f); yield return 1f; Inbox.Add("세진", "04:01", "형 저 괜찮아요 북쪽 둑이에요 해 뜨면 헤엄쳐서 가죠 뭐 ㅋㅋ"); yield return 4.5f; Close(hero, 20f, 1.5f, 1.48f, 1.5f, 30f); yield return c.Say("현우: …바보야. 물이 얼음장인데.", hero, 1.2f); Inbox.Clear(); if (phone != null) phone.SetActive(false); Plain(hero); c.Fill(.55f); }
            Two(hero, doyun, 30f); hero.Look(doyun); doyun.Look(hero); yield return c.Say(six ? "박도윤 하사: 여섯 다 건넜다. 임무 끝." : "박도윤 하사: 다섯이다. …가자. 가서 기다리자.", doyun, .4f); yield return c.Say("현우: 저기 저 굴다리 지나면, 저희 동넵니다.", hero, .9f);
            yield return c.Fade(1f, .8f); March(line); yield return c.Fade(0f, 1.2f); yield return 2.2f; yield return c.Say("집까지 삼 킬로미터. 나흘 만에, 처음으로 뛰지 않고 걸었다.", null, 1.8f); yield return c.Fade(1f, 1.8f);
        }

        /// 북쪽 끝에서부터 차례로 터지고, 토막이 하나씩 물로 떨어진다
        bool blown; IEnumerator Blow()
        {
            if (blown) yield break; blown = true; float[] ends = { 17f, 56f, 83f, 119f, 150f }; for (int k = 0; k < spans.Length; k++) { StartCoroutine(Drop(spans[k], ends[k], ends[k + 1], k)); yield return new WaitForSeconds(.55f); }
        }
        IEnumerator Drop(Transform s, float z0, float z1, int k)
        {
            float mid = (z0 + z1) / 2; foreach (float z in new[] { z0, z1 }) foreach (int e in new[] { -1, 1 }) { Vector3 p = new(e * 8f, River.Deck(z) - 1.2f, z); Fx.Explosion(p, .5f, 3.4f); Fx.Smoke(p + Vector3.up * 2f, Vector3.up * 4f, 7f, 7f, new Color(.22f, .20f, .18f, .6f)); } Vector3 mine = new(0, River.Deck(mid), mid); SoundBank.PlayFar(SoundId.FarBlast, mine, 1f, .7f, 40f); SoundBank.Play2D(SoundId.Boom, .75f); C.Quake(.5f);
            yield return new WaitForSeconds(.22f); foreach (var c in s.GetComponentsInChildren<Collider>()) c.enabled = false; Vector3 at = s.position; Quaternion q = s.rotation; float v = 0f, down = 0f, lean = 0f, dir = k % 2 == 0 ? 1f : -1f; bool wet = false; while (down < 26f) { float dt = Time.deltaTime; v += 9.4f * dt * (wet ? .15f : 1f); if (wet) v = Mathf.Min(v, 5f); down += v * dt; lean = Mathf.Min(lean + dt * (3f + 4f * down / 10f), 15f); s.SetPositionAndRotation(at + Vector3.down * down, q * Quaternion.Euler(dir * lean, 0, dir * lean * .3f)); if (!wet && down > 9.5f) { wet = true; for (float z = z0; z <= z1; z += 6f) foreach (int e in new[] { -1, 0, 1 }) Splash.Up(new Vector3(e * 8f + Random.Range(-1f, 1f), River.Water, z), Random.Range(1.2f, 2.2f)); C.Quake(.3f); } yield return null; } s.gameObject.SetActive(false);
        }
        void March(Performer[] line)
        {
            var c = C; foreach (var p in All) { Plain(p); p.Hide(); } for (int i = 0; i < line.Length; i++) { line[i].Put(V(-1f + (i % 2) * 1.6f, 0, 262f - i * 2.8f), 2f); line[i].Walk(V(-.6f + (i % 2) * 1.2f, 0, 340f), 1.3f); } foreach (var s in spans) if (s != null) s.gameObject.SetActive(false); mission.Stars.Launch(V(-16f, 0, 292f), 46f, true); c.Cut(V(3.2f, 1.7f, 238f), V(0f, 2.2f, 270f), 38f); c.Glide(V(3f, 4.6f, 240f), V(0f, 6f, 290f), 14f);
        }
        public void Closed() { Clear(); Inbox.Clear(); if (Cinema.Mute) return; mission.Mates.Show(false); if (!sky.Night) sky.Dark(1.6f, .12f); sky.Calm = true; bool six = Flow.Chosen("sejin", 1) == 1; March(six ? new[] { doyun, jiho, taesik, hero, sejin, haram } : new[] { doyun, jiho, taesik, hero, haram }); C.Stay(); }
    }
}
