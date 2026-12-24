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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Go() { if (Environment.GetCommandLineArgs().Contains("-bot")) { Cinema.Mute = true; DontDestroyOnLoad(new GameObject("자동 조종").AddComponent<WarBot>().gameObject); } }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60 * Mathf.Max(1, Mathf.CeilToInt(float.Parse(Arg("-speed") ?? "1") / 3f)); if (!Application.isBatchMode) Screen.SetResolution(960, 540, FullScreenMode.Windowed); float length = float.Parse(Arg("-bot") ?? "60"), speed = float.Parse(Arg("-speed") ?? "1"); int role = int.Parse(Arg("-role") ?? "0"), seed = int.Parse(Arg("-seed") ?? "1"); bool idle = Arg("-idle") != null; float die = float.Parse(Arg("-die") ?? "0"), calls = 0; bool ducked = false; began = Time.realtimeSinceStartup; bool fled = false; int hurt = 0, thinks = 0, bombs = 0, byGun = 0, byRifle = 0, byBomb = 0, prone = 0; float next = 0, second = 0, played = 0, worst = 0; double think = 0; float gunOn = 0, gunSeen = 0, gunShot = 0, hid = 0; var was = new Vector3[4000]; int tread = 0, looks = 0, most = 0; bool done = false; string end = "";
            Application.logMessageReceived += (m, _, k) => { if (k == LogType.Exception) { log.AppendLine("   !! " + m); } };
            while (!done && Time.realtimeSinceStartup - began < length)
            {
                // 한 목숨
                yield return null; var rig = PlayerRig.Instance; if (rig == null || Battle.I == null || Operation.I == null) continue; rig.inputs.simulated = true; Random.InitState(seed * 977 + deaths); if (GameSession.Instance.Phase == SessionPhase.Paused) GameSession.Instance.SetPaused(false); yield return new WaitForSeconds(1f); Roles.I.Pick(role); float born = Time.time, seen = 0, stuck = 0, dodge = 0, wait = 0; int target = -1, step = 0; var stage = Operation.I.Step; rig.health.Damaged += d => { hurt++; wait = Time.time; if (d.amount == Nest.Damage) byGun++; else if (d.amount == 12f || d.amount == 11f) byRifle++; else byBomb++; }; Vector2 wobble = Vector2.zero; Vector3 look = Vector3.forward, last = rig.transform.position;
                while (rig != null && !rig.health.IsDead && Time.realtimeSinceStartup - began < length)
                {
                    Time.timeScale = speed; played += Time.deltaTime; var i = rig.inputs; var m = Operation.I; Vector3 me = rig.transform.position, eye = rig.EyePosition; i.fire = i.reload = false; float hp = rig.health.Current; think += Battle.I.ThinkMs; thinks++; worst = Mathf.Max(worst, Battle.I.ThinkMs);
                    if (GameSession.Instance.Phase == SessionPhase.Complete) { done = true; break; } if (m.Step != stage) { stage = m.Step; step = 0; log.AppendLine($"   {played,4:0} s  >> 고비를 넘음: 이제 {(m.Fighting ? m.Name : "끝")}, 전선 {Battle.I.line.x:0}/{Battle.I.line.y:0}, 처치 {m.Kills}, 병력 {Battle.I.Alive(0)}/{Battle.I.Alive(1)}"); var box = Supply.Closest(me); if (box != null) box.Interact(rig); }
                    if (die > 0 && played > die) { die = -1; log.AppendLine($"   일부러 쓰러뜨림: {m.Name}, 처치 {m.Kills}"); rig.health.Apply(new DamageInfo { amount = 999f, point = me, direction = Vector3.forward, sourcePosition = me }); }
                    if (Time.time - second >= 1f) { bool fresh = Time.time - second < 1.2f; second = Time.time; int n = Battle.I.Treading(was); if (fresh) { tread += n; looks++; most = Mathf.Max(most, n); } }
                    if (!idle)
                    {
                        var way = m.Phases[Mathf.Min(stage, m.Fights - 1)].path; bool nest = m.Fighting && m.Here.task == Operation.Task.Nest, valley = Field.I.map == Field.Map.Valley; Vector2 go = way[Mathf.Min(step, way.Length - 1)], gap = go - new Vector2(me.x, me.z); float touch = m.Here.floor > 8f && step > 1 && step < way.Length - 1 ? .6f : 2.2f; if (gap.magnitude < touch && step < way.Length - 1) { step++; stuck = Time.time; } bool there = gap.magnitude < touch, covered = valley && stage <= 1 && Field.Trench(new float2(me.x, me.z)) < 1.6f || nest && there && Field.I.map == Field.Map.Pass;
                        if (m.Fighting && m.Here.task == Operation.Task.Hunt) { int eyeing = m.Marksmen.Visible(eye); if (eyeing >= 0 && eyeing != target) { target = eyeing; seen = Time.time + Random.Range(.6f, 1.2f); } } bool gun = nest && m.Nest.Gunner >= 0 && !Physics.Linecast(eye, m.Nest.Head, Layers.WorldMask, QueryTriggerInteraction.Ignore); if (gun) { if (target != m.Nest.Gunner) { target = m.Nest.Gunner; seen = Time.time + Random.Range(.5f, 1f); } }
                        else if (target < 0 || !Battle.I.Visible(target, eye, out _)) { target = Battle.I.Nearest(eye, Vector3.forward, 28f, -2f); if (target < 0) target = Battle.I.Nearest(eye, rig.controller.cam.transform.forward, role == 1 ? 200f : 95f); seen = Time.time + Random.Range(.45f, .9f); }
                        bool bomb = Grenade.Live != null && Vector3.Distance(Grenade.Live.transform.position, me) < 7.5f; if (bomb && !fled) bombs++; fled = bomb;
                        // 전차: 보이면 바주카포로 바꿔 쏘고, 겨누면 옆으로 뛴다. 포탄 소리가 나면 엎드린다
                        Tank steel = null; float reach = 105f; bool aimed = false; foreach (var t in Tank.All) if (t.team == 1 && !t.Dead) { aimed |= t.Threat > .25f; float d = Vector3.Distance(t.transform.position, me); if (d < reach && !Physics.Linecast(eye, Vector3.MoveTowards(t.transform.position + Vector3.up * 1.4f, eye, 4.5f), Layers.WorldMask, QueryTriggerInteraction.Ignore) && Field.I.Sees(eye, t.transform.position + Vector3.up * 1.5f)) { reach = d; steel = t; } }
                        var tube = Roles.I.roles[Roles.Bazooka]; bool has = Roles.I.Current == Roles.Bazooka ? rig.weapon.TotalRounds > 0 : tube.now + tube.left > 0; if (steel != null && has) { if (Roles.I.Current != Roles.Bazooka) Roles.I.Pick(Roles.Bazooka); } else if (Roles.I.Current == Roles.Bazooka && rig.weapon.Current != Weapon.State.Reloading) Roles.I.Pick(role);
                        bool duck = Battle.I.guns != null && Battle.I.guns.Danger > .3f; if (duck && !ducked) prone++; ducked = duck; if (Battle.I.guns != null && Battle.I.guns.Calls > 0 && Battle.I.guns.Wait <= 0f && target >= 0 && nest && played > calls) { calls = played + 12f; Battle.I.guns.Call(); }
                        // 다치면 숨고, 표적이 있으면 서서 쏘고, 없으면 다음 자리로 뛴다
                        bool hide = hp < 50f || hp < (valley ? 90f : 66f) && covered && Time.time - wait < 4.5f, shoot = target >= 0 && !hide && Mathf.Repeat(Time.time + seed, 9f) < (nest && covered || m.Contested ? 9f : 4.5f); if (Vector3.Distance(me, last) > .5f) { last = me; stuck = Time.time; } if (Time.time - stuck > 1.6f && !there) dodge = Time.time + .8f;
                        if (aimed && !covered) { shoot = false; hide = false; } Vector3 want = steel != null && has && !aimed || duck || there || shoot || hide && (covered || Time.time - wait < 1.2f) ? Vector3.zero : new Vector3(gap.x, 0, gap.y).normalized; if (Time.time < dodge) want = Quaternion.Euler(0, 80, 0) * new Vector3(gap.x, 0, gap.y).normalized; if (bomb) { want = me - Grenade.Live.transform.position; want.y = 0; want = want.sqrMagnitude < .1f ? Vector3.back : want.normalized; } Vector3 local = Quaternion.Inverse(Quaternion.Euler(0, rig.controller.cam.transform.eulerAngles.y, 0)) * want; i.move = new Vector2(local.x, local.z); i.sprint = !shoot && want != Vector3.zero && local.z > .7f; i.crouch = want == Vector3.zero && (hide || !covered && (valley || !nest)); rig.controller.Stance(i.crouch, duck && !aimed); i.aim = shoot || steel != null && has; if (nest) { if (m.Nest.Gunner >= 0) gunOn += Time.deltaTime; if (gun) gunSeen += Time.deltaTime; if (gun && shoot) gunShot += Time.deltaTime; if (hide) hid += Time.deltaTime; } Vector3 chest = default; if (steel != null && has) { Vector3 to = steel.transform.position + Vector3.up * 1.1f; look = Vector3.Slerp(look, (to - eye).normalized, 1 - Mathf.Exp(-7 * Time.deltaTime)); rig.controller.LookAt(eye + look * 50f); i.fire = Vector3.Angle(look, to - eye) < .8f && rig.weapon.Aim01 > .9f && Mathf.Repeat(Time.time, 1f) < .3f; } else
                        if (shoot && (Battle.I.Visible(target, eye, out chest) || gun))
                        {
                            if (nest && target == m.Nest.Gunner) chest = m.Nest.Head - Vector3.up * .08f; float err = role == 1 ? .12f : .45f; wobble = Vector2.Lerp(wobble, Random.insideUnitCircle * err * 2.2f, Time.deltaTime * 5f); look = Vector3.Slerp(look, (chest - eye).normalized, 1 - Mathf.Exp(-9 * Time.deltaTime)); rig.controller.LookAt(eye + Quaternion.Euler(wobble.x, wobble.y, 0) * look * 50f); if (Time.time > seen && Vector3.Angle(look, chest - eye) < 1.2f && rig.weapon.Aim01 > .9f) i.fire = Mathf.Repeat(Time.time, .8f) < (role == 2 ? .6f : .35f);
                        }
                        else { look = Vector3.Slerp(look, want == Vector3.zero ? Vector3.forward : want, Time.deltaTime * 5); rig.controller.LookAt(eye + look * 50f); }
                        if (rig.weapon.RoundsInMagazine == 0) rig.weapon.TryReload(); if (rig.weapon.TotalRounds == 0) { log.AppendLine($"   {played,4:0} s  탄이 떨어짐"); Roles.I.Refill(); }
                    }
                    if (played > next) { next += 8; log.AppendLine($"   {played,4:0} s  {m.Name} 푼 정도 {m.Progress * 100,3:0}%  밀기 {m.Push:0.00}  처치 {m.Kills,3}  맞음 {hurt,3}  죽음 {deaths}  체력 {hp,3:0}  나 {me.x,4:0},{me.z,4:0}  선 {Battle.I.line.x,4:0}/{Battle.I.line.y,4:0}  병력 {Battle.I.Alive(0)}/{Battle.I.Alive(1)}  잃음 {Battle.I.Lost(0)}/{Battle.I.Lost(1)}  진지 {(m.Nest == null ? 0 : m.Nest.Crew)}명 (사수 {gunOn:0} 보임 {gunSeen:0} 쏨 {gunShot:0} 숨음 {hid:0} 눈 {eye.y - me.y:0.0} 막힘 {(m.Nest != null && Physics.Linecast(eye, m.Nest.Head, out var w, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? w.collider.name + w.point.ToString("F1") : "없음")} 머리 {(m.Nest == null ? default : m.Nest.Head):F1})  마당의 적 {m.Close}  적 전차 {m.FoeTanks}  본 적과의 거리 {(target >= 0 ? Vector3.Distance(me, new Vector3(Battle.I.Men[target].pos.x, me.y, Battle.I.Men[target].pos.y)) : 0):0}"); }
                    yield return null;
                }
                if (!done && rig != null && rig.health.IsDead) { deaths++; log.AppendLine($"   {played,4:0} s  쓰러짐: {Operation.I.Name}, {Time.time - born:0}초 버팀, 자리 {rig.transform.position.x:0},{rig.transform.position.z:0}"); Time.timeScale = speed; while (GameSession.Instance != null && GameSession.Instance.Phase == SessionPhase.Dead) yield return null; }
            }
            end = done ? "끝까지 감" : "시간이 다 됨"; var s = Telemetry.Current; File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), $"bot_{role}_{seed}{(idle ? "_idle" : "")}.txt"), $"역할 {Roles.I.roles[role].name}{(idle ? " (가만히)" : "")} 씨앗 {seed}: {end}, 놀이 시간 {played:0}초, 고비마다 {Operation.I.Trace}, 처치 {Operation.I.Kills}, 맞음 {hurt} (기관총 {byGun}, 소총 {byRifle}, 폭발 {byBomb}, 수류탄 {bombs}개, 엎드림 {prone}), 전차 {Battle.I.Tanks}, 죽음 {deaths}, 명중률 {100f * s.hits / Mathf.Max(1, s.shots):0}% ({s.shots}발), 제자리 뛰기 평균 {tread / Mathf.Max(1f, looks):0.0}명 최대 {most}명, 숨을 곳 {Battle.I.Covers}, 생각 {think / Mathf.Max(1, thinks):0.00} ms (최대 {worst:0.00})\n{log}"); Application.Quit();
        }
    }
}
