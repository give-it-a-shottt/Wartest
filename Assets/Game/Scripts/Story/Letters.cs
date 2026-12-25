using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 부치지 못한 편지. 미션마다 두 통씩, 세워 둔 총과 두고 간 가방에 끼워져 있다. 우리 편, 저쪽 편, 살던 사람이 쓴 것이 섞여 있다.
    /// 찾은 편지는 저장 파일에 남아 제목 화면에서 다시 읽는다.
    /// </summary>
    public static class Letters
    {
        public sealed class Note { public string id, from, text; public int chapter; /* 살던 사람의 것은 가방, 군인의 것은 총 */ public bool bag; public Vector3 at; public bool Found => Flow.Chosen("note_" + id) > 0; }
        static Note New(string id, int chapter, bool bag, float x, float y, float z, string from, string text) => new Note { id = id, chapter = chapter, bag = bag, at = new Vector3(x, y, z), from = from, text = text };
        public static readonly Note[] All =
        {
            New("camp1", 0, false, 12f, 0, 47f, "훈련장 조교의 쪽지", "예비군 선배님들께.\n2박 3일 금방 갑니다. 내일 점심은 제육입니다.\n총은 세 번 확인하고 돌려주세요.\n저도 다음 달이면 집에 갑니다.\n그럼 저도 곧 예비군입니다.\n그때 뵙겠습니다."),
            New("camp2", 0, true, 4f, 1.5f, 93f, "영수증 뒷면에 쓴 글", "여보. 전화가 안 터져서 여기 적어 둔다.\n내일 문자로 옮겨 보낼게.\n오늘 사격에서 열 발 중에 두 발 맞혔다. 웃지 마라.\n애 신발 온 거 신겨 봤어? 작으면 바꿔야 돼.\n모레 저녁은 집에서 먹을게."),
            New("field1", 1, true, 33f, 0, 116f, "논 주인이 남긴 쪽지", "군인들 보시오.\n이 논은 아버지 때부터 부쳐 온 논이오.\n모레가 벼 베는 날이었소.\n쌀은 다 가져가도 좋으니 집만은 태우지 마시오.\n광에 물하고 감자가 있소.\n어느 쪽 군인이든 먹으시오."),
            New("field2", 1, false, -5f, 0, -4f, "저쪽 병사의 편지", "어머니.\n여기 와서 처음으로 남쪽 들판을 보았습니다.\n우리 들판하고 똑같습니다. 벼도 같은 벼고\n허수아비도 똑같이 생겼습니다.\n빈집 부엌에는 국이 끓다 만 채로 있었습니다.\n어머니, 저는 총을 잘 못 쏩니다.\n그래서 다행이라고 생각합니다."),
            New("pass1", 2, false, 9f, 60f, 25f, "저격수의 수첩", "숨을 참고 셋을 센다.\n아버지가 노루 사냥을 가르쳐 줄 때 한 말이다.\n아버지는 노루가 새끼를 데리고 있으면 총을 내렸다.\n오늘 조준경 안의 사람은 물을 마시고 있었다.\n나는 셋까지 세고, 넷을 세고, 다섯을 셌다.\n그 사람은 물을 다 마시고 걸어갔다."),
            New("pass2", 2, false, 11f, 60f, 79f, "어린 병사의 편지", "누나에게.\n나이를 두 살 올려 적은 걸 여기서는 아무도 모릅니다.\n산은 밤에 춥고, 산 아래에는 불빛이 하나도 없습니다.\n형들은 잘해 줍니다. 내일은 내려간다고 합니다.\n내려가면 제일 먼저 신발을 말리고 싶습니다."),
            New("city1", 3, true, 38f, 0, -12f, "현관문에 붙어 있던 종이", "103동 1204호입니다.\n고양이를 못 데리고 갑니다. 이름은 두부입니다.\n문은 열어 두고 갑니다. 사료는 싱크대 밑에 있습니다.\n누구든 이 글을 보시면 밥 한 번만 주세요.\n겁이 많아서 소파 밑에 있을 겁니다.\n두부야, 하고 부르면 나옵니다."),
            New("city2", 3, true, -9f, 0, 52f, "공책을 찢어 쓴 편지", "민준이에게.\n우리 남쪽으로 간대. 너희 집도 갔어?\n학원 숙제 안 해도 돼서 처음에는 좋았어.\n근데 이제는 그냥 학원 가고 싶어.\n내 축구공 안 돌려줘도 돼.\n대신 꼭 다시 만나서 차자."),
            New("bridge1", 4, false, 6f, 0, -34f, "공병의 수첩", "다리를 끊으라는 명령을 받았다.\n차는 다 지나갔다고 했는데\n스위치를 누르기 전에 불빛이 하나 보였다.\n멈추라고 소리쳤다. 차는 멈췄고, 사람들은 걸어서 돌아갔다.\n삼십 년 전에 이 다리를 놓은 사람이 우리 아버지다.\n다시 놓을 때는 내가 놓겠다."),
            New("bridge2", 4, false, 4f, 7f, 221f, "저쪽 하사의 편지", "여보. 강을 보았소. 대동강보다 넓소.\n강 건너에 높은 집들이 서 있는데 창마다 불이 꺼져 있소.\n저 창 하나하나에 저녁이 있었을 거요.\n돌아가면 당신하고 강가에 앉아\n아무 말도 안 하고 싶소.\n딸애 이름은 당신이 지은 대로 하시오. 봄이, 좋은 이름이오."),
            New("home1", 5, true, 4f, 0, 82f, "고래 벽화 옆의 쪽지", "이 벽에 고래를 그린 사람은 우리 반입니다.\n고래는 집을 찾아서 아주 멀리까지 헤엄친대요.\n선생님이 그랬어요.\n혹시 벽이 무너지면 조각을 모아 주세요.\n우리가 다시 붙일게요."),
            New("home2", 5, true, -29f, 3.6f, 283f, "이웃집에 남긴 쪽지", "5층 할머니께.\n문을 두드렸는데 안 계셔서 적어 둡니다.\n저희는 학교로 피해 있을게요.\n국 끓여서 문 앞에 뒀어요. 식으면 데워 드세요.\n돌아오면 지난번처럼 화투 한 판 해요.\n이번에는 안 봐 드려요."),
        };
        public static int Count { get { int n = 0; foreach (var a in All) if (a.Found) n++; return n; } }

        /// <summary>아직 줍지 않은 채 이 장면에 놓여 있는 편지 (레이더가 보여 준다)</summary>
        [NoAutoStaticsCleanup] public static readonly List<Letter> Here = new List<Letter>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Wake() { Here.Clear(); SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            Here.Clear(); if (Flow.AtTitle || Flow.Free != null || Array.IndexOf(Environment.GetCommandLineArgs(), "-film") >= 0) return; int chapter = Array.FindIndex(Flow.Chapters, c => c.scene == scene.name); if (chapter < 0) return;
            new GameObject("편지 놓기").AddComponent<LetterMan>().chapter = chapter;
        }

        /// 적어 둔 자리에서 가장 가까운 빈 땅을 찾는다
        public static bool Spot(Vector3 at, out Vector3 found)
        {
            for (int ring = 0; ring < 9; ring++) for (int k = 0; k < (ring == 0 ? 1 : 6 + ring * 2); k++)
            {
                float a = k * Mathf.PI * 2f / (6 + ring * 2); Vector3 p = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ring * .7f; if (!Physics.Raycast(p + Vector3.up * 2.4f, Vector3.down, out var hit, 120f, Layers.WorldMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .86f || hit.point.y > at.y + 6f) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * .55f, hit.point + Vector3.up * 1.5f, .4f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; found = hit.point; return true;
            }
            found = at; return false;
        }
    }

    /// <summary>장면이 자리를 잡은 뒤에 편지를 놓는다.</summary>
    public class LetterMan : MonoBehaviour
    {
        public int chapter; PlayerRig rig; float next;
        System.Collections.IEnumerator Start()
        {
            yield return null; yield return null; Physics.SyncTransforms(); rig = PlayerRig.Instance; var gun = Resources.Load<GameObject>("LetterRifle"); var bag = Resources.Load<GameObject>("LetterBag"); if (gun == null || bag == null) yield break;
            foreach (var n in Letters.All) { if (n.chapter != chapter) continue; if (!Letters.Spot(n.at, out var p)) { Debug.LogWarning($"편지를 놓을 자리가 없다: {n.id}"); continue; } var g = Instantiate(n.bag ? bag : gun, p, Quaternion.Euler(0, (n.id.Length * 67 + n.at.x * 31f) % 360f, 0)); g.name = "편지 " + n.id; g.AddComponent<Letter>().Lay(n); }
        }
        /// 처음 가까이 갔을 때 한 번 알려 준다
        void Update()
        {
            if (Time.time < next || rig == null || rig.inputs.simulated || !GameSession.IsPlaying) return; next = Time.time + .4f; if (Flow.Chosen("note_told") > 0) { enabled = false; return; } Vector3 me = rig.controller.cam.transform.position;
            foreach (var l in Letters.Here) { Vector3 p = l.transform.position + Vector3.up * .5f; if ((p - me).sqrMagnitude > 121f || Physics.Linecast(me, p, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; Flow.Record("note_told", 1); Hud.Hint(l.note.bag ? "두고 간 가방에 편지가 끼워져 있다. 다가가서 [E]를 누른다" : "세워 둔 총에 편지가 끼워져 있다. 다가가서 [E]를 누른다", 8f); return; }
        }
    }

    /// <summary>총이나 가방에 끼워진 편지 한 통</summary>
    public class Letter : MonoBehaviour, IInteractable
    {
        public Letters.Note note; Renderer paper; MaterialPropertyBlock block; static readonly int glow = Shader.PropertyToID("_EmissionColor");
        public string Prompt => "편지를 읽는다";
        public void Lay(Letters.Note n)
        {
            note = n; var t = transform.Find("봉투"); paper = t == null ? null : t.GetComponent<Renderer>(); if (n.Found) { if (paper != null) paper.enabled = false; enabled = false; return; }
            var box = gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = new Vector3(0, .5f, 0); box.size = new Vector3(.6f, 1f, .6f); block = new MaterialPropertyBlock(); Letters.Here.Add(this);
        }
        public string Interact(PlayerRig rig)
        {
            GetComponent<Collider>().enabled = false; if (paper != null) paper.enabled = false; enabled = false; Letters.Here.Remove(this); SoundBank.Play2D(SoundId.Pickup, .6f); if (rig.inputs.simulated) return null; Flow.Record("note_" + note.id, 1); if (GameSession.Instance != null) GameSession.Instance.Hold(); LetterView.Show(note, () => { if (GameSession.Instance != null && !GameSession.IsPlaying) GameSession.Instance.SetPaused(false); if (Letters.Count == Letters.All.Length) Feats.Earn("letters"); }); return null;
        }
        /// 멀리서도 눈에 띄게 천천히 밝아졌다 어두워진다
        void Update() { if (paper == null) return; float k = Mathf.Pow(.5f + .5f * Mathf.Sin(Time.time * 2.2f), 3f); block.SetColor(glow, new Color(1f, .93f, .78f) * (.05f + .75f * k)); paper.SetPropertyBlock(block); }
        void OnDestroy() => Letters.Here.Remove(this);
    }

    /// <summary>펼친 편지. 아무 키나 누르면 접는다.</summary>
    public class LetterView : MonoBehaviour
    {
        static LetterView live; static float shut = -1f; public static bool On => live != null || Time.unscaledTime - shut < .2f; Action done; CanvasGroup all; RectTransform sheet; float born; Texture2D made; static Font pen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { live = null; shut = -1f; pen = null; }
        public static LetterView Show(Letters.Note n, Action done = null)
        {
            if (live != null) Destroy(live.gameObject); var g = new GameObject("펼친 편지"); var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 70; var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var v = live = g.AddComponent<LetterView>(); v.done = done; v.all = g.AddComponent<CanvasGroup>(); v.all.alpha = 0f; v.born = Time.unscaledTime; if (pen == null) pen = Resources.Load<Font>("NanumPenScript-Regular");
            var mid = new Vector2(.5f, .5f); UiKit.Fill(g.transform, "어둠", new Color(.02f, .02f, .025f, .72f)); var ink = new Color(.13f, .13f, .20f); v.sheet = UiKit.Rect(g.transform, "종이", mid, new Vector2(0, 12), new Vector2(940, 760)); v.sheet.localRotation = Quaternion.Euler(0, 0, n.bag ? .9f : -1.1f); var shade = UiKit.Box(v.sheet, "그림자", mid, new Vector2(10, -14), new Vector2(952, 768), new Color(0, 0, 0, .35f)); shade.raycastTarget = false; var face = UiKit.Rect(v.sheet, "바탕", mid, Vector2.zero, new Vector2(940, 760)).gameObject.AddComponent<RawImage>(); face.raycastTarget = false; face.texture = v.made = Paper(n);
            var body = UiKit.Label(v.sheet, "글", mid, new Vector2(8, 6), new Vector2(800, 620), 46, TextAnchor.MiddleLeft, ink); if (pen != null) body.font = pen; body.lineSpacing = 1.22f; body.resizeTextForBestFit = true; body.resizeTextMinSize = 26; body.resizeTextMaxSize = Lang.English ? 42 : 48; body.verticalOverflow = VerticalWrapMode.Truncate; body.text = n.text;
            var from = UiKit.Shadowed(UiKit.Label(g.transform, "누가", mid, new Vector2(0, 440), new Vector2(1200, 40), 26, TextAnchor.MiddleCenter, new Color(.93f, .91f, .85f))); from.text = $"{Flow.Chapters[n.chapter].place}      {n.from}"; var foot = UiKit.Shadowed(UiKit.Label(g.transform, "아래", mid, new Vector2(0, -492), new Vector2(1200, 36), 22, TextAnchor.MiddleCenter, new Color(.93f, .91f, .85f, .7f))); foot.text = $"모은 편지  {Letters.Count} / {Letters.All.Length}      [E] 접는다"; SoundBank.Play2D(SoundId.Bandage, .35f); return v;
        }
        /// 누런 종이: 자잘한 얼룩, 접은 자국, 그어진 줄
        static Texture2D Paper(Letters.Note n)
        {
            const int w = 470, h = 380; var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[w * h]; float seed = n.id.GetHashCode() % 977; bool lined = n.id == "city2" || n.id == "pass1" || n.id == "bridge1";
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float a = Mathf.PerlinNoise(x * .012f + seed, y * .012f) * .09f + Mathf.PerlinNoise(x * .21f, y * .21f + seed) * .035f, edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)), dark = Mathf.Exp(-edge / 9f) * .10f; float fold = Mathf.Exp(-Mathf.Abs(y - h / 3f) / 1.3f) + Mathf.Exp(-Mathf.Abs(y - h * 2f / 3f) / 1.3f) + Mathf.Exp(-Mathf.Abs(x - w / 2f) / 1.3f) * .6f; float v = .97f - a - dark - fold * .055f; var c = new Color(v, v * .955f, v * .86f, 1f); if (lined && y % 27 == 9) c = Color.Lerp(c, new Color(.45f, .56f, .72f), .38f); px[y * w + x] = c;
            }
            t.SetPixels32(px); t.Apply(false); return t;
        }
        void Update()
        {
            float age = Time.unscaledTime - born; all.alpha = Mathf.Clamp01(age * 5f); sheet.localScale = Vector3.one * Mathf.Lerp(.96f, 1f, Mathf.SmoothStep(0, 1, age * 4f)); if (age < .45f) return; var key = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            if (key != null && key.anyKey.wasPressedThisFrame || mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) || pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) Fold();
        }
        public void Fold() { if (live != this) return; live = null; shut = Time.unscaledTime; SoundBank.Play2D(SoundId.PhoneTap, .3f); done?.Invoke(); Destroy(gameObject); }
        void OnDestroy() { if (live == this) live = null; if (made != null) Destroy(made); }
    }
}
