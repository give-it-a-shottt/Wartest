using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WayHome
{
    public enum SessionPhase { Playing, Paused, Dead, Complete }

    /// <summary>시작, 일시정지, 사망, 도착.</summary>
    [DefaultExecutionOrder(-95)]
    public class GameSession : MonoBehaviour
    {
        [NoAutoStaticsCleanup] public static GameSession Instance { get; private set; }
        public static bool IsPlaying => Instance == null || Instance.Phase == SessionPhase.Playing;

        public PlayerRig rig;

        public SessionPhase Phase { get; private set; }
        public string LogPath { get; private set; }
        float phaseStart;
        bool hadFocus;
        [NoAutoStaticsCleanup] static bool sameRun;     // 저장 지점에서 이어 하면 기록을 이어서 센다

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => sameRun = false;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            if (!sameRun) Telemetry.Current = new Telemetry();
            sameRun = false;
        }

        void OnDestroy() { if (Instance == this) Instance = null; Time.timeScale = 1f; }

        void Start()
        {
            rig.health.Damaged += d => { Telemetry.Current.damageTaken += d.amount; SoundBank.Play2D(SoundId.Hurt, .8f); };
            rig.health.Died += _ => OnDeath();
            if (Flow.AtTitle) return; if (Flow.Scaled) rig.health.hurt = Flow.Hurt;
            LockCursor(true);
        }

        Panel panel;
        System.Collections.Generic.List<Menu.Item> PauseItems(Menu m) { var list = Paused(m); if (Flow.Free != null) { list.RemoveAt(1); list[1] = new Menu.Item("이 싸움을 처음부터", () => Restart(false)); } if (!rig.Held && !Cinema.Playing) list.Insert(Flow.Free != null ? 2 : 3, new Menu.Item("사진 찍기", Photo)); return list; }
        /// <summary>멈춘 채로 카메라만 떼어 돌아다닌다</summary>
        public void Photo() { if (panel != null) { panel.Close(); panel = null; } LockCursor(true); PhotoMode.Begin(rig); }
        System.Collections.Generic.List<Menu.Item> Paused(Menu m) => new()
        {
            new Menu.Item("계속하기", () => SetPaused(false)), new Menu.Item("마지막 저장 지점부터", () => Restart(true)), new Menu.Item("이 미션을 처음부터", () => Restart(false)),
            new Menu.Item("설정", () => m.Set("설정", Menu.Settings(m, rig.inputs), true)), new Menu.Item("조작 방법", () => { var list = new System.Collections.Generic.List<Menu.Item>(); foreach (string s in Hud.Controls.Split('\n')) list.Add(new Menu.Item(s, null) { dim = false }); list.Add(new Menu.Item("뒤로", () => m.Back())); m.Set("조작 방법", list, true); }),
            new Menu.Item("제목 화면으로", () => { Time.timeScale = 1f; Flow.Title(); }), new Menu.Item("게임 끝내기", Flow.Quit),
        };
        void ShowResult()
        {
            if (rig.inputs.simulated) return; panel = Panel.Open(null, 0f, new Vector2(.5f, 0), new Vector2(0, -420), TextAnchor.MiddleCenter, 34); var list = new System.Collections.Generic.List<Menu.Item>();
            if (Flow.HasNext) list.Add(new Menu.Item("다음으로", Flow.Next)); list.Add(new Menu.Item("다시 하기", () => Restart(false))); list.Add(new Menu.Item("제목 화면으로", () => { if (Flow.HasNext) { Flow.Data.chapter = Flow.Current + 1; Flow.Data.stage = 0; Flow.Data.checkpoint = ""; Flow.Data.reached = Mathf.Max(Flow.Data.reached, Flow.Current + 1); Flow.Write(); } Flow.Title(); })); panel.menu.Set("", list);
        }

        void Update()
        {
            var input = rig.inputs; if (Flow.AtTitle) return;
            switch (Phase)
            {
                case SessionPhase.Playing:
                    Telemetry.Current.minutes += Time.deltaTime / 60f;
                    // 게임 창을 쓰다가 벗어났을 때만 멈춘다. 시작하자마자 멈추지 않게 한다.
                    bool lostFocus = hadFocus && !Application.isFocused && !input.simulated;
                    hadFocus = Application.isFocused;
                    if (input.pauseDown || lostFocus) SetPaused(true);
                    break;
                case SessionPhase.Paused:
                    if (PhotoMode.On) break;
                    if (input.pauseDown && (panel == null || !panel.menu.Back())) SetPaused(false);
                    break;
                case SessionPhase.Dead:
                    if (Time.unscaledTime - phaseStart > 3f) { if (Revive == null) Restart(true); else { Enter(SessionPhase.Playing); Revive(); } }
                    break;
            }
        }

        /// <summary>편지를 읽는 동안 멈춘다. 멈춤 메뉴는 열지 않는다. 다시 시작할 때는 SetPaused(false)</summary>
        public void Hold() { Enter(SessionPhase.Paused); Time.timeScale = 0f; }
        public void SetPaused(bool paused)
        {
            Enter(paused ? SessionPhase.Paused : SessionPhase.Playing);
            Time.timeScale = paused ? 0f : 1f;
            LockCursor(!paused);
            if (!paused) rig.inputs.SwallowFire();
            if (panel != null) { panel.Close(); panel = null; }
            if (paused && !rig.inputs.simulated) { panel = Panel.Open("일시정지", .72f, new Vector2(0, .5f), new Vector2(190, 40), TextAnchor.MiddleLeft); panel.menu.Set("", PauseItems(panel.menu)); }
        }

        /// <summary>쓰러졌을 때 장면을 다시 부르지 않고 되살린다. 자유 전투가 쓴다</summary>
        public System.Action Revive;
        void OnDeath()
        {
            Telemetry.Current.deaths++;
            LogPath = Telemetry.Current.Finish("death", rig);
            Enter(SessionPhase.Dead);
        }

        public void Complete()
        {
            if (Phase != SessionPhase.Playing) return;
            LogPath = Telemetry.Current.Finish("complete", rig);
            Enter(SessionPhase.Complete);
            LockCursor(false); ShowResult(); if (Flow.Running) Feats.Finish(Flow.Current, Telemetry.Current.deaths);
        }

        void Enter(SessionPhase phase) { Phase = phase; phaseStart = Time.unscaledTime; }

        void LockCursor(bool locked)
        {
            if (rig.inputs.simulated) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <param name="fromSave">마지막 저장 지점에서 이어 한다. 거짓이면 미션을 처음부터 한다.</param>
        public void Restart(bool fromSave)
        {
            sameRun = fromSave;
            if (!fromSave) { Checkpoint.Last = null; Mission1.StartAt = null; }
            Time.timeScale = 1f; if (Flow.Free != null) { Flow.Begin(Flow.Free); return; } if (!fromSave && Flow.Running) { Flow.Begin(Flow.Current); return; }
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // 빌드 목록에 없는 장면도 에디터에서 다시 시작할 수 있게 한다
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }
    }
}
