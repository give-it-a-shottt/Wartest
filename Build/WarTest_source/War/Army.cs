using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using Random = Unity.Mathematics.Random;

namespace WayHome.War
{
    /// <summary>표에 구워 둔 동작의 번호. CrowdBaker가 적은 차례와 같다.</summary>
    public static class Clip
    {
        public const int Idle = 0, Walk = 1, Jog = 2, Run = 3, Dash = 4, Press = 5, Aim = 6, Kneel = 7, Fire = 8, KneelFire = 9, FallFront = 10, FallLeft = 11, FallRight = 12, FallRunA = 13, FallRunB = 14, FallKneelA = 15, FallKneelB = 16, BlastA = 17, BlastB = 18;
    }

    public struct Man
    {
        public float2 pos, goal, slot;          // 자리, 갈 곳, 분대 안에서 제 자리
        public float yaw, face, speed, want;    // 지금 방향과 바라볼 방향, 지금 빠르기와 내려는 빠르기
        public float next, think, until, quiet; // 다음 발사, 다음 표적 고르기, 되살아날 때, 사격 자세가 끝날 때
        public float phase, fade, hp, tint, nerve, stride;
        public float2 aim, order; public float slow, best, since, way;    // 막힘을 알아채는 값: 보던 목적지, 버티기 시작할 때의 명령, 느려진 시간, 가장 가까이 간 거리와 그때, 돌아가는 쪽
        public byte held;                       // 막혀서 그 자리에 자리를 잡았다
        public int last, squad, target;         // 앞 동작의 장면, 분대, 표적(-1 없음, -2 플레이어)
        public byte team, alive, clip, kneel, burst, moving;
    }

    public enum Order : byte { March, Fight, RushFirst, RushSecond, Back }

    public struct Squad { public float2 at, old, mean; public float home, until, foeDistance; public int foe, foe2, alive, blind; public byte team; public Order order; }

    /// <summary>총알 한 발. kind = 쏜 편(0 아군, 1 적) + 예광탄이면 2</summary>
    public struct Shot { public float3 from; public float time; public float3 to; public float kind; }
    public struct Death { public float2 pos; public float yaw, tint, phase, time; public byte team, clip, was; public int by; }

    public static class War
    {
        public const int PerSquad = 10, Cells = 32, Grid = 176; public const float CellSize = 32f, GridSize = 4f, Reach = 175f;
        public const int Me = -2;
        public static int Cell(float2 p) { int2 c = clamp((int2)floor(p / CellSize) + Cells / 2, 0, Cells - 1); return c.y * Cells + c.x; }
        public static int Fine(float2 p) { int2 c = clamp((int2)floor(p / GridSize) + Grid / 2, 0, Grid - 1); return c.y * Grid + c.x; }
        public static float Turn(float from, float to) { float d = to - from; return d - 2 * PI * round(d / (2 * PI)); }
        public static float2 Forward(int team) => float2(0, team == 0 ? 1 : -1);
        public static float Height(in NativeArray<float> h, float2 p)
        {
            p = clamp(p + Field.Size / 2, 0f, Field.Size - .001f); int2 c = (int2)p; float2 f = p - c; int i = c.y * Field.Side + c.x;
            return lerp(lerp(h[i], h[i + 1], f.x), lerp(h[i + Field.Side], h[i + Field.Side + 1], f.x), f.y);
        }
        /// 땅에 가리지 않고 보이는가
        public static bool Clear(in NativeArray<float> h, float3 a, float3 b) { for (int k = 1; k < 9; k++) { float3 p = lerp(a, b, k / 9.3f); if (Height(h, p.xz) > p.y) return false; } return true; }
    }

    /// <summary>한 장면의 생각: 분대의 움직임, 표적 고르기, 사격, 쓰러짐과 충원.</summary>
    [BurstCompile]
    public struct Think : IJob
    {
        public NativeArray<Man> men; public NativeArray<Squad> squads; [ReadOnly] public NativeArray<float> h; public NativeArray<int> crowd, cellStart, cellItems, score;
        public NativeList<Shot> shots; public NativeList<Death> deaths;
        public float time, lethal, playerPush; public uint seed; public int tick; public float3 player, muzzleA, kneelA, muzzleB, kneelB; Random rng;

