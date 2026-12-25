using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>제목 화면. 미션 2의 전장을 밤으로 바꾸고, 능선에 선 현우의 등 너머로 수백 명의 전투가 이어진다. 그 앞에 메뉴를 띄운다.</summary>
    public class TitleScreen : MonoBehaviour
    {
        static readonly Color Paper = new(.93f, .91f, .85f), Amber = new(.93f, .72f, .38f); static readonly Vector2 Stand = new(-26.5f, -161f);
        Mission2 mission; PlayerRig rig; Menu menu; Text name1, name2, foot; float born, nextFlare = 4f;

        public static void Begin(Mission2 m) { var t = new GameObject("제목 화면").AddComponent<TitleScreen>(); t.mission = m; t.rig = m.rig; }

        void Start()
        {
            born = Time.time; rig.Held = true; Hud.Hide(true); FindAnyObjectByType<BattleHud>().gameObject.SetActive(false); foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            rig.controller.Teleport(Field.I.On(Stand.x, Stand.y - 7f, .05f), 0f); mission.battle.tankTruce = 1e9f; mission.Mates.Show(false); mission.story.sky.Dark(1.5f, .42f); mission.story.hero.Put(Field.I.On(Stand.x, Stand.y), 14f); mission.story.hero.figure.bow = 3f;
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 50; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            var left = new Vector2(0, 1); name1 = UiKit.Shadowed(UiKit.Label(transform, "이름", left, new Vector2(166, -150), new Vector2(1500, 190), 148, TextAnchor.MiddleLeft, Paper)); name1.text = "귀가"; name2 = UiKit.Shadowed(UiKit.Label(transform, "영어 이름", left, new Vector2(176, -330), new Vector2(900, 40), 30, TextAnchor.MiddleLeft, Amber)); name2.text = "T H E   W A Y   H O M E";
            foot = UiKit.Shadowed(UiKit.Label(transform, "아래 글", new Vector2(1, 0), new Vector2(-60, 40), new Vector2(900, 30), 20, TextAnchor.MiddleRight, new Color(Paper.r, Paper.g, Paper.b, .45f))); foot.text = "이 이야기의 인물, 부대, 사건은 모두 지어낸 것입니다.      시험판";
            menu = Menu.Open(transform, new Vector2(0, .5f), new Vector2(176, -210), TextAnchor.MiddleLeft, 40); menu.lift = 250f; menu.Set("", Main());
        }

        List<Menu.Item> Main()
        {
            var list = new List<Menu.Item>(); if (Flow.CanContinue) { var c = Flow.Chapters[Flow.Data.chapter]; list.Add(new Menu.Item($"이어하기      <size=26><color=#A8A499>{c.Name}</color></size>", Flow.Continue)); }
            list.Add(new Menu.Item("새 게임", () => { if (!Flow.CanContinue) { Flow.NewGame(); return; } menu.Set("이어하던 기록은 지워진다.", new List<Menu.Item> { new("처음부터 시작한다", Flow.NewGame), new("돌아간다", () => menu.Back()) }, true); }));
            list.Add(new Menu.Item("미션 고르기", () => { var pick = new List<Menu.Item>(); foreach (var c in Flow.Chapters) { int n = c.Number - 1; bool open = c.ready && n <= Flow.Data.reached; pick.Add(new Menu.Item(open ? $"{c.Name}      <size=26><color=#A8A499>{c.when},  집까지 {c.left} km</color></size>" : c.ready ? $"{c.Name}      <size=26>아직 가 보지 못했다</size>" : $"{c.Name}      <size=26>만드는 중</size>", () => Flow.Begin(n)) { dim = !open }); } pick.Add(new Menu.Item("뒤로", () => menu.Back())); menu.Set("", pick, true); }));
            list.Add(new Menu.Item($"오늘의 싸움      <size=26><color=#A8A499>{System.DateTime.Now.Month}월 {System.DateTime.Now.Day}일</color></size>", () => menu.Set("날마다 바뀌는 싸움 하나. 오늘 안에는 몇 번이든 다시 할 수 있다.", Daily(), true)));
            list.Add(new Menu.Item("자유 전투", () => menu.Set("거점 넷을 뺏고 지킨다. 마지막 거점까지 차지하면 이긴다.", Skirmish(), true)));
            list.Add(new Menu.Item("버티기", () => menu.Set("한자리에서 몰려오는 적을 끝까지 막는다. 공격을 막을 때마다 강해진다.", Endure(), true)));
            list.Add(new Menu.Item($"기록과 편지      <size=26><color=#A8A499>{Feats.Count + Letters.Count} / {Feats.All.Length + Letters.All.Length}</color></size>", () => menu.Set("", Kept(), true)));
            list.Add(new Menu.Item("설정", () => menu.Set("", Menu.Settings(menu, rig.inputs), true))); list.Add(new Menu.Item("끝내기", Flow.Quit)); return list;
        }

        /// 해낸 일과 편지로 가는 자리
        List<Menu.Item> Kept() => new() { new($"해낸 일      <size=26><color=#A8A499>{Feats.Count} / {Feats.All.Length}</color></size>", () => menu.Set("", Records(), true)), new($"편지      <size=26><color=#A8A499>{Letters.Count} / {Letters.All.Length}</color></size>", () => menu.Set("전장에서 찾은, 부치지 못한 편지", Mail(), true)), Finish.Row(), new("뒤로", () => menu.Back()) };

        /// 찾은 편지는 다시 읽고, 못 찾은 것은 어느 미션에 있는지만 알려 준다
        List<Menu.Item> Mail()
        {
            var list = new List<Menu.Item>(); foreach (var n in Letters.All) { string place = $"<size=24><color=#A8A499>{Flow.Chapters[n.chapter].place}</color></size>"; list.Add(new Menu.Item(n.Found ? $"{n.from}      {place}" : $"아직 찾지 못한 편지      {place}", () => LetterView.Show(n)) { dim = !n.Found }); }
            list.Add(new Menu.Item("뒤로", () => menu.Back())); return list;
        }

        /// 해낸 일. 아직인 것은 흐리게, 이야기를 미리 알려 주는 것은 가려서 보여 준다
        List<Menu.Item> Records()
        {
            var list = new List<Menu.Item>(); foreach (var f in Feats.All) { bool done = f.Done; string tone = done ? "#F5BD61" : "#ABA89E", quiet = done ? "#EDE8D9" : "#ABA89E", name = $"<color={tone}>{f.name}</color>", text = $"<size=23><color={quiet}>{(done || !f.secret ? f.text : "아직 알 수 없다")}</color></size>"; list.Add(new Menu.Item(name, () => text, null)); }
            list.Add(new Menu.Item("뒤로", () => menu.Back())); return list;
        }

        /// 자유 전투를 고르는 자리: 맡을 일, 때, 난이도
        int map = Mathf.Clamp(Flow.Chosen("free_map"), 0, Flow.Grounds.Length - 1), job = Mathf.Clamp(Flow.Chosen("free_role"), 0, 4); bool dark = Flow.Chosen("free_night") == 1;
        int Role => job == 4 && !Flow.Grounds[map].tank ? 0 : job; bool Dark => Flow.Grounds[map].when < 0 ? dark : Flow.Grounds[map].when == 1;
        List<Menu.Item> Skirmish()
        {
            var best = new Menu.Item("", null) { dim = true }; best.text = () => { int n = Flow.Chosen(new Flow.Fight { map = map, role = Role, night = Dark }.Key); return n > 0 ? $"<size=28>최고 기록   {n:N0}점</size>" : "<size=28>아직 기록이 없다</size>"; };
            return new List<Menu.Item> { new("싸움터로 간다", () => Flow.Skirmish(map, Role, Dark)), new("싸움터", () => $"‹  {Flow.Grounds[map].name}  ›", d => map = (map + d + Flow.Grounds.Length) % Flow.Grounds.Length), new("맡을 일", () => $"‹  {Flow.Jobs[Role]}  ›", d => { int all = Flow.Grounds[map].tank ? 5 : 4; job = (Role + d + all) % all; }), new("때", () => Flow.Grounds[map].when < 0 ? $"‹  {(dark ? "달밤" : "아침")}  ›" : Dark ? "달밤" : "한낮", _ => { if (Flow.Grounds[map].when < 0) dark = !dark; }), new("날씨", () => $"‹  {Weather.Names[Mathf.Clamp(Flow.Sky, 0, 2)]}  ›", d => Flow.Sky = (Flow.Sky + d + 3) % 3), new("난이도", () => $"‹  {Flow.Levels[Flow.Data.level]}  ›", d => { Flow.Data.level = (Flow.Data.level + d + 3) % 3; Flow.Write(); }), best, new("뒤로", () => menu.Back()) };
        }

        /// 오늘의 싸움: 조건은 날짜가 정하고 난이도만 고른다
        List<Menu.Item> Daily()
        {
            var f = Today.Of(Today.Number); var rule = Today.Twist(f.day); var g = Flow.Grounds[f.map]; Menu.Item Row(string name, string text) => new(name, () => $"<size=30>{text}</size>", null);
            var best = new Menu.Item("", null) { dim = true }; best.text = () => { int n = Flow.Chosen(f.Key); return n > 0 ? $"<size=28>오늘의 최고 기록   {n:N0}점</size>" : "<size=28>오늘은 아직 싸우지 않았다</size>"; };
            return new List<Menu.Item> { new("싸우러 간다", () => Flow.Begin(f)), Row("싸움터", $"{g.name}   {(f.stand ? "버티기" : "자유 전투")}"), Row("맡을 일", Flow.Jobs[f.role]), Row("때", $"{(f.map == 1 ? "한낮" : f.night ? "달밤" : "아침")}   {Weather.Names[f.sky]}"), Row("조건", $"<color=#F5BD61>{rule.name}</color>   {rule.text}"), new("난이도", () => $"‹  {Flow.Levels[Flow.Data.level]}  ›", d => { Flow.Data.level = (Flow.Data.level + d + 3) % 3; Flow.Write(); }), best, new("뒤로", () => menu.Back()) };
        }

        /// 버티기를 고르는 자리
        List<Menu.Item> Endure()
        {
            int Gun() => Mathf.Min(3, job); var best = new Menu.Item("", null) { dim = true }; best.text = () => { string key = new Flow.Fight { map = map, night = Dark, stand = true }.Key; int n = Flow.Chosen(key); return n > 0 ? $"<size=28>최고 기록   {n:N0}점   막아 낸 공격 {Flow.Chosen(key + "w")}번</size>" : "<size=28>아직 기록이 없다</size>"; };
            return new List<Menu.Item> { new("자리로 간다", () => Flow.Skirmish(map, Gun(), Dark, true)), new("싸움터", () => $"‹  {Flow.Grounds[map].name}  ›", d => map = (map + d + Flow.Grounds.Length) % Flow.Grounds.Length), new("무기", () => $"‹  {Flow.Jobs[Gun()]}  ›", d => job = (Gun() + d + 4) % 4), new("때", () => Flow.Grounds[map].when < 0 ? $"‹  {(dark ? "달밤" : "아침")}  ›" : Dark ? "달밤" : "한낮", _ => { if (Flow.Grounds[map].when < 0) dark = !dark; }), new("날씨", () => $"‹  {Weather.Names[Mathf.Clamp(Flow.Sky, 0, 2)]}  ›", d => Flow.Sky = (Flow.Sky + d + 3) % 3), new("난이도", () => $"‹  {Flow.Levels[Flow.Data.level]}  ›", d => { Flow.Data.level = (Flow.Data.level + d + 3) % 3; Flow.Write(); }), best, new("뒤로", () => menu.Back()) };
        }

        void Update()
        {
            if (!rig.inputs.simulated && Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) menu.Back(); float t = Time.time - born; name1.enabled = name2.enabled = !menu.Raised; if (name1.fontSize != (Lang.English ? 118 : 148)) { name1.fontSize = Lang.English ? 118 : 148; name2.text = Lang.English ? "귀 가" : "T H E   W A Y   H O M E"; }
            if (t > nextFlare) { nextFlare = t + Random.Range(11f, 19f); Flare.Launch(Field.I.On(Random.Range(-90f, 80f), Random.Range(-40f, 40f))); }
        }

        void LateUpdate()
        {
            // 아주 천천히 다가갔다 물러난다
            float t = Time.time - born, k = .5f - .5f * Mathf.Cos(t * Mathf.PI / 48f); float N(float speed, float row) => Mathf.PerlinNoise(t * speed, row) - .5f; Vector3 at = Vector3.Lerp(Field.I.On(Stand.x - 2.1f, Stand.y - 5.8f, 1.9f), Field.I.On(Stand.x - 1.55f, Stand.y - 4.3f, 2.05f), k) + new Vector3(N(.21f, 1f), N(.18f, 2f), 0) * .12f, look = Vector3.Lerp(Field.I.On(-34f, -70f, 5.5f), Field.I.On(-30f, -60f, 3.5f), k);
            var cam = rig.controller.cam; cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at) * Quaternion.Euler(N(.31f, 5f) * .5f, N(.27f, 6f) * .6f, N(.2f, 7f) * .4f)); cam.fieldOfView = 38f;
        }
    }
}
