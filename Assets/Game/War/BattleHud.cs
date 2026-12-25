using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>시험 전투의 화면 정보: 양편의 남은 병력, 전선의 자리, 내가 쓰러뜨린 수, 고른 무기, 저격 조준경.</summary>
    public class BattleHud : MonoBehaviour
    {
        static readonly Color Paper = new Color(.93f, .91f, .85f), Dim = new Color(.93f, .91f, .85f, .62f), Blue = new Color(.42f, .70f, .95f), Red = new Color(.90f, .33f, .22f), Amber = new Color(.96f, .70f, .30f);
        Text ours, theirs, kills, note; Image warnBack; bool spotted; Text[] roles; Image ourBar, theirBar, sign, halo; Image[] marks; RectTransform front, point; CanvasGroup pointer; Plate whereBack; Text[] tags; RectTransform bomb; Text bombText; Text where, ammo; CanvasGroup scope; float mark, noteUntil; RectTransform[] steel; Text[] steelText; Image[] steelSign; Text warn, strike, pouch, optic; Image breath; CanvasGroup breathOn;

        void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -1; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            Scope(); var top = new Vector2(.5f, 1); Plate.Area(transform, "바탕", top, new Vector2(0, -22), new Vector2(800, 118), .5f);
            UiKit.Shadowed(UiKit.Label(transform, "아군 이름", top, new Vector2(-300, -36), new Vector2(160, 34), 24, TextAnchor.MiddleLeft, Dim)).text = "아군" + Operation.I.Count.tag; UiKit.Shadowed(UiKit.Label(transform, "적 이름", top, new Vector2(300, -36), new Vector2(160, 34), 24, TextAnchor.MiddleRight, Dim)).text = "적" + Operation.I.Count.tag;
            ours = UiKit.Shadowed(UiKit.Label(transform, "아군", top, new Vector2(-116, -32), new Vector2(200, 46), 40, TextAnchor.MiddleRight, Paper)); theirs = UiKit.Shadowed(UiKit.Label(transform, "적", top, new Vector2(116, -32), new Vector2(200, 46), 40, TextAnchor.MiddleLeft, Paper));
            Color back = new Color(0, 0, 0, .5f); var a = UiKit.Box(transform, "아군 바탕", top, new Vector2(-186, -84), new Vector2(340, 10), back); ourBar = UiKit.Box(a.transform, "아군 막대", new Vector2(1, .5f), Vector2.zero, new Vector2(340, 10), Blue); var b = UiKit.Box(transform, "적 바탕", top, new Vector2(186, -84), new Vector2(340, 10), back); theirBar = UiKit.Box(b.transform, "적 막대", new Vector2(0, .5f), Vector2.zero, new Vector2(340, 10), Red);
            var line = UiKit.Box(transform, "전선", top, new Vector2(0, -108), new Vector2(712, 4), back); front = UiKit.Box(line.transform, "전선 자리", new Vector2(.5f, .5f), Vector2.zero, new Vector2(6, 18), Paper).rectTransform; var c = new Vector2(.5f, .5f);
            // 고비 세 곳의 자리: 넘으면 밝아진다
            var plan = Operation.I.Phases; low = plan[0].hold - 6f; high = Mathf.Max(plan[^1].target.y + 12f, plan[0].hold + 60f); marks = new Image[plan.Length]; for (int i = 0; i < marks.Length; i++) { marks[i] = UiKit.Box(line.transform, "고비", c, new Vector2(Bar(plan[i].target.y + (i > 0 && plan[i].task == Operation.Task.Defend && Mathf.Abs(plan[i].target.y - plan[i - 1].target.y) < 6f ? 8f : 0f)), 0), new Vector2(13, 13), Dim); marks[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45); }
            // 갈 곳을 가리키는 표시와 거리, 푼 정도
            point = UiKit.Rect(transform, "갈 곳", Vector2.zero, Vector2.zero, new Vector2(10, 10)); pointer = point.gameObject.AddComponent<CanvasGroup>(); sign = UiKit.Box(point, "마름모", c, Vector2.zero, new Vector2(15, 15), Amber); sign.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); where = UiKit.Shadowed(UiKit.Label(point, "거리", c, new Vector2(0, -30), new Vector2(420, 36), 25, TextAnchor.MiddleCenter, Paper)); where.horizontalOverflow = HorizontalWrapMode.Overflow; whereBack = new Plate(where, .55f);
            var under = UiKit.Box(point, "바탕", c, new Vector2(0, -56), new Vector2(120, 6), back); halo = UiKit.Box(under.transform, "푼 정도", new Vector2(0, .5f), Vector2.zero, new Vector2(0, 6), Amber);
            tags = new Text[Mates.Names.Length]; for (int i = 0; i < tags.Length; i++) { tags[i] = UiKit.Shadowed(UiKit.Label(transform, "이름표", Vector2.zero, Vector2.zero, new Vector2(240, 28), 20, TextAnchor.MiddleCenter, Blue)); tags[i].text = Mates.Names[i]; tags[i].rectTransform.pivot = c; }
            hurt = UiKit.Rect(transform, "다친 사람", Vector2.zero, Vector2.zero, new Vector2(10, 10)); hurtSign = UiKit.Box(hurt, "마름모", c, Vector2.zero, new Vector2(15, 15), Aid); hurtSign.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); hurtText = UiKit.Shadowed(UiKit.Label(hurt, "글", c, new Vector2(0, 28), new Vector2(420, 34), 23, TextAnchor.MiddleCenter, Aid)); hurt.gameObject.SetActive(false);
            bomb = UiKit.Rect(transform, "수류탄", Vector2.zero, Vector2.zero, new Vector2(10, 10)); var danger = UiKit.Box(bomb, "마름모", c, Vector2.zero, new Vector2(22, 22), Red); danger.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); bombText = UiKit.Shadowed(UiKit.Label(bomb, "글", c, new Vector2(0, 32), new Vector2(300, 36), 28, TextAnchor.MiddleCenter, Red)); bomb.gameObject.SetActive(false);
            steel = new RectTransform[6]; steelText = new Text[6]; steelSign = new Image[6]; for (int i = 0; i < 6; i++) { steel[i] = UiKit.Rect(transform, "전차", Vector2.zero, Vector2.zero, new Vector2(10, 10)); steelSign[i] = UiKit.Box(steel[i], "마름모", c, Vector2.zero, new Vector2(12, 12), Red); steelSign[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45); steelText[i] = UiKit.Shadowed(UiKit.Label(steel[i], "글", c, new Vector2(0, 24), new Vector2(320, 30), 21, TextAnchor.MiddleCenter, Red)); steel[i].gameObject.SetActive(false); }
            warnBack = UiKit.Box(transform, "경고 바탕", c, new Vector2(0, -170), new Vector2(620, 58), new Color(.03f, .03f, .035f, .66f)); warnBack.enabled = false; warn = UiKit.Shadowed(UiKit.Label(transform, "경고", c, new Vector2(0, -170), new Vector2(900, 48), 34, TextAnchor.MiddleCenter, Red)); strike = UiKit.Shadowed(UiKit.Label(transform, "포격", new Vector2(1, 0), new Vector2(-60, 208 + Roles.I.roles.Length * 38 + 6), new Vector2(700, 36), 24, TextAnchor.MiddleRight, Dim)); pouch = UiKit.Shadowed(UiKit.Label(transform, "수류탄 수", new Vector2(1, 0), new Vector2(-60, 208 + Roles.I.roles.Length * 38 + 42), new Vector2(420, 36), 24, TextAnchor.MiddleRight, Dim));
            ammo = UiKit.Shadowed(UiKit.Label(transform, "보급", new Vector2(.5f, 0), new Vector2(0, 210), new Vector2(700, 34), 24, TextAnchor.MiddleCenter, Amber));
            kills = UiKit.Shadowed(UiKit.Label(transform, "처치", Vector2.one, new Vector2(-60, -44), new Vector2(620, 60), 40, TextAnchor.MiddleRight, Paper)); kills.supportRichText = true; note = UiKit.Shadowed(UiKit.Label(transform, "안내", top, new Vector2(0, -150), new Vector2(1100, 40), 28, TextAnchor.MiddleCenter, Amber));
            var all = Roles.I.roles; roles = new Text[all.Length]; for (int i = 0; i < all.Length; i++) roles[i] = UiKit.Shadowed(UiKit.Label(transform, "무기 " + all[i].name, new Vector2(1, 0), new Vector2(-60, 208 + (all.Length - 1 - i) * 38), new Vector2(260, 36), 26, TextAnchor.MiddleRight, Dim)); Roles.I.Changed += Choose; Choose();
            // 레이더의 지도는 미션 1의 것이라 이 싸움터에서는 감춘다
            Hud.Words = Words;
            foreach (var r in FindAnyObjectByType<Hud>().GetComponentsInChildren<RectTransform>(true)) if (r.name == "레이더") r.gameObject.SetActive(false);
            Battle.I.TankHurt += (t, dead) => { mark = 1; SoundBank.Play2D(SoundId.HitHead, .5f); Tell(dead ? $"{t.Label}를 멈췄다. 포격 요청이 하나 늘었다" : "명중! 한 발 더 쏘면 멈춘다", 4f); };
            Battle.I.PlayerKill += _ => { mark = 1; if (Battle.I.Kills % 8 == 0 && Operation.I.Push < 1f) Tell("곁의 분대가 힘을 얻어 앞으로 나아간다", 3.5f); };
        }

        float low = -90f, high = 150f; float Bar(float z) => Mathf.Clamp(Mathf.InverseLerp(low, high, z), 0, 1) * 700f - 350f;
        public void Tell(string text, float seconds) { note.text = text; noteUntil = Time.time + seconds; }
        void Choose() { for (int i = 0; i < roles.Length; i++) { bool on = i == Roles.I.Current; roles[i].text = $"{Roles.I.roles[i].name}   {i + 1}"; roles[i].color = on ? Paper : new Color(Dim.r, Dim.g, Dim.b, .42f); roles[i].fontSize = on ? 30 : 24; } }

        /// 조준경: 가운데만 뚫린 검은 막과 십자선
        void Scope()
        {
            var root = UiKit.Rect(transform, "조준경", Vector2.zero, Vector2.zero, Vector2.zero); root.anchorMax = Vector2.one; scope = root.gameObject.AddComponent<CanvasGroup>(); scope.alpha = 0; const int N = 512; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float r = new Vector2(x + .5f - N / 2, y + .5f - N / 2).magnitude / (N / 2); px[y * N + x] = new Color32(3, 3, 4, (byte)(255 * Mathf.Clamp01(Mathf.SmoothStep(0, 1, (r - .80f) / .16f) * .55f + Mathf.Clamp01((r - .955f) * 60f)))); } tex.SetPixels32(px); tex.Apply();
            var mid = new Vector2(.5f, .5f); UiKit.Box(root, "구멍", mid, Vector2.zero, new Vector2(1080, 1080), Color.white).sprite = Sprite.Create(tex, new Rect(0, 0, N, N), mid); Color ink = new Color(.02f, .02f, .02f, .92f);
            UiKit.Box(root, "왼쪽 막", mid, new Vector2(-540 - 700, 0), new Vector2(1402, 1100), new Color32(3, 3, 4, 255)); UiKit.Box(root, "오른쪽 막", mid, new Vector2(540 + 700, 0), new Vector2(1402, 1100), new Color32(3, 3, 4, 255));
            foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.down, Vector2.up }) { bool flat = d.x != 0; UiKit.Box(root, "가는 선", mid, d * 100, flat ? new Vector2(180, 1.6f) : new Vector2(1.6f, 180), ink); if (d != Vector2.up) UiKit.Box(root, "굵은 선", mid, d * 355, flat ? new Vector2(330, 5) : new Vector2(5, 330), ink); }
            for (int k = 1; k <= 4; k++) UiKit.Box(root, "눈금", mid, new Vector2(0, -k * 38), new Vector2(22 - k * 2, 1.6f), ink); for (int k = 1; k <= 4; k++) foreach (int s in new[] { -1, 1 }) UiKit.Box(root, "눈금", mid, new Vector2(s * k * 38, 0), new Vector2(1.6f, 12), ink); UiKit.Box(root, "가운데 점", mid, Vector2.zero, new Vector2(4, 4), new Color(.85f, .10f, .05f, .95f));
            optic = UiKit.Label(root, "배율", mid, new Vector2(250, -205), new Vector2(360, 30), 20, TextAnchor.MiddleCenter, new Color(.80f, .78f, .70f, .95f)); optic = UiKit.Shadowed(optic); var tray = UiKit.Box(root, "숨 바탕", mid, new Vector2(250, -230), new Vector2(180, 5), new Color(0, 0, 0, .6f)); breathOn = tray.gameObject.AddComponent<CanvasGroup>(); breath = UiKit.Box(tray.transform, "숨", new Vector2(0, .5f), Vector2.zero, new Vector2(180, 5), new Color(.85f, .82f, .72f));
        }

        void LateUpdate()
        {
            var w = Battle.I; if (w == null) return; var (_, a, b, full, most) = Operation.I.Count; if (Time.frameCount % 6 == 0) { ours.text = a.ToString("N0"); theirs.text = b.ToString("N0"); }
            ourBar.rectTransform.sizeDelta = new Vector2(340 * a / full, 10); theirBar.rectTransform.sizeDelta = new Vector2(340 * b / most, 10); front.anchoredPosition = new Vector2(Mathf.Lerp(front.anchoredPosition.x, Bar((w.line.x + Mathf.Min(w.line.y, w.line.x + 60f)) * .5f), .02f), 0); Guide();
            mark = Mathf.MoveTowards(mark, 0, Time.deltaTime * 1.5f); if (Time.frameCount % 5 == 0) kills.text = Operation.I.Corner; kills.color = Color.Lerp(new Color(Dim.r, Dim.g, Dim.b, .88f), new Color(1f, .74f, .36f), mark); kills.transform.localScale = Vector3.one * (1f + mark * .16f);
            Scoping(); Hurt(); Dangers(); GetComponent<Canvas>().enabled = !Cinema.Playing && GameSession.Instance.Phase != SessionPhase.Complete; note.enabled = Time.time < noteUntil && GameSession.IsPlaying;
        }

        RectTransform hurt; Text hurtText; Image hurtSign; static readonly Color Aid = new Color(.58f, .90f, .62f);
        /// 쓰러진 건우와, 끌고 갈 하람의 자리
        /// 자막이 놓이는 높이. 표시는 이보다 위에 둔다
        const float Low = 330f; Vector2 pointerAt;
        void Hurt()
        {
            var r = Operation.I.Rescue; var sign = Operation.I.Sign; var rig = Operation.I.rig; bool aid = r != null && r.Open, on = (aid || sign.on != null) && GameSession.IsPlaying && (!rig.Held || Away) && !Roles.I.Scoped; Vector3 spot = aid ? r.Mark : sign.at; if (hurt.gameObject.activeSelf != on) hurt.gameObject.SetActive(on); if (!on) return; var size = ((RectTransform)transform).rect.size; Vector3 v = rig.controller.cam.WorldToViewportPoint(spot); Vector2 at = new((v.x - .5f) * size.x, (v.y - .5f) * size.y); if (v.z < 0) at = new Vector2(-at.x, -size.y);
            hurt.anchoredPosition = new Vector2(Mathf.Clamp(at.x, 170f - size.x * .5f, size.x * .5f - 170f), Mathf.Clamp(at.y, Low - size.y * .5f, size.y * .5f - 230f)) + size * .5f; { Vector2 gap = hurt.anchoredPosition - pointerAt; if (pointer.alpha > .05f && Mathf.Abs(gap.x) < 210f && Mathf.Abs(gap.y) < 62f) hurt.anchoredPosition = new Vector2(hurt.anchoredPosition.x, pointerAt.y + (gap.y < 0 && pointerAt.y > Low + 80f ? -66f : 66f)); } float d = Vector3.Distance(spot, rig.EyePosition); hurtText.text = !aid ? $"{sign.on}  {d:0} m" : r.Now == Rescue.State.Dragged ? $"하람에게  {d:0} m" : $"건우  {d:0} m"; float a = aid && r.Now == Rescue.State.Dragged ? 1f : .75f + .25f * Mathf.Sin(Time.time * 5f); hurtText.color = hurtSign.color = new Color(Aid.r, Aid.g, Aid.b, a);
        }

        void Scoping()
        {
            var r = Roles.I; scope.alpha = r.Scoped ? 1 : 0; if (!r.Scoped) return; optic.text = r.Holding ? "숨을 참는 중" : $"{r.Zoom:0.#}배  [휠]      숨 참기 [Shift]"; breathOn.alpha = r.Breath < .995f ? 1 : 0; breath.rectTransform.sizeDelta = new Vector2(180 * r.Breath, 5); float s = 1f + .02f * Mathf.Clamp01(1f - (PlayerRig.Instance.weapon.Aim01 - PlayerController.ScopeAt) * 12f); scope.transform.localScale = Vector3.one * s;
        }

        /// 전차나 드론의 눈으로 보고 있는가
        static bool Away => Ride.On || Drones.Flying;
        /// 적 전차의 자리, 나를 겨누는 전차와 떨어지는 포탄의 경고, 남은 포격
        void Dangers()
        {
            var m = Operation.I; var rig = m.rig; var cam = rig.controller.cam; var size = ((RectTransform)transform).rect.size; bool on = m.Fighting && GameSession.IsPlaying && (!rig.Held || Away); float threat = 0f; int k = 0; foreach (var t in Tank.All)
            {
                if (t.team == 0 || t.Dead) continue; threat = Mathf.Max(threat, t.Threat); if (!on || k >= steel.Length) continue; Vector3 p = t.transform.position + Vector3.up * 3.6f, v = cam.WorldToViewportPoint(p); float d = Vector3.Distance(p, rig.EyePosition); bool aims = t.Threat > .1f; if (v.z < 0 || d > (aims ? 400f : 175f * (1f - .6f * Weather.Murk)) || v.x < .02f || v.x > .98f || v.y < .04f || v.y > .92f) continue;
                steel[k].gameObject.SetActive(true); steel[k].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); Color c = aims ? Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 4f, 1f)) : new Color(Red.r, Red.g, Red.b, .8f); steelSign[k].color = steelText[k].color = c; steelText[k].text = $"{t.Label}  {d:0} m{(t.Armor < 60f ? "  한 발 더" : "")}"; k++;
            }
            spotted = false; if (m.Marksmen != null && on && m.Here.task == Operation.Task.Hunt) for (int i = 0; i < Marksmen.Count && k < steel.Length; i++)
            {
                // 반짝인 저격수의 자리: 겨누는 동안과 그 뒤 몇 초만 보인다
                if (!m.Marksmen.Shown(i, out Vector3 p, out bool aims)) continue; Vector3 v = cam.WorldToViewportPoint(p); if (v.z < 0 || v.x < .02f || v.x > .98f || v.y < .04f || v.y > .92f) continue; spotted = true; steel[k].gameObject.SetActive(true); steel[k].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); Color c = aims ? Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 5f, 1f)) : new Color(Red.r, Red.g, Red.b, .6f); steelSign[k].color = steelText[k].color = c; steelText[k].text = $"저격수  {Vector3.Distance(p, rig.EyePosition):0} m"; k++;
            }
            if (Officer.I != null && on && k < steel.Length && Officer.I.Marked(out Vector3 chief)) { Vector3 v = cam.WorldToViewportPoint(chief); if (v.z > 0 && v.x > .02f && v.x < .98f && v.y > .04f && v.y < .92f) { steel[k].gameObject.SetActive(true); steel[k].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); steelSign[k].color = steelText[k].color = new Color(Amber.r, Amber.g, Amber.b, .9f); steelText[k].text = $"지휘관  {Vector3.Distance(chief, rig.EyePosition):0} m"; k++; } }
            var air = Drones.I; if (air != null && on && !Drones.Flying) for (int i = 0; i < air.Marks && k < steel.Length; i++) { if (!air.Marked(i, out Vector3 p, out string label, out bool hot)) continue; Vector3 v = cam.WorldToViewportPoint(p); if (v.z < 0 || v.x < .02f || v.x > .98f || v.y < .04f || v.y > .95f) continue; steel[k].gameObject.SetActive(true); steel[k].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); steelSign[k].color = steelText[k].color = hot ? Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 5f, 1f)) : new Color(Amber.r, Amber.g, Amber.b, .8f); steelText[k].text = label; k++; }
            float scope = m.Marksmen != null && on ? m.Marksmen.Threat : 0f; for (; k < steel.Length; k++) if (steel[k].gameObject.activeSelf) steel[k].gameObject.SetActive(false); var g = Battle.I.guns; for (int i = 0; i < roles.Length; i++) roles[i].enabled = !Away; string say = !on || !rig.CanAct && !Ride.On ? "" : Ride.On ? (threat > .12f ? "적 전차가 우리를 겨눈다   움직이면 덜 맞는다" : "") : air != null && air.Danger > .2f ? "자폭 드론이 온다   쏘거나 숨기" : g != null && g.Danger > .25f && !rig.controller.IsProne ? "포탄이 떨어진다   [Z] 엎드리기" : threat > .12f ? "포신이 이쪽을 겨눈다   뛰어서 피하기" : scope > .05f ? "저격수가 겨눈다   숨거나 뛰기" : air != null && air.Watched > .3f ? "정찰 드론이 보고 있다   숨거나 떨어뜨리기" : ""; warn.text = say; warnBack.enabled = say != ""; if (say != "") warnBack.rectTransform.sizeDelta = new Vector2(warn.preferredWidth + 56f, 58); if (say != "") { warn.color = Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 3f, 1f) * .7f); }
            pouch.text = !on || Away ? "" : $"5  수류탄 {Roles.I.Grenades}   [G]"; pouch.color = Roles.I.Grenades > 0 ? Paper : Dim;
            strike.text = g == null || !on || Away ? "" : g.Wait > 0f ? $"포격  다시 겨누는 중 {g.Wait:0}" : g.Calls > 0 ? $"포격 요청 {g.Calls}번   [T]" : ""; if (air != null && on && !Away && (air.Left > 0 || air.Wait > 0f)) strike.text = (air.Wait > 0f ? $"드론  배터리 가는 중 {air.Wait:0}" : $"드론 {air.Left}대   [V]") + (strike.text == "" ? "" : "      " + strike.text); strike.color = g != null && g.Calls > 0 && g.Wait <= 0f ? Paper : Dim;
        }

        /// 갈 곳의 방향과 거리. 화면 밖이면 가장자리에 붙는다. 기관총이 나를 노리면 붉어진다
        void Guide()
        {
            var m = Operation.I; var rig = m.rig; for (int i = 0; i < marks.Length; i++) marks[i].color = i == m.Risk ? Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 2.4f, 1f)) : i < m.Passed ? Paper : i == m.Passed ? Amber : new Color(Dim.r, Dim.g, Dim.b, .4f);
            bool on = m.Fighting && GameSession.IsPlaying && (!rig.Held || Away); var cam = rig.controller.cam; Vector3 to = m.Last ?? m.Target, v = cam.WorldToViewportPoint(to); var size = ((RectTransform)transform).rect.size; Vector2 at = new((v.x - .5f) * size.x, (v.y - .5f) * size.y); if (v.z < 0) at = new Vector2(-at.x, -size.y); Vector2 most = new(size.x * .5f - Mathf.Max(130f, where.preferredWidth * .5f + 50f), size.y * .5f - 190f); bool out_ = v.z < 0 || Mathf.Abs(at.x) > most.x || Mathf.Abs(at.y) > most.y; at = new(Mathf.Clamp(at.x, -most.x, most.x), Mathf.Clamp(at.y, Low - size.y * .5f, most.y)); if (at.x > size.x * .5f - 460f && at.y < 490f - size.y * .5f) at.y = 490f - size.y * .5f; /* 오른쪽 아래의 무기와 탄약을 가리지 않는다 */ if (m.Inside && m.Last == null) at = new(0, size.y * .5f - 215f); point.anchoredPosition = pointerAt = at + size * .5f;
            Names(cam, size); Vector3 d = to - rig.transform.position; d.y = 0; bool hot = m.Hot; float want = !on || spotted ? 0 : m.Inside ? 1f : Mathf.Lerp(hot ? 1f : .85f, hot ? .8f : .35f, rig.weapon.Aim01); pointer.alpha = Mathf.MoveTowards(pointer.alpha, want, Time.deltaTime * 4f);
            sign.color = hot ? Color.Lerp(Red, Amber, Mathf.PingPong(Time.time * 4f, 1f) * .5f) : m.Contested || m.Risk >= 0 ? Red : Amber; where.text = m.Told != null ? m.Told : m.Last != null ? $"남은 적 {m.LastFew}명   {d.magnitude:0} m" : m.Contested ? "적이 남아 있다" : m.Inside ? m.Here.holding : m.Here.task == Operation.Task.Nest && m.Nest.Down ? "제압 중. 아군이 붙는다" : m.Here.task == Operation.Task.Hunt ? $"저격수 {m.Marksmen.Left}명 남음   {d.magnitude:0} m" : $"{m.Name}   {d.magnitude:0} m";
            whereBack.Follow(); halo.rectTransform.sizeDelta = new Vector2(120f * m.Progress, 6); halo.transform.parent.gameObject.SetActive(m.Progress > .01f);
            // 탄이 모자라면 가까운 보급 상자를 알려 준다
            var box = Supply.Closest(rig.transform.position); float far = box == null ? 0 : Vector3.Distance(box.transform.position, rig.transform.position); var r = Roles.I.roles[Mathf.Max(0, Roles.I.Current)]; bool low = rig.weapon.TotalRounds < (r.reserve + r.magazine) * .30f; Depots(on && !Away, low || Roles.I.Grenades == 0); ammo.text = on && !Away && low && far > 6f ? $"탄이 얼마 없다. 보급 상자까지 {far:0} m {Side(box.transform.position, rig)}" : "";
        }
        /// 열린 보급 상자의 자리. 늘 옅게 보이고, 탄이나 수류탄이 모자라면 밝아진다
        readonly Supply[] boxes = new Supply[2]; readonly RectTransform[] depot = new RectTransform[2]; readonly Text[] depotText = new Text[2]; readonly CanvasGroup[] depotShow = new CanvasGroup[2]; static readonly Color Stock = new(.55f, .86f, .52f);
        void Depots(bool on, bool low)
        {
            var rig = Operation.I.rig; var cam = rig.controller.cam; var size = ((RectTransform)transform).rect.size; int n = on ? Supply.Around(rig.transform.position, boxes, low ? 220f : 130f) : 0; for (int i = 0; i < 2; i++)
            {
                if (depot[i] == null) { if (i >= n) continue; var c = new Vector2(.5f, .5f); depot[i] = UiKit.Rect(transform, "보급 자리", Vector2.zero, Vector2.zero, new Vector2(10, 10)); depotShow[i] = depot[i].gameObject.AddComponent<CanvasGroup>(); UiKit.Box(depot[i], "테", c, Vector2.zero, new Vector2(24, 20), new Color(0, 0, 0, .6f)); UiKit.Box(depot[i], "상자", c, Vector2.zero, new Vector2(20, 16), Stock); UiKit.Box(depot[i], "띠", c, Vector2.zero, new Vector2(4, 16), new Color(.1f, .14f, .1f)); depotText[i] = UiKit.Shadowed(UiKit.Label(depot[i], "글", c, new Vector2(0, -25), new Vector2(300, 30), 20, TextAnchor.MiddleCenter, Stock)); }
                bool show = i < n; if (show) { Vector3 at = boxes[i].transform.position + Vector3.up * 1.5f, v = cam.WorldToViewportPoint(at); float d = Vector3.Distance(at, rig.EyePosition); show = v.z > .3f && d > 3f && v.x > .02f && v.x < .98f && v.y > .06f && v.y < .94f; if (show) { depot[i].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); depotText[i].text = $"보급  {d:0} m"; depotShow[i].alpha = (low ? 1f : .85f) * (1f - rig.weapon.Aim01 * .75f); } }
                if (depot[i].gameObject.activeSelf != show) depot[i].gameObject.SetActive(show);
            }
        }
        /// 3분대의 이름표와 떨어진 수류탄
        void Names(Camera cam, Vector2 size)
        {
            var m = Operation.I; bool on = GameSession.IsPlaying && !Roles.I.Scoped; for (int i = 0; i < tags.Length; i++)
            {
                var man = Battle.I.Men[m.Mates.First + i]; Vector3 head = Field.I.On(man.pos.x, man.pos.y, man.speed > .5f || man.kneel == 0 ? 2.05f : man.kneel == 1 ? 1.55f : .95f), v = cam.WorldToViewportPoint(head); bool show = on && man.size > 0f && v.z > .5f && v.z < 32f && v.x > .02f && v.x < .98f && v.y > .05f && v.y < .95f; tags[i].enabled = show; if (!show) continue; tags[i].rectTransform.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); tags[i].color = new Color(Blue.r, Blue.g, Blue.b, Mathf.Clamp01((32f - v.z) / 14f) * .85f * (1f - m.rig.weapon.Aim01 * .7f));
            }
            Post_(cam, size, on); var g = Grenade.Live; float d = g == null ? 99f : Vector3.Distance(g.transform.position, m.rig.transform.position); bool near = g != null && d < 13f && GameSession.IsPlaying; if (bomb.gameObject.activeSelf != near) bomb.gameObject.SetActive(near); if (!near) return;
            Vector3 p = cam.WorldToViewportPoint(g.transform.position); Vector2 at = new((p.x - .5f) * size.x, (p.y - .5f) * size.y), most = new(size.x * .5f - 160f, size.y * .5f - 200f); if (p.z < 0) at = new Vector2(-at.x, -size.y); bomb.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -most.x, most.x), Mathf.Clamp(at.y, -most.y, most.y)) + size * .5f; bombText.text = $"수류탄  {d:0} m"; bomb.localScale = Vector3.one * (1f + .18f * Mathf.PingPong(Time.time * 5f, 1f));
        }
        /// 보내 둔 분대의 자리
        RectTransform post; Text postText;
        void Post_(Camera cam, Vector2 size, bool on)
        {
            var m = Operation.I; var at = m.Mates.Post; on &= at != null && m.Fighting && !Away; if (post == null) { if (!on) return; var c = new Vector2(.5f, .5f); post = UiKit.Rect(transform, "분대의 자리", Vector2.zero, Vector2.zero, new Vector2(10, 10)); UiKit.Box(post, "마름모", c, Vector2.zero, new Vector2(13, 13), Blue).rectTransform.localRotation = Quaternion.Euler(0, 0, 45); postText = UiKit.Shadowed(UiKit.Label(post, "글", c, new Vector2(0, 27), new Vector2(420, 32), 21, TextAnchor.MiddleCenter, Blue)); }
            Vector3 v = on ? cam.WorldToViewportPoint(at.Value + Vector3.up * 1.6f) : default; on &= v.z > 0f && v.x > .02f && v.x < .98f && v.y > .04f && v.y < .92f; if (post.gameObject.activeSelf != on) post.gameObject.SetActive(on); if (!on) return; post.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); postText.text = $"3분대  {Vector3.Distance(at.Value, m.rig.transform.position):0} m      [X] 부르기";
        }
        static string Side(Vector3 p, PlayerRig rig) { Vector3 d = p - rig.transform.position; float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(rig.controller.cam.transform.forward, Vector3.up), Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up); return Mathf.Abs(a) < 35 ? "앞쪽" : Mathf.Abs(a) > 140 ? "뒤쪽" : a < 0 ? "왼쪽" : "오른쪽"; }

        /// 쓰러졌을 때와 끝났을 때의 글
        (string, string) Words(SessionPhase phase)
        {
            var m = Operation.I; if (phase == SessionPhase.Dead) return m.Fallen; return m.Words;
        }
    }
}