        public void Execute()
        {
            rng = new Random(seed); for (int i = 0; i < crowd.Length; i++) crowd[i] = 0; score[0] = score[1] = 0;
            for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; crowd[m.team * War.Cells * War.Cells + War.Cell(m.pos)]++; score[m.team]++; }
            for (int s = tick % 8; s < squads.Length; s += 8) Decide(s);
            for (int i = 0; i < men.Length; i++) One(i);
            // 가까운 사람을 빨리 찾도록 4 m 칸에 나눠 담는다
            for (int i = 0; i < cellStart.Length; i++) cellStart[i] = 0; for (int i = 0; i < cellItems.Length; i++) cellItems[i] = -1;
            for (int i = 0; i < men.Length; i++) if (men[i].alive == 1) cellStart[War.Fine(men[i].pos) + 1]++;
            for (int i = 1; i < cellStart.Length; i++) cellStart[i] += cellStart[i - 1];
            for (int i = 0; i < men.Length; i++) if (men[i].alive == 1) { int c = War.Fine(men[i].pos); int at = cellStart[c + 1] - 1; while (at >= cellStart[c] && cellItems[at] != -1) at--; cellItems[at] = i; }
        }

        int Count(int team, float2 p, float radius)
        {
            int n = 0; int2 lo = clamp((int2)floor((p - radius) / War.CellSize) + War.Cells / 2, 0, War.Cells - 1), hi = clamp((int2)floor((p + radius) / War.CellSize) + War.Cells / 2, 0, War.Cells - 1);
            for (int z = lo.y; z <= hi.y; z++) for (int x = lo.x; x <= hi.x; x++) n += crowd[(team * War.Cells + z) * War.Cells + x]; return n;
        }

        void Decide(int s)
        {
            var q = squads[s]; float2 mean = 0; int n = 0; for (int k = 0; k < War.PerSquad; k++) { var m = men[s * War.PerSquad + k]; if (m.alive == 1) { mean += m.pos; n++; } }
            q.alive = n; q.mean = n > 0 ? mean / n : q.at; float d1 = 1e9f, d2 = 1e9f; q.foe = q.foe2 = -1; int half = squads.Length / 2, first = q.team == 0 ? half : 0;
            for (int e = first; e < first + half; e++) { if (squads[e].alive < 2) continue; float d = distance(q.mean, squads[e].mean); if (d < d1) { d2 = d1; q.foe2 = q.foe; d1 = d; q.foe = e; } else if (d < d2) { d2 = d; q.foe2 = e; } }
            q.foeDistance = d1; float2 ahead = War.Forward(q.team);
            if (n < 2 && time > q.until) { q.at = float2(q.home + rng.NextFloat(-14, 14), -ahead.y * rng.NextFloat(196, 236)); q.old = q.at; q.order = Order.March; q.until = time + 9f; q.blind = 0; }
            else if (time >= q.until)
            {
                float2 dir = q.foe < 0 ? ahead : normalizesafe(lerp(ahead, normalizesafe(squads[q.foe].mean - q.at), .45f), ahead);
                float push = Count(q.team, q.at, 60f) / (Count(1 - q.team, q.at + dir * 75f, 70f) + 1f); if (q.team == 0) push *= 1f + playerPush * smoothstep(120f, 45f, distance(q.at, player.xz));
                float r = rng.NextFloat(); bool blind = q.blind > 14;
                if (q.order == Order.RushFirst) { q.order = Order.RushSecond; q.until = time + distance(q.at, q.old) / 3.5f + .7f; }
                else if (d1 > 132f || blind) { q.old = q.at; q.at += dir * (blind ? 16f : 26f); q.order = Order.March; q.until = time + (blind ? 4.5f : 6.5f); }
                else if (d1 > 40f && push > .82f && r < .62f) { float step = rng.NextFloat(9, 19); q.old = q.at; q.at += dir * step; q.order = Order.RushFirst; q.until = time + step / 3.5f + .7f; }
                else if (push < .55f && r < .60f) { q.old = q.at; q.at -= dir * 16f; q.order = Order.Back; q.until = time + 5.5f; }
                else { q.order = Order.Fight; q.until = time + rng.NextFloat(3.5f, 8.5f); }
                q.blind = 0; q.at.x = clamp(lerp(q.at.x, q.home, .14f), -305f, 305f); q.at.y = clamp(q.at.y, -262f, 262f);
            }
            squads[s] = q;
        }

