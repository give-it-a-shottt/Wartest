using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 소총과 바주카포의 조준경. 겨누면 눈이 렌즈에 닿는 순간 확대되고, 휠로 배율을 바꾼다.
    /// 저격총의 조준경은 숨 참기까지 있어서 Roles와 BattleHud가 따로 맡는다.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class Optic : MonoBehaviour
    {
        public enum Kind { None, Rifle, Rocket }
        public static Optic I { get; private set; }
        /// <summary>배율마다의 시야각. 60도를 1배로 센다</summary>
        static readonly float[][] Fovs = { null, new[] { 30f, 20f, 15f }, new[] { 24f, 15f } };
        /// <summary>바주카포의 탄두가 떨어지는 정도: 거리(m)마다 겨눈 선에서 벗어나는 각도(라디안)</summary>
        static float Drop(float d) => 3.2f * (60f - d) / (2f * 110f * 110f);
        static readonly float[] Far = { 100f, 200f, 300f };

        public Kind Now { get; private set; } public bool Scoped { get; private set; }
        PlayerRig rig; WeaponView view; Renderer[] parts; CanvasGroup whole, rifle, rocket; Canvas canvas; Text info; RectTransform[] marks; readonly int[] zoom = new int[3]; bool hidden; float measured, next; readonly GameObject[] bodies = new GameObject[3];

        public static Optic On(PlayerRig rig)
        {
            if (I != null) return I; var g = new GameObject("조준경"); I = g.AddComponent<Optic>(); I.rig = rig; I.view = rig.GetComponentInChildren<WeaponView>(true); I.Draw(); return I;
        }
        void OnDestroy() { if (I == this) I = null; }

        /// <summary>지금 든 총의 조준경. None이면 이 조준경은 쉰다</summary>
        public void Fit(Kind kind, Transform gun)
        {
            Now = kind; if (kind == Kind.None) { Update(); return; } rig.controller.scope = true; if (bodies[(int)kind] == null && gun != null) { bodies[(int)kind] = Build(kind, gun); parts = null; }
        }

        void Update()
        {
            if (rig == null) return; bool on = Now != Kind.None && rig.weapon.Armed && rig.weapon.Aim01 > PlayerController.ScopeAt && rig.CanAct; int k = (int)Now;
            if (on != Scoped) { Scoped = on; next = 0f; }
            var hand = rig.inputs; hand.clicks = rig.CanAct && rig.weapon.Armed && (Now != Kind.None || rig.controller.scope) && !rig.weapon.switching; if (rig.phone.IsOpen || rig.controller.IsVaulting || Now != Kind.None && hand.sprint && hand.move.y > .5f) hand.Unaim();
            if (Now != Kind.None)
            {
                var c = rig.controller; var fovs = Fovs[k];
                if (on && !rig.inputs.simulated)
                {
                    int was = zoom[k]; int seen = hand.Closer ? fovs.Length - 1 : was; if (hand.zoomDown) { zoom[k] = (seen + 1) % fovs.Length; hand.Steady(); } float w = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f; if (Mathf.Abs(w) > .01f) { zoom[k] = Mathf.Clamp(seen + (w > 0f ? 1 : -1), 0, fovs.Length - 1); hand.Steady(); } if (was != zoom[k]) SoundBank.Play2D(SoundId.PhoneTap, .25f);
                }
                c.aimFov = fovs[hand.Closer ? fovs.Length - 1 : zoom[k]]; c.lookScale = on ? Mathf.Tan(c.aimFov * .5f * Mathf.Deg2Rad) / Mathf.Tan(c.baseFov * .5f * Mathf.Deg2Rad) * 1.75f : 1f;
            }
        }

        void LateUpdate()
        {
            if (rig == null) return; if (hidden != Scoped) { hidden = Scoped; parts ??= view.GetComponentsInChildren<Renderer>(true); foreach (var r in parts) if (r != null) r.enabled = !hidden && rig.weapon.Armed; }
            canvas.enabled = Scoped; whole.alpha = Scoped ? 1f : 0f; if (!Scoped) return; rifle.alpha = Now == Kind.Rifle ? 1f : 0f; rocket.alpha = Now == Kind.Rocket ? 1f : 0f; float fov = rig.controller.aimFov; string zoomed = $"{60f / fov:0.#}배  [휠]"; if (Now == Kind.Rifle) { info.text = zoomed; return; }
            // 거리와, 그 거리에서 맞는 자리의 눈금
            if (Time.time > next) { next = Time.time + .12f; var eye = rig.controller.cam.transform; measured = Physics.Raycast(eye.position, eye.forward, out var hit, 400f, Layers.ShotMask, QueryTriggerInteraction.Ignore) ? hit.distance : 0f; }
            info.text = measured > 0f ? $"{zoomed}      거리 {measured:0} m" : zoomed; float unit = 540f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad); for (int i = 0; i < marks.Length; i++) marks[i].anchoredPosition = new Vector2(0f, Drop(Far[i]) * unit);
        }

        // ---------------------------------------------------------------- 렌즈 안의 그림
        void Draw()
        {
            canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -5; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; canvas.enabled = false; whole = gameObject.AddComponent<CanvasGroup>(); whole.alpha = 0f;
            var mid = new Vector2(.5f, .5f); Color red = new(.95f, .20f, .10f, .95f), ink = new(.03f, .03f, .03f, .90f), glow = new(.98f, .70f, .28f, .95f);
            var hole = Round(512, r => Mathf.Clamp01(Mathf.SmoothStep(0, 1, (r - .84f) / .14f) * .5f + Mathf.Clamp01((r - .965f) * 60f)), new Color32(3, 3, 4, 255)); var ring = Round(256, r => Mathf.Clamp01(1f - Mathf.Abs(r - .93f) * 26f), new Color32(255, 255, 255, 255));
            CanvasGroup Lens(string name, float size)
            {
                var root = UiKit.Rect(transform, name, Vector2.zero, Vector2.zero, Vector2.zero); root.anchorMax = Vector2.one; UiKit.Box(root, "구멍", mid, Vector2.zero, new Vector2(size, size), Color.white).sprite = hole; foreach (int k in new[] { -1, 1 }) UiKit.Box(root, "막", mid, new Vector2(k * (size * .5f + 698f), 0), new Vector2(1400f, 1700f), new Color32(3, 3, 4, 255)); return root.gameObject.AddComponent<CanvasGroup>();
            }
            // 소총: 넓게 트인 렌즈와 붉은 점
            rifle = Lens("소총 조준경", 1560f); var a = rifle.transform; UiKit.Box(a, "고리", mid, Vector2.zero, new Vector2(118, 118), red).sprite = ring; UiKit.Box(a, "점", mid, Vector2.zero, new Vector2(6, 6), red); foreach (int k in new[] { -1, 1 }) UiKit.Box(a, "선", mid, new Vector2(k * 150f, 0), new Vector2(150f, 2.4f), ink); UiKit.Box(a, "선", mid, new Vector2(0, -150f), new Vector2(2.4f, 150f), ink);
            // 바주카포: 거리마다 겨눌 자리를 적은 눈금
            rocket = Lens("바주카포 조준경", 1300f); var b = rocket.transform; foreach (int k in new[] { -1, 1 }) { UiKit.Box(b, "선", mid, new Vector2(k * 62f, 0), new Vector2(84f, 3f), glow); UiKit.Box(b, "굵은 선", mid, new Vector2(k * 420f, 0), new Vector2(380f, 5f), ink); } UiKit.Box(b, "위", mid, new Vector2(0, 44f), new Vector2(3f, 48f), glow); UiKit.Box(b, "점", mid, Vector2.zero, new Vector2(5, 5), glow);
            marks = new RectTransform[Far.Length]; for (int i = 0; i < Far.Length; i++) { marks[i] = UiKit.Rect(b, "거리 눈금", mid, Vector2.zero, new Vector2(10, 10)); UiKit.Box(marks[i], "줄", mid, Vector2.zero, new Vector2(46f - i * 8f, 2.6f), glow); UiKit.Shadowed(UiKit.Label(marks[i], "글", mid, new Vector2(56f, 0), new Vector2(70, 24), 17, TextAnchor.MiddleCenter, glow)).text = $"{Far[i]:0}"; }
            info = UiKit.Shadowed(UiKit.Label(transform, "배율", mid, new Vector2(300, -250), new Vector2(460, 32), 22, TextAnchor.MiddleCenter, new Color(.86f, .83f, .74f, .95f)));
        }
        static Sprite Round(int n, System.Func<float, float> alpha, Color32 tint)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float r = new Vector2(x + .5f - n / 2, y + .5f - n / 2).magnitude / (n / 2); px[y * n + x] = new Color32(tint.r, tint.g, tint.b, (byte)(255 * alpha(r))); } t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
        }

        // ---------------------------------------------------------------- 총 위에 얹힌 모양
        GameObject Build(Kind kind, Transform gun)
        {
            Material from = null; foreach (var r in gun.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial != null) { from = r.sharedMaterial; break; } var root = new GameObject("조준경 몸통"); root.transform.SetParent(gun, false); if (from == null) return root;
            // 총의 재질에서 무늬만 한 점짜리로 바꾼다. 켜진 기능은 그대로 두어야 실행 파일에도 같은 셰이더가 있다
            Texture2D Dot(Color c) { var t = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); t.SetPixel(0, 0, c); t.Apply(); return t; }
            Material Make(Color c, float gloss, float metal) { var m = new Material(from); foreach (var t in m.GetTexturePropertyNames()) m.SetTexture(t, null); m.SetTexture("_MetallicGlossMap", Dot(new Color(metal, metal, metal, gloss))); m.SetTexture("_BumpMap", Dot(new Color(.5f, .5f, 1f, 1f))); m.SetTexture("_OcclusionMap", Dot(Color.white)); m.SetColor("_BaseColor", c); m.SetColor("_Color", c); m.SetColor("_EmissionColor", Color.black); m.SetFloat("_Smoothness", 1f); return m; }
            var steel = Make(new Color(.055f, .055f, .06f), .38f, .4f); var glass = Make(new Color(.05f, .07f, .11f), .93f, .1f);
            void Part(PrimitiveType type, Vector3 at, Vector3 size, Material m, bool along) { var g = GameObject.CreatePrimitive(type); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root.transform, false); g.transform.localPosition = at; g.transform.localRotation = along ? Quaternion.Euler(90, 0, 0) : Quaternion.identity; g.transform.localScale = size; g.layer = gun.gameObject.layer; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            // 원통은 높이가 2라서 길이의 반을 적는다
            void Tube(float x, float y, float z, float length, float radius, Material m) => Part(PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(radius * 2f, length * .5f, radius * 2f), m, true);
            if (kind == Kind.Rifle)
            {
                const float y = .088f, z = -.085f; Tube(0, y, z, .092f, .0098f, steel); Tube(0, y, z + .053f, .030f, .0132f, steel); Tube(0, y, z - .050f, .020f, .0118f, steel); Tube(0, y, z + .0685f, .001f, .0115f, glass); Tube(0, y, z - .0605f, .001f, .0098f, glass);
                Part(PrimitiveType.Cylinder, new Vector3(0, y + .0125f, z), new Vector3(.013f, .005f, .013f), steel, false); Part(PrimitiveType.Cylinder, new Vector3(.0125f, y, z), new Vector3(.013f, .005f, .013f), steel, false); Part(PrimitiveType.Cube, new Vector3(0, y - .019f, z), new Vector3(.013f, .020f, .060f), steel, false);
            }
            else
            {
                const float x = -.050f, y = .058f, z = .10f; Tube(x, y, z, .100f, .0120f, steel); Tube(x, y, z + .060f, .036f, .0165f, steel); Tube(x, y, z - .056f, .024f, .0145f, steel); Tube(x, y, z + .0785f, .001f, .0145f, glass); Tube(x, y, z - .0685f, .001f, .0120f, glass); Part(PrimitiveType.Cube, new Vector3(x + .016f, y - .014f, z), new Vector3(.034f, .012f, .050f), steel, false);
            }
            return root;
        }
    }
}
