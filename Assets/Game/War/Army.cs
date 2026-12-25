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
        public const int Idle = 0, Walk = 1, Jog = 2, Run = 3, Dash = 4, Press = 5, Aim = 6, Kneel = 7, Fire = 8, KneelFire = 9, FallFront = 10, FallLeft = 11, FallRight = 12, FallRunA = 13, FallRunB = 14, FallKneelA = 15, FallKneelB = 16, BlastA = 17, BlastB = 18, Prone = 19, ProneFire = 20, FallProne = 21, Throw = 22;
    }

    /// <summary>사람의 종류. 얼굴, 장구, 총이 다르다. CrowdBaker가 만드는 차례와 같다.</summary>
    public static class Cast
    {
        public const int Allies = 7, Count = 11, Rifle = 0, Sergeant = 1, Medic = 2, Gunner = 3, Sniper = 4, Rocket = 5, Friend = 6, Foe = 7, FoeGunner = 8, FoeRocket = 9, FoeOfficer = 10;
        /// 분대에서 j번째 사람이 맡는 일
        public static byte Role(int team, int j, float dice) => (byte)(team == 0 ? j switch { 0 => Sergeant, 3 => Gunner, 6 => Medic, 8 => Rocket, 9 => dice < .4f ? Sniper : Rifle, _ => dice < .72f ? Rifle : dice < .82f ? Sniper : dice < .92f ? Rocket : Sergeant } : j switch { 0 => FoeOfficer, 2 => FoeGunner, 5 => FoeRocket, 7 => dice < .5f ? FoeGunner : Foe, _ => dice < .76f ? Foe : dice < .88f ? FoeRocket : FoeOfficer });
        /// 그리는 생김새: 앞의 AllyLooks개가 아군. 소총수는 여러 사람 가운데 하나다
        public const int AllyLooks = 12, Looks = 21;
        public static int Look(int kind, float tint) { int dice = (int)(frac(abs(tint) * 977.13f) * 6f) % 6; return kind == Rifle ? (dice == 0 ? 0 : Allies - 1 + dice) : kind < Foe ? kind : kind == Foe ? AllyLooks + (dice == 0 ? 0 : 3 + dice) : AllyLooks + kind - Foe; }
        public static bool Heavy(int kind) => kind == Gunner || kind == FoeGunner;
    }

    /// <summary>선 자세, 앉은 자세(1), 엎드린 자세(2)의 높이</summary>
    public static class Tall
    {
        public static float Eye(int kneel) => kneel == 2 ? .52f : kneel == 1 ? 1.05f : 1.5f; public static float Chest(int kneel) => kneel == 2 ? .26f : kneel == 1 ? .72f : 1.15f; public static float Seen(int kneel) => kneel == 2 ? .42f : kneel == 1 ? .9f : 1.3f; public static float Top(int kneel) => kneel == 2 ? .55f : kneel == 1 ? 1.2f : 1.8f;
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
        public float fear, peek, hide; public float2 basis, spot, face0; public int cover;      // 고개를 숙이고 있을 때까지, 내밀고 쏠 때까지, 숨어 있을 때까지. 숨을 곳을 고를 때의 분대 자리, 그 자리, 그때 본 적의 방향, 숨을 곳의 번호(-1 없음, -2 정해진 자리)
        public byte back;                       // 적을 보면서 뒷걸음질한다
        public byte low;                        // 숨을 곳에 자리를 잡았다
        public float flat, sit, toss, size;     // 포탄 소리에 엎드려 있을 때까지, 엎드려서는 안 보여 앉아 있을 때까지, 수류탄을 던지는 동작이 끝날 때, 키
        public byte kind;                       // 사람의 종류 (Cast)
        public float halt, look, bend, glimpse, toward; public float2 edge, nook;      // 마주쳐서 멈춰 싸울 때까지, 다음에 살필 때, 다음 모퉁이를 살필 수 있는 때, 내다보기 시작한 때(0이면 아님), 내다볼 방향. 모퉁이 끝과 숨은 자리
        public float lift;                      // 땅에서 떠 있는 높이: 창문, 육교, 옥상에 선 사람
        public byte guard;                      // 진지를 지키는 사람: 1 아군의 총에는 쓰러지지 않는다, 2 자리와 방향을 진지가 정한다
    }

    public enum Order : byte { March, Fight, RushFirst, RushSecond, Back }

    public struct Squad { public float2 at, old, mean; public float home, depth, until, foeDistance; public int foe, foe2, alive, blind, pinned; public float stay; public byte team, post, raid, mate, hunt, sent; public float2 spot; public float alarm, huntUntil, side, wary; public Order order; }      // pinned 고개를 들지 못하는 사람 수, stay 명령이 없으면 이때까지 자리를 지킨다, mate 플레이어와 함께 다니는 분대, hunt 플레이어의 옆으로 돌아간다, alarm 플레이어를 알아챈 상태가 끝날 때      // depth 지키는 선에서 뒤로 물러선 거리, post 진지에서 움직이지 않는다, raid 선을 넘어 진지를 되찾으러 간다

    /// <summary>총알 한 발. kind = 쏜 편(0 아군, 1 적) + 예광탄이면 2</summary>
    public struct Shot { public float3 from; public float time; public float3 to; public float kind; }
    public struct Death { public float2 pos; public float yaw, tint, phase, time, size, lift; public byte team, clip, was, kind; public int by; }

    public static class War
    {
        public const int PerSquad = 10, Cells = 32, Grid = 176; public const float CellSize = 32f, GridSize = 4f, Reach = 175f;
        public const int Me = -2;
        public static int Cell(float2 p) { int2 c = clamp((int2)floor(p / CellSize) + Cells / 2, 0, Cells - 1); return c.y * Cells + c.x; }
        public static int Fine(float2 p) { int2 c = clamp((int2)floor(p / GridSize) + Grid / 2, 0, Grid - 1); return c.y * Grid + c.x; }
        public static float Turn(float from, float to) { float d = to - from; return d - 2 * PI * round(d / (2 * PI)); }
        /// 다리 위에서는 난간 안쪽만 디딜 수 있다. deck = (반 너비, 처음 z, 끝 z), 0이면 다리가 없다
        public static float2 Lane(float3 deck, float2 p, float room) { if (deck.x > 0f && p.y > deck.y && p.y < deck.z) { float w = deck.x - room; p.x = abs(p.x) < 14f || p.y > River.Shore - 4f ? clamp(p.x, -w, w) : p.x; } return p; }
        public static float2 Forward(int team) => float2(0, team == 0 ? 1 : -1);
        public static float Height(in NativeArray<float> h, float2 p)
        {
            p = clamp(p + Field.Size / 2, 0f, Field.Size - .001f); int2 c = (int2)p; float2 f = p - c; int i = c.y * Field.Side + c.x;
            return lerp(lerp(h[i], h[i + 1], f.x), lerp(h[i + Field.Side], h[i + Field.Side + 1], f.x), f.y);
        }
        /// 땅에 가리지 않고 보이는가
        public static bool Clear(in NativeArray<float> h, float3 a, float3 b) { for (int k = 1; k < 9; k++) { float3 p = lerp(a, b, k / 9.3f); if (Height(h, p.xz) > p.y) return false; } return true; }
        /// 건물이 있는 전장에서는 3 m마다 촘촘히 본다. 양 끝의 창가와 벽 모서리는 건너뛴다
        public static bool Open(in NativeArray<float> s, bool town, float3 a, float3 b) { if (!town) return Clear(s, a, b); float l = distance(a, b); int n = clamp((int)(l / 3f), 2, 80); for (int k = 1; k < n; k++) { float t = (float)k / n; if (t * l < 2.6f || (1f - t) * l < 2.6f) continue; float3 p = lerp(a, b, t); if (Height(s, p.xz) > p.y) return false; } return true; }
    }

    /// <summary>한 장면의 생각: 분대의 움직임, 표적 고르기, 사격, 쓰러짐과 충원.</summary>
    [BurstCompile]
    public struct Think : IJob
    {
        public NativeArray<Man> men; public NativeArray<Squad> squads; [ReadOnly] public NativeArray<float> h, sight, wall; public NativeArray<int> crowd, cellStart, cellItems, score;
        public NativeList<Shot> shots; public NativeList<Death> deaths;
        [ReadOnly] public NativeArray<float4> covers; [ReadOnly] public NativeArray<float3> walls, solids; public NativeArray<int> owner;      // 숨을 곳 (x, z, 반지름, 0 물건 / 1 구덩이와 교통호), 총알을 막는 건물, 숨을 곳의 주인
        public bool seen; public float2 heading; int hunts;
        public float2 rear; public float3 deck; public float2 line, prize; public bool charge, over, hush, finite; public float open; public int least;       // 아군과 적이 넘지 않는 선 (z), 되찾으러 갈 자리, 함께 전진하는 중, 적이 물러나는 중
        public float time, lethal, playerPush, dusk, reach; public uint seed; public int tick; public float3 player, muzzleA, kneelA, proneA, muzzleB, kneelB, proneB; public bool lowly; bool town; Random rng;

        public void Execute()
        {
            rng = new Random(seed); for (int i = 0; i < crowd.Length; i++) crowd[i] = 0; score[0] = score[1] = 0;
            for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; crowd[m.team * War.Cells * War.Cells + War.Cell(m.pos)]++; score[m.team]++; }
            town = wall.Length > 0; hunts = 0; for (int s = squads.Length / 2; s < squads.Length; s++) hunts += squads[s].hunt; for (int s = tick % 8; s < squads.Length; s += 8) if (squads[s].mate == 0) Decide(s); else Follow(s);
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
            var q = squads[s]; float2 mean = 0; int n = 0, pinned = 0; for (int k = 0; k < War.PerSquad; k++) { var m = men[s * War.PerSquad + k]; if (m.alive == 1) { mean += m.pos; n++; if (m.fear > time || m.flat > time) pinned++; } }
            if (n < q.alive) q.wary = time + 18f; q.pinned = pinned; q.alive = n; q.mean = n > 0 ? mean / n : q.at; float d1 = 1e9f, d2 = 1e9f; int before = q.foe; q.foe = q.foe2 = -1; int half = squads.Length / 2, first = q.team == 0 ? half : 0;
            for (int e = first; e < first + half; e++) { if (squads[e].alive < 2) continue; float d = distance(q.mean, squads[e].mean) * (e == before ? .72f : 1f); if (d < d1) { d2 = d1; q.foe2 = q.foe; d1 = d; q.foe = e; } else if (d < d2) { d2 = d; q.foe2 = e; } }
            if (q.foe >= 0) d1 = distance(q.mean, squads[q.foe].mean); q.foeDistance = d1; float2 ahead = War.Forward(q.team); if (q.post == 1) { squads[s] = q; return; }
            float limit = clamp(q.team == 0 ? line.x - q.depth : line.y + q.depth, -258f, 258f), room = (limit - q.at.y) * ahead.y;      // 선까지 남은 거리. 넘었으면 0보다 작다
            float near = distance(q.mean, player.xz); if (q.team == 1 && seen && near < 30f) q.alarm = max(q.alarm, time + 5f);
            if (over && q.team == 1) { q.hunt = 0; if (q.at.y < 266f) { q.old = q.at; q.at = float2(q.at.x, 267f); q.order = Order.Back; q.until = time + 99f; } squads[s] = q; return; }
            if (n < 2 && time > q.until) { q.at = float2(q.home + rng.NextFloat(-14, 14), clamp(limit - ahead.y * rng.NextFloat(40, 80), max(-262f, rear.x), min(262f, rear.y))); q.old = q.at; q.order = Order.March; q.until = time + 9f; q.blind = 0; q.raid = q.hunt = 0; }
            else if (q.raid == 1) { if (time >= q.until) { float2 way = prize - q.at; float left = length(way), step = min(max(left - 6f, 0), rng.NextFloat(12, 20)); q.old = q.at; if (step > 1f) { q.at += way / left * step; q.order = Order.RushFirst; q.until = time + step / 3.5f + 1.2f; } else { q.order = Order.Fight; q.until = time + 4f; } } }
            else if (q.hunt == 1)
            {
                // 플레이어의 옆으로 돌아간 다음, 다가가서 싸운다. 반은 뛰고 반은 엄호한다
                if (time > q.huntUntil || near > 120f || !seen) { q.hunt = 0; q.until = time; }
                else if (time >= q.until)
                {
                    if (q.order == Order.RushFirst) { q.order = Order.RushSecond; q.until = time + distance(q.at, q.old) / 3.5f + .5f; }
                    else { float2 to = player.xz + float2(q.side * 30f, 9f); if (distance(q.at, to) < 9f || abs(q.at.x - player.x) > 24f && q.at.y - player.z < 14f) to = player.xz + float2(q.side * 13f, 3f); to.y = max(to.y, line.x + 5f); float2 way = to - q.at; float left = length(way), step = min(left, rng.NextFloat(9, 15)); if (step > 2f) { q.old = q.at; q.at += way / left * step; q.order = Order.RushFirst; q.until = time + step / 3.5f + 1f; } else { q.order = Order.Fight; q.until = time + 3f; } }
                }
            }
            else if (q.team == 1 && hunts < 2 && seen && time < q.alarm && near < 85f && q.alive > 5 && player.z > line.x - 10f && rng.NextFloat() < .06f) { q.hunt = 1; hunts++; q.huntUntil = time + rng.NextFloat(24, 34); q.side = q.at.x > player.x + 4f ? 1 : q.at.x < player.x - 4f ? -1 : rng.NextBool() ? 1 : -1; q.until = time; }
            else if (time > q.stay - 6f && q.order != Order.RushFirst && Cut(q, d1, ahead, out float2 away))
            {
                // 에워싸이기 전에 반은 쏘고 반은 물러난다. 물러난 자리에서 다시 버틴다
                q.old = q.at; q.at += away * rng.NextFloat(22, 32); q.at.y = clamp(q.at.y, max(-262f, rear.x), min(262f, rear.y)); q.order = Order.RushFirst; q.until = time + 7.5f; q.stay = time + rng.NextFloat(20, 30); q.blind = 0;
            }
            else if (room < (q.stay > time ? -20f : -13f)) { q.old = q.at; q.at.y = limit - ahead.y * rng.NextFloat(0, 5); q.order = Order.Back; q.until = time + min(-room, 50f) / 3.4f + .8f; q.stay = q.until + rng.NextFloat(12, 22); }
            else if (time >= q.until)
            {
                float2 dir = q.foe < 0 ? ahead : normalizesafe(lerp(ahead, normalizesafe(squads[q.foe].mean - q.at), .45f), ahead);
                float push = Count(q.team, q.at, 60f) / (Count(1 - q.team, q.at + dir * 75f, 70f) + 1f); if (q.team == 0) push *= 1f + playerPush * smoothstep(120f, 45f, distance(q.at, player.xz));
                float r = rng.NextFloat(); bool blind = q.blind > 60, moved = true, told = q.team == 0 && room > 24f, calm = time > q.stay && pinned < 2;      // 멀리 나아가라는 명령, 스스로 움직여도 될 만큼 잠잠함
                if (charge && q.team == 0 && room > 3f && q.order != Order.RushFirst) { float step = min(room, rng.NextFloat(14, 24)); q.old = q.at; q.at.y += step; q.order = Order.RushFirst; q.until = time + step / 3.6f + .5f; }
                else if (q.order == Order.RushFirst) { q.order = Order.RushSecond; q.until = time + distance(q.at, q.old) / 3.5f + .7f; q.stay = max(q.stay, q.until + rng.NextFloat(24, 42)); moved = false; }
                else if (told && q.alive > 3) { float step = min(room, rng.NextFloat(14, 24)); q.old = q.at; q.at += dir * step; q.order = Order.RushFirst; q.until = time + step / 3.5f + .7f; }
                else if (room > 2f && (d1 > 132f || blind)) { q.old = q.at; q.at += dir * min(room, blind ? 16f : 26f); q.order = Order.March; q.until = time + (blind ? 4.5f : 6.5f); }
                else if (calm && room > 11f && d1 > 34f && push > .95f && r < .7f) { float step = min(room, rng.NextFloat(9, 19)); q.old = q.at; q.at += dir * step; q.order = Order.RushFirst; q.until = time + step / 3.5f + .7f; }
                else if ((push < .45f || q.alive < 5 && push < .8f) && time > q.stay - 8f) { q.old = q.at; q.at -= dir * 20f; q.order = Order.RushFirst; q.until = time + 6.4f; q.stay = time + rng.NextFloat(22, 34); }
                else { q.order = Order.Fight; q.until = time + rng.NextFloat(2f, 4f); moved = false; }
                if (moved) { q.blind = 0; q.at.x = clamp(lerp(q.at.x, q.home, .14f), -305f, 305f); } q.at.y = clamp(q.at.y, -262f, 262f);
            }
            if (town) q.at = Field.Free(wall, q.at, 2.4f); q.at = War.Lane(deck, q.at, 2.5f); squads[s] = q;
        }

        /// 에워싸이는 중인가: 가까운 적이 두 옆에 다 있거나 뒤에 있고, 곁의 우리 편보다 많다. away는 빠져나갈 쪽
        bool Cut(in Squad q, float nearest, float2 ahead, out float2 away)
        {
            away = -ahead; if (nearest > 75f || q.alive < 2) return false; int half = squads.Length / 2, first = q.team == 0 ? half : 0, left = 0, right = 0, back = 0, all = 0; float2 press = 0;
            for (int e = first; e < first + half; e++) { var f = squads[e]; if (f.alive < 3) continue; float2 d = f.mean - q.mean; float l = length(d); if (l > 75f || l < .1f) continue; Side(d / l, ahead, f.alive, ref left, ref right, ref back); all += f.alive; press += d / l * f.alive / max(l, 12f); }
            if (q.team == 1 && seen) { float2 d = player.xz - q.mean; float l = length(d); if (l < 40f && l > .1f) { Side(d / l, ahead, 4, ref left, ref right, ref back); all += 4; press += d / l * .3f; } }
            if (!(left > 3 && right > 3 || back > 4)) return false; int pals = 0; for (int e = half - first; e < half - first + half; e++) if (distance(squads[e].mean, q.mean) < 45f) pals += squads[e].alive; if (all < pals * .8f) return false; away = normalizesafe(-normalizesafe(press) - ahead * .8f, -ahead); return true;
        }
        static void Side(float2 d, float2 ahead, int n, ref int left, ref int right, ref int back) { float c = dot(d, ahead); if (c < -.42f) back += n; if (c < .26f) { if (d.x * ahead.y - d.y * ahead.x < 0f) left += n; else right += n; } }

        /// 플레이어와 함께 다니는 3분대: 조금 뒤와 옆에서 따라오며 숨을 곳을 찾는다
        void Follow(int s)
        {
            var q = squads[s]; float2 mean = 0; int n = 0; for (int k = 0; k < War.PerSquad; k++) { var m = men[s * War.PerSquad + k]; if (m.alive == 1) { mean += m.pos; n++; } } if (n < q.alive) q.wary = time + 18f; q.alive = n; if (n > 0) q.mean = mean / n; float d1 = 1e9f; q.foe = q.foe2 = -1; int half = squads.Length / 2; for (int e = half; e < squads.Length; e++) { if (squads[e].alive < 2) continue; float d = distance(q.mean, squads[e].mean); if (d < d1) { d1 = d; q.foe2 = q.foe; q.foe = e; } } q.foeDistance = d1;
            float2 want = q.sent == 1 ? q.spot : player.xz - heading * 1.5f; if (distance(q.at, want) > (q.sent == 1 ? 1f : 9f)) { q.old = q.at; q.at = want; q.order = Order.March; q.until = time + 1f; } else if (time > q.until) q.order = Order.Fight; squads[s] = q;
        }

        /// 적이 있는 쪽. 플레이어를 알아챘으면 플레이어 쪽이다
        /// 엎드릴 만한 땅인가: 몸이 놓일 자리가 너무 기울면 총구가 하늘이나 땅을 향한다
        bool Level(in Man m) { float2 f = float2(sin(m.yaw), cos(m.yaw)) * .9f, r = float2(f.y, -f.x) * .5f; float a = (War.Height(h, m.pos + f) - War.Height(h, m.pos - f)) / 1.8f, b = (War.Height(h, m.pos + r) - War.Height(h, m.pos - r)) / .9f; return a > -.30f && a < .17f && abs(b) < .35f; }
        float2 Danger(in Man m, in Squad q, float2 at) => q.team == 1 && time < q.alarm && distance(at, player.xz) < 95f ? normalizesafe(player.xz - at, War.Forward(1)) : q.foe >= 0 ? normalizesafe(squads[q.foe].mean - at, War.Forward(m.team)) : War.Forward(m.team);
        static float2 Behind(float4 c, float2 danger) => c.w > .5f ? c.xy : c.xy - danger * (c.z + .62f);

        /// 분대가 자리를 옮길 때마다 제 자리 가까이에서 빈 숨을 곳을 하나 맡는다
        void Settle(ref Man m, int i, in Squad q, float2 basis)
        {
            if (m.cover >= 0 && q.raid == 0 && q.hunt == 0 && distance(m.spot, basis + m.slot) < 6.5f) { m.basis = basis; return; }      // 지금 숨은 곳이 새 자리에서 가까우면 옮기지 않는다
            if (m.cover >= 0) owner[m.cover] = -1; m.cover = -1; m.basis = basis; float2 want = basis + m.slot, danger = Danger(m, q, want); m.face0 = danger; m.spot = want; m.hide = 0;
            if (q.post == 1 && (m.nerve > .85f || m.lift > 0f)) { m.cover = -2; return; } if (town) want = m.spot = Field.Free(wall, want, .7f); want = m.spot = War.Lane(deck, want, 1f); float best = q.mate == 1 ? 8f : q.post == 1 ? 6f : 12f; float y0 = q.team == 0 ? -999f : line.y - 5f, y1 = q.team == 0 ? line.x + 5f : 999f; if (q.raid == 1 || q.hunt == 1 || q.mate == 1 || q.post == 1) { y0 = -999f; y1 = 999f; }
            for (int c = 0; c < covers.Length; c++) { if (owner[c] >= 0) continue; float2 p = Behind(covers[c], danger); float d = distance(p, want); if (deck.x > 0f && d < best && any(War.Lane(deck, p, .5f) != p)) continue; if (d >= best || p.y < y0 || p.y > y1 || q.mate == 1 && q.sent == 0 && distance(p, player.xz) < 2.2f || Shut(p) || town && !Walk(want, p)) continue; best = d; m.cover = c; m.spot = p; }
            if (m.cover >= 0) { owner[m.cover] = i; return; }
            // 숨을 곳이 없으면 제 자리로 가되, 물건 안쪽이면 바깥으로 비켜선다
            for (int pass = 0; pass < 5; pass++) { bool clear = true; for (int k = 0; k < solids.Length; k++) { float2 d = m.spot - solids[k].xy; float l = length(d), r = solids[k].z + .75f; if (l >= r - .02f) continue; m.spot = solids[k].xy + (l > .05f ? d / l : -danger) * r; clear = false; } if (clear) break; } m.spot = War.Lane(deck, m.spot, .5f);
        }

        /// 벽을 지나지 않고 갈 수 있는가
        bool Walk(float2 a, float2 b) { for (int k = 1; k <= 5; k++) if (Field.At(wall, lerp(a, b, k / 5f)) < .38f) return false; return true; }
        /// 다른 물건에 막혀 설 수 없는 자리인가
        bool Shut(float2 p) { for (int k = 0; k < solids.Length; k++) if (distancesq(p, solids[k].xy) < (solids[k].z + .52f) * (solids[k].z + .52f)) return true; return false; }

        void One(int i)
        {
            var m = men[i]; var q = squads[m.squad]; float2 ahead = War.Forward(m.team);
            if (m.alive == 0)
            {
                if (m.cover >= 0) { owner[m.cover] = -1; m.cover = -1; m.basis = 9999f; men[i] = m; }
                if (time < m.until || q.post == 1 || q.raid == 1 || over && m.team == 1 || finite && time > open && (m.team == 1 || score[0] > least)) return;      // 이야기의 싸움에서는 쓰러진 적의 자리가 다시 차지 않는다
                m.alive = 1; m.hp = 1; m.pos = q.at + m.slot - ahead * rng.NextFloat(110, 170); m.pos.x += rng.NextFloat(-9, 9); m.pos.y = clamp(m.pos.y, max(-268f, rear.x), min(268f, rear.y)); m.pos = War.Lane(deck, m.pos, 1f); if (town) m.pos = Field.Free(wall, m.pos, 1.2f); m.yaw = m.team == 0 ? 0 : PI; m.clip = Clip.Run; m.speed = 3.5f; m.target = -1; m.fade = 0; m.moving = 1; m.kneel = 0; m.held = 0; m.slow = 0; m.way = 0; m.basis = 9999f; m.fear = 0; m.flat = 0; m.toss = 0; m.sit = 0; m.halt = 0; m.glimpse = 0;      // 뒤에서 달려와 빈자리를 채운다
            }
            if (over && m.team == 1 && m.pos.y > 252f) { m.alive = 0; m.until = 1e9f; men[i] = m; return; }       // 능선 너머로 물러났다
            if ((m.guard & 2) != 0) { m.moving = 0; m.want = 0; m.goal = m.pos; men[i] = m; return; }
            if (time < m.toss) { m.moving = 0; m.want = 0; men[i] = m; return; }
            if (time < m.flat && m.low == 0 && m.lift <= 0f && m.speed < 5.2f) { m.moving = 0; m.want = 0; m.kneel = (byte)(Level(m) ? 2 : 1); m.goal = m.pos; men[i] = m; return; }      // 포탄이 떨어진다: 그 자리에 엎드린다
            bool first = i % War.PerSquad < 5; float2 basis = q.order == Order.RushFirst && !first ? q.old : q.at; if (any(basis != m.basis)) Settle(ref m, i, q, basis); m.goal = m.spot;
            if (m.held == 1) { if (all(m.order == q.at)) m.goal = m.pos; else m.held = 0; }      // 길이 막혀 멈춘 사람은 다음 명령까지 그 자리에서 싸운다
            float2 to = m.goal - m.pos; float far = length(to); m.moving = (byte)(far > (m.cover != -1 ? m.moving == 1 ? .30f : .9f : m.moving == 1 ? .6f : 2.1f) ? 1 : 0); m.low = (byte)(m.cover != -1 && m.moving == 0 && m.held == 0 ? 1 : 0);
            if (time < m.halt || m.moving == 1 && Meet(ref m, ref q, i, to / max(far, .01f), far)) { Stand(ref m, i); men[i] = m; return; }
            if (m.moving == 1)
            {
                bool danger = q.foeDistance < 170f; m.want = (q.mate == 1 ? (far > 9f ? 5.4f : 3.5f) : far > 45f ? 4.5f : danger ? 3.6f : 2.7f) * m.stride; if (time < q.wary && town && far < 40f && !charge) m.want = min(m.want, 2.6f); m.kneel = 0; if (m.target != War.Me) m.target = -1; m.quiet = 0;
                // 적이 앞에 있는데 짧게 물러날 때는 등을 돌리지 않는다
                float2 front = Danger(m, q, m.pos); if (danger && q.order != Order.Back && far < (m.back == 1 ? 11f : 9f) && dot(to, front) < -.25f * far) { m.back = 1; m.want = 1.45f; m.face = atan2(front.x, front.y); } else m.back = 0; m.think = min(m.think, time + .5f);
            }
            else
            {
                m.want = 0; m.back = 0; bool scared = time < m.fear, up = !scared;
                if (m.low == 1 && q.foeDistance < 200f && !over)
                {
                    // 내밀고 쏘기와 숨기를 번갈아 한다. 적의 방향이 크게 바뀌면 물건의 반대쪽으로 돌아간다
                    if (time > m.hide) { m.peek = time + rng.NextFloat(1.5f, 3.4f); m.hide = m.peek + rng.NextFloat(1.0f, 2.9f); if (m.cover >= 0) { float2 danger = Danger(m, q, m.pos); if (dot(danger, m.face0) < .72f) { m.face0 = danger; m.spot = Behind(covers[m.cover], danger); } } }
                    if (scared) { m.peek = min(m.peek, time); m.hide = max(m.hide, m.fear + .5f + m.nerve * 1.6f); }      // 총알이 스치면 잠잠해질 때까지 나오지 않는다
                    up = up && time < m.peek; m.kneel = (byte)(up ? 0 : 1);
                }
                else if (over || q.foeDistance > 240f && q.mate == 0) m.kneel = 0;
                else if (q.mate == 1) m.kneel = (byte)(lowly && q.sent == 0 && Level(m) ? 2 : scared || m.nerve < .72f ? 1 : 0);                    // 3분대는 플레이어가 엎드리면 함께 엎드린다
                else m.kneel = (byte)(time > m.sit && (Cast.Heavy(m.kind) || scared || m.nerve > .36f) && Level(m) ? 2 : m.nerve < .84f ? 1 : 0);      // 가릴 것이 없으면 엎드려 쏜다
                bool knows = m.team == 1 && seen && time < q.alarm && m.target != War.Me && up && distance(m.pos, player.xz) < 100f; if (knows && rng.NextFloat() < .02f) { m.target = War.Me; m.think = time + rng.NextFloat(1f, 2.4f); }
                if (over) m.target = -1; else if (time > m.think && m.target != War.Me) { m.think = time + rng.NextFloat(1.3f, 3.4f); m.target = Pick(m, q); if (m.target < 0) { if (m.kneel == 2) { m.sit = time + rng.NextFloat(5f, 9f); m.think = time + .7f; } else m.think = time + rng.NextFloat(.5f, 1.3f); q.blind++; squads[m.squad] = q; } }
                if (m.target == War.Me) { float2 d = player.xz - m.pos; m.face = atan2(d.x, d.y); if (time > m.think) m.target = -1; }
                else if (m.target >= 0)
                {
                    var t = men[m.target];
                    if (t.alive == 0) { m.target = -1; m.think = time + rng.NextFloat(.2f, .9f); }
                    else { float2 d = t.pos - m.pos; m.face = atan2(d.x, d.y); if (up && !hush && time >= m.next && abs(War.Turn(m.yaw, m.face)) < .14f) Fire(ref m, t, i); }
                }
                else if (q.order != Order.March) { float2 toward = Danger(m, q, m.pos); m.face = atan2(toward.x, toward.y) + sin(floor(time / (3.5f + m.nerve * 3f) + m.nerve * 9f) * 12.9f + i) * .42f; }      // 몇 초마다 옆을 살핀다
            }
            men[i] = m;
        }

        // ---------------------------------------------------------------- 가는 길에 마주침
        /// 걷다가 적을 보면 그 자리에 멈춰 싸운다. 시가지의 모퉁이에서는 멈춰서 내다본 다음 나아간다
        bool Meet(ref Man m, ref Squad q, int i, float2 dir, float far)
        {
            if (over || hush || time < m.look || q.order == Order.Back || m.lift > 0f || m.back == 1 || q.mate == 1 && far > 13f) return false; m.look = time + rng.NextFloat(.2f, .45f); if (See(ref m, ref q, i)) return true;
            bool wary = time < q.wary; if (!town || time < m.bend || q.foeDistance > 130f || charge && m.team == 0 || !wary && m.nerve > .7f) return false;
            // 벽을 따라 걷는데 앞에서 그 벽이 끝난다
            float d = Field.Wall(wall, m.pos, out float2 n); if (d > 2.6f || abs(dot(dir, n)) > .8f) return false; float2 along = normalizesafe(dir - n * dot(dir, n)); float deep = d + 1.1f; if (Field.At(wall, m.pos - n * deep) > .5f || Field.At(wall, m.pos + along * 2f - n * deep) < 1f) return false;
            m.bend = time + rng.NextFloat(6f, 10f); m.glimpse = time; m.halt = time + (wary ? 3.1f : 2.2f); m.nook = m.pos; m.edge = m.pos + along * 1.7f; float2 round = normalizesafe(along * .55f - n); m.toward = atan2(round.x, round.y); m.look = time + .5f; m.target = -1; return true;
        }
        /// 가까이에서 마주친 적이 보이는가. 보이면 멈춰 싸울 시간을 정한다
        bool See(ref Man m, ref Squad q, int i)
        {
            float2 look = float2(sin(m.yaw), cos(m.yaw)), d = player.xz - m.pos; float l = length(d); int found = -1;
            if (m.team == 1 && seen && l < (lowly ? 13f : 44f) * (1f - .4f * saturate(dusk)) && l > .1f && (l < 9f || dot(d / l, look) > .3f) && War.Open(sight, town, Eye(m, 1.5f), player) && !Walled(m.pos, player.xz)) { found = War.Me; q.alarm = max(q.alarm, time + 6f); squads[m.squad] = q; }
            else { found = Pick(m, q); if (found >= 0 && distance(men[found].pos, m.pos) > (charge && m.team == 0 ? 22f : town ? 40f : 34f)) found = -1; }
            if (found == -1) return false; m.target = found; m.glimpse = 0; m.halt = time + rng.NextFloat(2.4f, 4.6f); m.look = m.halt + (q.order == Order.Fight ? 1f : 2.4f); m.next = max(m.next, time + .2f + .35f * m.nerve); return true;
        }
        void Stand(ref Man m, int i)
        {
            m.low = 0; m.back = 0;
            if (m.glimpse > 0f)
            {
                // 모퉁이: 한 걸음 내밀어 보고, 숨었다가, 다시 나온다
                float t = time - m.glimpse, all = m.halt - m.glimpse; float2 to = t > .35f && t < all * .52f ? m.edge : m.nook; m.goal = to; m.face = m.toward; m.kneel = 0; m.moving = (byte)(distance(m.pos, to) > .18f ? 1 : 0); m.back = m.moving; m.want = m.moving == 1 ? 1.5f : 0f; if (time > m.look) { m.look = time + .2f; var q = squads[m.squad]; if (!See(ref m, ref q, i)) m.look = max(m.look, time + .2f); } return;
            }
            m.moving = 0; m.want = 0; m.goal = m.pos; bool scared = time < m.fear; m.kneel = (byte)(scared || m.nerve < .6f ? 1 : 0);
            if (m.target == War.Me) { float2 d = player.xz - m.pos; m.face = atan2(d.x, d.y); m.think = m.halt; }
            else if (m.target >= 0) { var t = men[m.target]; if (t.alive == 0) { m.target = -1; m.halt = min(m.halt, time + rng.NextFloat(.4f, 1f)); } else { float2 d = t.pos - m.pos; m.face = atan2(d.x, d.y); if (!scared && !hush && time >= m.next && abs(War.Turn(m.yaw, m.face)) < .14f) Fire(ref m, t, i); } }
        }

        float3 Eye(in Man m, float up) => float3(m.pos.x, War.Height(h, m.pos) + m.lift + up, m.pos.y);

        int Pick(in Man m, in Squad q)
        {
            float3 eye = Eye(m, Tall.Eye(m.kneel)); float2 look = float2(sin(m.yaw), cos(m.yaw));
            for (int a = 0; a < 7; a++)
            {
                int j; bool shown = a == 0; if (shown) { j = men[m.squad * War.PerSquad + rng.NextInt(War.PerSquad)].target; if (j < 0) continue; } else { int s = a < 5 ? q.foe : q.foe2; if (s < 0) continue; j = s * War.PerSquad + rng.NextInt(War.PerSquad); } var t = men[j];      // 첫 번은 옆 사람이 가리키는 적
                float2 way = t.pos - m.pos; float l = length(way); if (t.alive == 0 || l > reach || l < .1f) continue; bool loud = t.quiet > time - 1.5f;
                // 사람의 눈: 앞쪽 120도, 가까우면 옆까지. 멀거나 낮거나 숨어 있으면 놓치고, 쏘거나 뛰면 눈에 띈다
                if (!shown) { float c = dot(way / l, look); if (c < (l < 22f ? -.1f : .5f) && !(loud && l < 60f)) continue; float see = 2.2f * exp(-l * (1f + dusk) / 75f) * (t.kneel == 2 ? .4f : t.kneel == 1 ? .65f : 1f) * (t.low == 1 ? .7f : 1f) * (t.moving == 1 ? 1.6f : 1f) * (loud ? 2.4f : 1f); if (rng.NextFloat() > see) continue; } if (War.Open(sight, town, eye, Eye(t, Tall.Seen(t.kneel))) && !Walled(m.pos, t.pos)) return j;
            }
            return -1;
        }

        /// 건물이 사이를 막고 있는가
        bool Walled(float2 a, float2 b) { float2 d = b - a; float l = max(dot(d, d), .01f); for (int k = 0; k < walls.Length; k++) if (distance(walls[k].xy, a + d * saturate(dot(walls[k].xy - a, d) / l)) < walls[k].z * .7f) return true; return false; }

        void Fire(ref Man m, in Man t, int me)
        {
            float3 local = m.team == 0 ? (m.kneel == 2 ? proneA : m.kneel == 1 ? kneelA : muzzleA) : (m.kneel == 2 ? proneB : m.kneel == 1 ? kneelB : muzzleB); bool heavy = Cast.Heavy(m.kind); sincos(m.yaw, out float s, out float c);
            float3 from = Eye(m, local.y) + float3(c * local.x + s * local.z, 0, -s * local.x + c * local.z), aim = Eye(t, Tall.Chest(t.kneel)); float range = distance(aim, from);
            float chance = lethal * (squads[m.squad].mate == 1 ? 5f : 1f) * exp(-range / 95f) * (t.low == 1 ? (t.kneel >= 1 ? .05f : .55f) : t.kneel == 2 ? .30f : t.kneel == 1 ? .5f : 1f) * (t.speed > 2f ? .7f : 1f); bool hit = rng.NextFloat() < chance; float3 to = aim;
            if (!hit) { float2 off = (rng.NextFloat2() + rng.NextFloat2() - 1f) * (.010f * range + .35f); float3 dir = normalize(aim + float3(off.x * c, off.y * .8f + .15f, -off.x * s) - from); to = from + dir * 260f; for (float d = range * .8f; d < 260f; d += 7f) { float3 p = from + dir * d; if (War.Height(sight, p.xz) > p.y) { to = p; break; } } }
            m.burst--; shots.Add(new Shot { from = from, to = to, time = time, kind = m.team + (m.burst % 4 == 1 ? 2 : 0) }); m.quiet = time + .16f;
            if (m.burst == 0 || m.burst > 30) { m.burst = (byte)(heavy ? rng.NextInt(7, 15) : rng.NextInt(3, 7)); m.next = time + rng.NextFloat(heavy ? .9f : 1.2f, heavy ? 2.6f : 3.8f); } else m.next = time + (heavy ? .085f : .1f);
            if (!hit && t.guard < 2 && t.moving == 0 && rng.NextFloat() < (heavy ? .34f : .16f)) { var scared = men[m.target]; scared.fear = max(scared.fear, time + rng.NextFloat(.5f, 1.5f)); men[m.target] = scared; }       // 스친 총알에 고개를 숙인다
            if (hit) Hurt(m.target, normalize(to - from), rng.NextFloat(.5f, 1.4f), me);
        }

        void Hurt(int j, float3 dir, float amount, int by)
        {
            var t = men[j]; if (t.alive == 0 || (t.guard & 1) != 0) return; t.hp -= amount; if (t.hp > 0) { men[j] = t; return; }
            men[j] = Fell(ref t, dir.xz, time, rng.NextFloat(14f, 26f), rng.NextFloat(), by, deaths, score);
        }

        /// 쓰러뜨린다. 맞은 쪽과 자세에 맞는 쓰러짐을 고른다
        public static Man Fell(ref Man t, float2 dir, float time, float wait, float dice, int by, NativeList<Death> deaths, NativeArray<int> score)
        {
            float side = sin(War.Turn(t.yaw, atan2(dir.x, dir.y))); byte clip = (byte)(t.kneel == 2 && t.speed < 1f ? Clip.FallProne : t.speed > 2f ? (dice < .5f ? Clip.FallRunA : Clip.FallRunB) : t.kneel == 1 ? (dice < .5f ? Clip.FallKneelA : Clip.FallKneelB) : side > .4f ? Clip.FallLeft : side < -.4f ? Clip.FallRight : Clip.FallFront);
            deaths.Add(new Death { pos = t.pos, yaw = t.yaw, tint = t.tint, phase = t.phase, time = time, team = t.team, clip = clip, was = t.clip, by = by, kind = t.kind, size = t.size, lift = t.lift }); score[2 + t.team]++; t.alive = 0; t.hp = 0; t.until = time + wait; t.target = -1; t.speed = 0; return t;
        }
    }

    /// <summary>한 장면의 움직임: 걷기, 서로 비키기, 장애물 돌아가기, 동작 고르기.</summary>
    [BurstCompile]
    public struct Step : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<Man> men; [ReadOnly] public NativeArray<Man> before; [ReadOnly] public NativeArray<int> cellStart, cellItems; [ReadOnly] public NativeArray<int4> clips; [ReadOnly] public NativeArray<float3> obstacles; [ReadOnly] public NativeParallelMultiHashMap<int, int> near; [ReadOnly] public NativeArray<Squad> squads;
        public float3 deck; public float dt, time; public bool detour; public float2 me; [ReadOnly] public NativeArray<float3> hulls; [ReadOnly] public NativeArray<float> wall;

        public void Execute(int i)
        {
            var m = men[i]; if (m.alive == 0) return;
            float2 to = m.goal - m.pos; float far = length(to); float2 dir = far > .01f ? to / far : 0, push = 0; int2 c = clamp((int2)floor(m.pos / War.GridSize) + War.Grid / 2, 1, War.Grid - 2);
            bool touch = false; { float2 d = m.pos - me; float l = length(d); if (l < 1.3f && l > .001f) push += d / l * (1.3f - l) * 3f; }
            for (int z = c.y - 1; z <= c.y + 1; z++) for (int x = c.x - 1; x <= c.x + 1; x++)
            {
                int cell = z * War.Grid + x; for (int k = cellStart[cell]; k < cellStart[cell + 1]; k++) { int j = cellItems[k]; if (j == i || j < 0) continue; float2 d = m.pos - before[j].pos; float l = length(d); if (l < 1.25f && l > .001f) push += d / l * (1.25f - l); }
                if (near.TryGetFirstValue(cell, out int o, out var it)) do { float3 b = obstacles[o]; float2 d = m.pos - b.xy; float l = length(d), r = b.z + .45f; if (l < r + 1.3f && l > .001f) { float2 n = d / l; bool bars = dot(dir, n) < 0 && -dot(d, dir) < far + .15f; float2 side = float2(-n.y, n.x) * (dot(float2(-n.y, n.x), dir) < 0 ? -1 : 1); if (detour && bars) { touch = true; if (m.way == 0) m.way = dot(float2(-n.y, n.x), dir) < 0 ? -1 : 1; side = float2(-n.y, n.x) * m.way; } if (l < r) push += n * (r - l) * 9f; if (bars) dir = normalizesafe(lerp(dir, side, saturate((r + 1.3f - l) / 1.3f))); } } while (near.TryGetNextValue(out o, ref it));
            }
            for (int o = 0; o < hulls.Length; o++) { float3 b = hulls[o]; float2 d = m.pos - b.xy; float l = length(d), r = b.z + .5f; if (l > r + 1.6f || l < .001f) continue; float2 n = d / l; if (l < r) push += n * (r - l) * 9f; if (dot(dir, n) < 0) { touch = true; float2 side = float2(-n.y, n.x); if (m.way == 0) m.way = dot(side, dir) < 0 ? -1 : 1; dir = normalizesafe(lerp(dir, side * m.way, saturate((r + 1.6f - l) / 1.6f))); } }
            if (wall.Length > 0)
            {
                // 건물: 벽에 닿기 전에 벽을 따라 돌고, 벽 안으로는 들어가지 않는다
                float d = Field.Wall(wall, m.pos, out float2 n); if (d < .55f) push += n * (.55f - d) * 9f; if (d < 2.4f && m.moving == 1 && dot(dir, n) < 0f) { float2 side = float2(-n.y, n.x); touch = true; if (m.way == 0) m.way = dot(side, dir) < 0 ? -1 : 1; dir = normalizesafe(lerp(dir, side * m.way, saturate((2.4f - d) / 1.7f)), side * m.way); }
            }
            m.speed = m.speed < m.want ? min(m.want, m.speed + 7f * dt) : max(m.want, m.speed - 11f * dt); float2 v = dir * min(m.speed, far / max(dt, .001f)); if (m.moving == 1 || lengthsq(push) > .09f) v += push * 2.4f;
            float2 from = m.pos; if (m.lift <= 0f && (m.guard & 2) == 0) { m.pos = clamp(m.pos + v * dt, -330f, 330f); if (deck.x > 0f && m.pos.y > deck.y && m.pos.y < deck.z) m.pos.x = abs(from.x) < deck.x + 1.6f ? clamp(m.pos.x, .45f - deck.x, deck.x - .45f) : m.pos.x < 0f ? min(m.pos.x, -deck.x - 3.2f) : max(m.pos.x, deck.x + 3.2f); }
            if (detour && m.moving == 1)
            {
                // 한쪽으로 끝까지 돌아가되, 나아가지 못하면 뛰기를 멈추고 자리를 잡는다
                if (!touch) m.way = 0; if (distance(m.aim, m.goal) > .5f) { m.aim = m.goal; m.best = far; m.since = time; } if (far < m.best - .4f) { m.best = far; m.since = time; }
                m.slow = distance(from, m.pos) < .35f * m.speed * dt ? m.slow + dt : max(0f, m.slow - 2f * dt); if (m.slow > .45f || time - m.since > 3.5f) { m.held = 1; m.order = squads[m.squad].at; m.slow = 0; m.moving = 0; m.want = 0; }
            }
            else m.slow = 0; if (m.moving == 1 && m.back == 0 && lengthsq(v) > .2f) m.face = atan2(v.x, v.y);
            float turn = (m.moving == 1 && m.back == 0 ? 6.5f : 3.6f) * dt; m.yaw += clamp(War.Turn(m.yaw, m.face), -turn, turn);

            bool danger = squads[m.squad].foeDistance < 170f; int clip;
            if (m.speed > 4.05f) clip = Clip.Run; else if (m.speed > 2.9f) clip = danger ? Clip.Dash : Clip.Jog; else if (m.speed > 2.0f) clip = Clip.Jog; else if (m.speed > .35f) clip = m.back == 1 ? Clip.Press : Clip.Walk;
            else clip = time < m.toss ? Clip.Throw : m.kneel == 2 ? (time < m.quiet ? Clip.ProneFire : Clip.Prone) : m.kneel == 1 ? (time < m.quiet ? Clip.KneelFire : Clip.Kneel) : time < m.quiet ? Clip.Fire : danger ? Clip.Aim : Clip.Idle;
            bool lying = clip == Clip.Prone || clip == Clip.ProneFire; if (clip != m.clip) { var was = clips[m.clip]; bool gait = m.clip >= Clip.Walk && m.clip <= Clip.Press && clip >= Clip.Walk && clip <= Clip.Press; m.last = was.x + min((int)(m.phase * was.y), was.y - 1); m.fade = 1; m.clip = (byte)clip; if (!gait) m.phase = clip == Clip.Throw ? 0 : frac(m.nerve * 7.3f + m.tint); }
            float rate = clip == Clip.Walk || clip == Clip.Press ? m.speed / 1.38f : clip == Clip.Run ? m.speed / 2.62f : clip == Clip.Jog || clip == Clip.Dash ? m.speed / 2.267f      /* 구운 동작의 보폭: FigureAnimator.Cycle */ : 1f / asfloat(clips[clip].w); m.phase = clip == Clip.Throw ? min(m.phase + rate * dt, .999f) : frac(m.phase + (m.back == 1 && clip == Clip.Press ? 1f - frac(rate * dt) : rate * dt)); m.fade = max(0, m.fade - dt * (lying && m.fade > 0 ? 2.6f : clip >= Clip.Aim ? 3.6f : 5.5f)); men[i] = m;
        }
    }
}