        void One(int i)
        {
            var m = men[i]; var q = squads[m.squad]; float2 ahead = War.Forward(m.team);
            if (m.alive == 0)
            {
                if (time < m.until) return;
                m.alive = 1; m.hp = 1; m.pos = q.at + m.slot - ahead * rng.NextFloat(110, 170); m.pos.x += rng.NextFloat(-9, 9); m.pos.y = clamp(m.pos.y, -268f, 268f); m.yaw = m.team == 0 ? 0 : PI; m.clip = Clip.Run; m.speed = 3.5f; m.target = -1; m.fade = 0; m.moving = 1; m.kneel = 0; m.held = 0; m.slow = 0; m.way = 0;      // 뒤에서 달려와 빈자리를 채운다
            }
            bool first = i % War.PerSquad < 5; m.goal = (q.order == Order.RushFirst && !first ? q.old : q.at) + m.slot;
            if (m.held == 1) { if (all(m.order == q.at)) m.goal = m.pos; else m.held = 0; }      // 길이 막혀 멈춘 사람은 다음 명령까지 그 자리에서 싸운다
            float2 to = m.goal - m.pos; float far = length(to); m.moving = (byte)(far > (m.moving == 1 ? .6f : 2.1f) ? 1 : 0);
            if (m.moving == 1)
            {
                bool danger = q.foeDistance < 170f; m.want = (far > 45f ? 4.5f : danger ? 3.6f : 2.7f) * m.stride; m.kneel = 0; if (m.target != War.Me) m.target = -1; m.quiet = 0; m.think = min(m.think, time + .5f);
            }
            else
            {
                m.want = 0; m.kneel = (byte)(m.nerve < .72f && q.foeDistance < 240f ? 1 : 0);
                if (time > m.think && m.target != War.Me) { m.think = time + rng.NextFloat(1.3f, 3.4f); m.target = Pick(m, q); if (m.target < 0) { q.blind++; squads[m.squad] = q; } }
                if (m.target == War.Me) { float2 d = player.xz - m.pos; m.face = atan2(d.x, d.y); if (time > m.think) m.target = -1; }
                else if (m.target >= 0)
                {
                    var t = men[m.target];
                    if (t.alive == 0) { m.target = -1; m.think = time + rng.NextFloat(.2f, .9f); }
                    else { float2 d = t.pos - m.pos; m.face = atan2(d.x, d.y); if (time >= m.next && abs(War.Turn(m.yaw, m.face)) < .14f) Fire(ref m, t, i); }
                }
                else if (q.order != Order.March) m.face = atan2(ahead.x, ahead.y) + (m.nerve - .5f) * .7f;
            }
            men[i] = m;
        }

        float3 Eye(in Man m, float up) => float3(m.pos.x, War.Height(h, m.pos) + up, m.pos.y);

        int Pick(in Man m, in Squad q)
        {
            float3 eye = Eye(m, m.kneel == 1 ? 1.05f : 1.5f);
            for (int a = 0; a < 6; a++)
            {
                int s = a < 4 ? q.foe : q.foe2; if (s < 0) continue; int j = s * War.PerSquad + rng.NextInt(War.PerSquad); var t = men[j];
                if (t.alive == 0 || distance(t.pos, m.pos) > War.Reach) continue; if (War.Clear(h, eye, Eye(t, t.kneel == 1 ? .9f : 1.3f))) return j;
            }
            return -1;
        }

