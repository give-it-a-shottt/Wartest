using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>큰 전투. 싸움터마다 병력이 다르다. 병사는 게임 오브젝트가 아니라 표의 한 줄이고, 여기서 매 장면 계산해 한꺼번에 그린다.</summary>
    public class Battle : MonoBehaviour
    {
        public const float BodyLife = 75f;
        public static Battle I { get; private set; }

        [Tooltip("건물 모퉁이: 몸을 반쯤 가리고 쏘는 자리 (x, z)")] public Vector2[] corners = new Vector2[0];
        public CrowdBody ally, foe; public Material shotMaterial, shadeMaterial; public PlayerRig rig; public Transform sun; public Meadow meadow; public Vector3[] obstacles = new Vector3[0];
        public int squadsPerSide = 100; public float shadowDistance = 60f;
        [Tooltip("한 발이 맞을 확률의 바탕값")] public float lethal = .030f;

        [Tooltip("막힌 병사가 돌아가거나 자리를 잡는다. 끄면 예전처럼 움직인다")] public bool detour = true;
        /// <summary>앞서 적어 둔 때부터 걷거나 뛰는 동작인데 40 cm도 못 간 사람의 수. 자동 시험이 쓴다.</summary>
        public int Treading(Vector3[] was)
        {
            int n = 0; for (int i = 0; i < men.Length; i++) { var m = men[i]; bool gait = m.alive == 1 && m.clip >= Clip.Walk && m.clip <= Clip.Press; if (gait && was[i].z > .5f && distance(m.pos, float2(was[i].x, was[i].y)) < .4f) n++; was[i] = new Vector3(m.pos.x, m.pos.y, gait ? 1 : 0); } return n;
        }
        /// <summary>적과 가까운 사람 가운데 뜻 없이 등을 돌린 사람, 그리고 자리를 옮기는 중인 사람의 수. 자동 시험이 쓴다</summary>
        public readonly int[] Why = new int[9];
        public (int away, int moving, int near) Posture()
        {
            int away = 0, moving = 0, near = 0; for (int i = 0; i < men.Length; i++) { var m = men[i]; var q = squads[m.squad]; if (m.alive == 0 || q.foe < 0 || q.foeDistance > 110f || (m.guard & 2) != 0) continue; near++; if (m.moving == 1) { moving++; Why[(int)q.order]++; if (q.order == Order.Fight) { Why[5]++; if (distance(m.goal, m.pos) > 14f) Why[6]++; else if (q.post == 1) Why[7]++; else if (q.raid + q.hunt + q.mate > 0) Why[8]++; } } float2 d = normalizesafe(squads[q.foe].mean - m.pos); if (dot(d, float2(sin(m.yaw), cos(m.yaw))) < -.3f && (m.moving == 0 || distance(m.goal, m.pos) < 5f)) away++; } return (away, moving, near);
        }
        /// <summary>이야기 장면에서 양편이 총을 쏘지 않게 한다.</summary>
        [System.NonSerialized] public bool hush;
        public int Alive(int team) => score[team];
        public int Lost(int team) => score[2 + team];
        public int Kills { get; private set; }
        public float Front { get; private set; }
        public int Drawn => crowd.Drawn; public int Triangles => crowd.Triangles;
        public float ThinkMs { get; private set; } public float DrawMs { get; private set; }

        NativeArray<Man> men, before; NativeArray<Squad> squads; NativeArray<int> density, cellStart, cellItems, score; NativeList<Shot> shots; NativeList<Death> deaths; NativeArray<Death> bodies; NativeArray<Shot> ring; NativeArray<float3> blocks; NativeParallelMultiHashMap<int, int> near;
        GraphicsBuffer ringBuffer; MaterialPropertyBlock ringBlock; Crowd crowd; int nextBody, nextRing, tick; float nextThreat, nextSound, courage; readonly List<(float at, Vector3 from, int man, int left)> threats = new(); readonly List<(float at, SoundId id, Vector3 point, float volume, float pitch, float near)> later = new(); NativeArray<float3> hulls;

        /// <summary>미션이 정하는 것: 아군과 적이 넘지 않는 선 (z), 되찾으러 갈 자리, 함께 전진하는 중, 적이 물러나는 중.</summary>
        [System.NonSerialized] public float2 line = float2(-44, 44), prize; [System.NonSerialized] public bool charge, over; public Operation mission; /// <summary>아군이 뒤에서 달려오는 자리의 끝과 적의 것 (z). 강을 등지고 싸울 때 물에서 나오지 않게 한다</summary>
        [System.NonSerialized] public float2 rear = float2(-268f, 268f);
        /// <summary>쓰러진 적이 다시 채워지지 않는다 (이야기의 싸움). 다음 고비나 다음 물결이 시작할 때만 새 줄이 온다. 아군은 6할 아래로 줄었을 때만 채운다</summary>
        public bool Finite { get; private set; } float open;
        /// <summary>새 줄이 뒤에서 올라온다: 다음 진지를 지키던 적, 그리고 함께 갈 아군</summary>
        public void Reinforce()
        {
            if (!Finite) return; float now = Time.time; int half = men.Length / 2, foes = 0, all = 0; for (int i = half; i < men.Length; i++) { if (men[i].until <= 1e8f || men[i].alive == 1) all++; foes += men[i].alive; }
            int need = Mathf.Max(0, Mathf.CeilToInt(all * Least) - foes), dead = all - foes;      // 적은 줄어든 채로 이어지고, 절반 아래로 내려갔을 때만 절반까지 채운다
            for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 1 || m.until > 1e8f) continue; bool comes = i < half; if (!comes) { comes = Random.value * dead < need; if (comes) need--; dead--; } m.until = now + (comes ? Random.Range(.1f, 6f) : 60f); men[i] = m; } open = now + 6.5f;
        }
        const float Least = .5f;
        public NativeArray<Man> Men => men; internal NativeArray<Squad> Squads => squads;

        /// 그래픽 장치 없이 돌리는 자동 시험에서는 그리지 않는다
        bool dark; NativeArray<int4> clips; NativeArray<float4> covers; NativeArray<float3> walls; NativeArray<int> owner; public Material grenade;
        /// <summary>숨을 곳의 수. 시험이 적는다.</summary>
        public int Covers => covers.Length;

        [Tooltip("로켓 탄두의 모양. 꺼 둔 채로 장면에 둔다")] public GameObject rocketLook; public Artillery guns;
        /// <summary>플레이어가 마지막으로 쏜 때, 전차가 플레이어를 노리지 않는 동안 (막 시작했을 때)</summary>
        public float LastShot { get; private set; } = -99f; [System.NonSerialized] public float tankTruce; public int Tanks { get; private set; }
        /// <summary>플레이어가 전차를 맞혔다 (멈췄으면 true)</summary>
        public System.Action<Tank, bool> TankHurt;
        public delegate void Struck(Vector3 from); public event Struck PlayerStruck; public event System.Action<bool> PlayerKill;

        void Awake()
        {
            built = obstacles.Length; foreach (var d in Drum.Spots(Field.I.map)) { System.Array.Resize(ref obstacles, obstacles.Length + 1); obstacles[^1] = new Vector3(d.x, d.y, Drum.Wide); }
            I = this; dark = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null; squadsPerSide = Field.I.map switch { Field.Map.Valley => 40, Field.Map.River => 30, Field.Map.Pass => 25, _ => 20 }; int n = squadsPerSide * 2 * War.PerSquad; const Allocator P = Allocator.Persistent; men = new(n, P); before = new(n, P); squads = new(squadsPerSide * 2, P); density = new(2 * War.Cells * War.Cells, P); cellStart = new(War.Grid * War.Grid + 1, P); cellItems = new(n, P); score = new(4, P); shots = new(256, P); deaths = new(256, P); bodies = new(700, P); ring = new(2048, P); blocks = new(obstacles.Length, P); near = new(obstacles.Length * 9 + 1, P);
            for (int i = 0; i < bodies.Length; i++) bodies[i] = new Death { team = 9 };
            for (int i = 0; i < obstacles.Length; i++) { var o = obstacles[i]; blocks[i] = float3(o.x, o.y, o.z); int r = Mathf.CeilToInt((o.z + 2f) / War.GridSize); var seen = new HashSet<int>(); for (int z = -r; z <= r; z++) for (int x = -r; x <= r; x++) { int c = War.Fine(float2(o.x + x * War.GridSize, o.y + z * War.GridSize)); if (seen.Add(c)) near.Add(c, i); } }
            // 숨을 곳: 어른 허리 높이의 물건, 알맞게 깊은 포탄 구덩이, 교통호
            var list = new List<float4>(); foreach (var o in obstacles) if (o.z >= .6f && o.z <= 2.4f) list.Add(float4(o.x, o.y, o.z, 0)); bool valley = Field.I.map == Field.Map.Valley, pass = Field.I.map == Field.Map.Pass; foreach (var p in Field.I.Pits) if (p.z > 1.7f && Mathf.Abs(p.x) < 300f && Field.I.Dug(p.xy) > 4f) list.Add(float4(p.x, p.y, p.z, 1)); if (valley) foreach (var p in Field.Trenches(2.6f)) list.Add(float4(p, 1f, 1)); if (pass) foreach (var p in Ridge.Posts(2.6f)) list.Add(float4(p, 1f, 1)); foreach (var p in corners) list.Add(float4(p.x, p.y, .5f, 1)); covers = new(list.ToArray(), P); owner = new(list.Count, P); for (int i = 0; i < owner.Length; i++) owner[i] = -1;
            var solid = new List<float3>(); foreach (var o in obstacles) if (o.z > 4f && !Field.I.Town) solid.Add(float3(o.x, o.y, o.z)); walls = new(solid.ToArray(), P);
            Weapon.Crowd = Aimed; Weapon.Blow = Blow; Rocket.Look = rocketLook; hulls = new(0, P); tankTruce = Time.time + 14f; TankHurt = (t, dead) => { if (dead) { Tanks++; courage = .9f; if (guns != null) guns.Grant(1); } };
        }

        int built;
        /// <summary>싸우는 동안 없어지거나 다시 서는 엄폐물(드럼통)을 병사들에게 알린다.</summary>
        internal void Shelter(Vector2 spot, bool on)
        {
            for (int i = built; i < obstacles.Length; i++) { if (Mathf.Abs(obstacles[i].x - spot.x) + Mathf.Abs(obstacles[i].y - spot.y) > .1f) continue; blocks[i] = float3(spot.x, spot.y, on ? obstacles[i].z : -.45f); }
            for (int i = 0; i < covers.Length; i++) { var c = covers[i]; float2 at = c.x > 5000f ? c.xy - 10000f : c.xy; if (abs(at.x - spot.x) + abs(at.y - spot.y) > .1f) continue; covers[i] = float4(on ? at : at + 10000f, c.z, c.w); }
        }

        void Start()
        {
            Drum.Stand(Field.I.map); Random.InitState(5); gameObject.AddComponent<Drones>(); var deep = new[] { 0f, 13f, 28f, 46f, 68f }; if (mission != null) line = mission.Begin(); Finite = mission != null && !mission.Dormant && mission is not (Skirmish or Endure); Haze();
            for (int s = 0; s < squads.Length; s++)
            {
                int team = s < squadsPerSide ? 0 : 1, k = s % squadsPerSide, columns = squadsPerSide / deep.Length, row = k / columns; float home = mission != null ? mission.Home(k % columns, columns, row) : -205f + 410f * (k % columns + (row % 2) * .5f + .25f) / columns, side = team == 0 ? -1 : 1, depth = Mathf.Max(0, deep[row] + Random.Range(-4f, 4f)); float2 at = float2(home, clamp((team == 0 ? line.x : line.y) + side * depth, -258f, 258f)); if (Field.I.Town) at = Field.I.Free(at, 3f);
                squads[s] = new Squad { at = at, old = at, mean = at, home = home, depth = depth, team = (byte)team, order = Order.Fight, until = Time.time + Random.Range(0f, 6f), alive = War.PerSquad, foe = -1, foe2 = -1, foeDistance = 999 };
                for (int j = 0; j < War.PerSquad; j++)
                {
                    float2 slot = float2((j - 4.5f) * 2.3f + Random.Range(-1f, 1f), Random.Range(-4.2f, 4.2f));
                    float2 spot = at + slot; if (Field.I.Town) spot = Field.I.Free(spot, .9f); men[s * War.PerSquad + j] = new Man { pos = spot, goal = spot, slot = slot, yaw = team == 0 ? 0 : PI, face = team == 0 ? 0 : PI, hp = 1, alive = 1, team = (byte)team, squad = s, target = -1, clip = Clip.Aim, burst = 4, stride = Random.Range(.92f, 1.10f), nerve = Random.value, tint = Random.Range(-.16f, .14f), phase = Random.value, next = Time.time + Random.Range(.5f, 4f), think = Time.time + Random.Range(0f, 2f), kind = Cast.Role(team, j, Random.value), size = Random.Range(.955f, 1.04f) };
                }
            }
            if (mission != null) mission.Post(this);
            if (dark) { rig.weapon.Fired += Heard; clips = Crowd.Table(ally); nextThreat = Time.time + 5f; return; }
            rig.weapon.Fired += Heard;
            crowd = new Crowd(ally, foe, shadeMaterial, men.Length + bodies.Length, Field.I.HeightMap); ringBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, ring.Length, 32); ringBlock = new MaterialPropertyBlock(); ears = rig.controller.cam.gameObject.AddComponent<AudioLowPassFilter>(); ears.cutoffFrequency = 22000f; nextThreat = Time.time + 5f; clips = crowd.clips;
            float span = RenderSettings.fogDensity; Shader.SetGlobalFloat("_FogSpan", span);
        }

        void OnDestroy()
        {
            Weapon.Crowd = null; Weapon.Blow = null; if (dark) clips.Dispose(); crowd?.Dispose(); ringBuffer?.Dispose(); men.Dispose(); before.Dispose(); squads.Dispose(); density.Dispose(); cellStart.Dispose(); cellItems.Dispose(); score.Dispose(); shots.Dispose(); deaths.Dispose(); bodies.Dispose(); ring.Dispose(); blocks.Dispose(); near.Dispose(); covers.Dispose(); walls.Dispose(); owner.Dispose(); hulls.Dispose(); if (I == this) I = null;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0f) return; double t0 = Time.realtimeSinceStartupAsDouble; tick++; shots.Clear(); deaths.Clear(); courage = Mathf.MoveTowards(courage, 0, dt * .012f);
            var h = Field.I.heights; var wall = Field.I.wall; Vector3 me = rig.transform.position;
            new Think { men = men, squads = squads, h = h, sight = Field.I.sight, wall = wall, crowd = density, cellStart = cellStart, cellItems = cellItems, score = score, shots = shots, deaths = deaths, time = Time.time, covers = covers, walls = walls, solids = blocks, owner = owner, seen = rig.CanAct, heading = normalizesafe(float2(rig.transform.forward.x, rig.transform.forward.z), float2(0, 1)), line = line, prize = prize, charge = charge, over = over, finite = Finite, open = open, least = men.Length * 3 / 10, hush = hush, lethal = lethal, playerPush = .25f + courage, rear = rear, deck = Deck, seed = (uint)(tick * 7919 + 13), tick = tick, player = me, muzzleA = ally.muzzleStand, kneelA = ally.muzzleKneel, proneA = ally.muzzleProne, muzzleB = foe.muzzleStand, kneelB = foe.muzzleKneel, proneB = foe.muzzleProne, lowly = rig.controller.IsProne, dusk = StarShell.Dark + 3f * Weather.Murk, reach = War.Reach * (1f - .5f * Weather.Murk) }.Run();
            Hulls(); before.CopyFrom(men); new Step { wall = wall, hulls = hulls, men = men, before = before, cellStart = cellStart, cellItems = cellItems, clips = clips, obstacles = blocks, near = near, squads = squads, dt = dt, time = Time.time, detour = detour, deck = Deck, me = float2(me.x, me.z) }.Schedule(men.Length, 128).Complete();
            foreach (var d in deaths) Lay(d); Hear(); Teach(); foreach (var s in shots) Trace(s);
            Echo(); if (!hush) { Threaten(me); Bomb(me); Teams(me); } Drift(me);
            if (tick % 30 == 0) { float a = 0, b = 0; int na = 0, nb = 0; foreach (var q in squads) if (q.alive > 1 && q.foeDistance < 150f) { if (q.team == 0) { a += q.mean.y; na++; } else { b += q.mean.y; nb++; } } if (na > 0 && nb > 0) Front = (a / na + b / nb) * .5f; }
            ThinkMs = Mathf.Lerp(ThinkMs, (float)(Time.realtimeSinceStartupAsDouble - t0) * 1000f, .05f);
        }

        void LateUpdate()
        {
            if (dark) return; double t0 = Time.realtimeSinceStartupAsDouble; var cam = rig.controller.cam; if (View != null) cam = View; if (meadow != null) meadow.Draw(cam); crowd.Draw(cam, men, bodies, Field.I.heights, shadowDistance, sun.forward);
            ringBuffer.SetData(ring); ringBlock.SetBuffer("_Shots", ringBuffer); ringBlock.SetFloat("_Now", Time.time); ringBlock.SetFloat("_Pixel", 2f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / cam.pixelHeight);
            Graphics.RenderPrimitives(new RenderParams(shotMaterial) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 1200), matProps = ringBlock, shadowCastingMode = ShadowCastingMode.Off }, MeshTopology.Triangles, 18, ring.Length);
            DrawMs = Mathf.Lerp(DrawMs, (float)(Time.realtimeSinceStartupAsDouble - t0) * 1000f, .05f);
        }
        static float3 Deck => Field.I.map == Field.Map.River ? float3(River.Half, River.From, River.To) : default;
        /// <summary>촬영용으로 다른 카메라에서 볼 때 쓴다.</summary>
        public Camera View { get; set; }
        /// <summary>이 동안은 아무도 플레이어를 노리지 않는다. 시작하는 순간에 숨을 고르게 한다.</summary>
        /// <summary>이야기 장면을 위해 그 자리의 사람을 소리 없이 치운다. 다시 오지 않는다</summary>
        public void Vanish(int team, System.Func<float2, bool> where) { for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.team != team || m.alive == 0 || !where(m.pos)) continue; m.alive = 0; m.target = -1; m.until = 1e9f; m.speed = 0; men[i] = m; } }
        public void Truce(float seconds) { nextThreat = Mathf.Max(nextThreat, Time.time + seconds); tankTruce = Mathf.Max(tankTruce, Time.time + seconds); threats.Clear(); }

        void Trace(Shot s) { ring[nextRing] = s; nextRing = (nextRing + 1) % ring.Length; }
        /// <summary>내가 마지막으로 쓰러뜨린 거리. 터지는 것에 쓰러졌으면 0</summary>
        public float LastFar { get; private set; }
        /// <summary>한 사람이 쓰러졌다</summary>
        internal event System.Action<Death> Laid;
        /// <summary>한 자리 둘레의 적 분대가 물러난다. 물러난 분대의 수를 돌려준다</summary>
        internal int Rout(float2 at, float radius, float back, float seconds)
        {
            int n = 0; for (int s = squads.Length / 2; s < squads.Length; s++) { var q = squads[s]; if (q.post == 1 || q.alive < 1 || distance(q.mean, at) > radius) continue; n++; q.old = q.at; float2 to = float2(q.mean.x + Random.Range(-6f, 6f), clamp(q.mean.y + back + Random.Range(-4f, 6f), rear.x, rear.y)); q.at = Field.I.Town ? Field.I.Free(to, 3f) : to; q.order = Order.Back; q.until = Time.time + seconds + Random.Range(-1f, 2f); q.stay = q.until + Random.Range(7f, 13f); q.hunt = 0; q.blind = 0; squads[s] = q; }
            for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || m.guard != 0 || distance(m.pos, at) > radius * .5f) continue; m.fear = Mathf.Max(m.fear, Time.time + Random.Range(.3f, 1.4f)); m.think = Mathf.Min(m.think, Time.time + .2f); men[i] = m; } courage = 1f; return n;
        }
        void Lay(Death d, bool head = false, float far = 0f) { Laid?.Invoke(d); bodies[nextBody] = d; nextBody = (nextBody + 1) % bodies.Length; if (d.by == War.Me) { Kills++; LastFar = far; courage = Mathf.Min(courage + .05f, .9f); PlayerKill?.Invoke(head); } }

        // ---------------------------------------------------------------- 소리: 가까운 총소리만 골라 낸다
        void Hear()
        {
            if (Time.time < nextSound || shots.Length == 0) return; Vector3 ear = rig.EyePosition; int best = -1; float value = 0;
            for (int i = 0; i < shots.Length; i++) { float d = Vector3.Distance(ear, shots[i].from), v = Random.Range(.5f, 1f) / (12f + d); if (v > value) { value = v; best = i; } }
            float far = Vector3.Distance(ear, shots[best].from); nextSound = Time.time + Random.Range(.035f, .10f); SoundBank.PlayAt(shots[best].kind % 2 < .5f ? SoundId.PlayerShot : SoundId.EnemyShot, shots[best].from, Mathf.Clamp(1.1f - far / 210f, .22f, .9f), Random.Range(.88f, 1.05f) - far * .0007f);
        }

        // ---------------------------------------------------------------- 포격
        /// 멀리서 난 소리는 늦게 들린다
        void Echo()
        {
            for (int i = later.Count - 1; i >= 0; i--) if (Time.time >= later[i].at) { var s = later[i]; later.RemoveAt(i); SoundBank.PlayFar(s.id, s.point, s.volume, s.pitch, s.near); }
            if (ears != null) { deaf = Mathf.MoveTowards(deaf, 0f, Time.deltaTime / 3.2f); ears.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Pow(deaf, .35f)); ears.enabled = deaf > .01f; }
        }
        AudioLowPassFilter ears; float deaf;
        internal void Later(float delay, SoundId id, Vector3 point, float volume, float pitch, float near) { if (later.Count < 60) later.Add((Time.time + delay, id, point, volume, pitch, near)); }

        /// <summary>터지는 소리와 흔들림. amount 1이 큰 포탄이다.</summary>
        public void Boom(Vector3 p, float amount, SoundId id)
        {
            float d = Vector3.Distance(p, rig.EyePosition), close = Mathf.Clamp01(1f - d / (150f * amount)); Later(d / 340f, d < 95f ? id : SoundId.FarBlast, p, Mathf.Lerp(.5f, 1f, close) * Mathf.Sqrt(amount), Random.Range(.85f, 1.12f), 9f + 7f * amount); rig.controller.Shake(close * close * .85f * amount); if (d < 11f * amount) deaf = Mathf.Max(deaf, 1f - d / (13f * amount));
        }
        /// <summary>포탄 한 발이 땅에서 터진다.</summary>
        public void Burst(Vector3 p, float size = 1f, float radius = 7.5f, int by = -1, bool heavy = true)
        {
            if (Splash.Wet(ref p)) { Splash.Up(p, size); Boom(p, heavy ? .8f : .55f, SoundId.Boom); return; }
            Fx.Explosion(p, heavy ? .8f : .6f, size * Random.Range(.9f, 1.15f)); Boom(p, heavy ? 1f : .75f, SoundId.Boom); Blast(p, radius, by);
        }
        /// <summary>플레이어가 파편에 맞는지 본다. 엎드리거나 구덩이와 물건 뒤에 있으면 거의 피한다. 성한 몸이면 한 번에 쓰러지지 않는다.</summary>
        internal void Harm(Vector3 p, float radius, float damage, float scale = 1f)
        {
            if (!rig.CanAct) return; Vector3 at = p + Vector3.up * .45f, chest = rig.ChestPosition; float d = Vector3.Distance(at, chest); if (d >= radius) return; var c = rig.controller;
            bool open = !Physics.Linecast(at, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore) || !Physics.Linecast(at + Vector3.up * .5f, rig.EyePosition, Layers.WorldMask, QueryTriggerInteraction.Ignore); float k = (c.IsProne ? .20f : c.IsCrouching ? .60f : 1f) * (open ? 1f : .18f), amount = damage * scale * k * Mathf.Pow(1f - d / radius, .8f), hp = rig.health.Current; if (hp > 55f) amount = Mathf.Min(amount, hp - 12f); if (amount > 2.5f) Wound(amount, p);
        }
        /// <summary>날아가는 것이 이번 장면에 지나는 길에 선 사람</summary>
        internal bool Struckby(Vector3 a, Vector3 d, float l, int team, out Vector3 body)
        {
            body = default; int half = men.Length / 2; for (int i = team * half; i < (team + 1) * half; i++) { var m = men[i]; if (m.alive == 0) continue; float x = m.pos.x - a.x, z = m.pos.y - a.z; if (Mathf.Abs(x) > l + .5f || Mathf.Abs(z) > l + .5f) continue; float along = Mathf.Clamp((x * d.x + z * d.z) / Mathf.Max(d.x * d.x + d.z * d.z, 1e-4f), 0f, l), ox = x - d.x * along, oz = z - d.z * along; if (ox * ox + oz * oz > .25f) continue; Vector3 q = a + d * along; float up = q.y - Field.I.Height(q) - m.lift; if (up < -.2f || up > Tall.Top(m.kneel)) continue; body = q; return true; } return false;
        }
        /// <summary>훑고 지나간 기관총에 한 사람이 쓰러진다.</summary>
        internal void Sweep(Vector3 to, float radius, int team, Vector3 dir)
        {
            int half = men.Length / 2; for (int i = team * half; i < (team + 1) * half; i++) { var m = men[i]; if (m.alive == 0 || (m.guard & 1) != 0 || distance(m.pos, float2(to.x, to.z)) > radius) continue; Fall(i, dir.normalized, -1, Random.Range(8f, 15f)); return; }
        }
        /// <summary>둘레의 적 분대에게 플레이어의 자리를 알린다.</summary>
        internal void Alarm(Vector3 p, float reach, float seconds) { for (int s = 0; s < squads.Length; s++) { var q = squads[s]; if (q.team != 1 || distance(q.mean, float2(p.x, p.z)) > reach) continue; q.alarm = Mathf.Max(q.alarm, Time.time + seconds); squads[s] = q; } }
        public void Fallen(Tank t) { if (mission != null) mission.TankDown(t); }

        /// 병사가 돌아갈 전차의 자리: 한 대에 원 둘
        void Hulls()
        {
            int n = Tank.All.Count * 2 + shut.Length; if (hulls.Length != n) { hulls.Dispose(); hulls = new(n, Allocator.Persistent); } for (int i = 0; i < Tank.All.Count; i++) { var t = Tank.All[i]; for (int k = 0; k < 2; k++) { Vector3 p = t.transform.position + t.transform.forward * (t.half * (k == 0 ? .5f : -.5f)); hulls[i * 2 + k] = float3(p.x, p.z, t.wide + .35f); } } for (int k = 0; k < shut.Length; k++) hulls[n - 1 - k] = shut[k];
        }
        /// <summary>군중이 들어가지 않는 곳들 (x, z, 반지름)</summary>
        [System.NonSerialized] public float3[] shut = new float3[0];

        // ---------------------------------------------------------------- 바주카포를 든 병사들: 전차를 쏘고, 가끔 플레이어를 노린다
        float nextTeam = 12f, nextAtMe = 30f; /// 자유 전투의 전차병은 바주카포가 더 자주 노린다
        static bool Hunted => Operation.I is Skirmish && Ride.On && Ride.Mine != null && !Ride.Mine.Dead;
        void Teams(Vector3 me)
        {
            if (Time.timeSinceLevelLoad < nextTeam || over) return; nextTeam = Time.timeSinceLevelLoad + Random.Range(4f, 8f) * (Hunted ? .5f : 1f); int half = men.Length / 2;
            if (Tank.All.Count > 0) { var t = Hunted && Random.value < .45f ? Ride.Mine : Tank.All[Random.Range(0, Tank.All.Count)]; if (!t.Dead && !t.idle && Shooter(1 - t.team, t.transform.position, 34f, 120f, 1.4f, out Vector3 from)) { Vector3 off = Random.insideUnitSphere * (Random.value < .5f ? .6f : 4.5f), to = t.transform.position + Vector3.up * 1.2f + off; Rocket.Launch(from, from, (to - from).normalized, 1 - t.team, -1); } }
            if (Time.timeSinceLevelLoad > nextAtMe && rig.CanAct && me.z > line.x - 20f && Time.time > tankTruce && Shooter(1, me, 45f, 110f, 1f, out Vector3 eye)) { nextAtMe = Time.timeSinceLevelLoad + Random.Range(26f, 44f); Vector2 o = Random.insideUnitCircle.normalized * Random.Range(2.4f, 5.5f); Vector3 to = Field.I.On(me.x + o.x, me.z + o.y, .1f); Rocket.Launch(eye, eye, (to - eye).normalized, 1, -1); mission.Shout("문태식: 로켓이다! 피해!"); }
        }
        bool Shooter(int team, Vector3 to, float least, float most, float up, out Vector3 from)
        {
            int half = men.Length / 2; from = default; Vector3 aim = to + Vector3.up * up; for (int tries = 0; tries < 180; tries++) { var m = men[team * half + Random.Range(0, half)]; if (m.alive == 0 || m.moving == 1 || (m.guard & 2) != 0) continue; float d = distance(m.pos, float2(to.x, to.z)); if (d < least || d > most) continue; if (m.kind != (team == 0 ? Cast.Rocket : Cast.FoeRocket) && tries < 150) continue; Vector3 p = Field.I.On(m.pos.x, m.pos.y, Tall.Eye(m.kneel) + .1f + m.lift); p += (aim - p).normalized * .8f; if (!Field.I.Sees(p, aim) || Physics.Linecast(p, Vector3.MoveTowards(aim, p, 4.5f), Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; from = p; return true; } return false;
        }
        /// <summary>포탄 소리를 들은 사람들이 엎드린다.</summary>
        public void Duck(Vector3 p, float radius, float seconds)
        {
            float2 c = float2(p.x, p.z); float now = Time.time; for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || (m.guard & 2) != 0) continue; float l = distance(m.pos, c); if (l > radius || Random.value > .86f - .35f * l / radius) continue; m.flat = Mathf.Max(m.flat, now + seconds + Random.Range(-.3f, 1.1f)); m.fear = Mathf.Max(m.fear, m.flat); men[i] = m; }
        }
        /// <summary>터진 자리 둘레의 사람이 쓰러진다. spare는 봐주는 편 (내 수류탄에 아군은 다치지 않는다)</summary>
        public void Blast(Vector3 p, float radius, int by, int spare = -1)
        {
            Drum.Near(p, radius * .7f, by); float2 c = float2(p.x, p.z); float ground = p.y - Field.I.Height(p);
            for (int i = 0; i < men.Length; i++)
            {
                var m = men[i]; if (m.alive == 0 || m.team == spare || Mathf.Abs(m.lift - ground) > 5f || (m.guard & 1) != 0 && by != War.Me) continue; float2 d = m.pos - c; float l = length(d) * (m.kneel == 2 ? 1.75f : 1f); if (l > radius || Random.value < l / radius * .55f || (m.guard & 1) != 0 && l > 2.4f && Random.value < .5f) continue; float2 away = l > .1f ? d / l : float2(0, 1); bool a = Random.value < .6f;
                m.yaw = a ? atan2(-away.x, -away.y) : atan2(away.x, away.y) - 1.188f; Lay(new Death { pos = m.pos, yaw = m.yaw, tint = m.tint, phase = m.phase, time = Time.time, team = m.team, clip = (byte)(a ? Clip.BlastA : Clip.BlastB), was = m.clip, by = by, kind = m.kind, size = m.size, lift = m.lift }); score[2 + m.team]++; m.alive = 0; m.target = -1; m.until = Time.time + Random.Range(7f, 14f); m.speed = 0; men[i] = m;
            }
        }

        // ---------------------------------------------------------------- 전선에 낮게 깔린 먼지와 화약 연기
        ParticleSystem haze; float nextHaze;
        void Haze()
        {
            haze = new GameObject("전선의 연기").AddComponent<ParticleSystem>(); haze.transform.SetParent(transform); haze.Stop(); var main = haze.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 40; main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 17f); main.startSize = new ParticleSystem.MinMaxCurve(13f, 25f); main.startSpeed = 0f; main.startRotation = new ParticleSystem.MinMaxCurve(-.4f, .4f); main.startColor = new Color(.42f, .37f, .31f, .30f);
            var emission = haze.emission; emission.enabled = false; var shape = haze.shape; shape.enabled = false; var v = haze.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(.5f, 1.3f); v.y = new ParticleSystem.MinMaxCurve(.10f, .35f); v.z = new ParticleSystem.MinMaxCurve(-.3f, .2f);
            var over = haze.sizeOverLifetime; over.enabled = true; over.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .55f, 1, 1f)); var fade = haze.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var r = haze.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FindAnyObjectByType<Fx>().softMaterial; r.maxParticleSize = 1.2f; Fx.Animate(haze, 8, true, true); haze.Play();
        }
        void Drift(Vector3 me)
        {
            if (Time.time < nextHaze) return; nextHaze = Time.time + .42f; Vector3 p = new Vector3(Mathf.Clamp(me.x + Random.Range(-150f, 150f), -240f, 240f), 0, Front + Random.Range(-62f, 62f)); if ((p - new Vector3(me.x, 0, me.z)).sqrMagnitude < 26f * 26f) return; p.y = Field.I.Height(p) + Random.Range(2.5f, 5f); haze.Emit(new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false }, 1);
        }

        // ---------------------------------------------------------------- 플레이어가 쏜 총
        /// 이 싸움에서 내 바주카포로 멈춘 전차
        internal int rockets;
        bool Aimed(Vector3 from, Vector3 dir, float reach, float damage, out Vector3 point, out bool head)
        {
            int best = -1; float nearest = reach; head = false; point = default; float3 o = from, d = normalize((float3)dir);
            for (int i = 0; i < men.Length; i++)
            {
                var m = men[i]; if (m.alive == 0 || m.team == 0) continue; float2 to = m.pos - o.xz; float along = dot(to, d.xz); if (along < 0 || along > nearest + 2f || abs(to.x * d.z - to.y * d.x) > 1.2f) continue;
                float y = Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + m.lift; bool low = m.kneel == 1 && m.speed < .5f; float3 fwd = float3(sin(m.yaw), 0, cos(m.yaw)), foot = float3(m.pos.x, y, m.pos.y); if (m.kneel == 2 && m.speed < .5f)
                {
                    // 엎드린 몸: 허리에서 어깨까지 누운 막대, 다리, 머리
                    if (Sphere(o, d, foot + float3(0, .45f, 0) + fwd * .23f, .15f, out float a) && a < nearest) { nearest = a; best = i; head = true; }
                    if (Rod(o, d, foot + float3(0, .16f, 0) - fwd * 1.05f, foot + float3(0, .27f, 0) + fwd * .06f, .19f, out a) && a < nearest - .02f) { nearest = a; best = i; head = false; } continue;
                }
                float3 skull = float3(m.pos.x, y + (low ? 1.17f : 1.62f), m.pos.y) + fwd * .10f;
                if (Sphere(o, d, skull, .15f, out float t) && t < nearest) { nearest = t; best = i; head = true; }
                if (Rod(o, d, float3(m.pos.x, y + .12f, m.pos.y), float3(m.pos.x, y + (low ? .98f : 1.42f), m.pos.y) + fwd * .05f, .25f, out t) && t < nearest - .02f) { nearest = t; best = i; head = false; }
            }
            if (Drones.I != null && Drones.I.Shot(from, dir, nearest, damage) || best < 0) return false; point = from + (Vector3)(d * nearest); var hit = men[best]; hit.hp -= damage * (head ? 3f : 1f) / 100f + (head ? .5f : 0); if (Officer.I != null && Officer.I.Who == best) hit.hp -= (Officer.Tough - 1f) * (damage * (head ? 3f : 1f) / 100f + (head ? .5f : 0)); hit.think = Mathf.Min(hit.think, Time.time + .4f);
            if (hit.hp <= 0) { if (nearest > 200f && Roles.I != null && Roles.I.Current == Roles.Sniper) Feats.Earn("far"); deaths.Clear(); men[best] = Think.Fell(ref hit, d.xz, Time.time, Random.Range(8f, 15f), Random.value, War.Me, deaths, score); foreach (var x in deaths) Lay(x, head, nearest); deaths.Clear(); } else men[best] = hit;
            return true;
        }
        /// 개머리판이 닿는 가장 가까운 적을 쓰러뜨린다
        bool Blow(Vector3 from, Vector3 dir, float reach)
        {
            int i = Close(from, dir, reach, .55f); if (i < 0) return false; Fall(i, dir, War.Me, Random.Range(8f, 15f)); if (++butts == 3) Feats.Earn("butt"); if (Streak.I != null) Streak.I.Bonus("개머리판", 15); return true;
        }
        /// <summary>눈앞 reach 안에 선 적. 없으면 -1</summary>
        internal int Close(Vector3 from, Vector3 dir, float reach, float cone)
        {
            int best = -1; float near = reach; float2 o = float2(from.x, from.z), d = normalizesafe(float2(dir.x, dir.z)); for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; float2 to = m.pos - o; float l = length(to); if (l >= near || l > .5f && dot(to / l, d) < cone) continue; Vector3 body = new(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + m.lift + .9f, m.pos.y); if (Mathf.Abs(body.y + .3f - from.y) > 1.7f || Physics.Linecast(from, body, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; near = l; best = i; } return best;
        }
        int butts; /// <summary>개머리판으로 쓰러뜨린 수</summary>
        public int Butts => butts; float nextClose; void Teach()
        {
            if (Time.time < nextClose) return; nextClose = Time.time + .35f; if (rig.inputs.simulated || !rig.CanAct || Flow.Chosen("note_strike") > 0 || Close(rig.EyePosition, rig.controller.cam.transform.forward, 4f, .6f) < 0) return; Flow.Record("note_strike", 1); Hud.Hint("[B] 바로 앞의 적은 개머리판으로 친다", 6f);
        }
        /// <summary>이 병사가 눈에 보이는가. 자동 시험이 쓴다.</summary>
        public bool Visible(int i, Vector3 eye, out Vector3 chest)
        {
            var m = men[i]; chest = new Vector3(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + m.lift + (m.speed < .5f ? Tall.Chest(m.kneel) : 1.12f), m.pos.y); return m.alive == 1 && Field.I.Sees(eye, chest) && !Physics.Linecast(eye, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }
        /// <summary>앞쪽에 보이는 가장 가까운 적. 없으면 -1. 자동 시험이 쓴다.</summary>
        public int Nearest(Vector3 eye, Vector3 forward, float reach, float cone = .5f)
        {
            int best = -1; float near = reach; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; Vector3 d = new Vector3(m.pos.x - eye.x, 0, m.pos.y - eye.z); float l = d.magnitude; if (l < near && Vector3.Dot(d / l, forward) > cone && Visible(i, eye, out _)) { near = l; best = i; } } return best;
        }
        static bool Sphere(float3 o, float3 d, float3 c, float r, out float t) { float3 m = o - c; float b = dot(m, d), q = dot(m, m) - r * r, s = b * b - q; t = -b - sqrt(max(s, 0)); return s >= 0 && t > 0; }
        /// 세운 막대(몸통)와 총알 길의 가장 가까운 거리
        static bool Rod(float3 o, float3 d, float3 a, float3 b, float r, out float t)
        {
            float3 u = b - a, w = o - a; float c = dot(u, u), e = dot(d, u), f = dot(d, w), g = dot(u, w), den = c - e * e; t = den < 1e-5f ? -f : clamp((e * g - c * f) / den, 0, 1e4f); float s = saturate((e * t + g) / c); t = dot(a + u * s - o, d); bool hit = t > 0 && distance(o + d * t, a + u * s) < r; t -= r * .7f; return hit;
        }

        /// <summary>한 사람을 쓰러뜨린다. 진지의 기관총이 아군을 맞혔거나, 아군이 진지에 붙었을 때 쓴다.</summary>
        internal void Fall(int i, Vector3 dir, int by, float wait) { var m = men[i]; if (m.alive == 0) return; deaths.Clear(); men[i] = Think.Fell(ref m, float2(dir.x, dir.z), Time.time, wait, Random.value, by, deaths, score); foreach (var x in deaths) Lay(x); deaths.Clear(); }
        internal void Tracer(Vector3 from, Vector3 to, bool bright) => Trace(new Shot { from = from, to = to, time = Time.time, kind = bright ? 3 : 1 });
        /// <summary>플레이어가 맞았다.</summary>
        internal void Wound(float amount, Vector3 from) { Vector3 chest = rig.ChestPosition; rig.health.Apply(new DamageInfo { amount = amount, point = chest, direction = (chest - from).normalized, sourcePosition = from }); PlayerStruck?.Invoke(from); }

        // ---------------------------------------------------------------- 플레이어를 노리는 적
        /// 플레이어의 총알이 곁을 스치면 고개를 숙이고, 그 분대는 플레이어를 알아챈다
        void Heard()
        {
            var cam = rig.controller.cam.transform; Vector3 o = cam.position, d = cam.forward; float now = Time.time; LastShot = now;
            for (int i = men.Length / 2; i < men.Length; i++)
            {
                var m = men[i]; if (m.alive == 0 || (m.guard & 2) != 0) continue; float x = m.pos.x - o.x, z = m.pos.y - o.z, along = x * d.x + z * d.z; if (along < 2f || along > 260f || Mathf.Abs(x * d.z - z * d.x) > 2.2f) continue;
                Vector3 c = Field.I.On(m.pos.x, m.pos.y, 1.1f + m.lift) - o; if ((c - d * Vector3.Dot(c, d)).magnitude > 1.7f + along * .008f) continue; if (m.moving == 0 && Random.value < .75f) { m.fear = Mathf.Max(m.fear, now + Random.Range(.8f, 2.3f)); men[i] = m; } var q = squads[m.squad]; q.alarm = Mathf.Max(q.alarm, now + 9f); squads[m.squad] = q;
            }
        }

        // ---------------------------------------------------------------- 수류탄: 적이 손으로 던질 만큼 가까이 있는데 한자리에 오래 있으면 날아온다
        Vector3 camp; float campSince, nextBomb = 12f;
        void Bomb(Vector3 me)
        {
            if ((me - camp).sqrMagnitude > 4.5f * 4.5f || !rig.CanAct) { camp = me; campSince = Time.time; } if (over || Time.time - campSince < 8f || Time.timeSinceLevelLoad < 15f || Time.time < nextBomb || Grenade.Live != null || me.z < line.x - 4f) return;
            int best = -1, pals = 0; float near = 27f; for (int i = 0; i < men.Length / 2; i++) if (men[i].alive == 1 && (men[i].guard & 1) == 0 && distance(men[i].pos, float2(me.x, me.z)) < 9f) pals++; if (pals > 5) { nextBomb = Time.time + 3f; return; } for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || (m.guard & 2) != 0) continue; float d = distance(m.pos, float2(me.x, me.z)); if (d > 9f && d < near && m.lift <= 0f && Field.I.Sees(Field.I.On(m.pos.x, m.pos.y, 2.2f), rig.EyePosition + Vector3.up * .6f)) { near = d; best = i; } } nextBomb = Time.time + 2f; if (best < 0) return; nextBomb = Time.time + Random.Range(12f, 20f);
            Vector2 off = Random.insideUnitCircle * 2.4f; Vector3 to = Field.I.On(me.x + off.x, me.z + off.y, .02f); { var who = men[best]; who.toss = Time.time + 1.15f; who.face = Mathf.Atan2(to.x - who.pos.x, to.z - who.pos.y); who.kneel = 0; men[best] = who; StartCoroutine(Hurl(best, to)); }
        }

        /// 팔을 휘두르는 때에 맞춰 손에서 떠난다. 그 사이에 쓰러지면 던지지 못한다
        System.Collections.IEnumerator Hurl(int man, Vector3 to)
        {
            yield return new WaitForSeconds(.62f); var m = men[man]; if (m.alive == 1 && !over) Grenade.Throw(Field.I.On(m.pos.x, m.pos.y, 1.95f), to, grenade);
        }
        /// 몸을 내민 지 얼마 되지 않았으면 적의 총알이 덜 맞는다. 살짝 내밀어 쏘고 숨는 것이 통하게 한다
        internal float Exposed(bool open) { float now = Time.time; if (open) { if (now - lastOpen > 1.3f) openSince = now; lastOpen = now; } return Mathf.Lerp(.25f, 1f, (now - openSince) / 2.4f); }
        float openSince, lastOpen = -9f;
        /// <summary>어둠에 몸이 가려진 정도 (0~1). 조명탄이 떠 있거나, 손전등을 켰거나, 막 쏘았으면 0이다</summary>
        public float Hidden => Time.time - LastShot < 2.5f || Lamp ? 0f : StarShell.Dark; bool Lamp => rig.phone != null && rig.phone.LightOn;
        /// 사람의 눈: 앞쪽 120도만 보고, 앉거나 엎드려 가만히 있으면 가까이서야 알아본다. 총소리는 등 뒤에서도 듣는다
        bool Notices(in Man m, float2 at, float d)
        {
            if (Time.time - LastShot < 2.5f && d < 90f || d < 6f) return true; float2 to = (at - m.pos) / Mathf.Max(d, .1f); if (dot(to, float2(sin(m.yaw), cos(m.yaw))) < (d < 20f ? 0f : .5f)) return false;
            var c = rig.controller; return d < 165f * (Time.time - LastShot < 2.5f ? 1f : (c.IsProne ? .34f : c.IsCrouching ? .58f : .9f) * (c.IsMoving ? 1.15f : 1f));
        }
        void Threaten(Vector3 me)
        {
            if (!rig.CanAct || over) { threats.Clear(); return; }
            if (Time.time > nextThreat)
            {
                // 내밀고 있는 적 가운데 하나가 나를 겨눈다. 나를 알아챈 분대가 먼저다
                Vector3 chest = rig.ChestPosition; float2 at = float2(me.x, me.z); int close = 0; float now = Time.time, under = 0, reach = Mathf.Lerp(165f, 48f, Hidden); int best = -1;
                for (int tries = 0; tries < 6 && best < 0; tries++)
                {
                    int pick = -1; float least = 1e9f; for (int i = men.Length / 2; i < men.Length; i++)
                    {
                        var m = men[i]; if (m.alive == 0 || m.moving == 1 || (m.guard & 2) != 0 || now < m.fear || m.low == 1 && m.kneel == 1) continue; float d = distance(m.pos, at); if (d > reach) continue; bool knows = now < squads[m.squad].alarm; if (tries == 0 && knows && d < 70f) close++; if (!knows && !Notices(m, at, d)) continue; float w = d * (knows ? .45f : 1f) * Random.Range(.6f, 1.4f) + 5f; if (w > under && w < least) { least = w; pick = i; }
                    }
                    if (pick < 0) break; under = least * 1.02f; var t = men[pick]; Vector3 eye = Field.I.On(t.pos.x, t.pos.y, Tall.Eye(t.kneel) + t.lift); if (!Physics.Linecast(eye, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore)) best = pick;
                }
                nextThreat = now + (close >= 3 ? Random.Range(.38f, 1.0f) : Random.Range(.5f, 1.35f));
                if (best >= 0) { var m = men[best]; { var u = squads[m.squad]; u.alarm = Mathf.Max(u.alarm, now + 4f); squads[m.squad] = u; } m.target = War.Me; m.think = now + 1.3f; m.peek = Mathf.Max(m.peek, now + 1.1f); m.hide = Mathf.Max(m.hide, m.peek + .8f); men[best] = m; threats.Add((now + .45f, default, best, 3)); }
            }
            for (int i = threats.Count - 1; i >= 0; i--)
            {
                var t = threats[i]; if (Time.time < t.at) continue; var m = men[t.man]; threats.RemoveAt(i); if (m.alive == 0) continue; if (t.left > 1) threats.Add((Time.time + .11f, default, t.man, t.left - 1));
                float3 local = m.kneel == 2 ? foe.muzzleProne : m.kneel == 1 ? foe.muzzleKneel : foe.muzzleStand; Vector3 from = new Vector3(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + local.y + m.lift, m.pos.y) + Quaternion.Euler(0, m.yaw * Mathf.Rad2Deg, 0) * new Vector3(local.x, 0, local.z), chest = rig.ChestPosition; float d = Vector3.Distance(from, chest);
                bool open = !Physics.Linecast(from, chest, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore); float chance = .102f * Exposed(open) * Mathf.Lerp(1f, .55f, StarShell.Dark) * Mathf.Exp(-d / 95f) * (rig.controller.IsMoving ? .55f : 1f) * (rig.controller.IsProne ? .34f : rig.controller.IsCrouching ? .6f : 1f); bool hit = open && Random.value < chance;
                Vector3 to = hit ? chest : chest + Random.onUnitSphere * Random.Range(.5f, 1.8f); if (!hit) { Vector3 dir = (to - from).normalized; to = Physics.Raycast(from, dir, out var stop, 240f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? stop.point : from + dir * 240f; }
                Trace(new Shot { from = from, to = to, time = Time.time, kind = 3 }); m.quiet = Time.time + .16f; men[t.man] = m; SoundBank.PlayAt(SoundId.EnemyShot, from, .8f); if (!hit) SoundBank.PlayAt(SoundId.Whizz, rig.EyePosition + Random.onUnitSphere, .5f);
                else Wound(12f, from);
            }
        }
    }
}
