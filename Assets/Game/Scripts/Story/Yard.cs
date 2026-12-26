using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome
{
    /// <summary>
    /// 미션 1의 연병장. 전쟁 전에는 예비군들이 쉬고 있어 말을 걸 수 있고, 사이렌이 울리면 모래주머니 뒤로 달려가 정문을 함께 지킨다.
    /// 사람은 이야기 배우를, 적은 장면에 있는 소총수를 본떠 만든다. 그래서 장면을 다시 만들 필요가 없다.
    /// </summary>
    public class Yard : MonoBehaviour
    {
        /// <summary>말을 걸 수 있는 사람. 두 번째부터는 다음 말을 한다.</summary>
        public class Talk : MonoBehaviour, IInteractable
        {
            internal Man man; int next; public string Prompt => man.yard.Alarm || next >= man.lines.Length ? null : "말 걸기";
            public string Interact(PlayerRig rig) { if (Prompt == null) return null; if (next == 0) man.yard.Talked++; man.body.Look(rig.controller.cam.transform.position); man.watch = Time.time + 6f; string s = man.lines[next++]; man.body.Talk(Mathf.Max(.8f, s.Length * .085f)); return s; }
        }
        internal class Man
        {
            public Yard yard; public Performer body; public Vector3 post; public string[] lines; public float watch, next, up, pace, low = 2.7f; public bool down, there, gone, busy; public Collider solid; public Vector3 a, b; public bool strolls; public EnemyAI foe; public int burst; public Queue<Vector4> way = new Queue<Vector4>();
        }

        readonly List<Man> men = new List<Man>(); readonly List<EnemyAI> foes = new List<EnemyAI>(); Mission1 mission; PlayerRig rig; Door[] doors = new Door[0]; bool rally; GameObject gateFence, westFence, stop; EnemyAI model; bool fight;
        /// <summary>실탄을 나눠 주는 상자</summary>
        public AmmoCrate Crate { get; private set; }
        /// <summary>말을 건 사람의 수, 비상이 걸렸는가, 이 전투에서 쓰러진 적</summary>
        public int Talked { get; internal set; } public bool Alarm { get; private set; } public int Down => foes.Count(f => f == null || f.State == EnemyState.Dead); public int Sent => foes.Count; public int Alive => Sent - Down;
        /// <summary>생활관을 나온 세진이 연병장의 제자리에 닿을 때까지는 걸어가는 세진이 따로 있다</summary>
        Actor walker; public Vector3 Sejin => (walker != null ? walker.transform.position : men.Count > 0 ? men[0].body.transform.position : Vector3.zero) + Vector3.up * 1.95f;
        void Arrive(bool here) { if (walker == null || !here && walker.gameObject.activeSelf) return; Vector3 at = walker.transform.position; bool far = walker.gameObject.activeSelf; float yaw = walker.transform.eulerAngles.y; walker.gameObject.SetActive(false); walker = null; if (men.Count > 0) men[0].body.Put(far ? at : men[0].a, far ? yaw : 25f); }
        public static readonly Vector3 CrateAt = new Vector3(6.9f, 0f, 54.6f), Line = new Vector3(4f, .9f, 55.6f), Gate = new Vector3(0f, 0f, 89.6f);

        static Vector3 V(float x, float z) => new Vector3(x, 0f, z);

        public static Yard Open(Mission1 mission)
        {
            var y = new GameObject("연병장").AddComponent<Yard>(); y.mission = mission; y.rig = mission.rig; if (mission.Step < MissionStep.Attack) y.Build(); else y.Wait(); return y;
        }

        /// 정문을 잃은 뒤에 다시 시작했다: 살아남은 사람들은 먼저 뒷산에 올라가 있다
        void Wait() { People(); Alarm = rally = true; for (int i = 0; i < men.Count; i++) { var m = men[i]; m.strolls = false; m.solid.enabled = false; if (i is 3 or 4) { m.down = true; m.body.Hide(); continue; } m.gone = true; m.body.Put(Up(Top[i]), Top[i].w); } }
        void Build()
        {
            doors = FindObjectsByType<Door>(FindObjectsInactive.Exclude);
            // 막사의 북쪽 문과 옆길을 열고, 대신 정문과 서쪽 틈을 철조망으로 막는다
            GameObject fence = null; foreach (Transform t in mission.rangeWall.before[0].transform) if (t.name == "철조망") { fence = t.gameObject; t.gameObject.SetActive(false); }
            if (fence != null) { gateFence = Block(fence, Gate, 1.24f, 0f, "정문", "정문은 훈련이 끝날 때까지 닫혀 있다. 모레 다섯 시에 열린다."); westFence = Block(fence, V(-28.5f, 90f), .8f, 0f, "철조망", "담 밖은 산이다. 훈련 중에는 나갈 수 없다."); }
            Crate = Instantiate(mission.crate, CrateAt + Vector3.up * .25f, Quaternion.Euler(0, 8f, 0), transform); Crate.name = "실탄 상자"; Crate.fill = 90; Crate.closed = mission.crate.closed = "잠겨 있다. 실탄은 일곱 시 사격 때 나눠 준다.";
            model = mission.enemies.GetComponentsInChildren<EnemyAI>(true).FirstOrDefault();
            People();
        }
        void People()
        {
            var s = mission.scenes; if (s == null || s.first == null || s.sejin == null) return;
            // 0번은 세진, 1번은 조교. 자리는 쉬는 곳, 지키는 곳
            Add(s.sejin, V(3.1f, 55.4f), 25f, V(2.7f, 55.75f), "세진: 형, 저기 봐요. 노을이 꼭 불난 것 같네.", "세진: 끝나면 진짜 치킨 먹으러 가요. 저 두 마리 먹을 수 있어요.", "세진: 일곱 시 사격이래요. 그때까지는 자유 시간.");
            men[0].a = V(3.1f, 55.4f); if (mission.Step == MissionStep.Barracks && mission.sejin != null) { walker = mission.sejin; walker.speed = 1.9f; walker.path = new[] { V(20f, 31f), V(20f, 48.2f), V(14f, 51.2f), V(6.5f, 52.4f), V(3.3f, 55f) }; men[0].body.Hide(); }
            Add(s.second, V(7.9f, 55.3f), 205f, V(8.7f, 70.7f), "조교: 실탄은 일곱 시에 나눠 준다. 그때까지 쉬어라. 담배는 트럭 뒤에서.", "조교: 총은 바닥에 놓지 말고. 그거 너보다 나이 많다.");
            Add(s.first, V(17.2f, 51.6f), 62f, V(14.2f, 62.8f), "예비군: 난 올해가 마지막이야. 내년부터는 민방위지.", "예비군: 밥은 카레래. 어제도 카레였는데.");
            Add(s.second, V(18.5f, 52.3f), 242f, V(16.1f, 62.6f), "예비군: 마지막 해에 비 안 오는 게 어디예요.");
            Add(s.first, V(13.9f, 77.6f), 118f, V(-2.6f, 70.7f), "예비군: 내일이 딸 유치원 발표회야. 토끼래, 토끼.", "예비군: 사진 볼래? …아, 휴대폰 두고 왔지.");
            Add(s.second, V(1.9f, 87.3f), 0f, V(-14.6f, 56.7f), "초병: 밖이 조용해요. 저 길에 원래 차가 많거든요.", "초병: 아까부터 한 대도 안 지나갔어요.");
            Add(s.first, V(-4f, 60.5f), 90f, V(-1.2f, 70.6f), "예비군: 스무 바퀴만 뛰려고. 앉아 있으면 배 나와."); var run = men[men.Count - 1]; run.strolls = true; run.a = V(-4f, 60.3f); run.b = V(11f, 60.9f); run.body.Walk(run.b, 2.4f);
        }

        GameObject Block(GameObject fence, Vector3 at, float wide, float yaw, string name, string line)
        {
            var g = Instantiate(fence, at + Vector3.up * 1.2f, Quaternion.Euler(0, yaw, 0), transform); g.name = name; g.transform.localScale = new Vector3(wide, 1f, 1f); var e = g.GetComponent<Examine>(); if (e != null) { e.prompt = name; e.line = line; } g.SetActive(true); return g;
        }

        void Add(Performer from, Vector3 at, float yaw, Vector3 post, params string[] lines)
        {
            var p = Instantiate(from, transform); int k = men.Count; p.name = k == 0 ? "세진" : $"예비군 {k}"; Wardrobe.Dress(p, k > 0 ? Wardrobe.Reserves[(k - 1) % Wardrobe.Reserves.Length] : "ManOh"); p.gameObject.SetActive(true); p.Put(at, yaw); if (k > 0) { p.transform.localScale = Vector3.one * (1f + Shift(k, 1) * .03f); p.figure.head.localScale = Vector3.Scale(p.figure.head.localScale, new Vector3(1f + Shift(k, 2) * .045f, 1f + Shift(k, 3) * .045f, 1f)); }
            var m = new Man { yard = this, body = p, post = post, lines = lines }; var c = p.gameObject.AddComponent<CapsuleCollider>(); c.radius = .26f; c.height = 1.75f; c.center = Vector3.up * .9f; m.solid = c; p.gameObject.AddComponent<Talk>().man = m; men.Add(m); m.up = Random.Range(0f, 3f); m.next = Time.time + Random.Range(1f, 3f);
        }
        /// 사람마다 다른 -1~1의 값. 언제나 같은 값이 나온다
        static float Shift(int k, int row) => Mathf.Repeat(k * .618f + row * .377f, 1f) * 2f - 1f;

        // ---------------------------------------------------------------- 비상
        /// <summary>사이렌: 모두 하던 일을 멈추고 지킬 자리로 달려간다.</summary>
        public void Muster(bool now = false)
        {
            Arrive(true); Alarm = true; Crate.closed = mission.crate.closed = null; foreach (var m in men) { m.strolls = false; m.solid.enabled = false; m.body.LookAhead(); if (now) { m.body.Put(m.post, 0f); m.there = true; } else Go(m, Random.Range(3.2f, 4.2f), m.post); }
        }
        /// 모래주머니와 상자를 돌아서 차례로 간다
        static void Go(Man m, float pace, params Vector3[] stops)
        {
            m.pace = pace; m.way.Clear(); Vector3 from = m.body.transform.position; var path = new UnityEngine.AI.NavMeshPath(); foreach (var to in stops) { if (UnityEngine.AI.NavMesh.SamplePosition(from, out var a, 1.5f, -1) && UnityEngine.AI.NavMesh.SamplePosition(to, out var b, 1.5f, -1) && UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, -1, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) for (int i = 1; i < path.corners.Length - 1; i++) m.way.Enqueue(path.corners[i]); m.way.Enqueue(to); from = to; }
            Next(m);
        }
        /// 다음 자리로. w는 가는 모양: 0 달리기, 1 허리를 굽히고, 2 기어서, 3 숙이고 달리기
        static void Next(Man m)
        {
            Vector4 to = m.way.Dequeue(); int how = Mathf.RoundToInt(to.w); var f = m.body.figure; f.duck = how == 1 ? 1f : 0f; f.prone = how == 2 ? 1f : 0f; f.stoop = how == 3 || how == 0 && m.gone ? 1f : 0f; f.crouch = 0f; f.aiming = false; m.body.Walk(to, how switch { 1 => m.low, 2 => m.low * .40f, _ => m.pace });
        }
        /// <summary>한 사람의 말. who는 사람의 번호</summary>
        public void Voice(int who, string text) { if (who < men.Count && !men[who].down) men[who].body.Talk(Mathf.Max(.8f, text.Length * .085f)); Hud.Say(text); }

        /// <summary>정문이 터지고 적이 들어올 수 있게 된다.</summary>
        public void Breach() { if (gateFence != null) gateFence.SetActive(false); fight = true; if (stop == null) { stop = new GameObject("정문 밖으로 나가지 못하게") { layer = 2 }; stop.transform.SetParent(transform); stop.transform.position = Gate + new Vector3(0, 2f, -1.4f); stop.AddComponent<BoxCollider>().size = new Vector3(9f, 4f, .4f); } }
        /// <summary>적 한 무리를 정문 밖에서 들여보낸다.</summary>
        public void Wave(int count)
        {
            if (model == null) return; Breach(); for (int i = 0; i < count; i++) { var e = Instantiate(model, V((i % 2 == 0 ? -1f : 1f) * (.8f + i % 3 * .7f), 93.5f + i * 1.7f), Quaternion.Euler(0, 180, 0), transform); e.name = "들어온 적"; Wardrobe.Dress(e, Wardrobe.Foes[foes.Count % Wardrobe.Foes.Length]); e.patrolPoints = Array.Empty<Vector3>(); e.gameObject.SetActive(true); foes.Add(e); StartCoroutine(Push(e)); }
        }
        IEnumerator Push(EnemyAI e) { yield return null; yield return null; if (e != null && e.State != EnemyState.Dead) e.Storm(Target); }
        /// 적이 노릴 사람: 가장 가까운 예비군
        Transform Target(EnemyAI e) { Man best = null; float near = 1e9f; foreach (var m in men) { if (m.down || m.gone) continue; float d = (m.body.transform.position - e.transform.position).sqrMagnitude * (1f + Shift(foes.IndexOf(e) + 1, men.IndexOf(m)) * .5f); if (d < near) { near = d; best = m; } } return best?.body.figure.torso; }

        /// <summary>who번이 총에 맞아 쓰러진다.</summary>
        public void Lose(int who, Vector3 dir) { if (who >= men.Count || men[who].down) return; var m = men[who]; m.down = true; m.body.enabled = false; m.body.figure.Die(dir); }
        /// 사격장 안에서 숨을 고르는 자리와 뒷산에 모이는 자리 (x, 높이는 땅이 정한다, z, 보는 쪽)
        static readonly Vector4[] Rest = { new(4.4f, 0, 15.6f, 60f), new(5.4f, 0, 20.6f, 70f), new(1.8f, 0, 22.4f, 80f), default, default, new(-2.6f, 0, 16.4f, 60f), new(1.2f, 0, 10.4f, 40f) };
        static readonly Vector4[] Top = { new(-.4f, 0, 128.4f, 195f), new(-2.8f, 0, 130.6f, 178f), new(-5.8f, 0, 128.8f, 140f), default, default, new(-4.4f, 0, 125.6f, 186f), new(1.6f, 0, 131.6f, 205f) };
        /// <summary>뒷산의 집결지</summary>
        public static Vector3 Meeting => Up(new Vector4(-1.6f, 0, 126.6f, 0));
        static Vector3 Up(Vector4 at) => new Vector3(at.x, Physics.Raycast(new Vector3(at.x, 30f, at.z), Vector3.down, out var h, 40f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? h.point.y : 0f, at.z);
        /// <summary>함께 사격장으로 물러나 숨는다.</summary>
        public void Retreat() { for (int i = 0; i < men.Count; i++) { var m = men[i]; if (m.down) continue; m.there = false; m.gone = true; m.body.figure.crouch = 0f; m.body.figure.aiming = false; Go(m, Random.Range(3.8f, 4.6f), V(i % 2 == 0 ? 10.4f : 11.4f, 30f), V(10.6f, 24.6f), V(10.4f, 19.6f), V(6.9f, 19.5f), V(Rest[i].x, Rest[i].z)); m.body.figure.stoop = 1f; } }
        /// <summary>무너진 서쪽 벽으로 나가 부대 담을 따라 뒷산까지 달린다. 사라지지 않고 거기서 기다린다.</summary>
        public void Scatter()
        {
            rally = true; int k = 0; for (int i = 0; i < men.Count; i++) { var m = men[i]; if (m.down) continue; float side = k++ % 2 * .9f; m.body.LookAhead(); m.pace = Random.Range(4.4f, 4.9f); m.low = 2.7f + Shift(i, 5) * .12f; m.way.Clear(); /* 낮은 담(높이 1.36 m)을 따라 허리를 굽히고 가다가, 담이 끊긴 곳은 기어서 지난다 */ foreach (var p in new[] { Way(-9.5f, 25.2f + side * .4f, 3), Way(-14.5f, 26.6f + side, 3), Way(-27.4f - side, 33f, 3), Way(-27.0f - side, 47f, 1), Way(-27.0f - side, 66.6f, 1), Way(-27.0f - side, 74f, 2), Way(-27.4f - side, 88f, 1), Way(-28.4f - side * .3f, 93f, 1), Way(-20f, 101f + side, 3), Way(-9f, 107f + side, 1), Way(Top[i].x, Top[i].z, 1) }) m.way.Enqueue(p); StartCoroutine(Off(m, k * .7f)); }
        }
        static Vector4 Way(float x, float z, int how) => new Vector4(x, 0f, z, how);
        IEnumerator Off(Man m, float wait) { m.busy = true; yield return new WaitForSeconds(wait); m.busy = false; Next(m); }
        /// <summary>플레이어가 집결지에 닿았다. 아직 멀리서 뛰고 있는 사람은 도착해 있게 한다.</summary>
        public void Gather() { for (int i = 0; i < men.Count; i++) { var m = men[i]; Vector3 at = Up(Top[i]); if (!m.down && (m.body.transform.position - at).magnitude > 22f && (m.body.transform.position - rig.transform.position).magnitude > 22f) { m.way.Clear(); m.body.figure.duck = m.body.figure.prone = m.body.figure.stoop = 0f; m.body.Put(at, Top[i].w); } } }
        /// <summary>끝 장면이 시작되면 배우에게 자리를 내준다.</summary>
        public void Leave() { foreach (var m in men) m.body.Hide(); enabled = false; }
        /// <summary>다음 장으로 넘어간다. 사람들은 남고, 연병장에 남은 적과 울타리는 치운다.</summary>
        public void Close() { fight = false; if (westFence != null) westFence.SetActive(false); if (gateFence != null) gateFence.SetActive(false); if (stop != null) stop.SetActive(false); foreach (var e in foes) if (e != null && e.State != EnemyState.Dead) Destroy(e.gameObject); }

        // ---------------------------------------------------------------- 사람들
        void Update()
        {
            if (!GameSession.IsPlaying) return; float dt = Time.deltaTime; Arrive(false); foreach (var d in doors) if (d != null && !d.Open && (walker != null && walker.gameObject.activeSelf && (walker.transform.position - d.transform.position).sqrMagnitude < 4.5f || men.Exists(m => !m.down && m.body.gameObject.activeSelf && (m.body.transform.position - d.transform.position).sqrMagnitude < 4.5f))) d.Push();
            foreach (var m in men)
            {
                if (m.down) continue; var p = m.body; var f = p.figure;
                if (!Alarm) { if (m.strolls && p.Arrived) p.Walk((p.transform.position - m.b).sqrMagnitude < 4f ? m.a : m.b, 2.4f); else if (!m.strolls) { float d = (rig.transform.position - p.transform.position).magnitude; if (d < 4.5f) p.Look(rig.controller.cam.transform.position); else if (Time.time > m.watch) p.LookAhead(); } continue; }
                if (m.gone) { if (m.busy || !p.Arrived) continue; if (m.way.Count > 0) { Next(m); continue; } int i = men.IndexOf(m); f.duck = f.stoop = f.prone = 0f; f.crouch = Mathf.MoveTowards(f.crouch, !rally || i is 2 or 5 ? 1f : 0f, dt * 2.5f); f.aiming = rally && i == 5; bool close = (rig.transform.position - p.transform.position).sqrMagnitude < 90f; if (close && i != 5) p.Look(rig.controller.cam.transform.position); else p.LookAhead(); if (close && rally && i is 0 or 1) p.Face(rig.transform.position, 140f); else p.Turn(rally ? Top[i].w : Rest[i].w, 140f); continue; }
                if (!m.there) { f.crouch = 0f; if (p.Arrived && m.way.Count > 0) Next(m); else if (p.Arrived) { m.there = true; m.next = Time.time + Random.Range(.4f, 1.6f); p.Turn(0f); } continue; }
                Shoot(m, dt);
            }
        }

        /// 모래주머니 뒤에 앉아 있다가 일어나 쏘고 다시 앉는다
        void Shoot(Man m, float dt)
        {
            var p = m.body; var f = p.figure; if (!fight || Alive == 0) { f.aiming = m.up % 3f > 1.5f; f.crouch = 1f; f.aimPitch = 0f; m.up += dt * .4f; p.Turn(0f, 120f); return; }
            m.up += dt; bool stand = Mathf.Repeat(m.up, 4.6f) < 2.7f; f.crouch = stand ? 0f : 1f; f.aiming = stand; if (m.foe == null || m.foe.State == EnemyState.Dead || Random.value < dt * .2f) m.foe = Pick(m); if (m.foe == null) return; Vector3 at = m.foe.transform.position + Vector3.up * 1.15f, eye = p.transform.position + Vector3.up * 1.5f, to = at - eye; p.Face(at, 260f); f.aimPitch = Mathf.Lerp(f.aimPitch, -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, 8f * dt);
            if (!stand || Mathf.Repeat(m.up, 4.6f) < .7f || Time.time < m.next || Vector3.Angle(p.transform.forward, new Vector3(to.x, 0, to.z)) > 9f) return; m.burst++; m.next = Time.time + (m.burst % 3 == 0 ? Random.Range(.8f, 1.6f) : .13f);
            bool hit = Random.value < .10f; Vector3 aim = (at + (hit ? Vector3.zero : Random.insideUnitSphere * 1.1f) - eye).normalized, muzzle = f.gun.position + p.transform.forward * .55f; Vector3 end = eye + aim * 120f; if (Physics.Raycast(eye, aim, out var wall, 120f, Layers.ShotMask, QueryTriggerInteraction.Ignore)) { end = wall.point; if (!hit || wall.distance < to.magnitude) { hit = false; Fx.Impact(wall.point, wall.normal); } } if (hit) { end = at; m.foe.Health.Apply(new DamageInfo { amount = 34f, point = at, direction = aim, sourcePosition = p.transform.position }); }
            f.Recoil(); Fx.MuzzleFlash(muzzle, aim); Fx.Tracer(muzzle, end); SoundBank.PlayAt(SoundId.PlayerShot, muzzle, .55f);
        }
        EnemyAI Pick(Man m) { EnemyAI best = null; float score = 1e9f; foreach (var e in foes) { if (e == null || e.State == EnemyState.Dead) continue; float s = (e.transform.position - m.body.transform.position).magnitude + Random.value * 14f; if (s < score) { score = s; best = e; } } return best; }
    }
}