        void Fire(ref Man m, in Man t, int me)
        {
            float3 local = m.team == 0 ? (m.kneel == 1 ? kneelA : muzzleA) : (m.kneel == 1 ? kneelB : muzzleB); sincos(m.yaw, out float s, out float c);
            float3 from = Eye(m, local.y) + float3(c * local.x + s * local.z, 0, -s * local.x + c * local.z), aim = Eye(t, t.kneel == 1 ? .72f : 1.15f); float range = distance(aim, from);
            float chance = lethal * exp(-range / 95f) * (t.kneel == 1 ? .5f : 1f) * (t.speed > 2f ? .7f : 1f); bool hit = rng.NextFloat() < chance; float3 to = aim;
            if (!hit) { float2 off = (rng.NextFloat2() + rng.NextFloat2() - 1f) * (.010f * range + .35f); float3 dir = normalize(aim + float3(off.x * c, off.y * .8f + .15f, -off.x * s) - from); to = from + dir * 260f; for (float d = range * .8f; d < 260f; d += 7f) { float3 p = from + dir * d; if (War.Height(h, p.xz) > p.y) { to = p; break; } } }
            m.burst--; shots.Add(new Shot { from = from, to = to, time = time, kind = m.team + (m.burst % 4 == 1 ? 2 : 0) }); m.quiet = time + .16f;
            if (m.burst == 0 || m.burst > 9) { m.burst = (byte)rng.NextInt(3, 7); m.next = time + rng.NextFloat(1.2f, 3.8f); } else m.next = time + .1f;
            if (hit) Hurt(m.target, normalize(to - from), rng.NextFloat(.5f, 1.4f), me);
        }

        void Hurt(int j, float3 dir, float amount, int by)
        {
            var t = men[j]; if (t.alive == 0) return; t.hp -= amount; if (t.hp > 0) { men[j] = t; return; }
            men[j] = Fell(ref t, dir.xz, time, rng.NextFloat(7f, 14f), rng.NextFloat(), by, deaths, score);
        }

