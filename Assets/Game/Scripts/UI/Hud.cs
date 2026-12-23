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
        public string startCard = "18:40   동원훈련장\n집까지 41km";

        static readonly Vector2 Mid = new Vector2(.5f, .5f);
        static readonly Color Paper = new Color(.93f, .91f, .85f);
        const string Controls =
            "이동 WASD   달리기 Shift   앉기 Ctrl\n사격 왼쪽 버튼   조준 오른쪽 버튼\n재장전 R 짧게   탄창 확인 R 길게\n" +
            "휴대폰 Tab   손전등 F\n줍기 E   붕대 H\n일시정지 Esc   도움말 F1   화면 정보 F2";

        RectTransform[] cross;
        Image hitMark, vignette, black, barBack, bar;
        Text prompt, speech, card, help, big, small, notice;
        CanvasGroup crossGroup, dotGroup;
        public StatusHud Status { get; private set; }
        float speechUntil, hitUntil, hurt, spread, noticeUntil;
        bool helpOpen = true;
        float helpUntil = 14f;

        public static void Say(string text)
        {
            if (I == null || string.IsNullOrEmpty(text)) return;
            I.speech.text = text;
            I.speechUntil = Time.time + 2f + text.Length * .06f;
        }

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
            speech = UiKit.Shadowed(UiKit.Label(t, "말", new Vector2(.5f, 0), new Vector2(0, 130), new Vector2(1300, 90), 32, TextAnchor.LowerCenter, Paper));
            notice = UiKit.Shadowed(UiKit.Label(t, "알림", Vector2.one, new Vector2(-50, -294), new Vector2(620, 80), 24, TextAnchor.UpperRight, Paper));
            card = UiKit.Shadowed(UiKit.Label(t, "시작 카드", new Vector2(0, 0), new Vector2(60, 150), new Vector2(900, 130), 40, TextAnchor.LowerLeft, Paper));
            card.text = startCard;
            help = UiKit.Shadowed(UiKit.Label(t, "도움말", new Vector2(0, 1), new Vector2(50, -50), new Vector2(800, 260), 23, TextAnchor.UpperLeft, Paper));
            help.text = Controls;

            Status = StatusHud.Create(t, rig);
            black = UiKit.Fill(t, "암전", new Color(.02f, .02f, .025f, 0));
            big = UiKit.Label(t, "큰 글", Mid, new Vector2(0, 170), new Vector2(1400, 90), 54, TextAnchor.MiddleCenter, Paper);
            small = UiKit.Label(t, "작은 글", Mid, new Vector2(0, -60), new Vector2(1200, 420), 28, TextAnchor.MiddleCenter, Paper);
        }

        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            rig.weapon.HitEnemy += head => { hitUntil = Time.time + .13f; hitMark.color = head ? new Color(1f, .55f, .3f) : Color.white; };
            rig.weapon.MagazineChecked += Say;
            rig.vitals.Message += Say;
            rig.health.Damaged += _ => hurt = 1f;
            rig.phone.Received += m => { notice.text = $"휴대폰이 울린다 (Tab)\n{m.sender}"; noticeUntil = Time.time + 5f; };
        }

        void Update()
        {
            var phase = GameSession.Instance.Phase;
            bool playing = phase == SessionPhase.Playing;
            if (rig.inputs.helpDown) { helpOpen = !(helpOpen && Time.timeSinceLevelLoad < helpUntil); helpUntil = float.MaxValue; }

            // 조준점
            var weapon = rig.weapon;
            float want = 8f + (1f - weapon.Aim01) * 10f + rig.controller.PlanarSpeed * 2.4f;
            spread = Mathf.Lerp(spread, want, 14f * Time.deltaTime);
            cross[0].anchoredPosition = Vector2.left * spread; cross[1].anchoredPosition = Vector2.right * spread;
            cross[2].anchoredPosition = Vector2.up * spread; cross[3].anchoredPosition = Vector2.down * spread;
            // 겨누면 선은 사라지고 가운데 점만 남는다
            dotGroup.alpha = playing && !weapon.Lowered && weapon.Current == Weapon.State.Ready ? 1f : 0f;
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

            float age = Time.timeSinceLevelLoad;
            card.enabled = playing && age < 6f;
            card.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.Clamp01(age * 1.2f) * Mathf.Clamp01(6f - age));
            help.enabled = playing && helpOpen && age < helpUntil;

            UpdateOverlay(phase);
        }

        void UpdateOverlay(SessionPhase phase)
        {
            float target = phase == SessionPhase.Playing ? 0f : phase == SessionPhase.Paused ? .72f : .94f;
            float alpha = Mathf.MoveTowards(black.color.a, target, Time.unscaledDeltaTime * (phase == SessionPhase.Paused ? 8f : 1.4f));
            black.color = new Color(.02f, .02f, .025f, alpha);
            big.enabled = small.enabled = phase != SessionPhase.Playing;
            switch (phase)
            {
                case SessionPhase.Paused:
                    big.text = "일시정지";
                    small.text = $"왼쪽 버튼 또는 Esc   계속하기\nBackspace   처음부터\nA / D   마우스 감도  {rig.inputs.mouseSensitivity * 100f:0.0}\n\n{Controls}";
                    break;
                case SessionPhase.Dead:
                    big.text = "";
                    small.text = LastFamilyMessage();
                    break;
                case SessionPhase.Complete:
                    var s = Telemetry.Current;
                    big.text = "훈련장을 벗어났다";
                    small.text = $"걸린 시간  {Mathf.FloorToInt(s.minutes)}분 {Mathf.FloorToInt(s.minutes * 60) % 60}초\n지나친 적  {s.enemiesLeft}명\n" +
                                 $"남은 탄약  {s.roundsLeft}발\n배터리  {s.batteryLeft * 100:0}%\n\n[시험용] 명중률 {s.accuracy * 100:0}%   쏜 탄 {s.shots}   사망 {s.deaths}\n\nBackspace   다시 하기";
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
