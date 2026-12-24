using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace WayHome.War
{
    /// <summary>미션 6을 사람 대신 걸어 보는 자동 조종. "-walk 101"처럼 건우, 어린 병사, 세진의 선택을 주고 켰을 때만 움직인다. 숨어서 가고, 들키면 맞서고, 쓰러지면 저장한 자리에서 다시 한다.</summary>
    public class HomeBot : MonoBehaviour
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        [NoAutoStaticsCleanup] static readonly StringBuilder log = new(); int deaths, seen, node; float played, stuck, nextShot, speed; string pick; Vector3 last; NavMeshPath way;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Go() { if (Arg("-walk") == null) return; Cinema.Mute = true; Flow.NoDisk = true; DontDestroyOnLoad(new GameObject("자동 걷기").AddComponent<HomeBot>().gameObject); }

        static readonly Vector2[] West = { new(0, 60), new(0, 88), new(-5.6f, 96), new(-5.6f, 103.5f), new(-15, 103.5f), new(-23, 105), new(-23, 124), new(-23, 135), new(-23, 170), new(-23, 206.2f), new(-9, 206.2f) }, East = { new(0, 60), new(0, 88), new(5.6f, 99), new(5.6f, 108.6f), new(15, 108.6f), new(22.6f, 112), new(22.6f, 124), new(22.6f, 136), new(22.4f, 170), new(22.4f, 206.2f), new(9, 206.2f) };
        static readonly Vector2[] Lane = { new(1.5f, 208.5f), new(-1.2f, 213.3f), new(1.4f, 217.9f), new(-1.0f, 223.1f), new(1.2f, 227.9f), new(-1.5f, 233.0f), new(-7.4f, 238.9f), new(-14.2f, 243f), new(-14.2f, 251f) }, Hill = { new(-14.2f, 262f), new(-14.2f, 271f), new(-22f, 274.4f), new(-31.6f, 274.4f), new(-32f, 283f), new(-30.8f, 291f), new(-32.2f, 300f), new(-32.8f, 307.4f) };

        IEnumerator Start()
        {
            pick = Arg("-walk"); speed = float.Parse(Arg("-speed") ?? "4"); QualitySettings.vSyncCount = 0; Application.targetFrameRate = 200; string[] keys = { "geonu", "soldier", "sejin" }; for (int i = 0; i < 3; i++) Flow.Choose(keys[i], pick[i] - '0'); Mission6.StartAt = int.Parse(Arg("-stage") ?? "0"); Application.logMessageReceived += (m, t, k) => { if (k == LogType.Exception) Note("!! " + m + " " + t.Split('\n').FirstOrDefault()); }; way = new NavMeshPath(); SceneManager.LoadScene("Home"); yield return null; yield return null; float limit = float.Parse(Arg("-limit") ?? "200"), began = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - began < limit)
            {
                yield return null; var m = Mission6.I; var rig = PlayerRig.Instance; if (m == null || rig == null) continue; rig.inputs.simulated = true; if (GameSession.Instance.Phase == SessionPhase.Paused) GameSession.Instance.SetPaused(false); node = 0; var stage = (Mission6.Step)(-1); Vector2[] path = null; bool alarm = false; Vector3 lastSeen = Vector3.zero;
                while (rig != null && !rig.health.IsDead && Time.realtimeSinceStartup - began < limit)
                {
                    Time.timeScale = speed; played += Time.deltaTime; var i = rig.inputs; Vector3 me = rig.transform.position; i.fire = i.sprint = i.interactDown = false; i.move = Vector2.zero; if (m.Finished && !m.Running) { End($"끝까지 감. 쓰러짐 {deaths}, 들킴 {seen}, 쏜 탄 {Telemetry.Current.shots}, {played:0} s"); yield break; }
                    if (stage != m.Now) { stage = m.Now; path = stage switch { Mission6.Step.Street => m.Geonu ? West : East, Mission6.Step.Market => m.Geonu ? West.Skip(West.Length - 3).Concat(Lane).ToArray() : East.Skip(East.Length - 3).Concat(Lane).ToArray(), Mission6.Step.Alley => Hill, _ => null }; node = 0; float near = 1e9f; if (path != null) for (int k = 0; k < path.Length; k++) { float d = (path[k] - new Vector2(me.x, me.z)).magnitude; if (d < near) { near = d; node = k; } } Note($"{stage} 시작, 체력 {rig.health.Current:0}, 자리 {me:F0}"); stuck = Time.time; if (stage == Mission6.Step.Street) node = 0; }
                    EnemyAI foe = EnemyAI.All.Where(e => e != null && e.State == EnemyState.Combat).OrderBy(e => (e.transform.position - me).sqrMagnitude).FirstOrDefault(); if (foe != null && !alarm) { alarm = true; seen++; Note($"들킴: 나 {me:F0}, 적 {foe.transform.position:F0}"); } if (foe == null) alarm = false;
                    // 들켰으면 맞선다
                    if (foe != null && !Physics.Linecast(rig.EyePosition, foe.eyes.position, Layers.WorldMask, QueryTriggerInteraction.Ignore) && rig.weapon.TotalRounds > 0) { rig.controller.LookAt(foe.transform.position + Vector3.up * 1.25f + UnityEngine.Random.insideUnitSphere * .14f); rig.controller.Stance(true, false); i.fire = Time.frameCount % 3 != 0; if (rig.weapon.RoundsInMagazine == 0) rig.weapon.TryReload(); yield return null; continue; }
                    Vector3 goal; bool act = false, dash = false; if (m.Now == Mission6.Step.Inside) { goal = Hometown.Room + new Vector3(-.75f, 0, .15f); act = true; if ((me - goal).magnitude < 1.2f || Time.time - stuck > 6f) { rig.controller.LookAt(m.mother.transform.position); i.interactDown = Time.frameCount % 10 == 0; yield return null; continue; } }
                    else if (node >= path.Length) { if (m.Now != Mission6.Step.Alley) { yield return null; continue; } goal = m.door.transform.position + new Vector3(.55f, 0, -.35f); if (me.y > Hometown.HomeBase + 3f && (new Vector2(me.x - goal.x, me.z - goal.z)).magnitude < .8f) { bool lift = m.pot.GetComponent<Collider>().enabled; rig.controller.LookAt(lift ? m.pot.transform.position + Vector3.up * .3f : m.door.transform.position + Vector3.up * 1.1f); i.interactDown = Time.frameCount % 10 == 0; yield return null; continue; } }
                    else
                    {
                        goal = Hometown.On(path[node].x, path[node].y); if (new Vector2(me.x - goal.x, me.z - goal.z).magnitude < .7f) { node++; stuck = Time.time; continue; } bool lane = m.Now == Mission6.Step.Market && me.z > 206f;
                        // 앞의 자리가 누군가의 눈에 들면 앉아서 기다린다. 너무 오래면 그냥 간다
                        bool risky = Time.time - stuck < 32f && (EnemyAI.All.Any(e => e != null && e.State != EnemyState.Dead && (Looks(e, goal) || Looks(e, me + (goal - me).normalized * 2.5f)) && !Looks(e, me)) || lane && !m.watchman.Dead && m.watchman.Aim > 0f && (me - goal).magnitude > 1f && Time.time - stuck > 0f && Behind(m, me)); if (risky) { rig.controller.Stance(true, false); yield return null; continue; } dash = lane;
                    }
                    rig.controller.Stance(!dash && m.Now != Mission6.Step.Inside && !act && me.y < Hometown.HomeBase + .5f, false); if (NavMesh.SamplePosition(me, out var a, 2f, -1) && NavMesh.SamplePosition(goal, out var b, 2f, -1) && NavMesh.CalculatePath(a.position, b.position, -1, way) && way.corners.Length > 1) { Vector3 to = way.corners[1]; for (int k = 1; k < way.corners.Length && new Vector2(to.x - me.x, to.z - me.z).magnitude < .25f; k++) to = way.corners[k]; goal = to; }
                    Vector3 flat = goal - me; flat.y = 0; rig.controller.LookAt(rig.EyePosition + flat.normalized * 10f); i.move = Vector2.up; i.sprint = dash; if ((me - last).magnitude > .5f) { last = me; nextShot = Time.time; } else if (Time.time - nextShot > 25f) { Note($"막힘: 나 {me:F1}, 갈 곳 {goal:F1}, 단계 {m.Now} {node}"); nextShot = Time.time; i.jumpDown = true; }
                    yield return null;
                }
                if (rig != null && rig.health.IsDead) { deaths++; Note($"쓰러짐: {Mission6.I.Now}, 자리 {rig.transform.position:F0}, 저격 {Mission6.I.watchman.Shots}"); while (rig != null) yield return null; }
            }
            End("시간이 다 됨 " + (PlayerRig.Instance != null ? PlayerRig.Instance.transform.position.ToString("F1") : ""));
        }
        static bool Behind(Mission6 m, Vector3 p) => Physics.Linecast(m.watchman.eyes.position, p + Vector3.up * .95f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        static bool Looks(EnemyAI e, Vector3 p) { Vector3 to = p + Vector3.up - e.eyes.position; return to.magnitude < e.viewDistance && Vector3.Angle(new Vector3(e.transform.forward.x, 0, e.transform.forward.z), new Vector3(to.x, 0, to.z)) < e.viewAngle * .5f + 6f && !Physics.Linecast(e.eyes.position, p + Vector3.up * 1.05f, Layers.WorldMask, QueryTriggerInteraction.Ignore); }
        void Note(string s) => log.AppendLine($"   {played,4:0} s  {s}");
        void End(string how) { File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), $"walk_{pick}.txt"), $"건우 {pick[0]} 병사 {pick[1]} 세진 {pick[2]}: {how}\n{log}"); Application.Quit(); }
    }
}
