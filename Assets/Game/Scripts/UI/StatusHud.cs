using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 체력, 탄창, 레이더. F2로 켜고 끈다.
    /// 레이더에는 플레이어가 눈으로 봤거나 총을 쏜 적만 몇 초 동안 나온다. 숨어 있는 적은 나오지 않는다.
    /// </summary>
    public class StatusHud : MonoBehaviour
    {
        const string Pref = "wayhome.status";
        const float Radius = 112f, Range = 38f, Scale = Radius / Range;   // 반지름(화면), 반지름(m)
        const float Remember = 4f, SightDistance = 45f, AimedSightDistance = 80f;
        const int MagazineSlots = 5;

        static readonly Vector2 Mid = new Vector2(.5f, .5f);
        static readonly Color Paper = new Color(.93f, .91f, .85f), Dim = new Color(.93f, .91f, .85f, .62f), Back = new Color(0, 0, 0, .5f);
        static readonly Color Amber = new Color(.96f, .70f, .30f), Red = new Color(.92f, .27f, .18f), Me = new Color(.45f, .80f, 1f);

        class Contact { public Vector3 position; public float time; }

        PlayerRig rig;
        PhoneView phone;
        GameObject content, ammoPanel;
        readonly List<Texture2D> textures = new List<Texture2D>();

        Image healthBar, healthTrail;
        Text healthText, bandageText;
        Text rounds, magazines, ammoNote;
        readonly Image[] slots = new Image[MagazineSlots], slotBacks = new Image[MagazineSlots];
        RectTransform turn, goal, compass, north;
        RawImage map;
        Image view;
        Sprite dotSprite;
        readonly List<Image> dots = new List<Image>();
        readonly Dictionary<EnemyAI, Contact> contacts = new Dictionary<EnemyAI, Contact>();
        readonly List<EnemyAI> gone = new List<EnemyAI>();
        float trail = 1f, nextLook;
        int shownHealth = -1, shownBandages = -1, shownRounds = -1, shownReserve = -1;

        public bool Shown { get; private set; }
        public string RoundsText => rounds.text;
        public string HealthText => healthText.text;
        /// <summary>레이더가 지금 이 적을 표시하는가.</summary>
        public bool Knows(EnemyAI enemy) => contacts.ContainsKey(enemy);

        public static StatusHud Create(Transform parent, PlayerRig rig)
        {
            var root = UiKit.Rect(parent, "상태 표시", Vector2.zero, Vector2.zero, Vector2.zero);
            root.anchorMax = Vector2.one;
            root.gameObject.AddComponent<Canvas>();   // 매 프레임 움직이므로 다른 글자와 따로 그린다
            var hud = root.gameObject.AddComponent<StatusHud>();
            hud.rig = rig;
            hud.Build(root);
            hud.Show(PlayerPrefs.GetInt(Pref, 1) == 1);
            return hud;
        }

        public void Show(bool on) { Shown = on; }
        /// <summary>길이 바뀌었을 때 레이더의 지도를 새로 그린다.</summary>
        public void Resurvey() { if (map != null) map.enabled = false; }

        // ---------- 만들기 ----------
        void Build(RectTransform root)
        {
            var c = UiKit.Rect(root, "내용", Vector2.zero, Vector2.zero, Vector2.zero);
            c.anchorMax = Vector2.one;
            content = c.gameObject;
            BuildHealth(c);
            var a = UiKit.Rect(c, "탄약 칸", Vector2.zero, Vector2.zero, Vector2.zero);
            a.anchorMax = Vector2.one; ammoPanel = a.gameObject;
            BuildAmmo(a);
            BuildRadar(c);
        }

        void BuildHealth(Transform t)
        {
            Vector2 corner = Vector2.zero;
            Plate.Area(t, "체력 칸 바탕", corner, new Vector2(34, 28), new Vector2(332, 108), .5f);
            UiKit.Shadowed(UiKit.Label(t, "체력 이름", corner, new Vector2(60, 74), new Vector2(70, 34), 24, TextAnchor.LowerLeft, Dim)).text = "체력";
            healthText = UiKit.Shadowed(UiKit.Label(t, "체력 값", corner, new Vector2(118, 68), new Vector2(120, 50), 42, TextAnchor.LowerLeft, Paper));
            bandageText = UiKit.Shadowed(UiKit.Label(t, "붕대", corner, new Vector2(190, 74), new Vector2(150, 34), 24, TextAnchor.LowerRight, Dim));
            var back = UiKit.Box(t, "체력 바탕", corner, new Vector2(60, 50), new Vector2(280, 12), Back);
            healthTrail = UiKit.Box(back.transform, "줄어든 만큼", new Vector2(0, .5f), Vector2.zero, new Vector2(280, 12), new Color(.75f, .20f, .14f, .8f));
            healthBar = UiKit.Box(back.transform, "체력", new Vector2(0, .5f), Vector2.zero, new Vector2(280, 12), Paper);
        }

        void BuildAmmo(Transform t)
        {
            var corner = new Vector2(1, 0);
            Plate.Area(t, "탄약 칸 바탕", corner, new Vector2(-34, 24), new Vector2(252, 172), .5f);
            ammoNote = UiKit.Shadowed(UiKit.Label(t, "탄약 안내", corner, new Vector2(-60, 150), new Vector2(300, 34), 24, TextAnchor.LowerRight, Amber));
            rounds = UiKit.Shadowed(UiKit.Label(t, "탄약", corner, new Vector2(-60, 82), new Vector2(400, 70), 60, TextAnchor.LowerRight, Paper));
            rounds.supportRichText = true;
            for (int i = 0; i < MagazineSlots; i++)
            {
                slotBacks[i] = UiKit.Box(t, "예비 탄창", corner, new Vector2(-60 - i * 20, 48), new Vector2(14, 26), Back);
                slots[i] = UiKit.Box(slotBacks[i].transform, "남은 탄", new Vector2(.5f, 0), Vector2.zero, new Vector2(14, 26), Paper);
            }
            magazines = UiKit.Shadowed(UiKit.Label(t, "예비 탄창 수", corner, new Vector2(-60, 46), new Vector2(260, 32), 24, TextAnchor.LowerRight, Dim));
        }

        readonly List<Image> slips = new List<Image>();
        void BuildRadar(Transform t)
        {
            float size = Radius * 2f;
            dotSprite = Shape(32, (x, y) => Mathf.Clamp01(16f - Mathf.Sqrt(x * x + y * y)));
            var disc = Shape(256, (x, y) => Mathf.Clamp01(128f - Mathf.Sqrt(x * x + y * y)));
            var ringSprite = Shape(256, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Mathf.Clamp01(128f - r) * Mathf.Clamp01(r - 123f); });
            var arrow = Shape(64, (x, y) =>
            {
                float ax = Mathf.Abs(x);
                return Mathf.Clamp01((29f - y) * .36f - ax) * Mathf.Clamp01(y + 14f + ax * .55f);
            });

            var root = UiKit.Rect(t, "레이더", Vector2.one, new Vector2(-50, -50), new Vector2(size, size));
            var face = UiKit.Box(root, "바탕", Mid, Vector2.zero, new Vector2(size, size), new Color(.05f, .07f, .07f, .78f));
            face.sprite = disc;
            face.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            turn = UiKit.Rect(face.transform, "도는 판", Mid, Vector2.zero, new Vector2(size, size));
            map = UiKit.Rect(turn, "지도", Mid, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            map.raycastTarget = false; map.color = new Color(.80f, .86f, .82f, 1f); map.enabled = false;
            goal = UiKit.Box(turn, "목적지", Mid, Vector2.zero, new Vector2(13, 13), Amber).rectTransform;
            compass = UiKit.Rect(root, "방위", Mid, Vector2.zero, new Vector2(size, size));
            north = UiKit.Shadowed(UiKit.Label(compass, "북쪽", Mid, Vector2.zero, new Vector2(30, 24), 18, TextAnchor.MiddleCenter, Dim)).rectTransform;
            north.GetComponent<Text>().text = "N";

            view = UiKit.Box(face.transform, "시야", Mid, Vector2.zero, new Vector2(size, size), new Color(1, 1, 1, .10f));
            view.sprite = disc; view.type = Image.Type.Filled; view.fillMethod = Image.FillMethod.Radial360; view.fillOrigin = (int)Image.Origin360.Top; view.fillClockwise = true;
            UiKit.Box(face.transform, "나", Mid, Vector2.zero, new Vector2(24, 24), Me).sprite = arrow;
            UiKit.Box(root, "테두리", Mid, Vector2.zero, new Vector2(size + 2, size + 2), new Color(.93f, .91f, .85f, .55f)).sprite = ringSprite;
        }

        Sprite Shape(int n, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * alpha(x + .5f - n * .5f, y + .5f - n * .5f)));
            tex.SetPixels32(px); tex.Apply();
            textures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, n, n), Mid);
        }

        /// 위에서 아래로 높이를 재어 담장과 건물은 밝게, 몸을 숨길 만한 낮은 것은 흐리게 그린다.
        Texture2D Survey(Vector2 center, Vector2 size)
        {
            const float PerMetre = 4f, Top = 20f;
            int w = Mathf.RoundToInt(size.x * PerMetre), h = Mathf.RoundToInt(size.y * PerMetre);
            var rays = new NativeArray<RaycastCommand>(w * h, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(w * h, Allocator.TempJob);
            var query = new QueryParameters(Layers.WorldMask, false, QueryTriggerInteraction.Ignore, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    rays[y * w + x] = new RaycastCommand(new Vector3(center.x - size.x * .5f + (x + .5f) / PerMetre, Top, center.y - size.y * .5f + (y + .5f) / PerMetre), Vector3.down, query, Top + 1f);
            RaycastCommand.ScheduleBatch(rays, hits, 256).Complete();
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                float height = Top - hits[i].distance;
                bool ground = hits[i].distance <= 0f || height < .35f;
                px[i] = new Color32(255, 255, 255, (byte)(ground ? 0 : height < 1.5f ? 90 : 160));
            }
            rays.Dispose(); hits.Dispose();
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            textures.Add(tex);
            return tex;
        }

        void OnDestroy() { foreach (var t in textures) Destroy(t); }

        // ---------- 매 프레임 ----------
        void Update()
        {
            if (rig.inputs.hudDown) { Show(!Shown); PlayerPrefs.SetInt(Pref, Shown ? 1 : 0); }
            var phase = GameSession.Instance.Phase;
            bool visible = Shown && (phase == SessionPhase.Playing || phase == SessionPhase.Paused);
            if (content.activeSelf != visible) content.SetActive(visible);
            if (Time.time >= nextLook) { nextLook = Time.time + .12f; Look(); }
            if (!visible) return;
            UpdateHealth();
            UpdateAmmo();
        }

        void LateUpdate() { if (content.activeSelf) UpdateRadar(); }

        void UpdateHealth()
        {
            float ratio = Mathf.Clamp01(rig.health.Current / rig.health.Max);
            trail = trail < ratio ? ratio : Mathf.MoveTowards(trail, ratio, Time.deltaTime * .45f);
            healthBar.rectTransform.sizeDelta = new Vector2(280f * ratio, 12);
            healthTrail.rectTransform.sizeDelta = new Vector2(280f * trail, 12);

            int now = Mathf.CeilToInt(rig.health.Current);
            if (now != shownHealth)
            {
                shownHealth = now;
                healthText.text = now.ToString();
                healthBar.color = healthText.color = ratio > .6f ? Paper : ratio > .3f ? Amber : Red;
            }
            if (rig.vitals.Bandages != shownBandages)
            {
                shownBandages = rig.vitals.Bandages;
                bandageText.text = $"붕대 {shownBandages}";
            }
        }

        void UpdateAmmo()
        {
            var w = rig.weapon;
            if (ammoPanel.activeSelf != w.Armed) ammoPanel.SetActive(w.Armed);
            ammoNote.text = w.Current == Weapon.State.Reloading ? "재장전 중"
                : w.RoundsInMagazine > 5 ? "" : w.Reserve > 0 ? "R  재장전" : w.RoundsInMagazine == 0 ? "탄약 없음" : "마지막 탄창";
            if (w.endless) { if (shownRounds != -7) { shownRounds = -7; rounds.text = "거치"; for (int i = 0; i < MagazineSlots; i++) slotBacks[i].enabled = slots[i].enabled = false; magazines.text = ""; } ammoNote.text = w.jam ? "총열을 식힌다" : w.heat > .3f ? $"총열 {Mathf.RoundToInt(w.heat * 100f)}%" : ""; return; }
            if (w.RoundsInMagazine == shownRounds && w.Reserve == shownReserve) return;
            shownRounds = w.RoundsInMagazine; shownReserve = w.Reserve;

            string color = ColorUtility.ToHtmlStringRGB(shownRounds == 0 ? Red : shownRounds <= 5 ? Amber : Paper);
            rounds.text = $"<color=#{color}>{shownRounds}</color><size=30> / {shownReserve}</size>";
            int size = w.Spec.magazineSize, count = Mathf.CeilToInt(shownReserve / (float)size), drawn = Mathf.Min(count, MagazineSlots);
            for (int i = 0; i < MagazineSlots; i++)
            {
                slotBacks[i].enabled = slots[i].enabled = i < drawn;
                // 맨 왼쪽 탄창만 덜 찼을 수 있다
                float full = i < count - 1 ? 1f : (shownReserve - size * (count - 1)) / (float)size;
                slots[i].rectTransform.sizeDelta = new Vector2(14, 26f * Mathf.Clamp01(full));
            }
            magazines.text = count == 0 ? "예비 탄창 없음" : $"예비 탄창 {count}";
            magazines.rectTransform.anchoredPosition = new Vector2(-60 - drawn * 20 - (drawn > 0 ? 6 : 0), 46);
        }

        // 눈에 보이는 적과 방금 총을 쏜 적을 기억한다
        void Look()
        {
            foreach (var e in EnemyAI.All)
            {
                if (e.State == EnemyState.Dead || Time.time - e.LastFired > .3f && !InSight(e)) continue;
                if (!contacts.TryGetValue(e, out var c)) contacts[e] = c = new Contact();
                c.position = e.transform.position; c.time = Time.time;
            }
            gone.Clear();
            foreach (var pair in contacts)
                if (pair.Key == null || pair.Key.State == EnemyState.Dead || Time.time - pair.Value.time > Remember) gone.Add(pair.Key);
            foreach (var e in gone) contacts.Remove(e);
        }

        bool InSight(EnemyAI e)
        {
            var cam = rig.controller.cam;
            Vector3 v = cam.WorldToViewportPoint(e.eyes.position);
            float far = Mathf.Lerp(SightDistance, AimedSightDistance, rig.weapon.Aim01);
            return v.z > 0f && v.z < far && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f
                && !Physics.Linecast(cam.transform.position, e.eyes.position, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void UpdateRadar()
        {
            Vector3 me = rig.transform.position;
            float yaw = rig.transform.eulerAngles.y;
            turn.localRotation = compass.localRotation = Quaternion.Euler(0, 0, yaw);
            north.anchoredPosition = new Vector2(0, Radius + 13f);
            north.localRotation = goal.localRotation = Quaternion.Euler(0, 0, -yaw);
            goal.localRotation *= Quaternion.Euler(0, 0, 45f);

            var cam = rig.controller.cam;
            float width = Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, cam.aspect);
            view.fillAmount = width / 360f;
            view.rectTransform.localRotation = Quaternion.Euler(0, 0, width * .5f);

            if (phone == null) phone = rig.GetComponentInChildren<PhoneView>(true);
            if (phone != null)
            {
                if (!map.enabled) { if (map.texture != null) { textures.Remove((Texture2D)map.texture); Destroy(map.texture); } map.texture = Survey(phone.mapCenter, phone.mapSize); map.rectTransform.sizeDelta = phone.mapSize * Scale; map.enabled = true; }
                map.rectTransform.anchoredPosition = new Vector2(phone.mapCenter.x - me.x, phone.mapCenter.y - me.z) * Scale;
                goal.gameObject.SetActive(phone.destination != null);
                if (phone.destination != null) goal.anchoredPosition = Place(phone.destination.position - me, 12f, out _);
            }

            int n = 0;
            foreach (var c in contacts.Values)
            {
                if (n == dots.Count)
                {
                    var dot = UiKit.Box(turn, "적", Mid, Vector2.zero, new Vector2(12, 12), Red);
                    dot.sprite = dotSprite;
                    dots.Add(dot);
                }
                var d = dots[n++];
                d.enabled = true;
                d.rectTransform.anchoredPosition = Place(c.position - me, 8f, out bool outside);
                d.rectTransform.sizeDelta = Vector2.one * (outside ? 8f : 12f);
                d.color = new Color(Red.r, Red.g, Red.b, Mathf.Clamp01((Remember - (Time.time - c.time)) / 2f));
            }
            for (; n < dots.Count; n++) dots[n].enabled = false;
            // 가까이에 있는 편지: 작은 흰 점
            int s = 0; foreach (var l in Letters.Here) { Vector2 at = Place(l.transform.position - me, 8f, out bool outside); if (outside) continue; if (s == slips.Count) slips.Add(UiKit.Box(turn, "편지", Mid, Vector2.zero, new Vector2(11, 8), Paper)); var d = slips[s++]; d.enabled = true; d.rectTransform.anchoredPosition = at; d.rectTransform.localRotation = Quaternion.Euler(0, 0, -yaw); } for (; s < slips.Count; s++) slips[s].enabled = false;
        }

        /// 범위를 벗어난 것은 가장자리에 붙여 방향만 알려 준다.
        static Vector2 Place(Vector3 offset, float margin, out bool outside)
        {
            var p = new Vector2(offset.x, offset.z) * Scale;
            float limit = Radius - margin;
            outside = p.sqrMagnitude > limit * limit;
            return outside ? p.normalized * limit : p;
        }
    }
}
