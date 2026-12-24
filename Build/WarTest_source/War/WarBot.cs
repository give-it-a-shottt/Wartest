using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>사람 대신 싸워 보는 자동 조종. "-bot"을 붙여 켰을 때만 움직인다. 한 판의 처치 수, 맞은 횟수, 죽은 횟수, 전선의 움직임을 적는다.</summary>
    public class WarBot : MonoBehaviour
    {
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static int deaths; static float began; static readonly StringBuilder log = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Go() { if (Environment.GetCommandLineArgs().Contains("-bot")) DontDestroyOnLoad(new GameObject("자동 조종").AddComponent<WarBot>().gameObject); }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; Screen.SetResolution(960, 540, FullScreenMode.Windowed); float length = float.Parse(Arg("-bot") ?? "60"); int role = int.Parse(Arg("-role") ?? "0"); bool idle = Arg("-idle") != null; Random.InitState(int.Parse(Arg("-seed") ?? "1")); began = Time.realtimeSinceStartup; int kills = 0, fired = 0, hurt = 0; float next = 0, second = 0; var was = new Vector3[4000]; int tread = 0, looks = 0, most = 0; bool old = Environment.GetCommandLineArgs().Contains("-old");
            while (Time.realtimeSinceStartup - began < length)
            {
                // 한 목숨
                yield return null; var rig = PlayerRig.Instance; if (rig == null || Battle.I == null) continue; rig.inputs.simulated = true; Battle.I.detour = !old; if (GameSession.Instance.Phase == SessionPhase.Paused) GameSession.Instance.SetPaused(false); yield return new WaitForSeconds(1f); Roles.I.Pick(role); float born = Time.time, seen = 0; int target = -1, shots = 0, mine = 0; float lost = 1f; rig.weapon.Fired += () => shots++; rig.health.Damaged += _ => { hurt++; lost = Mathf.Min(lost, rig.health.Current / 100f); }; Vector2 wobble = Vector2.zero; Vector3 look = Vector3.forward;
                while (rig != null && !rig.health.IsDead && Time.realtimeSinceStartup - began < length)
                {
                    var i = rig.inputs; Vector3 me = rig.transform.position, eye = rig.EyePosition; i.fire = i.reload = false; mine = Battle.I.Kills; if (!idle && deaths == 0 && Time.realtimeSinceStartup - began > 24f) rig.health.Apply(new DamageInfo { amount = 999f, point = me, direction = Vector3.forward, sourcePosition = me });      // 죽은 뒤 다시 시작하는지 본다
                    if (Time.time - second >= 1f) { bool fresh = Time.time - second < 1.2f; second = Time.time; int n = Battle.I.Treading(was); if (fresh) { tread += n; looks++; most = Mathf.Max(most, n); } }
                    if (!idle)
                    {
                        if (target < 0 || !Battle.I.Visible(target, eye, out _)) { target = Battle.I.Nearest(eye, rig.controller.cam.transform.forward, role == 1 ? 260f : 130f); seen = Time.time + Random.Range(.45f, .9f); }
                        float gap = Battle.I.Front - me.z; bool hide = rig.health.Current < 45; i.move = new Vector2(Mathf.Sin(Time.time * .4f) * .4f, hide ? -1 : target >= 0 ? .0f : gap > (role == 1 ? 90 : 26) ? 1f : 0f); i.sprint = !hide && target < 0 && gap > 60; i.crouch = target >= 0 && !hide; i.aim = target >= 0;
                        if (target >= 0 && Battle.I.Visible(target, eye, out Vector3 chest))
                        {
                            float err = role == 1 ? .10f : .42f; wobble = Vector2.Lerp(wobble, Random.insideUnitCircle * err * 2.2f, Time.deltaTime * 5f); look = Vector3.Slerp(look, (chest - eye).normalized, 1 - Mathf.Exp(-9 * Time.deltaTime)); rig.controller.LookAt(eye + Quaternion.Euler(wobble.x, wobble.y, 0) * look * 50f); if (Time.time > seen && Vector3.Angle(look, chest - eye) < 1.2f && rig.weapon.Aim01 > .9f) i.fire = Mathf.Repeat(Time.time, .8f) < (role == 2 ? .55f : .35f);
                        }
                        else { look = Vector3.Slerp(look, Vector3.forward, Time.deltaTime * 3); rig.controller.LookAt(eye + look * 50f); }
                        if (rig.weapon.RoundsInMagazine == 0) rig.weapon.TryReload();
                    }
                    if (Time.realtimeSinceStartup - began > next) { next += 10; log.AppendLine($"   {Time.realtimeSinceStartup - began,4:0} s  처치 {kills + mine,3}  쏜 탄 {fired + shots,4}  맞음 {hurt,3}  죽음 {deaths}  체력 {rig.health.Current,3:0}  나 z {me.z,4:0}  전선 {Battle.I.Front,4:0}  병력 {Battle.I.Alive(0)}/{Battle.I.Alive(1)}  잃음 {Battle.I.Lost(0)}/{Battle.I.Lost(1)}"); }
                    yield return null;
                }
                kills += mine; fired += shots; if (rig != null && rig.health.IsDead) { deaths++; log.AppendLine($"   {Time.realtimeSinceStartup - began,4:0} s  쓰러짐: {Time.time - born:0}초 버팀, 처치 {mine}"); while (GameSession.Instance != null && GameSession.Instance.Phase == SessionPhase.Dead) yield return null; }
            }
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), $"bot_{role}{(idle ? "_idle" : "")}{(old ? "_old" : "")}.txt"), $"역할 {Roles.I.roles[role].name}{(idle ? " (가만히)" : "")} {length:0}초: 처치 {kills}, 쏜 탄 {fired}, 맞음 {hurt}, 죽음 {deaths}, 제자리 뛰기 평균 {tread / Mathf.Max(1f, looks):0.0}명 최대 {most}명 ({looks}번 봄)\n{log}"); Application.Quit();
        }
    }
}
