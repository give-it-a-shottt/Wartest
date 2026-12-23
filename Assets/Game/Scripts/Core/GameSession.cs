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
            LockCursor(true);
        }

        void Update()
        {
            var input = rig.inputs;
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
                    if (input.pauseDown || input.fireDown) SetPaused(false);
                    else if (input.reloadDown) Restart(true);
                    else if (input.restartDown) Restart(false);
                    if (Mathf.Abs(input.move.x) > .5f) input.ChangeSensitivity(1f + Mathf.Sign(input.move.x) * Time.unscaledDeltaTime);
                    break;
                case SessionPhase.Dead:
                    if (Time.unscaledTime - phaseStart > 3f) Restart(true);
                    break;
                case SessionPhase.Complete:
                    if (input.restartDown) Restart(false);
                    break;
            }
        }

        public void SetPaused(bool paused)
        {
            Enter(paused ? SessionPhase.Paused : SessionPhase.Playing);
            Time.timeScale = paused ? 0f : 1f;
            LockCursor(!paused);
            if (!paused) rig.inputs.SwallowFire();
        }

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
            LockCursor(false);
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
            Time.timeScale = 1f;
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
