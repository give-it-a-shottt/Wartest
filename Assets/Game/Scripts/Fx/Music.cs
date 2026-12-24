using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WayHome
{
    /// <summary>음악을 고르고 부드럽게 바꾼다. 싸움터에서는 거의 비워 두고, 제목과 이야기 장면, 고비의 끝에서만 들린다.</summary>
    public class Music : MonoBehaviour
    {
        [NoAutoStaticsCleanup] static Music I; AudioSource a, b, sting; string now = ""; float heat = -1f, level; bool ending; SessionPhase was; Scene at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (I != null || Application.isBatchMode) return; var g = new GameObject("음악"); DontDestroyOnLoad(g); I = g.AddComponent<Music>(); }

        /// <summary>싸움이 가장 거센 동안: 부를 때마다 몇 초씩 이어진다</summary>
        public static void Heat(float seconds) { if (I != null) I.heat = Mathf.Max(I.heat, Time.time + seconds); }
        /// <summary>마지막 장면부터는 끝 곡으로 바꾼다</summary>
        public static void Ending() { if (I != null) I.ending = true; }
        /// <summary>짧은 마디 하나를 얹는다</summary>
        public static void Sting(string name, float volume = .5f) { if (I == null) return; var clip = Resources.Load<AudioClip>("Music/" + name); if (clip != null) I.sting.PlayOneShot(clip, volume * Options.Music); }

        void Awake() { a = Make(); b = Make(); sting = Make(); sting.loop = false; }
        AudioSource Make() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; s.priority = 0; s.ignoreListenerPause = true; return s; }

        void Update()
        {
            var scene = SceneManager.GetActiveScene(); if (scene != at) { at = scene; ending = false; heat = -1f; was = SessionPhase.Playing; }
            var session = GameSession.Instance; var phase = session != null ? session.Phase : SessionPhase.Playing; if (phase != was) { if (phase == SessionPhase.Dead) { Sting("fell", .55f); heat = -1f; } was = phase; }
            string want = ""; float loud = 0f;
            if (scene.name == "Title") { want = "main"; loud = .60f; }
            else if (ending) { want = "ending"; loud = .62f; }
            else if (Cinema.Playing) { want = "story"; loud = .34f; }
            else if (phase == SessionPhase.Complete) { want = "main"; loud = .42f; }
            else if (Time.time < heat && phase != SessionPhase.Dead) { want = "tense"; loud = .30f; }
            if (phase == SessionPhase.Paused) loud *= .5f;
            if (want != now)
            {
                now = want; if (want != "") { (a, b) = (b, a); a.clip = Resources.Load<AudioClip>("Music/" + want); a.loop = want != "ending"; a.volume = 0f; if (a.clip != null) a.Play(); }
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f), up = now == "tense" ? .10f : .22f; level = loud * Options.Music;
            a.volume = Mathf.MoveTowards(a.volume, now == "" ? 0f : level, dt * (a.volume > level || now == "" ? .12f : up)); b.volume = Mathf.MoveTowards(b.volume, 0f, dt * .20f); if (b.isPlaying && b.volume <= 0f) b.Stop(); if (now == "" && a.isPlaying && a.volume <= 0f) a.Stop();
        }
    }
}
