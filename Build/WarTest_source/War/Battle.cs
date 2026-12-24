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
    /// <summary>1000 대 1000 전투. 병사는 게임 오브젝트가 아니라 표의 한 줄이고, 여기서 매 장면 계산해 한꺼번에 그린다.</summary>
    public class Battle : MonoBehaviour
    {
        public const float BodyLife = 75f;
        public static Battle I { get; private set; }

        public CrowdBody ally, foe; public Material shotMaterial, shadeMaterial; public PlayerRig rig; public Transform sun; public Meadow meadow; public Vector3[] obstacles = new Vector3[0];
        public int squadsPerSide = 100; public float shadowDistance = 60f;
        [Tooltip("한 발이 맞을 확률의 바탕값")] public float lethal = .030f;

        [Tooltip("막힌 병사가 돌아가거나 자리를 잡는다. 끄면 예전처럼 움직인다")] public bool detour = true;
        /// <summary>앞서 적어 둔 때부터 걷거나 뛰는 동작인데 40 cm도 못 간 사람의 수. 자동 시험이 쓴다.</summary>
        public int Treading(Vector3[] was)
        {
            int n = 0; for (int i = 0; i < men.Length; i++) { var m = men[i]; bool gait = m.alive == 1 && m.clip >= Clip.Walk && m.clip <= Clip.Press; if (gait && was[i].z > .5f && distance(m.pos, float2(was[i].x, was[i].y)) < .4f) n++; was[i] = new Vector3(m.pos.x, m.pos.y, gait ? 1 : 0); } return n;
        }
        public int Alive(int team) => score[team];
        public int Lost(int team) => score[2 + team];
        public int Kills { get; private set; }
        public float Front { get; private set; }
        public int Drawn => crowd.Drawn; public int Triangles => crowd.Triangles;
        public float ThinkMs { get; private set; } public float DrawMs { get; private set; }

        NativeArray<Man> men, before; NativeArray<Squad> squads; NativeArray<int> density, cellStart, cellItems, score; NativeList<Shot> shots; NativeList<Death> deaths; NativeArray<Death> bodies; NativeArray<Shot> ring; NativeArray<float3> blocks; NativeParallelMultiHashMap<int, int> near;
        GraphicsBuffer ringBuffer; MaterialPropertyBlock ringBlock; Crowd crowd; int nextBody, nextRing, tick; float nextShell, nextThreat, nextSound, courage; readonly List<(float at, Vector3 from, int man, int left)> threats = new(); readonly List<(float at, Vector3 point, float near)> booms = new();

        public delegate void Struck(Vector3 from); public event Struck PlayerStruck; public event System.Action<bool> PlayerKill;

        void Awake()
        {
            I = this; int n = squadsPerSide * 2 * War.PerSquad; const Allocator P = Allocator.Persistent; men = new(n, P); before = new(n, P); squads = new(squadsPerSide * 2, P); density = new(2 * War.Cells * War.Cells, P); cellStart = new(War.Grid * War.Grid + 1, P); cellItems = new(n, P); score = new(4, P); shots = new(256, P); deaths = new(256, P); bodies = new(700, P); ring = new(2048, P); blocks = new(obstacles.Length, P); near = new(obstacles.Length * 9 + 1, P);
            for (int i = 0; i < bodies.Length; i++) bodies[i] = new Death { team = 9 };
            for (int i = 0; i < obstacles.Length; i++) { var o = obstacles[i]; blocks[i] = float3(o.x, o.y, o.z); int r = Mathf.CeilToInt((o.z + 2f) / War.GridSize); var seen = new HashSet<int>(); for (int z = -r; z <= r; z++) for (int x = -r; x <= r; x++) { int c = War.Fine(float2(o.x + x * War.GridSize, o.y + z * War.GridSize)); if (seen.Add(c)) near.Add(c, i); } }
            Weapon.Crowd = Aimed;
        }

        void Start()
        {
            Random.InitState(5); var deep = new[] { 44f, 70f, 98f, 130f, 178f }; Haze();
            for (int s = 0; s < squads.Length; s++)
            {
                int team = s < squadsPerSide ? 0 : 1, k = s % squadsPerSide, columns = squadsPerSide / deep.Length, row = k / columns; float home = -205f + 410f * (k % columns + (row % 2) * .5f + .25f) / columns, side = team == 0 ? -1 : 1; float2 at = float2(home, side * (deep[row] + Random.Range(-7f, 7f)));
                squads[s] = new Squad { at = at, old = at, mean = at, home = home, team = (byte)team, order = Order.Fight, until = Time.time + Random.Range(0f, 6f), alive = War.PerSquad, foe = -1, foe2 = -1, foeDistance = 999 };
                for (int j = 0; j < War.PerSquad; j++)
                {
                    float2 slot = float2((j - 4.5f) * 2.3f + Random.Range(-1f, 1f), Random.Range(-4.2f, 4.2f));
                    men[s * War.PerSquad + j] = new Man { pos = at + slot, goal = at + slot, slot = slot, yaw = team == 0 ? 0 : PI, face = team == 0 ? 0 : PI, hp = 1, alive = 1, team = (byte)team, squad = s, target = -1, clip = Clip.Aim, burst = 4, stride = Random.Range(.92f, 1.10f), nerve = Random.value, tint = Random.Range(-.16f, .14f), phase = Random.value, next = Time.time + Random.Range(.5f, 4f), think = Time.time + Random.Range(0f, 2f) };
                }
            }
            crowd = new Crowd(ally, foe, shadeMaterial, men.Length + bodies.Length, Field.I.HeightMap); ringBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, ring.Length, 32); ringBlock = new MaterialPropertyBlock(); nextShell = Time.time + 1.5f; nextThreat = Time.time + 5f;
            float span = RenderSettings.fogDensity; Shader.SetGlobalFloat("_FogSpan", span);
        }

        void OnDestroy()
        {
            Weapon.Crowd = null; crowd?.Dispose(); ringBuffer?.Dispose(); men.Dispose(); before.Dispose(); squads.Dispose(); density.Dispose(); cellStart.Dispose(); cellItems.Dispose(); score.Dispose(); shots.Dispose(); deaths.Dispose(); bodies.Dispose(); ring.Dispose(); blocks.Dispose(); near.Dispose(); if (I == this) I = null;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0f) return; double t0 = Time.realtimeSinceStartupAsDouble; tick++; shots.Clear(); deaths.Clear(); courage = Mathf.MoveTowards(courage, 0, dt * .012f);
            var h = Field.I.heights; Vector3 me = rig.transform.position;
            new Think { men = men, squads = squads, h = h, crowd = density, cellStart = cellStart, cellItems = cellItems, score = score, shots = shots, deaths = deaths, time = Time.time, lethal = lethal, playerPush = .25f + courage, seed = (uint)(tick * 7919 + 13), tick = tick, player = me, muzzleA = ally.muzzleStand, kneelA = ally.muzzleKneel, muzzleB = foe.muzzleStand, kneelB = foe.muzzleKneel }.Run();
            before.CopyFrom(men); new Step { men = men, before = before, cellStart = cellStart, cellItems = cellItems, clips = crowd.clips, obstacles = blocks, near = near, squads = squads, dt = dt, time = Time.time, detour = detour }.Schedule(men.Length, 128).Complete();
            foreach (var d in deaths) Lay(d); Hear(); foreach (var s in shots) Trace(s);
            Shells(me); Threaten(me); Drift(me);
            if (tick % 30 == 0) { float a = 0, b = 0; int na = 0, nb = 0; foreach (var q in squads) if (q.alive > 1 && q.foeDistance < 150f) { if (q.team == 0) { a += q.mean.y; na++; } else { b += q.mean.y; nb++; } } if (na > 0 && nb > 0) Front = (a / na + b / nb) * .5f; }
            ThinkMs = Mathf.Lerp(ThinkMs, (float)(Time.realtimeSinceStartupAsDouble - t0) * 1000f, .05f);
        }

        void LateUpdate()
        {
            double t0 = Time.realtimeSinceStartupAsDouble; var cam = rig.controller.cam; if (View != null) cam = View; if (meadow != null) meadow.Draw(cam); crowd.Draw(cam, men, bodies, Field.I.heights, shadowDistance, sun.forward);
            ringBuffer.SetData(ring); ringBlock.SetBuffer("_Shots", ringBuffer); ringBlock.SetFloat("_Now", Time.time); ringBlock.SetFloat("_Pixel", 2f * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / cam.pixelHeight);
            Graphics.RenderPrimitives(new RenderParams(shotMaterial) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 1200), matProps = ringBlock, shadowCastingMode = ShadowCastingMode.Off }, MeshTopology.Triangles, 18, ring.Length);
            DrawMs = Mathf.Lerp(DrawMs, (float)(Time.realtimeSinceStartupAsDouble - t0) * 1000f, .05f);
        }
        /// <summary>촬영용으로 다른 카메라에서 볼 때 쓴다.</summary>
        public Camera View { get; set; }

        void Trace(Shot s) { ring[nextRing] = s; nextRing = (nextRing + 1) % ring.Length; }
        void Lay(Death d) { bodies[nextBody] = d; nextBody = (nextBody + 1) % bodies.Length; if (d.by == War.Me) { Kills++; courage = Mathf.Min(courage + .05f, .9f); PlayerKill?.Invoke(false); } }

        // ---------------------------------------------------------------- 소리: 가까운 총소리만 골라 낸다
        void Hear()
        {
            if (Time.time < nextSound || shots.Length == 0) return; Vector3 ear = rig.EyePosition; int best = -1; float value = 0;
            for (int i = 0; i < shots.Length; i++) { float d = Vector3.Distance(ear, shots[i].from), v = Random.Range(.5f, 1f) / (12f + d); if (v > value) { value = v; best = i; } }
            float far = Vector3.Distance(ear, shots[best].from); nextSound = Time.time + Random.Range(.035f, .10f); SoundBank.PlayAt(shots[best].kind % 2 < .5f ? SoundId.PlayerShot : SoundId.EnemyShot, shots[best].from, Mathf.Clamp(1.1f - far / 210f, .22f, .9f), Random.Range(.88f, 1.05f) - far * .0007f);
        }

        // ---------------------------------------------------------------- 포격
        void Shells(Vector3 me)
        {
            if (Time.time > nextShell)
            {
                nextShell = Time.time + Random.Range(.8f, 2.6f); for (int tries = 0; tries < 6; tries++) { Vector3 p = new Vector3(me.x + Random.Range(-190f, 190f), 0, Front + (Random.value < .5f ? -1 : 1) * Random.Range(28f, 120f)); if (Mathf.Abs(p.x) > 235f || Vector3.Distance(new Vector3(me.x, 0, me.z), p) < 26f) continue; p.y = Field.I.Height(p); Burst(p); break; }
            }
            for (int i = booms.Count - 1; i >= 0; i--) if (Time.time >= booms[i].at) { SoundBank.PlayAt(booms[i].near > .35f ? SoundId.Boom : SoundId.FarBlast, booms[i].point, Mathf.Lerp(.35f, 1f, booms[i].near), Random.Range(.85f, 1.1f)); booms.RemoveAt(i); }
        }
        public void Burst(Vector3 p)
        {
            float d = Vector3.Distance(p, rig.transform.position), close = Mathf.Clamp01(1f - d / 150f); Fx.Explosion(p, .8f, Random.Range(.8f, 1.35f)); booms.Add((Time.time + d / 340f, p, close)); rig.controller.Shake(close * close * .8f); Blast(p, 7.5f, -1);
        }
        public void Blast(Vector3 p, float radius, int by)
        {
            float2 c = float2(p.x, p.z);
            for (int i = 0; i < men.Length; i++)
            {
                var m = men[i]; if (m.alive == 0) continue; float2 d = m.pos - c; float l = length(d); if (l > radius || Random.value < l / radius * .55f) continue; float2 away = l > .1f ? d / l : float2(0, 1); bool a = Random.value < .6f;
                m.yaw = a ? atan2(-away.x, -away.y) : atan2(away.x, away.y) - 1.188f; Lay(new Death { pos = m.pos, yaw = m.yaw, tint = m.tint, phase = m.phase, time = Time.time, team = m.team, clip = (byte)(a ? Clip.BlastA : Clip.BlastB), was = m.clip, by = by }); score[2 + m.team]++; m.alive = 0; m.target = -1; m.until = Time.time + Random.Range(7f, 14f); m.speed = 0; men[i] = m;
            }
        }

        // ---------------------------------------------------------------- 전선에 낮게 깔린 먼지와 화약 연기
        ParticleSystem haze; float nextHaze;
        void Haze()
        {
            haze = new GameObject("전선의 연기").AddComponent<ParticleSystem>(); haze.transform.SetParent(transform); haze.Stop(); var main = haze.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 40; main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 17f); main.startSize = new ParticleSystem.MinMaxCurve(13f, 25f); main.startSpeed = 0f; main.startRotation = new ParticleSystem.MinMaxCurve(-.4f, .4f); main.startColor = new Color(.42f, .37f, .31f, .30f);
            var emission = haze.emission; emission.enabled = false; var shape = haze.shape; shape.enabled = false; var v = haze.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(.5f, 1.3f); v.y = new ParticleSystem.MinMaxCurve(.10f, .35f); v.z = new ParticleSystem.MinMaxCurve(-.3f, .2f);
            var over = haze.sizeOverLifetime; over.enabled = true; over.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .55f, 1, 1f)); var fade = haze.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var r = haze.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = FindFirstObjectByType<Fx>().softMaterial; r.maxParticleSize = 1.2f; Fx.Animate(haze, 8, true, true); haze.Play();
        }
        void Drift(Vector3 me)
        {
            if (Time.time < nextHaze) return; nextHaze = Time.time + .42f; Vector3 p = new Vector3(Mathf.Clamp(me.x + Random.Range(-150f, 150f), -240f, 240f), 0, Front + Random.Range(-62f, 62f)); if ((p - new Vector3(me.x, 0, me.z)).sqrMagnitude < 26f * 26f) return; p.y = Field.I.Height(p) + Random.Range(2.5f, 5f); haze.Emit(new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false }, 1);
        }

        // ---------------------------------------------------------------- 플레이어가 쏜 총
        bool Aimed(Vector3 from, Vector3 dir, float reach, float damage, out Vector3 point, out bool head)
        {
            int best = -1; float nearest = reach; head = false; point = default; float3 o = from, d = normalize((float3)dir);
            for (int i = 0; i < men.Length; i++)
            {
                var m = men[i]; if (m.alive == 0 || m.team == 0) continue; float2 to = m.pos - o.xz; float along = dot(to, d.xz); if (along < 0 || along > nearest + 2f || abs(to.x * d.z - to.y * d.x) > 1.2f) continue;
                float y = Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)); bool low = m.kneel == 1 && m.speed < .5f; float3 fwd = float3(sin(m.yaw), 0, cos(m.yaw)); float3 skull = float3(m.pos.x, y + (low ? 1.17f : 1.62f), m.pos.y) + fwd * .10f;
                if (Sphere(o, d, skull, .15f, out float t) && t < nearest) { nearest = t; best = i; head = true; }
                if (Rod(o, d, float3(m.pos.x, y + .12f, m.pos.y), float3(m.pos.x, y + (low ? .98f : 1.42f), m.pos.y) + fwd * .05f, .25f, out t) && t < nearest - .02f) { nearest = t; best = i; head = false; }
            }
            if (best < 0) return false; point = from + (Vector3)(d * nearest); var hit = men[best]; hit.hp -= damage * (head ? 3f : 1f) / 100f + (head ? .5f : 0); hit.think = Mathf.Min(hit.think, Time.time + .4f);
            if (hit.hp <= 0) { deaths.Clear(); men[best] = Think.Fell(ref hit, d.xz, Time.time, Random.Range(8f, 15f), Random.value, War.Me, deaths, score); foreach (var x in deaths) Lay(x); deaths.Clear(); } else men[best] = hit;
            return true;
        }
        /// <summary>이 병사가 눈에 보이는가. 자동 시험이 쓴다.</summary>
        public bool Visible(int i, Vector3 eye, out Vector3 chest)
        {
            var m = men[i]; chest = new Vector3(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + (m.kneel == 1 && m.speed < .5f ? .72f : 1.12f), m.pos.y); return m.alive == 1 && War.Clear(Field.I.heights, eye, chest) && !Physics.Linecast(eye, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }
        /// <summary>앞쪽에 보이는 가장 가까운 적. 없으면 -1. 자동 시험이 쓴다.</summary>
        public int Nearest(Vector3 eye, Vector3 forward, float reach)
        {
            int best = -1; float near = reach; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; Vector3 d = new Vector3(m.pos.x - eye.x, 0, m.pos.y - eye.z); float l = d.magnitude; if (l < near && Vector3.Dot(d / l, forward) > .5f && Visible(i, eye, out _)) { near = l; best = i; } } return best;
        }
        static bool Sphere(float3 o, float3 d, float3 c, float r, out float t) { float3 m = o - c; float b = dot(m, d), q = dot(m, m) - r * r, s = b * b - q; t = -b - sqrt(max(s, 0)); return s >= 0 && t > 0; }
        /// 세운 막대(몸통)와 총알 길의 가장 가까운 거리
        static bool Rod(float3 o, float3 d, float3 a, float3 b, float r, out float t)
        {
            float3 u = b - a, w = o - a; float c = dot(u, u), e = dot(d, u), f = dot(d, w), g = dot(u, w), den = c - e * e; t = den < 1e-5f ? -f : clamp((e * g - c * f) / den, 0, 1e4f); float s = saturate((e * t + g) / c); t = dot(a + u * s - o, d); bool hit = t > 0 && distance(o + d * t, a + u * s) < r; t -= r * .7f; return hit;
        }

        // ---------------------------------------------------------------- 플레이어를 노리는 적
        void Threaten(Vector3 me)
        {
            if (!rig.CanAct) { threats.Clear(); return; }
            if (Time.time > nextThreat)
            {
                nextThreat = Time.time + Random.Range(.35f, 1.0f); Vector3 chest = rig.ChestPosition; int best = -1; float bestScore = 1e9f;
                for (int k = 0; k < 40; k++)
                {
                    int i = men.Length / 2 + Random.Range(0, men.Length / 2); var m = men[i]; if (m.alive == 0 || m.moving == 1) continue; float d = distance(m.pos, float2(me.x, me.z)); if (d > 165f || d > bestScore) continue; Vector3 eye = new Vector3(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + 1.1f, m.pos.y);
                    if (Physics.Linecast(eye, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; best = i; bestScore = d * Random.Range(.7f, 1.3f);
                }
                if (best >= 0) { var m = men[best]; m.target = War.Me; m.think = Time.time + 1.3f; men[best] = m; threats.Add((Time.time + .45f, default, best, 3)); }
            }
            for (int i = threats.Count - 1; i >= 0; i--)
            {
                var t = threats[i]; if (Time.time < t.at) continue; var m = men[t.man]; threats.RemoveAt(i); if (m.alive == 0) continue; if (t.left > 1) threats.Add((Time.time + .11f, default, t.man, t.left - 1));
                float3 local = m.kneel == 1 ? foe.muzzleKneel : foe.muzzleStand; Vector3 from = new Vector3(m.pos.x, Field.I.Height(new Vector3(m.pos.x, 0, m.pos.y)) + local.y, m.pos.y) + Quaternion.Euler(0, m.yaw * Mathf.Rad2Deg, 0) * new Vector3(local.x, 0, local.z), chest = rig.ChestPosition; float d = Vector3.Distance(from, chest);
                bool open = !Physics.Linecast(from, chest, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore); float chance = .27f * Mathf.Exp(-d / 95f) * (rig.controller.IsMoving ? .55f : 1f) * (rig.controller.IsCrouching ? .6f : 1f); bool hit = open && Random.value < chance;
                Vector3 to = hit ? chest : chest + Random.onUnitSphere * Random.Range(.5f, 1.8f); if (!hit) { Vector3 dir = (to - from).normalized; to = Physics.Raycast(from, dir, out var stop, 240f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? stop.point : from + dir * 240f; }
                Trace(new Shot { from = from, to = to, time = Time.time, kind = 3 }); m.quiet = Time.time + .16f; men[t.man] = m; SoundBank.PlayAt(SoundId.EnemyShot, from, .8f); if (!hit) SoundBank.PlayAt(SoundId.Whizz, rig.EyePosition + Random.onUnitSphere, .5f);
                else { rig.health.Apply(new DamageInfo { amount = 12f, point = chest, direction = (chest - from).normalized, sourcePosition = from }); PlayerStruck?.Invoke(from); }
            }
        }
    }
}
