using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>게임 전체의 차례: 제목 화면, 미션 하나하나, 이어하기. 저장 파일은 이 PC에만 있다.</summary>
    public static class Flow
    {
        public sealed class Chapter { public string when, place, scene; public int left; public bool ready; public string Name => $"미션 {Number}   {place}"; public int Number; }
        public static readonly Chapter[] Chapters =
        {
            new Chapter { Number = 1, when = "첫날 저녁", place = "동원훈련장", left = 41, scene = "Prototype", ready = true },
            new Chapter { Number = 2, when = "둘째 날 아침", place = "들판", left = 38, scene = "War", ready = true },
            new Chapter { Number = 3, when = "둘째 날 밤", place = "고갯마루", left = 27, scene = "Pass", ready = true },
            new Chapter { Number = 4, when = "셋째 날 낮", place = "신도시", left = 14, scene = "City", ready = true },
            new Chapter { Number = 5, when = "넷째 날 새벽", place = "한강 다리", left = 5, scene = "Bridge", ready = true },
            new Chapter { Number = 6, when = "넷째 날 아침", place = "우리 동네", left = 2, scene = "Home", ready = true },
        };
        public const string TitleScene = "War";
        public static readonly string[] Levels = { "쉬움", "보통", "어려움" };

        [Serializable] public class Save { public int chapter = -1, reached = 0, stage, level = 1; public string checkpoint = ""; public List<string> keys = new List<string>(); public List<int> values = new List<int>(); }
        [NoAutoStaticsCleanup] static Save data; [NoAutoStaticsCleanup] static int now = -1; [NoAutoStaticsCleanup] public static bool NoDisk;
        static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");
        public static Save Data { get { if (data == null) { data = new Save(); try { if (!NoDisk && File.Exists(FilePath)) data = JsonUtility.FromJson<Save>(File.ReadAllText(FilePath)) ?? new Save(); } catch (Exception e) { Debug.LogWarning($"저장 파일을 읽지 못했다: {e.Message}"); } } return data; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data = null; now = -1; NoDisk = AtTitle = Robot = false; Free = null; Mercy = 1f; }

        /// <summary>제목 화면을 보여 주는 중이다. 전장 장면이 이것을 보고 전투를 배경으로만 튼다.</summary>
        [NoAutoStaticsCleanup] public static bool AtTitle;

        /// <summary>자유 전투에서 고른 것: 맡을 일(0 소총, 1 저격, 2 기관총, 3 바주카포, 4 전차)과 때</summary>
        public sealed class Fight { public int map, role, sky, day; public bool night, stand; public string Key => day > 0 ? $"free_t{day}" : stand ? $"free_s{map}{(night ? "n" : "d")}" : $"free_{(map == 0 ? "" : map + "_")}{role}{(night ? "n" : "d")}"; }
        /// <summary>자유 전투의 싸움터: 이름, 장면, 전차를 몰 수 있는가, 때 (-1 고를 수 있음, 0 낮만, 1 밤만), 이기고 졌을 때의 말</summary>
        public static readonly (string name, string scene, bool tank, int when, string won, string lost)[] Grounds = { ("들판", "War", true, -1, "들판을 되찾았다", "들판을 내주었다"), ("신도시", "City", false, 0, "거리를 되찾았다", "거리를 내주었다"), ("고갯마루", "Pass", false, 1, "고개를 되찾았다", "고개를 내주었다") };
        /// <summary>자유 전투를 하는 중이면 그 조건, 이야기를 하는 중이면 없음</summary>
        [NoAutoStaticsCleanup] public static Fight Free;
        /// <summary>자유 전투와 버티기의 날씨: 0 맑음, 1 비, 2 안개</summary>
        public static int Sky { get => Chosen("free_sky"); set { Keep("free_sky", value); Write(); } }
        /// <summary>고른 총 무늬</summary>
        public static int Paint { get => Chosen("free_paint"); set { Keep("free_paint", value); Write(); } }
        public static readonly string[] Jobs = { "소총", "저격", "기관총", "바주카포", "전차" };
        /// <summary>자유 전투, 또는 끝없이 몰려오는 적을 막는 버티기(stand)를 시작한다</summary>
        public static void Skirmish(int map, int role, bool night, bool stand = false)
        {
            var ground = Grounds[map]; if ((!ground.tank || stand) && role == 4) role = 0; if (ground.when >= 0) night = ground.when == 1; Keep("free_map", map); Keep("free_role", role); Keep("free_night", night ? 1 : 0); Begin(new Fight { map = map, role = role, night = night, stand = stand, sky = Mathf.Clamp(Sky, 0, 2) });
        }
        /// <summary>정해진 조건으로 싸움을 시작한다. 오늘의 싸움과 다시 하기가 쓴다</summary>
        public static void Begin(Fight f)
        {
            var ground = Grounds[f.map];
            AtTitle = false; now = -1; opening = false; Resume = 0; Checkpoint.Last = null; Mission1.StartAt = null; Free = f; string mode = f.day > 0 ? "오늘의 싸움" : f.stand ? "버티기" : "자유 전투", air = f.sky == 1 ? "   비" : f.sky == 2 ? "   안개" : ""; Write(); Loading.Go(ground.scene, new Chapter { when = (f.map == 1 ? $"{mode}   한낮" : f.night ? $"{mode}   달밤" : $"{mode}   아침") + air, place = ground.name, left = -1 });
        }
        static void Keep(string key, int value) { int k = Data.keys.IndexOf(key); if (k < 0) { Data.keys.Add(key); Data.values.Add(value); } else Data.values[k] = value; }
        /// <summary>가장 높은 점수를 적는다. 새 기록이면 참</summary>
        public static bool Record(string key, int score) { if (score <= Chosen(key)) return false; Keep(key, score); Write(); return true; }

        /// <summary>차례대로 하는 중인가. 장면을 편집기에서 바로 열었으면 거짓이다.</summary>
        public static bool Running => now >= 0;
        public static int Current => now;
        /// <summary>이 미션을 이야기부터 처음 시작하는가. 한 번 읽으면 지워진다.</summary>
        [NoAutoStaticsCleanup] static bool opening; public static bool Opening { get { bool o = opening; opening = false; return o; } }
        public static bool CanContinue => Data.chapter >= 0 && Data.chapter < Chapters.Length && Chapters[Data.chapter].ready;
        /// <summary>받는 피해의 배율: 쉬움, 보통, 어려움</summary>
        public static float Hurt => (Data.level == 0 ? .45f : Data.level == 2 ? 1.3f : 1f) * Mercy;
        /// <summary>같은 고비에서 거듭 쓰러지면 받는 피해를 줄인다. 두 번째부터 .85, .7, .55, 그 뒤로 .5</summary>
        [NoAutoStaticsCleanup] public static float Mercy = 1f; public static float Ease(int falls) => Mathf.Max(.5f, 1f - .15f * Mathf.Max(0, falls - 1));
        /// <summary>자동 조종으로 도는 중이다. 난이도를 실제 게임처럼 건다</summary>
        [NoAutoStaticsCleanup] public static bool Robot; public static bool Scaled => Running || Free != null || Robot;

        public static void Write() { if (NoDisk) return; try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); } catch (Exception e) { Debug.LogWarning($"저장하지 못했다: {e.Message}"); } }
        public static void Choose(string key, int value) { int k = Data.keys.IndexOf(key); if (k < 0) { Data.keys.Add(key); Data.values.Add(value); } else Data.values[k] = value; if (Running) Write(); }
        public static int Chosen(string key, int otherwise = 0) { int k = Data.keys.IndexOf(key); return k < 0 ? otherwise : Data.values[k]; }

        /// <summary>미션 안의 저장 지점. 미션 1은 Checkpoint 전체를, 큰 전투는 고비의 번호를 적는다.</summary>
        public static void Mark(int stage, Checkpoint point = null) { if (!Running) return; Data.chapter = now; Data.stage = stage; Data.checkpoint = point == null ? "" : JsonUtility.ToJson(point); Write(); }

        public static void NewGame() { var old = Data; data = new Save { level = old.level, reached = old.reached }; for (int i = 0; i < old.keys.Count; i++) if (old.keys[i].StartsWith("free_") || old.keys[i].StartsWith("feat_") || old.keys[i].StartsWith("note_")) Keep(old.keys[i], old.values[i]); Begin(0); }
        /// <summary>미션을 이야기부터 시작한다.</summary>
        public static void Begin(int chapter) { AtTitle = false; Free = null; now = chapter; opening = true; Checkpoint.Last = null; Mission1.StartAt = null; Data.chapter = chapter; Data.stage = 0; Data.checkpoint = ""; Data.reached = Mathf.Max(Data.reached, chapter); Write(); Loading.Go(Chapters[chapter].scene, Chapters[chapter]); }
        public static void Continue()
        {
            if (!CanContinue) return; AtTitle = false; Free = null; now = Data.chapter; opening = Data.stage == 0 && Data.checkpoint == ""; Checkpoint.Last = null; Mission1.StartAt = null; if (Data.checkpoint != "") { try { Checkpoint.Last = JsonUtility.FromJson<Checkpoint>(Data.checkpoint); } catch (Exception) { opening = true; } } Resume = Data.stage; Loading.Go(Chapters[now].scene, Chapters[now]);
        }
        /// <summary>이어 할 고비. 읽는 쪽이 지운다.</summary>
        [NoAutoStaticsCleanup] public static int Resume;
        /// <summary>지금 미션을 끝냈다. 다음 미션이 있으면 그리로, 없으면 제목 화면으로 간다.</summary>
        /// 다음에 할 미션. 아직 만들지 않은 것은 건너뛴다
        static int After { get { for (int n = now + 1; n < Chapters.Length; n++) if (Chapters[n].ready) return n; return -1; } }
        public static void Next() { int n = After; if (now >= 0 && n > 0) Begin(n); else { if (now >= 0) { Data.chapter = -1; Write(); } Title(); } }
        public static bool HasNext => now >= 0 && After > 0;
        public static void Title() { now = -1; Free = null; AtTitle = true; Loading.Go(TitleScene, null); }
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>장면을 불러오는 동안의 검은 화면. 미션의 때와 곳, 집까지 남은 거리를 보여 준다.</summary>
    public class Loading : MonoBehaviour
    {
        [NoAutoStaticsCleanup] static Loading live; Image black, line; Text text, tip; float alpha, target = 1f; public static bool Busy => live != null;
        static readonly string[] tips = { "바로 앞의 적은 [B] 개머리판으로 친다. 재장전하다가도 칠 수 있다.", "자유 전투와 버티기에서 스무 번을 이어 쓰러뜨리면 전투기가 도우러 온다.", "해낸 일이 쌓이면 총 무늬가 하나씩 열린다. 설정에서 고른다.", "겨누고 쏘면 멀리서도 맞는다. 달리면서 쏘면 거의 맞지 않는다.", "포탄 소리가 커지면 [Z]로 엎드린다. 엎드리면 파편을 거의 맞지 않는다.", "전차는 옆과 뒤가 약하다. 앞에서는 두 발이 필요하다.", "낮은 담과 모래주머니는 [Space]로 넘는다.", "저격총은 [Shift]를 눌러 숨을 참으면 흔들리지 않는다.", "분대원이 외치는 방향은 내가 보는 쪽이 열두 시다.", "엄폐물 옆에서 겨누면 몸을 기울여 내다본다. 앉아 있으면 위로도 내다본다.", "[X]를 누르면 분대가 보는 곳으로 가서 숨는다. 다시 누르면 돌아온다.", "세워 둔 총과 두고 간 가방에는 누군가의 편지가 끼워져 있다.", "안테나를 진 적은 지휘관이다. 쓰러뜨리면 둘레의 분대가 물러난다.", "붉은 드럼통은 쏘면 터진다. 적이 뒤에 숨었을 때가 좋다.", "안개가 끼면 적도 멀리 보지 못한다." };

        public static void Go(string scene, Flow.Chapter chapter)
        {
            if (live != null) return; Time.timeScale = 1f; Flow.Mercy = 1f; var g = new GameObject("불러오는 중"); DontDestroyOnLoad(g); live = g.AddComponent<Loading>(); live.StartCoroutine(live.Run(scene, chapter));
        }

        IEnumerator Run(string scene, Flow.Chapter chapter)
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 100; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var paper = new Color(.93f, .91f, .85f);
            black = UiKit.Fill(transform, "검은 화면", Color.clear); text = UiKit.Label(transform, "글", new Vector2(.5f, .5f), Vector2.zero, new Vector2(1500, 320), 38, TextAnchor.MiddleCenter, paper); text.supportRichText = true; text.lineSpacing = 1.35f; text.text = chapter == null ? "<size=104>귀가</size>\nTHE WAY HOME" : $"{chapter.when}\n<size=66>{chapter.place}</size>\n{(chapter.left < 0 ? "거점을 차례로 빼앗고 지킨다" : $"집까지 {chapter.left} km")}";
            tip = UiKit.Label(transform, "도움말", new Vector2(.5f, 0), new Vector2(0, 92), new Vector2(1500, 40), 24, TextAnchor.MiddleCenter, new Color(paper.r, paper.g, paper.b, .6f)); tip.supportRichText = true; tip.text = chapter == null ? "" : tips[UnityEngine.Random.Range(0, tips.Length)].Replace("[", "<color=#EDB861>[").Replace("]", "]</color>"); line = UiKit.Box(transform, "진행", new Vector2(.5f, 0), new Vector2(0, 66), new Vector2(0, 3), new Color(.93f, .72f, .38f, .8f));
            while (alpha < 1f) yield return null; float began = Time.unscaledTime; AsyncOperation load = null;
#if UNITY_EDITOR
            string path = null; foreach (var id in UnityEditor.AssetDatabase.FindAssets($"{scene} t:Scene")) { string p = UnityEditor.AssetDatabase.GUIDToAssetPath(id); if (Path.GetFileNameWithoutExtension(p) == scene && p.StartsWith("Assets/Game/")) path = p; } if (path != null) load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            load = SceneManager.LoadSceneAsync(scene);
#endif
            if (load == null) { Debug.LogError($"장면을 찾지 못했다: {scene}"); Destroy(gameObject); live = null; yield break; }
            load.allowSceneActivation = false; while (load.progress < .9f || Time.unscaledTime - began < (chapter == null ? 1.2f : 2.2f)) { line.rectTransform.sizeDelta = new Vector2(420f * Mathf.Clamp01(load.progress / .9f), 3); yield return null; }
            load.allowSceneActivation = true; while (!load.isDone) yield return null; yield return null; yield return null; target = 0f; while (alpha > 0f) yield return null; live = null; Destroy(gameObject);
        }

        void Update() { alpha = Mathf.MoveTowards(alpha, target, Mathf.Min(Time.unscaledDeltaTime, .05f) * (target > 0f ? 3f : 1.3f)); if (black == null) return; black.color = new Color(.02f, .02f, .025f, alpha); float a = target > 0f ? alpha : alpha * alpha; text.color = new Color(.93f, .91f, .85f, a); tip.color = new Color(.93f, .91f, .85f, a * .6f); line.color = new Color(.93f, .72f, .38f, a * .8f); }
        void OnDestroy() { if (live == this) live = null; }
    }
}
