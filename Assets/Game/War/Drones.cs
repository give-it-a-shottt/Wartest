using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 하늘의 드론. 적의 정찰 드론은 머리 위를 맴돌다 플레이어를 오래 보면 포를 부르고 둘레의 분대에 알린다.
    /// 자폭 드론은 큰 소리를 내며 날아와 부딪힌다. 둘 다 총으로 떨어뜨릴 수 있고, 지붕 밑에서는 보지 못한다.
    /// 플레이어는 [V]로 자폭 드론을 띄워 직접 몬다. 그 카메라로 [T] 포격도 부를 수 있다.
    /// </summary>
    [DefaultExecutionOrder(-39)]
    public class Drones : MonoBehaviour
    {
        const float Battery = 30f, Signal = 260f, Boom = 4.2f, Mine = 5.6f;
        sealed class Craft
        {
            public Transform body; public Transform[] props; public AudioSource sound; public Vector3 at, speed, seen; public int team, prey = -1;
            public bool dart, diving, falling, leaving, shouted, ducked; public float born, life, hp = 30f, spot, turn, call, near = 1e9f;
        }
        public static Drones I { get; private set; }
        /// <summary>플레이어가 드론을 몰고 있는가</summary>
        public static bool Flying => I != null && I.mine != null;

        /// <summary>남은 드론과, 다시 띄울 수 있을 때까지의 시간</summary>
        public int Left { get; private set; } = 1; public float Wait => Mathf.Max(0f, ready - Time.time);
        /// <summary>자폭 드론이 나를 노리고 다가오는 정도, 정찰 드론이 나를 알아본 정도 (0..1)</summary>
        public float Danger { get; private set; } public float Watched { get; private set; }
        /// <summary>시험 기록: 날아온 것, 떨어뜨린 것, 나를 맞힌 것, 포를 부른 것</summary>
        public static int Sent, Downed, Struck, Spotted; static object run;

        readonly List<Craft> sky = new(); Battle battle; PlayerRig rig; Material steel; Mesh frameBig, frameSmall, blade; float ready, nextWatch, nextDart, nextOther, nextShot; int stage = -1; static bool met, metDart, shown; float since;

        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; if (steel != null) Destroy(steel); foreach (var m in new[] { frameBig, frameSmall, blade }) if (m != null) Destroy(m); }
        void Start() { battle = GetComponent<Battle>(); rig = battle.rig; if (run != (object)Telemetry.Current) { run = Telemetry.Current; Sent = Downed = Struck = Spotted = 0; met = metDart = shown = false; } Models(); }
        public void Grant() { Left = Mathf.Min(most, Left + 1); } [System.NonSerialized] public int most = 2;
        /// <summary>자폭 드론 여러 대가 잇달아 온다</summary>
        public void Swarm(int n) { swarm += Today.Busy < 1f ? n * 2 : n; nextSwarm = Time.time + Random.Range(6f, 10f); } int swarm; float nextSwarm;

        /// 이야기 장면, 휴전, 싸움이 끝난 뒤에는 날지 않는다
        bool Quiet { get { var m = battle.mission; return m == null || m.Dormant || !m.Fighting || battle.hush || battle.over || Cinema.Playing || rig.health.IsDead; } }

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time; if (dt <= 0f || battle.mission == null || battle.mission.Dormant) return; bool quiet = Quiet;
            if (stage != battle.mission.Step) { bool first = stage < 0; stage = battle.mission.Step; float k = Pace; if (first) { nextWatch = now + Random.Range(18f, 32f) * k; nextDart = now + Random.Range(34f, 56f) * k; } else { nextWatch = Mathf.Max(nextWatch, now + 10f); nextDart = Mathf.Max(nextDart, now + 14f); } if (first) nextOther = now + Random.Range(10f, 18f); }
            // 들판의 첫 고비는 드론 없이 싸움부터 익힌다
            if (!quiet && now > battle.tankTruce && !(stage == 0 && Field.I.map == Field.Map.Valley && battle.mission is not (Skirmish or Endure))) Send(now); Danger = 0f; Watched = 0f;
            for (int i = sky.Count - 1; i >= 0; i--) { var c = sky[i]; if (quiet || c.dart && c.prey == War.Me && Flying) c.leaving = true; if (c.falling ? Fall(c, dt) : c.leaving ? Leave(c, dt) : c.dart ? Dart(c, dt) : Watch(c, dt)) { Drop(c); sky.RemoveAt(i); } else Show(c, dt); }
            if (!quiet) Shooters(now); Fly(dt, quiet);
            // 처음 한 번, 조금 싸운 뒤에 띄우는 법을 알려 준다
            if (!shown && !quiet && rig.CanAct && Left > 0 && !(stage == 0 && Field.I.map == Field.Map.Valley) && (since += dt) > 26f && Danger <= 0f) { shown = true; Hud.Hint("[V] 드론 띄우기   몰고 가서 적에게 부딪힌다", 10f); }
        }
        static float Pace => (Flow.Hurt < .8f ? 1.4f : Flow.Hurt > 1.2f ? .8f : 1f) * Today.Busy;

        // ---------------------------------------------------------------- 보내기
        void Send(float now)
        {
            Vector3 me = rig.transform.position; bool here = rig.CanAct || Ride.On; int eyes = 0, darts = 0; foreach (var c in sky) if (c.team == 1 && !c.leaving && !c.falling) { if (!c.dart) eyes++; else if (c.prey == War.Me) darts++; }
            if (now > nextWatch && here && eyes == 0) { nextWatch = now + 30f; var c = Make(1, false, new Vector3(me.x + Random.Range(-60f, 60f), High(me) + 44f, Mathf.Min(me.z + 150f, 330f))); c.turn = Random.Range(0f, 6f); c.life = Random.Range(60f, 85f); c.call = now + 6f; }
            if (now > nextDart && here && darts == 0) { nextDart = now + Random.Range(46f, 76f) * Pace; Sent++; Aim(1, War.Me); }
            if (swarm > 0 && now > nextSwarm && here) { swarm--; nextSwarm = now + Random.Range(2.2f, 3.8f); nextDart = Mathf.Max(nextDart, now + 24f); Sent++; Aim(1, War.Me); }
            // 양편이 서로에게 보내는 것
            if (now > nextOther && sky.Count < 5) { nextOther = now + Random.Range(11f, 21f); int team = Random.value < .5f ? 0 : 1, prey = Prey(1 - team, me); if (prey >= 0) Aim(team, prey); }
        }
        Craft Aim(int team, int prey)
        {
            Vector3 to = At(prey); float z = team == 1 ? Mathf.Min(to.z + Random.Range(105f, 140f), 335f) : Mathf.Max(to.z - Random.Range(105f, 140f), -335f); var from = new Vector3(to.x + Random.Range(-55f, 55f), 0, z); from.y = High(from) + 26f; var c = Make(team, true, from); c.prey = prey; c.seen = to; c.life = 24f; return c;
        }
        /// 시가지에서는 지붕보다 높이 난다
        static float High(Vector3 p) => Field.I.Height(p) + (Field.I.Town ? 20f : 0f);
        int Prey(int team, Vector3 me)
        {
            var men = battle.Men; int half = men.Length / 2; for (int k = 0; k < 40; k++) { int i = team * half + Random.Range(0, half); var m = men[i]; if (m.alive == 0 || m.moving == 1 || m.guard != 0 || m.lift > 1f) continue; float d = Vector2.Distance(new Vector2(m.pos.x, m.pos.y), new Vector2(me.x, me.z)); if (d > 16f && d < 130f && Mathf.Abs(m.pos.x) < 280f) return i; } return -1;
        }
        Vector3 At(int prey)
        {
            if (prey == War.Me) return Ride.On ? Ride.Mine.transform.position + Vector3.up * 1.5f : rig.ChestPosition; if (prey < 0) return Vector3.zero; var m = battle.Men[prey]; return Field.I.On(m.pos.x, m.pos.y, .9f + m.lift);
        }
        bool Clear(Vector3 from, Vector3 to, float spare = 0f) => Field.I.Sees(from, to) && !Physics.Linecast(from, spare > 0f ? Vector3.MoveTowards(to, from, spare) : to, Layers.WorldMask, QueryTriggerInteraction.Ignore);

        // ---------------------------------------------------------------- 정찰 드론: 맴돌며 본다
        bool Watch(Craft c, float dt)
        {
            float now = Time.time; Vector3 me = rig.transform.position; c.turn += dt * .32f; Vector3 to = new Vector3(me.x + Mathf.Sin(c.turn) * 24f, High(me) + 36f + Mathf.Sin(now * .5f) * 1.5f, me.z + 10f + Mathf.Cos(c.turn) * 20f); Steer(c, to - c.at, 11f, dt, .9f); if (now - c.born > c.life) c.leaving = true;
            bool sees = (rig.CanAct || Ride.On) && Vector3.Distance(c.at, me) < 90f && Clear(c.at, At(War.Me), Ride.On ? 4.5f : 0f); var p = rig.controller; float rate = now - battle.LastShot < 1f ? .32f : p.PlanarSpeed > .6f || Ride.On ? .26f : p.IsProne ? .07f : p.IsCrouching ? .12f : .18f; if (StarShell.Dark > .5f) rate *= .75f;
            c.spot = Mathf.Clamp01(c.spot + dt * (sees && now > c.call ? rate : -.22f)); Watched = Mathf.Max(Watched, c.spot);
            if (sees && !met && Vector3.Distance(c.at, me) < 60f) { met = true; battle.mission.Shout("박도윤 하사: 머리 위에 정찰 드론이다! 저게 오래 보면 포탄이 온다. 떨어뜨리거나 지붕 밑으로!"); }
            if (c.spot >= 1f) { c.spot = 0f; c.call = now + 32f * Pace; Spotted++; battle.Alarm(me, 90f, 9f); battle.mission.Shout("이하람: 들켰어요! 포탄이 와요, 자리 옮겨요!"); if (battle.guns != null) battle.guns.Rain(me, 3, 2.4f); else nextDart = Mathf.Min(nextDart, now + 2f); }
            return false;
        }

        // ---------------------------------------------------------------- 자폭 드론: 높이 다가와서 내리꽂는다
        bool Dart(Craft c, float dt)
        {
            float now = Time.time; bool me = c.prey == War.Me; if (!me && c.prey < 0) { c.leaving = true; return false; } if (!me && battle.Men[c.prey].alive == 0) { int other = Prey(1 - c.team, rig.transform.position); if (other < 0) { c.leaving = true; return false; } c.prey = other; c.diving = false; }
            Vector3 goal = At(c.prey), flat = goal - c.at; flat.y = 0f; float far = flat.magnitude; bool sees = Clear(c.at, goal, me && Ride.On ? 4.5f : 0f); if (sees) c.seen = goal; float away = Vector3.Distance(c.at, goal);
            if (!c.diving) { c.diving = far < 46f && (sees || now - c.born > c.life * .7f); Vector3 over = new Vector3(c.seen.x, High(c.seen) + (Field.I.Town ? 10f : 17f), c.seen.z) - c.at; if (Physics.Raycast(c.at, c.speed.normalized, 16f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) over = Vector3.up * 10f + over.normalized * 3f; if (far < 9f) over = Quaternion.Euler(0, 70f, 0) * over; Steer(c, over, 18f, dt, 1.7f); }
            else Steer(c, c.seen - c.at, 23f, dt, 1.25f, true);
            if (me) { Danger = Mathf.Max(Danger, Mathf.InverseLerp(115f, 35f, away)); if (!c.shouted && away < 95f) { c.shouted = true; if (!metDart) { metDart = true; battle.mission.Shout("문태식: 저 소리 들려? 자폭 드론이다! 쏴서 떨어뜨려!"); } else if (Random.value < .5f) battle.mission.Shout("문태식: 드론 온다! 하늘 봐!"); } }
            if (!c.ducked && c.diving) { c.ducked = true; battle.Duck(goal, 11f, 2.2f); }
            // 부딪힘: 벽, 땅, 노린 것의 곁. 옆으로 빗나가면 다시 올라가지 못하고 땅에 박힌다
            Vector3 step = c.speed * dt; float l = step.magnitude; bool hit = Physics.Raycast(c.at - step, step / Mathf.Max(l, 1e-4f), out var wall, l * 2f + .2f, Layers.WorldMask, QueryTriggerInteraction.Ignore); float floor = Field.I.Height(c.at); if (hit) c.at = wall.point - step.normalized * .2f; else if (c.at.y < floor + .25f) { c.at.y = floor + .1f; hit = true; }
            bool past = c.diving && away < 3f && away > c.near + .05f; c.near = Mathf.Min(c.near, away); if (!hit && !past && away > (me && Ride.On ? 3f : 1.5f) && now - c.born < c.life + 8f) return false;
            Burst(c, me); return true;
        }
        void Burst(Craft c, bool me)
        {
            Vector3 p = c.at; Fx.Explosion(p, .55f, .72f); battle.Boom(p, .62f, SoundId.Boom); battle.Blast(p, me ? 3.4f : Boom, -1); float hp = rig.health.Current; if (c.team == 1) { battle.Harm(p, 6.4f, 86f); if (me && Ride.On && Vector3.Distance(p, Ride.Mine.transform.position) < 6.5f) Ride.Mine.Strike(p, c.speed.normalized, -1); } if (rig.health.Current < hp - 1f) Struck++;
        }

        // ---------------------------------------------------------------- 나는 법
        static void Steer(Craft c, Vector3 to, float top, float dt, float agile, bool dive = false)
        {
            float d = to.magnitude; if (d < 1e-3f) return; Vector3 want = to / d * (dive ? top : Mathf.Min(top, d * .8f)); if (dive) { float now = Mathf.MoveTowards(c.speed.magnitude, top, 14f * dt); c.speed = Vector3.RotateTowards(c.speed.normalized, want.normalized, agile * dt, 0f) * now; } else c.speed = Vector3.Lerp(c.speed, want, 1f - Mathf.Exp(-agile * dt)); c.at += c.speed * dt;
        }
        bool Leave(Craft c, float dt) { Steer(c, new Vector3((c.at.x > rig.transform.position.x ? 1f : -1f) * 20f, 30f, c.team == 1 ? 60f : -60f), 20f, dt, 1.2f); c.born = Mathf.Min(c.born, Time.time); c.hp -= dt * 4f; return c.hp <= 0f; }
        bool Fall(Craft c, float dt)
        {
            c.speed += (Vector3.down * 9.8f - c.speed * .25f) * dt; Vector3 step = c.speed * dt; bool hit = Physics.Raycast(c.at, step.normalized, out var wall, step.magnitude + .1f, Layers.WorldMask, QueryTriggerInteraction.Ignore); c.at += step; float floor = Field.I.Height(c.at); if (Random.value < dt * 24f) Fx.Smoke(c.at, Vector3.up * .6f, .5f, 1.4f, new Color(.16f, .15f, .14f, .6f)); if (!hit && c.at.y > floor + .1f) return false;
            Vector3 p = hit ? wall.point : new Vector3(c.at.x, floor, c.at.z); Fx.Impact(p, Vector3.up); SoundBank.PlayAt(SoundId.Impact, p, .8f, .7f); return true;
        }
        void Show(Craft c, float dt)
        {
            Vector3 flat = c.dart && c.diving ? c.speed : new Vector3(c.speed.x, 0, c.speed.z); Quaternion want = c.falling ? c.body.rotation * Quaternion.Euler(420f * dt, 300f * dt, 200f * dt) : flat.sqrMagnitude > .2f ? Quaternion.LookRotation(flat) * Quaternion.Euler(c.diving ? 0f : Mathf.Min(28f, c.speed.magnitude * 1.5f), 0, 0) : c.body.rotation;
            c.body.SetPositionAndRotation(c.at, c.falling ? want : Quaternion.Slerp(c.body.rotation, want, 1f - Mathf.Exp(-7f * dt))); foreach (var p in c.props) p.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0); if (c.sound != null) c.sound.pitch = (c.dart ? 1.12f : .78f) + c.speed.magnitude * (c.dart ? .016f : .006f);
        }
        void Drop(Craft c) { if (c.body != null) Destroy(c.body.gameObject); }

        // ---------------------------------------------------------------- 떨어뜨리기
        /// <summary>플레이어의 총알이 드론에 맞는가. 작은 것이라 조금 너그럽게 본다.</summary>
        public bool Shot(Vector3 from, Vector3 dir, float reach, float damage)
        {
            Craft best = null; float near = reach; foreach (var c in sky) { if (c.team == 0 || c.falling) continue; Vector3 to = c.at - from; float along = Vector3.Dot(to, dir); if (along < 0f || along > near || (to - dir * along).magnitude > (c.dart ? .52f : .60f) + along * .0035f) continue; near = along; best = c; } if (best == null) return false;
            Vector3 p = from + dir * near; Fx.Impact(p, -dir); SoundBank.Play2D(SoundId.HitBody, .6f); Telemetry.Current.hits++; best.hp -= damage; if (best.hp > 0f) return true; Down(best); Downed++; FindAnyObjectByType<BattleHud>()?.Tell(best.dart ? "자폭 드론을 떨어뜨렸다" : "정찰 드론을 떨어뜨렸다", 3.5f); if (Downed == 5) Feats.Earn("drone"); return true;
        }
        void Down(Craft c)
        {
            if (!c.dart) { c.falling = true; if (c.sound != null) c.sound.volume = 0f; nextWatch = Time.time + Random.Range(44f, 68f) * Pace; return; }
            Fx.Explosion(c.at, .4f, .5f); battle.Boom(c.at, .5f, SoundId.Boom); if (c.at.y - Field.I.Height(c.at) < 3.5f) battle.Blast(c.at, 2.6f, -1); battle.Harm(c.at, 5f, 40f); Drop(c); sky.Remove(c);
        }
        /// 둘레의 병사들도 하늘을 쏜다. 잘 맞지는 않는다
        void Shooters(float now)
        {
            if (now < nextShot || sky.Count == 0) return; nextShot = now + Random.Range(.12f, .5f); var c = sky[Random.Range(0, sky.Count)]; if (c.falling || c.leaving) return; var men = battle.Men; int half = men.Length / 2;
            for (int k = 0; k < 24; k++) { var m = men[(1 - c.team) * half + Random.Range(0, half)]; if (m.alive == 0 || m.moving == 1 || m.kneel == 2 || (m.guard & 2) != 0) continue; Vector3 from = Field.I.On(m.pos.x, m.pos.y, 1.5f + m.lift); float d = Vector3.Distance(from, c.at); if (d > 75f || !Clear(from, c.at)) continue; Vector3 off = Random.insideUnitSphere * (.6f + d * .03f), dir = (c.at + off - from).normalized; battle.Tracer(from + dir, from + dir * (d + 30f), Random.value < .5f); if (Random.value < (c.prey == War.Me ? .010f : c.dart ? .035f : .014f)) Down(c); return; }
        }

        // ---------------------------------------------------------------- 화면에 띄울 것
        /// <summary>표시할 드론. 나를 보거나 노리는 것만 알려 준다.</summary>
        public int Marks => sky.Count;
        public bool Marked(int i, out Vector3 at, out string label, out bool hot)
        {
            var c = sky[i]; at = c.at; hot = c.dart; label = null; if (c.team == 0 || c.falling || c.leaving || c.dart && c.prey != War.Me) return false; float d = Vector3.Distance(c.at, rig.EyePosition); if (d > (c.dart ? 120f : 100f) || !Clear(rig.EyePosition, c.at)) return false; label = $"{(c.dart ? "자폭 드론" : "정찰 드론")}  {d:0} m"; return true;
        }
        /// <summary>자동 시험이 쏠 드론의 자리</summary>
        public bool Nearest(Vector3 eye, out Vector3 at) { at = default; float near = 85f; foreach (var c in sky) { if (c.team == 0 || c.falling || c.leaving || c.dart && c.prey != War.Me) continue; float d = Vector3.Distance(eye, c.at) - (c.dart ? 40f : 0f); if (d < near && Clear(eye, c.at)) { near = d; at = c.at + c.speed * .05f; } } return near < 85f; }

        // ---------------------------------------------------------------- 내 드론
        Craft mine; float yaw, pitch, roll, charge, blank; Vector3 keepAt; Quaternion keepTurn; readonly List<Renderer> hidden = new();
        void Fly(float dt, bool quiet)
        {
            var i = rig.inputs; if (mine == null) { if (blank > 0f) blank -= dt; if (!i.simulated && i.droneDown && rig.CanAct && !quiet) Launch(); return; }
            if (quiet || !rig.Held || rig.health.IsDead) { End(true); return; } charge -= dt; float far = Vector3.Distance(mine.at, rig.transform.position); if (charge <= 0f || far > Signal) { Hud.Say(charge <= 0f ? "드론의 배터리가 다 됐다." : "신호가 끊겼다."); mine.falling = true; mine.team = 0; sky.Add(mine); foreach (var r in mine.body.GetComponentsInChildren<Renderer>()) r.enabled = true; End(false); return; }
            yaw += i.look.x * .8f; pitch = Mathf.Clamp(pitch - i.look.y * .8f, -60f, 85f); Quaternion q = Quaternion.Euler(pitch, yaw, 0); Vector3 want = q * new Vector3(i.move.x * 11f, 0, i.move.y * (i.move.y > 0f ? i.sprint ? 22f : 14f : 9f)) + Vector3.up * ((i.skip ? 7f : 0f) - (i.crouch ? 7f : 0f)); mine.speed = Vector3.Lerp(mine.speed, want, 1f - Mathf.Exp(-3.4f * dt)); roll = Mathf.Lerp(roll, -i.move.x * 13f - i.look.x * 1.2f, 1f - Mathf.Exp(-6f * dt));
            Vector3 step = mine.speed * dt; float l = step.magnitude; if (l > 1e-4f)
            {
                Vector3 d = step / l; var tank = Tank.Hit(mine.at, d, l + .3f, 0, out Vector3 at); if (tank != null) { mine.at = at; Blow(tank); return; }
                if (Physics.SphereCast(mine.at, .16f, d, out var wall, l + .05f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { if (-Vector3.Dot(mine.speed, wall.normal) > 8.5f || wall.collider.GetComponentInParent<Tank>() is { team: 1 }) { mine.at = wall.point - d * .1f; Blow(wall.collider.GetComponentInParent<Tank>()); return; } mine.speed = Vector3.ProjectOnPlane(mine.speed, wall.normal); step = wall.normal * .02f; }
                else if (battle.Struckby(mine.at, d, l + .2f, 1, out Vector3 man)) { mine.at = man; Blow(null); return; }
            }
            mine.at += step; float low = Field.I.Height(mine.at) + .35f; if (mine.at.y < low) { if (mine.speed.y < -6f) { Blow(null); return; } mine.at.y = low; } mine.at.y = Mathf.Min(mine.at.y, High(mine.at) + 75f); if (mine.sound != null) mine.sound.pitch = 1f + mine.speed.magnitude * .017f;
            if (i.fireDown) { Blow(null); return; } if (i.callDown && battle.guns != null) battle.guns.Call(); if (i.droneDown || i.interactDown) End(true);
        }
        public bool Launch()
        {
            if (Left <= 0) { Hud.Say("남은 드론이 없다. 고비를 넘으면 하나를 받는다."); return false; } if (Wait > 0f) { Hud.Say("드론의 배터리를 갈고 있다."); return false; } if (Danger > .1f) { Hud.Say("자폭 드론이 오고 있다. 지금은 띄울 수 없다."); return false; }
            Vector3 eye = rig.EyePosition; foreach (var m in battle.Men) if (m.alive == 1 && m.team == 1 && Vector3.Distance(Field.I.On(m.pos.x, m.pos.y, m.lift), rig.transform.position) < 13f) { Hud.Say("적이 너무 가깝다. 뒤로 물러나서 띄워야 한다."); return false; }
            if (Physics.SphereCast(eye, .25f, Vector3.up, out _, 7f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { Hud.Say("지붕 밑에서는 드론을 띄울 수 없다."); return false; }
            Left--; shown = true; var cam = rig.controller.cam.transform; keepAt = cam.localPosition; keepTurn = cam.localRotation; yaw = cam.eulerAngles.y; pitch = 4f; roll = 0f; charge = Battery; mine = Make(0, true, eye + Vector3.up * 2.2f, true); mine.speed = Vector3.up * 5f; foreach (var r in mine.body.GetComponentsInChildren<Renderer>()) r.enabled = false; rig.Held = true; hidden.Clear();
            foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); } Build(); Hud.Vehicle(true); SoundBank.Play2D(SoundId.Pickup, .7f); return true;
        }
        void Blow(Tank tank)
        {
            Vector3 p = mine.at, d = mine.speed.sqrMagnitude > .1f ? mine.speed.normalized : Quaternion.Euler(pitch, yaw, 0) * Vector3.forward; int had = battle.Kills; bool was = tank != null && tank.Dead; if (tank != null && tank.team == 1) { tank.Strike(p, d, War.Me); } else Fx.Explosion(p, .6f, .8f); battle.Boom(p, .7f, SoundId.Boom); battle.Blast(p, Mine, War.Me, 0); int n = battle.Kills - had; blank = .55f; End(false); battle.Harm(p, 6.4f, 86f, .7f);
            if (tank == null || was) FindAnyObjectByType<BattleHud>()?.Tell(n > 0 ? $"드론으로 적 {n}명을 쓰러뜨렸다" : "드론이 빗나갔다", 3.5f);
        }
        /// back이면 드론이 돌아와 다시 쓸 수 있다
        void End(bool back)
        {
            if (mine == null) return; bool lost = sky.Contains(mine); if (!lost) Drop(mine); mine = null; ready = Time.time + (back ? 12f : 6f); if (back) Left++; foreach (var r in hidden) if (r != null) r.forceRenderingOff = false; hidden.Clear(); if (canvas != null) canvas.enabled = blank > 0f; Hud.Vehicle(false); rig.Held = false; rig.inputs.SwallowFire(); var cam = rig.controller.cam; cam.transform.localPosition = keepAt; cam.transform.localRotation = keepTurn; cam.fieldOfView = rig.controller.baseFov;
        }

        void LateUpdate()
        {
            if (canvas == null) return; if (mine == null) { bool still = blank > 0f; canvas.enabled = still; if (still) Paint(1f, false); return; }
            var cam = rig.controller.cam; float s = mine.speed.magnitude * .012f, n = Time.time * 23f; cam.transform.SetPositionAndRotation(mine.at, Quaternion.Euler(pitch + (Mathf.PerlinNoise(n, 1f) - .5f) * s, yaw + (Mathf.PerlinNoise(n, 5f) - .5f) * s, roll)); cam.fieldOfView = 84f; float far = Vector3.Distance(mine.at, rig.transform.position); Paint(Mathf.InverseLerp(Signal * .45f, Signal, far) + (charge < 4f ? .15f : 0f), true);
        }

        // ---------------------------------------------------------------- 드론의 화면
        Canvas canvas; RawImage snow; Text power, range, tip; CanvasGroup frame; RectTransform[] boxes; readonly List<int> found = new(); float nextLook; Texture2D grain;
        void Build()
        {
            if (canvas != null) { canvas.enabled = true; return; } var root = new GameObject("드론 화면"); root.transform.SetParent(transform, false); canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -2; var s = root.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f;
            const int N = 256; grain = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; var px = new Color32[N * N]; for (int y = 0; y < N; y++) { int row = Random.Range(0, 60); for (int x = 0; x < N; x++) { byte v = (byte)Mathf.Clamp(Random.Range(20, 235) + row - 30, 0, 255); px[y * N + x] = new Color32(v, v, v, (byte)Random.Range(90, 255)); } } grain.SetPixels32(px); grain.Apply();
            var all = UiKit.Rect(root.transform, "잡음", Vector2.zero, Vector2.zero, Vector2.zero); all.anchorMax = Vector2.one; snow = all.gameObject.AddComponent<RawImage>(); snow.texture = grain; snow.raycastTarget = false; var mid = new Vector2(.5f, .5f); var hold = UiKit.Rect(root.transform, "글", Vector2.zero, Vector2.zero, Vector2.zero); hold.anchorMax = Vector2.one; frame = hold.gameObject.AddComponent<CanvasGroup>(); Color ink = new(.86f, .95f, .86f, .85f), foe = new(.95f, .38f, .26f, .9f);
            foreach (int x in new[] { -1, 1 }) { UiKit.Box(hold, "선", mid, new Vector2(x * 44f, 0), new Vector2(46, 2), ink); foreach (int y in new[] { -1, 1 }) { UiKit.Box(hold, "모서리", mid, new Vector2(x * 430f, y * 300f), new Vector2(64, 3), ink); UiKit.Box(hold, "모서리", mid, new Vector2(x * 462f, y * 270f), new Vector2(3, 62), ink); } } UiKit.Box(hold, "점", mid, Vector2.zero, new Vector2(5, 5), ink);
            power = UiKit.Shadowed(UiKit.Label(hold, "배터리", mid, new Vector2(-330, 268), new Vector2(230, 36), 26, TextAnchor.MiddleLeft, ink)); range = UiKit.Shadowed(UiKit.Label(hold, "거리", mid, new Vector2(300, 268), new Vector2(290, 36), 26, TextAnchor.MiddleRight, ink)); tip = UiKit.Shadowed(UiKit.Label(hold, "조작", new Vector2(.5f, 0), new Vector2(0, 92), new Vector2(1500, 40), 25, TextAnchor.MiddleCenter, ink));
            boxes = new RectTransform[14]; for (int i = 0; i < boxes.Length; i++) { boxes[i] = UiKit.Rect(hold, "적", Vector2.zero, Vector2.zero, new Vector2(26, 26)); boxes[i].pivot = mid; foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) { UiKit.Box(boxes[i], "가", mid, new Vector2(x * 10f, y * 13f), new Vector2(8, 2), foe); UiKit.Box(boxes[i], "세", mid, new Vector2(x * 13f, y * 10f), new Vector2(2, 8), foe); } }
        }
        void Paint(float weak, bool live)
        {
            bool show = GameSession.IsPlaying; canvas.enabled = show; if (!show) return; weak = Mathf.Clamp01(weak); float flick = Mathf.PerlinNoise(Time.time * 9f, .3f); snow.uvRect = new Rect(Random.value, Random.value, 3.4f, 1.9f); snow.color = new Color(1, 1, 1, live ? .045f + weak * weak * .75f + (flick > .78f ? .07f : 0f) : .92f); frame.alpha = live ? 1f - weak * flick * .8f : 0f; if (!live) return;
            float up = mine.at.y - Field.I.Height(mine.at), left = charge / Battery; power.text = $"배터리 {left * 100f:0}%"; power.color = left < .25f ? Color.Lerp(new Color(.95f, .38f, .26f), new Color(.96f, .70f, .30f), Mathf.PingPong(Time.time * 3f, 1f)) : new Color(.86f, .95f, .86f, .85f); range.text = $"{Vector3.Distance(mine.at, rig.transform.position):0} m   ↕ {up:0} m"; tip.text = battle.guns != null && battle.guns.Calls > 0 ? "[왼쪽] 터뜨리기   [Shift] 빠르게   [T] 보는 곳에 포격   [V] 돌려보내기" : "[왼쪽] 터뜨리기   [Shift] 빠르게   [V] 돌려보내기";
            // 카메라가 잡은 사람
            var men = battle.Men; if (Time.time > nextLook) { nextLook = Time.time + .25f; found.Clear(); var f = rig.controller.cam.transform.forward; for (int i = men.Length / 2; i < men.Length && found.Count < boxes.Length; i++) { var m = men[i]; if (m.alive == 0) continue; Vector3 d = new Vector3(m.pos.x - mine.at.x, 0, m.pos.y - mine.at.z); if (d.magnitude > 95f || Vector3.Dot(d.normalized, f) < .1f || !battle.Visible(i, mine.at, out _)) continue; found.Add(i); } }
            var size = ((RectTransform)canvas.transform).rect.size; for (int k = 0; k < boxes.Length; k++) { bool on = k < found.Count && men[found[k]].alive == 1; if (on) { var m = men[found[k]]; Vector3 v = rig.controller.cam.WorldToViewportPoint(Field.I.On(m.pos.x, m.pos.y, m.lift + Mathf.Lerp(.9f, .3f, m.kneel * .5f))); on = v.z > 0f && v.x > .01f && v.x < .99f && v.y > .01f && v.y < .99f; if (on) boxes[k].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); } if (boxes[k].gameObject.activeSelf != on) boxes[k].gameObject.SetActive(on); }
        }

        // ---------------------------------------------------------------- 모양: 모두 상자를 이어 붙여 만든다
        void Models()
        {
            var look = battle.rocketLook != null ? battle.rocketLook.GetComponentInChildren<MeshRenderer>(true) : null; if (look == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return; steel = new Material(look.sharedMaterial) { name = "드론" }; steel.SetTexture("_BaseMap", null); steel.SetColor("_BaseColor", new Color(.075f, .078f, .080f)); steel.SetFloat("_Smoothness", .35f); steel.SetFloat("_Metallic", .1f);
            var small = new List<(Vector3, Vector3, float)> { (new(0, 0, 0), new(.11f, .035f, .20f), 0), (new(0, .042f, -.01f), new(.075f, .045f, .15f), 0), (new(0, .02f, .115f), new(.045f, .045f, .03f), 0), (new(0, -.055f, .03f), new(.075f, .07f, .26f), 0), (new(0, -.055f, .18f), new(.045f, .045f, .06f), 0), (new(0, .10f, -.10f), new(.008f, .10f, .008f), 0) }; Arms(small, .20f, .022f); frameSmall = Join(small);
            var big = new List<(Vector3, Vector3, float)> { (new(0, 0, 0), new(.20f, .10f, .34f), 0), (new(0, .06f, -.03f), new(.13f, .05f, .22f), 0), (new(0, -.09f, .13f), new(.09f, .09f, .09f), 0), (new(0, -.09f, .185f), new(.05f, .05f, .03f), 0) }; foreach (int x in new[] { -1, 1 }) { big.Add((new(x * .13f, -.14f, 0), new(.015f, .16f, .015f), 0)); big.Add((new(x * .13f, -.22f, 0), new(.015f, .015f, .30f), 0)); } Arms(big, .34f, .032f); frameBig = Join(big);
            blade = Join(new() { (Vector3.zero, new(.98f, .010f, .060f), 0), (new(0, .01f, 0), new(.09f, .04f, .09f), 45f) });
            static void Arms(List<(Vector3, Vector3, float)> parts, float r, float w) { for (int k = 0; k < 4; k++) { float a = 45f + k * 90f; Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward; parts.Add((d * r * .5f, new(w, w * .7f, r), a)); parts.Add((d * r + Vector3.up * .018f, new(w * 1.7f, w * 1.6f, w * 1.7f), a + 20f)); } }
        }
        static Mesh Join(List<(Vector3 at, Vector3 size, float turn)> parts)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); var cube = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); var c = new CombineInstance[parts.Count]; for (int i = 0; i < c.Length; i++) c[i] = new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(parts[i].at, Quaternion.Euler(0, parts[i].turn, 0), parts[i].size) }; var m = new Mesh { name = "드론" }; m.CombineMeshes(c); return m;
        }
        Craft Make(int team, bool dart, Vector3 at, bool own = false)
        {
            var g = new GameObject(dart ? "자폭 드론" : "정찰 드론"); g.transform.SetParent(transform); g.transform.position = at; var c = new Craft { body = g.transform, at = at, team = team, dart = dart, born = Time.time, life = 60f, props = new Transform[0], speed = team == 1 ? Vector3.back * 8f : Vector3.forward * 8f };
            if (steel != null) { Part(g, dart ? frameSmall : frameBig); float r = dart ? .20f : .34f; g.transform.localScale = Vector3.one * 1.35f; c.props = new Transform[4]; for (int k = 0; k < 4; k++) { var p = new GameObject("날개"); p.transform.SetParent(g.transform, false); p.transform.localPosition = Quaternion.Euler(0, 45f + k * 90f, 0) * Vector3.forward * r + Vector3.up * .045f; p.transform.localScale = new Vector3(r * 1.25f, 1f, r * 1.25f); Part(p, blade); c.props[k] = p.transform; } }
            c.sound = SoundBank.Loop(SoundId.Drone, g.transform, own ? .30f : dart ? .95f : .60f, own ? 5f : dart ? 9f : 7f, own ? 0f : 1f); if (c.sound != null) { c.sound.maxDistance = 420f; if (!own) c.sound.dopplerLevel = .8f; c.sound.time = Random.Range(0f, 1.5f); } return Add(c, own);
            void Part(GameObject to, Mesh m) { to.AddComponent<MeshFilter>().sharedMesh = m; to.AddComponent<MeshRenderer>().sharedMaterial = steel; }
        }
        Craft Add(Craft c, bool own) { if (!own) sky.Add(c); return c; }
    }
}
