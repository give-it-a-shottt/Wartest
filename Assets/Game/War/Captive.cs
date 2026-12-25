using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 능선을 지킨 뒤의 선택. 벙커 구석에 어린 병사가 손을 들고 앉아 있다. 보내 주면 비탈을 내려가고, 넘기면 포로가 된다.
    /// 어느 쪽이든 나무라지 않는다. 다만 우리 동네에서 다시 만날 수도 있다.
    /// </summary>
    public class Captive : MonoBehaviour
    {
        enum State { Waiting, Found, Asked, Done } State now; Mission3 mission; PlayerRig rig; Performer boy; float since, nag; int picked = -1; Verdict panel;
        public bool Open => now != State.Done || Time.time - since < 8.5f; /// <summary>아직 말을 걸지 않았다</summary>
        public bool Unmet => now <= State.Found; public Vector3 Mark => boy.transform.position + Vector3.up * 1.5f; public static readonly Vector2 Corner = new(Ridge.Bunker.x - 2.55f, Ridge.Bunker.y + 1.2f), Door = new(Ridge.Bunker.x + .35f, Ridge.Bunker.y + 4.6f);

        public static Captive Begin(Mission3 m) { var c = new GameObject("어린 병사").AddComponent<Captive>(); c.mission = m; c.rig = m.rig; c.boy = m.boy; c.since = Time.time; return c; }

        internal static void Sit(Performer boy)
        {
            var f = boy.figure; f.gun.gameObject.SetActive(false); f.seat = 1f; f.seatHeight = .08f; f.bow = 6f; f.stretch = .25f; f.left = new FigureAnimator.Hand { at = new Vector3(-.30f, .98f, .16f), elbow = new Vector3(-1f, -.5f, .2f), weight = 1f, roll = -90f }; f.right = new FigureAnimator.Hand { at = new Vector3(.30f, .98f, .16f), elbow = new Vector3(1f, -.5f, .2f), weight = 1f, roll = 90f };
        }

        void Update()
        {
            if (Time.deltaTime <= 0f || Cinema.Playing) return; float t = Time.time - since; Vector3 me = rig.transform.position; float d = Vector3.Distance(me, boy.transform.position);
            switch (now)
            {
                case State.Waiting:
                    if (t < 5f) return; now = State.Found; since = Time.time; nag = Time.time + 22f; boy.Put(Field.I.On(Corner.x, Corner.y), 128f); Sit(boy); boy.figure.Settle(); mission.Call("이하람: 벙커 안에 누가 있어요! 쏘지 마요, 손 들었어요!"); Hud.Objective("벙커 안을 확인한다"); break;
                case State.Found:
                    if (Mission3.Bot && t > 4f) { picked = Random.value < .5f ? 1 : 0; Settle(); return; } if (Time.time > nag) { nag = Time.time + 24f; mission.Call("박도윤 하사: 현우. 네가 제일 가까워. 벙커 안을 봐."); }
                    if (d > 3.6f) return; now = State.Asked; since = Time.time; rig.weapon.enabled = true; Roles.Locked = true; boy.Look(rig.controller.cam.transform.position); mission.Call("어린 병사: …쏘지 마십시오. 탄창, 비었습니다."); break;
                case State.Asked:
                    if (Mission3.Bot && t > 3f) { picked = Random.value < .5f ? 1 : 0; Settle(); return; }
                    boy.Look(rig.controller.cam.transform.position); if (t > 2.6f && panel == null) panel = Verdict.Show("열여덟쯤 되어 보인다. 총은 발밑에 내려놓았다.", "총을 내리고 보내 준다", "포로로 넘긴다"); if (panel != null && panel.Answer >= 0) { picked = panel.Answer == 0 ? 1 : 0; Destroy(panel.gameObject); panel = null; Settle(); } break;
            }
        }

        void Settle()
        {
            now = State.Done; since = Time.time; Roles.Locked = false; Flow.Choose("soldier", picked); Hud.Objective(""); var f = boy.figure; if (Mission3.Bot) return;
            if (picked == 1) { f.seat = f.bow = f.stretch = 0f; f.left.weight = f.right.weight = 0f; mission.Call("현우: 가. 뒤돌아보지 말고 쭉 내려가."); mission.Radio("어린 병사: …고맙습니다. 고맙습니다."); StartCoroutine(Leave()); }
            else { mission.Call("현우: 손 내리지 마. 여기 한 명 있어요!"); mission.Radio("박도윤 하사: 잘했다. 뒤로 넘기면 먹이고 재운다. 규정이 그래."); }
        }
        System.Collections.IEnumerator Leave() { yield return new WaitForSeconds(1.2f); boy.Walk(Field.I.On(Door.x, Ridge.Bunker.y + 1.2f), 1.5f); while (!boy.Arrived) yield return null; boy.Walk(Field.I.On(Door.x, Door.y), 1.9f); while (!boy.Arrived) yield return null; boy.LookAhead(); boy.Walk(Field.I.On(Door.x - 15f, Door.y + 34f), 3.4f); }
        void OnDestroy() => Roles.Locked = false;
    }

    /// <summary>두 가지 가운데 하나를 고르는 물음. [1]과 [2]로 답한다. 시간은 멈추지 않는다.</summary>
    public class Verdict : MonoBehaviour
    {
        public int Answer { get; private set; } = -1; CanvasGroup all; float born; readonly UnityEngine.UI.Text[] said = new UnityEngine.UI.Text[2]; string[] ways;
        public static Verdict Show(string what, string first, string second)
        {
            var g = new GameObject("물음"); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30; var s = g.AddComponent<UnityEngine.UI.CanvasScaler>(); s.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var v = g.AddComponent<Verdict>(); v.all = g.AddComponent<CanvasGroup>(); v.all.alpha = 0f; v.born = Time.time; v.ways = new[] { first, second };
            var mid = new Vector2(.5f, .5f); Color paper = new(.93f, .91f, .85f), amber = new(.93f, .72f, .38f); UiKit.Box(g.transform, "물음 바탕", mid, new Vector2(0, -118), new Vector2(1024, 58), new Color(.03f, .03f, .035f, .62f)); UiKit.Shadowed(UiKit.Label(g.transform, "물음 글", mid, new Vector2(0, -118), new Vector2(1200, 44), 28, TextAnchor.MiddleCenter, paper)).text = what;
            for (int i = 0; i < 2; i++) { var box = UiKit.Box(g.transform, "답", mid, new Vector2(i == 0 ? -262 : 262, -196), new Vector2(500, 74), new Color(.03f, .03f, .035f, .72f)); UiKit.Box(box.transform, "줄", new Vector2(0, .5f), new Vector2(2, 0), new Vector2(4, 74), amber); var t = UiKit.Label(box.transform, "글", mid, new Vector2(8, 0), new Vector2(470, 60), 28, TextAnchor.MiddleCenter, paper); t.supportRichText = true; v.said[i] = t; } return v;
        }
        void Update()
        {
            all.alpha = Mathf.MoveTowards(all.alpha, GameSession.IsPlaying ? 1f : 0f, Time.unscaledDeltaTime * 4f); for (int i = 0; i < 2; i++) said[i].text = $"<color=#EDB861>[{(Keys.Pad ? i == 0 ? "◀" : "▶" : i == 0 ? "1" : "2")}]</color>  {ways[i]}"; var hand = PlayerRig.Instance != null ? PlayerRig.Instance.inputs : null; if (hand == null || hand.simulated || !GameSession.IsPlaying || Time.time - born < .5f) return; if (hand.answer >= 0) Answer = hand.answer;
        }
        /// <summary>촬영이 대신 고른다</summary>
        public void Press(int k) => Answer = k;
    }
}
