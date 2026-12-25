using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>화면 표시. 체력, 탄창, 레이더는 StatusHud가 그린다.</summary>
    public class Hud : MonoBehaviour
    {
        [NoAutoStaticsCleanup] static Hud I;
        public PlayerRig rig;
        public PlayerInteractor interactor;
        static readonly Vector2 Mid = new Vector2(.5f, .5f);
        static readonly Color Paper = new Color(.93f, .91f, .85f), Amber = new Color(.96f, .70f, .30f);
        public const string Controls =
            "[W A S D] 걷기   [Shift] 달리기   [C] 앉기   [Z] 엎드리기\n[Space] 넘기   [왼쪽 버튼] 쏘기   [오른쪽 버튼] 겨누기\n[R] 재장전   [R] 길게 눌러 탄창 확인   [B] 개머리판으로 치기\n" +
            "[1] [2] [3] 주무기   [Q] 바주카포   [G] 수류탄   [T] 포격 부르기   [V] 드론 띄우기\n[X] 보는 곳으로 분대 보내기, 다시 부르기\n[휠] 조준경 배율   [Shift] 숨 참기\n[E] 줍기 · 타기   [H] 붕대   [F] 손전등   [Tab] 휴대폰\n[Esc] 일시정지   [F1] 도움말   [F2] 화면 정보";

        RectTransform[] cross;
        Image hitMark, vignette, black, barBack, bar;
        Text prompt, speech, title, help, big, small, notice, hint, objective, objectiveName, saved;
        CanvasGroup crossGroup, dotGroup, objectiveGroup;
        Plate[] plates;
        public StatusHud Status { get; private set; }
        float speechUntil, hitUntil, hurt, spread, noticeUntil, hintUntil, objectiveAt = -99f, savedUntil;
        bool helpOpen, curtain;

        /// <summary>한 문장을 읽는 데 주는 시간(초)</summary>
        public static float ReadingTime(string text) => 2f + Lang.T(text).Length * (Lang.English ? .042f : .06f);

        public static void Say(string text)
        {
            if (I == null || string.IsNullOrEmpty(text)) return;
            I.speech.text = text;
            I.speechUntil = Time.time + ReadingTime(text);
        }

        /// <summary>왼쪽 위의 목표. 비우면 사라진다. 바뀔 때만 다시 밝아진다.</summary>
        public static void Objective(string text)
        {
            if (I == null || I.objective.text == (text ?? "")) return;
            I.objective.text = text ?? ""; I.objectiveAt = Time.time;
            if (!string.IsNullOrEmpty(text)) SoundBank.Play2D(SoundId.PhoneTap, .25f);
        }

        /// <summary>조작 안내. 대괄호 안의 키는 색을 달리한다. 비우면 사라진다.</summary>
        public static void Hint(string text, float seconds = 9999f)
        {
            if (I == null) return;
            I.hint.text = (text ?? "").Replace("[", "<color=#F5B34D>[").Replace("]", "]</color>");
            I.hintUntil = string.IsNullOrEmpty(text) ? 0f : Time.time + seconds;
        }

        /// <summary>검은 화면 위의 큰 글. 비우면 화면이 서서히 밝아진다.</summary>
        public static void Title(string text)
        {
            if (I == null) return;
            I.curtain = !string.IsNullOrEmpty(text);
            if (I.curtain) { I.title.text = text; I.black.color = new Color(.02f, .02f, .025f, 1f); }
        }

        /// <summary>이야기 장면 동안 화면 표시를 모두 치운다.</summary>
        /// <summary>쓰러졌을 때와 끝났을 때의 글을 미션이 정한다. 없으면 미션 1의 글이 나온다.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] public static System.Func<SessionPhase, (string, string)> Words;
        /// <summary>탈것을 모는 동안 체력과 탄창을 감춘다</summary>
        public static void Vehicle(bool on) { if (I != null) I.Status.GetComponent<Canvas>().enabled = !on; }
        public static void Hide(bool hide) { if (I != null) I.GetComponent<Canvas>().enabled = !hide; }

        /// <summary>포격으로 길이 바뀌면 레이더의 지도를 새로 그린다.</summary>
        public static void Resurvey() { if (I != null) I.Status.Resurvey(); }

        public static void Saved() { if (I != null) I.savedUntil = Time.time + 2.4f; }

        public string ObjectiveText => objective.text;
        public string HintText => Time.time < hintUntil ? hint.text : "";
        public bool Dark => black.color.a > .5f;

        /// <summary>조준점의 네 선과 가운데 점이 보이는 정도 (0~1).</summary>
        public float CrossVisible => crossGroup.alpha;
        public float DotVisible => dotGroup.alpha;

        public string Speech => Time.time < speechUntil ? speech.text : "";

        void Awake()
        {
            I = this;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            Transform t = transform;

            vignette = UiKit.Fill(t, "피격 테두리", new Color(.5f, .04f, .03f, 0));
            vignette.sprite = VignetteSprite();

            var c = UiKit.Rect(t, "조준점", Mid, Vector2.zero, Vector2.one);
            crossGroup = c.gameObject.AddComponent<CanvasGroup>();
            cross = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                // 밝은 담장과 어두운 나무 앞에서 모두 보이도록 흰 선에 검은 테두리를 두른다
                var line = i < 2 ? new Vector2(12, 3) : new Vector2(3, 12);
                cross[i] = UiKit.Box(c, "선 테두리", Mid, Vector2.zero, line + Vector2.one * 3f, new Color(0, 0, 0, .92f)).rectTransform;
                UiKit.Box(cross[i], "선", Mid, Vector2.zero, line, Color.white);
            }
            var d = UiKit.Rect(t, "가운데 점", Mid, Vector2.zero, Vector2.one);
            dotGroup = d.gameObject.AddComponent<CanvasGroup>();
            var round = DotSprite();
            UiKit.Box(d, "점 테두리", Mid, Vector2.zero, new Vector2(10, 10), new Color(0, 0, 0, .92f)).sprite = round;
            UiKit.Box(d, "점", Mid, Vector2.zero, new Vector2(5, 5), Color.white).sprite = round;
            hitMark = UiKit.Box(t, "명중", Mid, Vector2.zero, new Vector2(10, 10), Color.clear);
            hitMark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);

            prompt = UiKit.Shadowed(UiKit.Label(t, "상호작용", Mid, new Vector2(0, -90), new Vector2(700, 40), 26, TextAnchor.MiddleCenter, Paper));
            barBack = UiKit.Box(t, "진행 바탕", Mid, new Vector2(0, -130), new Vector2(260, 6), new Color(0, 0, 0, .5f));
            bar = UiKit.Box(barBack.transform, "진행", new Vector2(0, .5f), Vector2.zero, new Vector2(0, 6), Paper);
            speech = UiKit.Subtitle(UiKit.Shadowed(UiKit.Label(t, "말", new Vector2(.5f, 0), new Vector2(0, 130), new Vector2(1300, 90), 32, TextAnchor.LowerCenter, Paper)));
            notice = UiKit.Shadowed(UiKit.Label(t, "알림", Vector2.one, new Vector2(-50, -294), new Vector2(620, 80), 24, TextAnchor.UpperRight, Paper));
            hint = UiKit.Shadowed(UiKit.Label(t, "조작 안내", new Vector2(.5f, 0), new Vector2(0, 74), new Vector2(1300, 40), 26, TextAnchor.LowerCenter, Paper));
            hint.supportRichText = true;

            var goal = UiKit.Rect(t, "목표", new Vector2(0, 1), new Vector2(54, -48), new Vector2(900, 90));
            objectiveGroup = goal.gameObject.AddComponent<CanvasGroup>();
            var mark = UiKit.Box(goal, "표시", new Vector2(0, 1), new Vector2(8, -13), new Vector2(11, 11), Amber).rectTransform;
            mark.pivot = Mid; mark.localRotation = Quaternion.Euler(0, 0, 45);
            objectiveName = UiKit.Shadowed(UiKit.Label(goal, "이름", new Vector2(0, 1), new Vector2(24, 0), new Vector2(200, 26), 20, TextAnchor.MiddleLeft, Amber));
            objectiveName.text = "목표";
            objective = UiKit.Shadowed(UiKit.Label(goal, "내용", new Vector2(0, 1), new Vector2(0, -30), new Vector2(490, 40), 29, TextAnchor.UpperLeft, Paper));
            saved = UiKit.Shadowed(UiKit.Label(goal, "저장", new Vector2(0, 1), new Vector2(0, -88), new Vector2(400, 30), 21, TextAnchor.UpperLeft, new Color(Paper.r, Paper.g, Paper.b, .75f)));
            saved.text = "저장했다";
            help = UiKit.Shadowed(UiKit.Label(t, "도움말", new Vector2(0, 1), new Vector2(54, -186), new Vector2(1200, 260), 23, TextAnchor.UpperLeft, Paper));
            help.text = Controls;

            plates = new[] { new Plate(objective, .78f, 30f), new Plate(saved, .5f), new Plate(speech), new Plate(notice), new Plate(hint), new Plate(help, .72f), new Plate(prompt, .5f) };

            Guide.Create(t, rig);
            Status = StatusHud.Create(t, rig);
            black = UiKit.Fill(t, "암전", new Color(.02f, .02f, .025f, 1f));      // 장면이 열릴 때마다 어둠에서 밝아진다
            title = UiKit.Label(t, "제목", Mid, Vector2.zero, new Vector2(1400, 300), 40, TextAnchor.MiddleCenter, Paper);
            title.lineSpacing = 1.35f; title.supportRichText = true; title.color = Color.clear;
            big = UiKit.Label(t, "큰 글", Mid, new Vector2(0, 170), new Vector2(1400, 90), 54, TextAnchor.MiddleCenter, Paper);
            small = UiKit.Label(t, "작은 글", Mid, new Vector2(0, -60), new Vector2(1200, 420), 28, TextAnchor.MiddleCenter, Paper);
        }

        void OnDestroy() { if (I == this) { I = null; Words = null; } }

        void Start()
        {
            rig.weapon.HitEnemy += head => { hitUntil = Time.time + .13f; hitMark.color = head ? new Color(1f, .55f, .3f) : Color.white; };
            rig.weapon.MagazineChecked += Say;
            rig.vitals.Message += Say;
            rig.health.Damaged += _ => hurt = 1f;
            rig.phone.Received += m => { notice.text = $"휴대폰이 울린다 (Tab)\n{m.sender}"; noticeUntil = Time.time + 6f; };
        }

        void Update()
        {
            var phase = GameSession.Instance.Phase;
            bool playing = phase == SessionPhase.Playing;
            if (rig.inputs.helpDown) helpOpen = !helpOpen;

            // 조준점
            var weapon = rig.weapon;
            float want = 8f + (1f - weapon.Aim01) * 10f + rig.controller.PlanarSpeed * 2.4f;
            spread = Mathf.Lerp(spread, want, 14f * Time.deltaTime);
            cross[0].anchoredPosition = Vector2.left * spread; cross[1].anchoredPosition = Vector2.right * spread;
            cross[2].anchoredPosition = Vector2.up * spread; cross[3].anchoredPosition = Vector2.down * spread;
            // 겨누면 선은 사라지고 가운데 점만 남는다
            dotGroup.alpha = playing && !rig.Held && !weapon.Lowered && weapon.Current == Weapon.State.Ready ? 1f : 0f;
            crossGroup.alpha = dotGroup.alpha * (1f - weapon.Aim01);
            hitMark.enabled = playing && Time.time < hitUntil;

            // 다칠수록 화면 가장자리가 붉어진다
            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.3f);
            float missing = 1f - rig.health.Current / rig.health.Max;
            float pulse = missing > .6f ? Mathf.Sin(Time.time * 5f) * .08f : 0f;
            vignette.color = new Color(.42f, .03f, .02f, Mathf.Clamp01(missing * .5f + hurt * .35f + pulse));

            prompt.text = playing && interactor.Target != null ? $"[E] {interactor.Target.Prompt}" : "";
            float progress = rig.vitals.BandageProgress;
            barBack.gameObject.SetActive(playing && rig.vitals.IsBandaging);
            bar.rectTransform.sizeDelta = new Vector2(260f * progress, 6);
            speech.enabled = Time.time < speechUntil && playing;
            notice.enabled = Time.time < noticeUntil && playing;

            hint.enabled = Time.time < hintUntil && playing;
            help.enabled = playing && helpOpen;

            // 목표는 바뀐 직후에 밝고, 읽을 시간이 지나면 흐려진다. 화면 정보를 끄면(F2) 아예 사라진다
            float since = Time.time - objectiveAt;
            float calm = Status.Shown ? .94f : 0f;
            objectiveGroup.alpha = !playing || objective.text == "" ? 0f : Mathf.Clamp01(since * 3f) * Mathf.Lerp(1f, calm, (since - 7f) / 2f);
            saved.enabled = Time.time < savedUntil;
            foreach (var plate in plates) plate.Follow();

            UpdateOverlay(phase);
        }

        void UpdateOverlay(SessionPhase phase)
        {
            float target = phase == SessionPhase.Playing ? (curtain ? 1f : 0f) : phase == SessionPhase.Paused ? 0f : phase == SessionPhase.Complete && Cinema.Staying ? .66f : .94f;
            float alpha = Mathf.MoveTowards(black.color.a, target, Time.unscaledDeltaTime * (phase == SessionPhase.Paused ? 8f : 1.4f));
            black.color = new Color(.02f, .02f, .025f, alpha);
            title.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.MoveTowards(title.color.a, curtain && phase == SessionPhase.Playing ? 1f : 0f, Time.unscaledDeltaTime * (curtain ? .9f : 2.5f)));
            big.enabled = small.enabled = phase is SessionPhase.Dead or SessionPhase.Complete;
            if (Words != null && big.enabled) { (big.text, small.text) = Words(phase); return; }
            switch (phase)
            {
                case SessionPhase.Dead:
                    big.text = "";
                    small.text = LastFamilyMessage();
                    break;
                case SessionPhase.Complete:
                    var s = Telemetry.Current;
                    big.text = "집까지 41km";
                    small.text = $"미션 1   동원훈련장   끝\n\n걸린 시간  {Mathf.FloorToInt(s.minutes)}분 {Mathf.FloorToInt(s.minutes * 60) % 60}초\n지나친 적  {s.enemiesLeft}명\n" +
                                 $"남은 탄약  {s.roundsLeft}발\n배터리  {s.batteryLeft * 100:0}%\n명중률  {s.accuracy * 100:0}%";
                    break;
            }
        }

        string LastFamilyMessage()
        {
            var all = rig.phone.Messages;
            for (int i = all.Count - 1; i >= 0; i--) if (all[i].sender == "엄마" || all[i].sender == "지은") return $"{all[i].sender}\n\n\"{all[i].body}\"";
            return "엄마\n\n\"훈련 끝나면 전화해.\"";
        }

        static Sprite DotSprite()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + .5f - n * .5f, dy = y + .5f - n * .5f;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n * .5f - Mathf.Sqrt(dx * dx + dy * dy))));
                }
            tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), Vector2.one * .5f);
        }

        static Sprite VignetteSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1;
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 1.45f, Mathf.Sqrt(dx * dx + dy * dy)))));
                }
            tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), Vector2.one * .5f);
        }
    }
}
