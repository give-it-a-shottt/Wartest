using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 플레이어가 전차에 타서 몰고 쏜다. WASD 몸체, 마우스 포탑, 왼쪽 버튼 대포, Space 기관총, 오른쪽 버튼 조준경, E 내리기.
    /// 카메라는 전차 뒤 위에서 따라온다. 가운데 점은 보는 곳, 고리는 포가 실제로 향한 곳이다. 둘이 겹치면 쏜다.
    /// 장갑이 다하면 밖으로 튕겨 나오고, 미션은 걸어서 이어진다.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class Ride : MonoBehaviour
    {
        public static Ride I { get; private set; } /// <summary>지금 타고 있는가</summary>
        public static bool On => I != null && I.riding; /// <summary>플레이어의 전차</summary>
        public static Tank Mine => I != null ? I.tank : null;
        public PlayerRig rig; public Tank tank; bool riding, sighting, thrown; float yaw, pitch, since, look01, shake, rate; Vector3 aim, eye; Handle door; readonly List<Renderer> hidden = new();
        /// <summary>자동 시험이 몬다</summary>
        [System.NonSerialized] public bool auto; public int Shells { get; private set; } /// <summary>전차가 부서졌다</summary>
        public System.Action Lost, Entered, Left; /// <summary>더는 탈 수 없는 자리인가 (다리 앞)</summary>
        [System.NonSerialized] public bool shut;
        Canvas canvas; RectTransform ring; Image dot, armor, load, belt; Text name_, load_, belt_; Image[] veil; CanvasGroup sight;

        public static Ride Begin(PlayerRig rig, Tank tank) { var r = new GameObject("전차 조종").AddComponent<Ride>(); r.rig = rig; r.tank = tank; tank.idle = true; tank.name = "우리 전차"; r.door = tank.gameObject.AddComponent<Handle>(); r.door.prompt = "전차에 탄다"; r.door.use = () => { r.Enter(); return null; }; return r; }
        void Awake() => I = this; void OnDestroy() { if (I == this) I = null; }

        public bool Can => !riding && !shut && tank != null && !tank.Dead && rig.CanAct;
        public void Enter()
        {
            if (!Can) return; riding = true; thrown = false; since = Time.time; rig.Held = true; tank.idle = false; tank.manual = true; yaw = tank.transform.eulerAngles.y; pitch = 6f; aim = tank.transform.position + tank.transform.forward * 80f; look01 = 0f; hidden.Clear(); door.enabled = false;
            foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
            Build(); canvas.enabled = true; Hud.Vehicle(true); SoundBank.Play2D(SoundId.MagazineIn, .8f); Hud.Hint("[W][A][S][D] 몰기   [왼쪽] 대포   [Space] 기관총   [오른쪽] 조준경   [E] 내리기", 22f); Entered?.Invoke();
        }
        /// <summary>내린다. 전차 옆의 빈 자리에 선다</summary>
        public void Leave()
        {
            if (!riding) return; riding = false; tank.manual = false; tank.idle = true; tank.steer = Vector2.zero; foreach (var r in hidden) if (r != null) r.forceRenderingOff = false; hidden.Clear(); canvas.enabled = false; Hud.Vehicle(false); rig.Held = false; rig.inputs.SwallowFire(); if (door != null) door.enabled = !tank.Dead;
            var t = tank.transform; Vector3 best = t.position - t.forward * (tank.half + 1.4f); foreach (Vector3 d in new[] { t.right * (tank.wide + 1.1f), -t.right * (tank.wide + 1.1f), -t.forward * (tank.half + 1.2f), -t.forward * (tank.half + 2.6f) + t.right * 1.5f }) { Vector3 p = t.position + d; p = Field.I.On(p.x, p.z, .06f); if (Physics.CheckCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.5f, .34f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; best = p; break; }
            rig.controller.Teleport(Field.I.On(best.x, best.z, .06f), yaw); rig.controller.cam.transform.localPosition = Vector3.up * 1.62f; rig.controller.cam.fieldOfView = rig.controller.baseFov; Left?.Invoke();
        }

        void Update()
        {
            float dt = Time.deltaTime; if (!riding || dt <= 0f || !GameSession.IsPlaying) return; if (Cinema.Playing) return;
            if (tank == null || tank.Dead) { if (!thrown) Thrown(); return; }
            var i = rig.inputs; if (auto) Pilot(); else
            {
                float scale = sighting ? .30f : 1f; yaw += i.look.x * scale; pitch = Mathf.Clamp(pitch - i.look.y * scale, -16f, 26f); tank.steer = i.move; sighting = i.aim; if (i.fireDown || i.fire && tank.Loaded >= 1f) Fire(); if (i.skip) tank.Spray(Battle.I); if (i.interactDown && Time.time - since > .6f) { Leave(); return; }
            }
            rig.controller.Teleport(tank.transform.position + Vector3.up * .9f, tank.transform.eulerAngles.y); tank.target = aim; Trample(); shake = Mathf.MoveTowards(shake * Mathf.Exp(-4f * dt), 0f, .1f * dt);
        }
        void Fire() { if (!tank.Cannon(Battle.I)) return; Shells++; shake = 1f; }
        /// <summary>맞았을 때의 흔들림</summary>
        public void Jolt(float amount) => shake = Mathf.Max(shake, amount);

        void Thrown()
        {
            thrown = true; Leave(); float hp = rig.health.Current; if (hp > 40f) rig.health.Apply(new DamageInfo { amount = hp - 40f, point = rig.ChestPosition, direction = Vector3.up, sourcePosition = tank.transform.position }); Battle.I.Truce(5f); rig.controller.Shake(.7f); Lost?.Invoke();
        }

        /// 밟고 지나간다
        void Trample()
        {
            if (Mathf.Abs(tank.Speed) < 1.6f) return; var b = Battle.I; var men = b.Men; Vector3 p = tank.transform.position, f = tank.transform.forward, r = tank.transform.right; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || m.lift > 0f) continue; float x = m.pos.x - p.x, z = m.pos.y - p.z; if (Mathf.Abs(x * r.x + z * r.z) < tank.wide + .2f && Mathf.Abs(x * f.x + z * f.z) < tank.half + .3f) b.Fall(i, f * Mathf.Sign(tank.Speed), War.Me, Random.Range(9f, 15f)); }
        }

        // ---------------------------------------------------------------- 카메라
        void LateUpdate()
        {
            if (!riding || tank == null || Cinema.Playing) return; float dt = Time.deltaTime; var cam = rig.controller.cam; Quaternion q = Quaternion.Euler(pitch, yaw, 0); Vector3 d = q * Vector3.forward; look01 = Mathf.MoveTowards(look01, sighting ? 1f : 0f, dt * 5f); Vector3 at; float reach;
            if (look01 > .5f) { Vector3 g = tank.gun.position; at = g + tank.turret.forward * 1.5f + tank.turret.up * .42f - tank.turret.right * .62f; reach = 4f; cam.fieldOfView = 17f; }
            else
            {
                Vector3 pivot = tank.transform.position + Vector3.up * 3.1f, back = pivot - d * 9.2f + Vector3.up * .9f, way = back - pivot; float l = way.magnitude; if (Physics.SphereCast(pivot, .35f, way / l, out var wall, l, Layers.WorldMask, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<Tank>() == null) back = pivot + way / l * Mathf.Max(2.4f, wall.distance); float low = Field.I.Height(back) + .8f; if (back.y < low) back.y = low; at = back; reach = Vector3.Distance(at, pivot) + 3.6f; cam.fieldOfView = 62f;
            }
            float s = shake * shake * 2.2f, n = Time.time * 19f; cam.transform.SetPositionAndRotation(at, q * Quaternion.Euler((Mathf.PerlinNoise(n, 1f) - .5f) * s, (Mathf.PerlinNoise(n, 5f) - .5f) * s, (Mathf.PerlinNoise(n, 9f) - .5f) * s)); eye = at;
            if (!auto) { Vector3 from = at + d * reach; aim = Physics.Raycast(from, d, out var hit, 420f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point : from + d * 420f; } Paint(cam);
        }

        // ---------------------------------------------------------------- 화면
        void Build()
        {
            if (canvas != null) return; canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -1; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var mid = new Vector2(.5f, .5f); Color paper = new(.93f, .91f, .85f), dim = new(.93f, .91f, .85f, .7f);
            var glass = UiKit.Rect(transform, "조준경", mid, Vector2.zero, new Vector2(10, 10)); sight = glass.gameObject.AddComponent<CanvasGroup>(); sight.alpha = 0f; Color ink = new(.02f, .02f, .02f, .97f), line = new(.90f, .84f, .66f, .85f); foreach (var (x, y, w, h) in new[] { (-1360f, 0f, 1200f, 1300f), (1360f, 0f, 1200f, 1300f), (0f, 720f, 1600f, 600f), (0f, -720f, 1600f, 600f) }) UiKit.Box(glass, "막", mid, new Vector2(x, y), new Vector2(w, h), ink);
            foreach (int k in new[] { -1, 1 }) { UiKit.Box(glass, "선", mid, new Vector2(k * 190f, 0), new Vector2(300f, 2f), line); UiKit.Box(glass, "선", mid, new Vector2(0, k * 150f), new Vector2(2f, 220f), line); for (int j = 1; j < 5; j++) UiKit.Box(glass, "눈금", mid, new Vector2(k * (40f + j * 62f), 0), new Vector2(2f, 16f), line); }
            dot = UiKit.Box(transform, "보는 곳", mid, Vector2.zero, new Vector2(7, 7), paper); ring = UiKit.Rect(transform, "포가 향한 곳", mid, Vector2.zero, new Vector2(46, 46)); for (int k = 0; k < 4; k++) { var bar = UiKit.Box(ring, "모서리", mid, new Vector2(k % 2 == 0 ? -21 : 21, k < 2 ? 21 : -21), new Vector2(14, 3), paper); UiKit.Box(ring, "모서리", mid, new Vector2(k % 2 == 0 ? -27 : 27, k < 2 ? 15 : -15), new Vector2(3, 14), paper); }
            var corner = new Vector2(1, 0); var back = UiKit.Box(transform, "바탕", corner, new Vector2(-54, 54), new Vector2(350, 190), new Color(.03f, .03f, .035f, .60f)); back.rectTransform.pivot = corner; name_ = Row(back.transform, "전차 장갑", 138f, out armor, new Color(.62f, .80f, .56f)); load_ = Row(back.transform, "대포", 82f, out load, new Color(.93f, .72f, .38f)); belt_ = Row(back.transform, "기관총", 26f, out belt, new Color(.90f, .45f, .28f));
            Text Row(Transform t, string title, float y, out Image bar, Color c) { var left = new Vector2(0, 0); var text = UiKit.Shadowed(UiKit.Label(t, title, left, new Vector2(24, y), new Vector2(300, 32), 24, TextAnchor.MiddleLeft, paper)); text.text = title; text.rectTransform.pivot = left; UiKit.Box(t, "줄 바탕", left, new Vector2(24, y - 8f), new Vector2(300, 6), new Color(1, 1, 1, .14f)).rectTransform.pivot = left; bar = UiKit.Box(t, "줄", left, new Vector2(24, y - 8f), new Vector2(300, 6), c); bar.rectTransform.pivot = left; return text; }
        }
        void Paint(Camera cam)
        {
            bool show = GameSession.IsPlaying; canvas.enabled = show; if (!show) return; sight.alpha = look01 > .5f ? 1f : 0f; dot.enabled = look01 <= .5f; Vector3 m = tank.muzzle.position, f = tank.muzzle.forward; float far = Mathf.Max(30f, Vector3.Distance(m, aim)); Vector3 p = Physics.Raycast(m, f, out var hit, far + 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point : m + f * far, v = cam.WorldToViewportPoint(p); var size = ((RectTransform)transform).rect.size; ring.gameObject.SetActive(v.z > 0f && look01 <= .5f || v.z > 0f && look01 > .5f);
            Vector2 at = new((v.x - .5f) * size.x, (v.y - .5f) * size.y); ring.anchoredPosition = at; bool ready = tank.Loaded >= 1f, on = at.magnitude < 26f; Color c = !ready ? new Color(.7f, .7f, .7f, .55f) : on ? new Color(.96f, .70f, .30f, 1f) : new Color(.93f, .91f, .85f, .9f); foreach (var g in ring.GetComponentsInChildren<Image>()) g.color = c;
            float a = Mathf.Clamp01(tank.Armor / 100f); armor.rectTransform.sizeDelta = new Vector2(300f * a, 6); armor.color = a > .5f ? new Color(.62f, .80f, .56f) : a > .25f ? new Color(.93f, .72f, .38f) : new Color(.90f, .33f, .22f); name_.text = $"전차 장갑   {a * 100f:0}"; load.rectTransform.sizeDelta = new Vector2(300f * tank.Loaded, 6); load_.text = ready ? "대포   쏠 수 있다" : "대포   장전 중"; belt.rectTransform.sizeDelta = new Vector2(300f * tank.Heat, 6); belt_.text = tank.Choked ? "기관총   너무 뜨겁다" : "기관총";
        }

        // ---------------------------------------------------------------- 자동 시험: 길을 따라가다 적 전차가 보이면 멈춰 쏜다
        Operation.Phase road; int step, stage = -1, wasted; float seen, bored, before, wide = 1f; Tank last; Vector2 wander; int prey = -1; float keep, stuck, back; Vector3 spot;
        /// 시험 기록: 자동 조종이 지금 무엇을 보고 있는가
        public string Note => $"겨냥 {(last != null ? last.name : "-")} 각 {Vector3.Angle(tank.muzzle.forward, tank.target - tank.muzzle.position):0.0} 장전 {tank.Loaded:0.0} 핸들 {tank.steer} 지루 {bored - Time.time:0} 뒤로 {back - Time.time:0} 몸 {tank.transform.eulerAngles:F0} 겨눈 곳 {tank.target:F0}";
        void Pilot()
        {
            var o = Operation.I; var b = Battle.I; if (stage != o.Step || road != o.Here) { stage = o.Step; road = o.Here; step = 0; } var way = o.Here.path; Vector3 p = tank.transform.position, at = tank.turret.position + Vector3.up * .8f; while (step < way.Length - 1 && Vector2.Distance(way[step], new Vector2(p.x, p.z)) < 7f) step++; Tank foe = null; float near = 170f; foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) { float l = Vector3.Distance(t.transform.position, p); Vector3 c = t.transform.position + Vector3.up * 1.4f; if (t == last && Time.time < bored) continue; if (l < near && Field.I.Sees(tank.turret.position + Vector3.up * .3f + (c - tank.turret.position).normalized * 4f, c) && !Physics.Linecast(at + (c - at).normalized * 4.6f, Vector3.MoveTowards(c, at, 4.6f), Layers.WorldMask, QueryTriggerInteraction.Ignore)) { near = l; foe = t; } }
            Vector2 to = way[step] - new Vector2(p.x, p.z); if (foe == null && step == way.Length - 1 && to.magnitude < 9f && o.Here.task == Operation.Task.Steel) { float far = 1e9f; foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) { Vector2 d = new(t.transform.position.x - p.x, t.transform.position.z - p.z); if (d.magnitude < far) { far = d.magnitude; to = d; } } if (far < 1e8f) wander = to; } if (foe == null && wander.magnitude > 12f && o.Here.task == Operation.Task.Steel) to = wander; else wander = Vector2.zero; float turn = Mathf.DeltaAngle(tank.transform.eulerAngles.y, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg); bool there = step == way.Length - 1 && to.magnitude < 6f; if (o.Step == 1 && p.z > -27f) there = true; tank.steer = foe != null || there ? Vector2.zero : new Vector2(Mathf.Clamp(turn / 14f, -1f, 1f), Mathf.Abs(turn) < 50f ? 1f : .15f);
            if (Time.time < back) tank.steer = new Vector2(back - Time.time > 1.6f ? 0f : wide, back - Time.time > 1.6f ? -1f : .9f); else if (tank.steer.y > .5f) { if (Vector3.Distance(p, spot) > 1.5f) { spot = p; stuck = Time.time; } else if (Time.time - stuck > 2.5f) { back = Time.time + 4.2f; stuck = back; wide = -wide; } } else { stuck = Time.time; spot = p; }
            if (foe != null) { aim = foe.transform.position + Vector3.up * 1.1f; if (tank.Aligned(1.1f)) { if ((seen += Time.deltaTime) > .4f && tank.Loaded >= 1f) { if (foe != last || foe.Armor < before) { last = foe; wasted = 0; } before = foe.Armor; if (++wasted > 3) { bored = Time.time + 7f; wasted = 0; } Fire(); } } else seen = 0f; }
            else { var men = b.Men; int man = prey; float close = 130f; if (man < 0 || Time.time > keep || men[man].alive == 0 || !b.Visible(man, at, out _)) { man = -1; for (int i = men.Length / 2; i < men.Length; i++) { if (men[i].alive == 0) continue; float l = Vector2.Distance(new Vector2(men[i].pos.x, men[i].pos.y), new Vector2(p.x, p.z)); if (l < close && l > (step > 0 && o.Step == 1 ? 9f : 7f) && b.Visible(i, at, out _)) { close = l; man = i; } } prey = man; keep = Time.time + 2.5f; } if (man >= 0) { b.Visible(man, at, out aim); if (tank.Aligned(8f)) tank.Spray(b); if (tank.Aligned(2f) && Vector3.Distance(at, aim) > 11f) Fire(); } else aim = p + tank.transform.forward * 60f + Vector3.up * 2f; }
            yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(aim.x - p.x, aim.z - p.z) * Mathf.Rad2Deg, Time.deltaTime * 3f);
        }
    }
}