        /// 쓰러뜨린다. 맞은 쪽과 자세에 맞는 쓰러짐을 고른다
        public static Man Fell(ref Man t, float2 dir, float time, float wait, float dice, int by, NativeList<Death> deaths, NativeArray<int> score)
        {
            float side = sin(War.Turn(t.yaw, atan2(dir.x, dir.y))); byte clip = (byte)(t.speed > 2f ? (dice < .5f ? Clip.FallRunA : Clip.FallRunB) : t.kneel == 1 ? (dice < .5f ? Clip.FallKneelA : Clip.FallKneelB) : side > .4f ? Clip.FallLeft : side < -.4f ? Clip.FallRight : Clip.FallFront);
            deaths.Add(new Death { pos = t.pos, yaw = t.yaw, tint = t.tint, phase = t.phase, time = time, team = t.team, clip = clip, was = t.clip, by = by }); score[2 + t.team]++; t.alive = 0; t.hp = 0; t.until = time + wait; t.target = -1; t.speed = 0; return t;
        }
    }

    /// <summary>한 장면의 움직임: 걷기, 서로 비키기, 장애물 돌아가기, 동작 고르기.</summary>
    [BurstCompile]
    public struct Step : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<Man> men; [ReadOnly] public NativeArray<Man> before; [ReadOnly] public NativeArray<int> cellStart, cellItems; [ReadOnly] public NativeArray<int4> clips; [ReadOnly] public NativeArray<float3> obstacles; [ReadOnly] public NativeParallelMultiHashMap<int, int> near; [ReadOnly] public NativeArray<Squad> squads;
        public float dt, time; public bool detour;

        public void Execute(int i)
        {
            var m = men[i]; if (m.alive == 0) return;
            float2 to = m.goal - m.pos; float far = length(to); float2 dir = far > .01f ? to / far : 0, push = 0; int2 c = clamp((int2)floor(m.pos / War.GridSize) + War.Grid / 2, 1, War.Grid - 2);
            bool touch = false;
            for (int z = c.y - 1; z <= c.y + 1; z++) for (int x = c.x - 1; x <= c.x + 1; x++)
            {
                int cell = z * War.Grid + x; for (int k = cellStart[cell]; k < cellStart[cell + 1]; k++) { int j = cellItems[k]; if (j == i || j < 0) continue; float2 d = m.pos - before[j].pos; float l = length(d); if (l < 1.25f && l > .001f) push += d / l * (1.25f - l); }
                if (near.TryGetFirstValue(cell, out int o, out var it)) do { float3 b = obstacles[o]; float2 d = m.pos - b.xy; float l = length(d), r = b.z + .45f; if (l < r + 1.3f && l > .001f) { float2 n = d / l, side = float2(-n.y, n.x) * (dot(float2(-n.y, n.x), dir) < 0 ? -1 : 1); if (detour && dot(dir, n) < 0) { touch = true; if (m.way == 0) m.way = dot(float2(-n.y, n.x), dir) < 0 ? -1 : 1; side = float2(-n.y, n.x) * m.way; } if (l < r) push += n * (r - l) * 9f; if (dot(dir, n) < 0) dir = normalizesafe(lerp(dir, side, saturate((r + 1.3f - l) / 1.3f))); } } while (near.TryGetNextValue(out o, ref it));
            }
            m.speed = m.speed < m.want ? min(m.want, m.speed + 7f * dt) : max(m.want, m.speed - 11f * dt); float2 v = dir * min(m.speed, far / max(dt, .001f)); if (m.moving == 1 || lengthsq(push) > .09f) v += push * 2.4f;
            float2 from = m.pos; m.pos = clamp(m.pos + v * dt, -330f, 330f);
            if (detour && m.moving == 1)
            {
                // 한쪽으로 끝까지 돌아가되, 나아가지 못하면 뛰기를 멈추고 자리를 잡는다
                if (!touch) m.way = 0; if (distance(m.aim, m.goal) > .5f) { m.aim = m.goal; m.best = far; m.since = time; } if (far < m.best - .4f) { m.best = far; m.since = time; }
                m.slow = distance(from, m.pos) < .35f * m.speed * dt ? m.slow + dt : max(0f, m.slow - 2f * dt); if (m.slow > .45f || time - m.since > 3.5f) { m.held = 1; m.order = squads[m.squad].at; m.slow = 0; m.moving = 0; m.want = 0; }
            }
            else m.slow = 0; if (m.moving == 1 && lengthsq(v) > .2f) m.face = atan2(v.x, v.y);
            m.yaw += clamp(War.Turn(m.yaw, m.face), -6.5f * dt, 6.5f * dt);

            bool danger = squads[m.squad].foeDistance < 170f; int clip;
            if (m.speed > 4.05f) clip = Clip.Run; else if (m.speed > 2.9f) clip = danger ? Clip.Dash : Clip.Jog; else if (m.speed > 2.0f) clip = Clip.Jog; else if (m.speed > .35f) clip = Clip.Walk;
            else clip = m.kneel == 1 ? (time < m.quiet ? Clip.KneelFire : Clip.Kneel) : time < m.quiet ? Clip.Fire : danger ? Clip.Aim : Clip.Idle;
            if (clip != m.clip) { var was = clips[m.clip]; bool gait = m.clip >= Clip.Walk && m.clip <= Clip.Press && clip >= Clip.Walk && clip <= Clip.Press; m.last = was.x + min((int)(m.phase * was.y), was.y - 1); m.fade = 1; m.clip = (byte)clip; if (!gait) m.phase = frac(m.nerve * 7.3f + m.tint); }
            float rate = clip == Clip.Walk || clip == Clip.Press ? m.speed / 1.38f : clip == Clip.Run ? m.speed / 2.62f : clip == Clip.Jog || clip == Clip.Dash ? m.speed / 2.267f      /* 구운 동작의 보폭: FigureAnimator.Cycle */ : 1f / asfloat(clips[clip].w); m.phase = frac(m.phase + rate * dt); m.fade = max(0, m.fade - dt * 5.5f); men[i] = m;
        }
    }
}
