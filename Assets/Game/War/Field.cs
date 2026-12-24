using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 전장의 땅 1 km. 1 m 간격의 높이표 하나로 보이는 모양, 충돌, 병사의 발밑, 시야를 모두 정한다.
    /// 가운데는 논과 폐허가 있는 골짜기, 남쪽과 북쪽은 양편의 능선, 바깥은 산이다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class Field : MonoBehaviour
    {
        public const int Size = 1024, Side = Size + 1, Chunk = 64;
        const float Bottom = -20f, Range = 200f;
        public static Field I { get; private set; }

        public Material ground;
        public enum Map : byte { Valley, Pass, City, River }
        [Tooltip("어느 전장의 땅인가")] public Map map;
        /// <summary>건물 한 채: 가운데 (x, z), 반 크기 (x, z), 도는 각(도), 땅에서 지붕까지의 높이</summary>
        [System.Serializable] public struct House { public Vector2 at, half; public float yaw, tall; }
        [Tooltip("총알과 눈길을 막고 병사가 돌아가는 건물")] public House[] houses = new House[0]; [Tooltip("숨을 구덩이 (x, z, 반지름)")] public Vector3[] pits = new Vector3[0]; [Tooltip("풀이 나지 않는 바닥 (x, z, 반 너비, 반 길이)")] public Vector4 bare;
        /// <summary>건물의 지붕까지 더한 높이표. 눈길과 총알이 막히는지 볼 때 쓴다.</summary>
        public NativeArray<float> sight;
        /// <summary>1 m마다 가장 가까운 건물까지의 거리. 안쪽은 음수, 멀면 Far. 건물이 없는 전장에서는 길이가 0이다.</summary>
        public NativeArray<float> wall; public const float Far = 12f; public bool Town => wall.Length > 0;
        public NativeArray<float> heights;
        /// <summary>땅의 종류 (풀, 길, 그을음, 젖음). 1 m에 하나.</summary>
        public NativeArray<Color32> kinds;
        /// <summary>벼가 서 있는 논이면 255.</summary>
        public NativeArray<byte> rice;
        /// <summary>높이(m)를 그대로 담은 그림. 땅에 붙는 그림자가 읽는다.</summary>
        public Texture2D HeightMap { get; private set; }

        /// <summary>포탄 자국 (x, z, 반지름). 병사가 숨을 자리로 쓴다.</summary>
        public float3[] Pits { get; private set; }

        void Awake()
        {
            I = this; Shader.SetGlobalFloat("_Stony", map == Map.Pass ? 1f : 0f); Shader.SetGlobalVector("_TownWave", map == Map.City ? new Vector4(1.1f, .7f) : Vector4.zero); Shader.SetGlobalVector("_Span", map == Map.River ? new Vector4(River.Hole, River.From, River.To, 1f) : Vector4.zero); heights = Make(map, pits, Allocator.Persistent, out var craters); Raise();
            HeightMap = new Texture2D(Side, Side, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "높이" }; HeightMap.SetPixelData(heights, 0); HeightMap.Apply(false, true);
            Pits = craters.ToArray(); Paint(craters); Solid(); Build(); craters.Dispose();
        }
        void OnDestroy() { if (heights.IsCreated) heights.Dispose(); if (kinds.IsCreated) kinds.Dispose(); if (rice.IsCreated) rice.Dispose(); if (sight.IsCreated) sight.Dispose(); if (wall.IsCreated) wall.Dispose(); if (I == this) I = null; }

        // ---------------------------------------------------------------- 건물
        /// 지붕의 높이와 벽까지의 거리를 1 m 칸에 적는다
        void Raise()
        {
            sight = new NativeArray<float>(heights, Allocator.Persistent); wall = new NativeArray<float>(houses.Length > 0 ? Side * Side : 0, Allocator.Persistent); if (houses.Length == 0) return;
            var list = new NativeArray<float4>(houses.Length * 2, Allocator.TempJob); for (int i = 0; i < houses.Length; i++) { var b = houses[i]; list[i * 2] = float4(b.at.x, b.at.y, b.half.x, b.half.y); list[i * 2 + 1] = float4(radians(b.yaw), b.tall, At(heights, b.at), 0); } new Stand { list = list, sight = sight, wall = wall }.Run(); list.Dispose();
        }
        [BurstCompile] struct Stand : IJob
        {
            [ReadOnly] public NativeArray<float4> list; public NativeArray<float> sight, wall;
            public void Execute()
            {
                for (int i = 0; i < wall.Length; i++) wall[i] = Far;
                for (int k = 0; k < list.Length; k += 2)
                {
                    float4 b = list[k], c = list[k + 1]; float r = length(b.zw) + Far; int2 lo = max((int2)floor(b.xy - r) + Size / 2, 0), hi = min((int2)ceil(b.xy + r) + Size / 2, Size);
                    for (int z = lo.y; z <= hi.y; z++) for (int x = lo.x; x <= hi.x; x++) { int i = z * Side + x; float d = Box(float2(x, z) - Size / 2, b, c.x); if (d < wall[i]) wall[i] = d; if (d < .25f) sight[i] = max(sight[i], c.z + c.y); }
                }
            }
        }
        /// 돌려 놓은 네모까지의 거리. 안쪽은 음수
        static float Box(float2 p, float4 b, float yaw) { p -= b.xy; sincos(yaw, out float s, out float c); float2 q = abs(float2(p.x * c - p.y * s, p.x * s + p.y * c)) - b.zw; return length(max(q, 0f)) + min(max(q.x, q.y), 0f); }
        /// <summary>벽에서 떨어진 거리와 벽에서 멀어지는 쪽</summary>
        public static float Wall(in NativeArray<float> w, float2 p, out float2 away) { float e = At(w, p + float2(1f, 0)) - At(w, p - float2(1f, 0)), n = At(w, p + float2(0, 1f)) - At(w, p - float2(0, 1f)); away = normalizesafe(float2(e, n), float2(1, 0)); return At(w, p); }
        /// <summary>건물 안이나 벽에 붙은 자리를 가까운 바깥으로 옮긴다.</summary>
        public static float2 Free(in NativeArray<float> w, float2 p, float room) { for (int k = 0; k < 8; k++) { float d = Wall(w, p, out float2 away); if (d >= room - .02f) break; p += away * (room - d + .02f); } return p; }
        public Vector2 Free(Vector2 p, float room) => Town ? (Vector2)Free(wall, p, room) : p;
        /// <summary>두 자리 사이를 땅과 건물이 막지 않는가</summary>
        public bool Sees(Vector3 a, Vector3 b) => War.Open(sight, Town, a, b);

        // ---------------------------------------------------------------- 높이
        /// <summary>땅의 높이표와 포탄 자국(x, z, 반지름)을 만든다. 언제 불러도 같은 땅이 나온다.</summary>
        public static NativeArray<float> Make(Map map, Vector3[] pits, Allocator allocator, out NativeArray<float3> craters)
        {
            if (map != Map.Valley)
            {
                var y = new NativeArray<float>(Side * Side, allocator); if (map == Map.Pass) new Ridge.Hill { h = y, side = Side, size = Size }.Schedule(Side * Side, 2048).Complete(); craters = new NativeArray<float3>(pits.Length, Allocator.TempJob); for (int i = 0; i < pits.Length; i++) craters[i] = pits[i];
                if (map == Map.City) new Streets { h = y }.Schedule(Side * Side, 2048).Complete(); if (map == Map.River) new River.Shape { h = y, side = Side, size = Size }.Schedule(Side * Side, 2048).Complete(); new Dig { h = y, craters = craters }.Run(); return y;
            }
            var h = new NativeArray<float>(Side * Side, allocator); var marks = new NativeArray<float3>(330 + 190, Allocator.TempJob); var rng = new Unity.Mathematics.Random(77);
            for (int i = 0; i < 330; i++) marks[i] = new float3(rng.NextFloat(-1, 1) * lerp(150f, 300f, rng.NextFloat()), (rng.NextFloat(-1, 1) + rng.NextFloat(-1, 1)) * 85f, lerp(1.1f, 4.2f, pow(rng.NextFloat(), 2.2f)));
            // 양편이 버티는 줄을 따라 한두 사람이 숨을 만한 구덩이가 더 있다
            for (int i = 330; i < marks.Length; i++) for (int tries = 0; tries < 30; tries++)
            {
                float side = rng.NextFloat(); float2 p = new float2(rng.NextFloat(-215f, 215f), side < .30f ? rng.NextFloat(-104f, -48f) : side < .62f ? rng.NextFloat(4f, 46f) : side < .88f ? rng.NextFloat(60f, 104f) : rng.NextFloat(-46f, -18f)); if (Trench(p) < 6f || distance(p, new float2(34, 54)) < 12f || distance(p, Yard) < 24f || abs(p.x - Road(p.y).x) < 6f || length((p - new float2(98, 6)) / new float2(48, 52)) < 1f) continue;
                bool alone = true; for (int k = 0; k < i && alone; k++) alone = distance(marks[k].xy, p) > marks[k].z + 3.6f; if (!alone) continue; marks[i] = new float3(p, rng.NextFloat(1.9f, 2.5f)); break;
            }
            new Shape { h = h }.Schedule(Side * Side, 2048).Complete(); new Dig { h = h, craters = marks }.Run(); craters = marks; return h;
        }

        /// <summary>논이면 1에 가깝다. 칸의 한가운데, 두렁까지의 거리, 칸마다 다른 값(0~1)도 알려 준다.</summary>
        public static float Paddy(float2 p, out float2 mid, out float rim, out float dice)
        {
            const float L = 43f, W = 24f; float2 q = float2(p.x * .978f + p.y * .208f, -p.x * .208f + p.y * .978f); float row = floor(q.y / W), shift = frac(sin(row * 12.99f) * 437.6f) * 40f; float2 cell = float2(floor((q.x + shift) / L), row), local = float2(q.x + shift - cell.x * L, q.y - row * W);
            mid = float2((cell.x + .5f) * L - shift, (cell.y + .5f) * W); mid = float2(mid.x * .978f - mid.y * .208f, mid.x * .208f + mid.y * .978f); rim = min(min(local.x, L - local.x), min(local.y, W - local.y)); dice = frac(sin(dot(cell, float2(127.1f, 311.7f))) * 4375.85f);
            float2 village = (p - float2(98f, 6f)) / float2(52f, 58f); return smoothstep(1f, .80f, max(abs(p.x + 60f) / 246f, abs(p.y) / 108f) + .08f * noise.snoise(p / 60f + 2.2f)) * smoothstep(.75f, 1.05f, length(village));
        }

        // ---------------------------------------------------------------- 교통호와 지휘소 터
        /// <summary>지휘소 마당의 한가운데 (x, z)</summary>
        public static readonly float2 Yard = new float2(22, 138);
        static float Along(float2 p, float2 a, float2 b) { float2 d = b - a; return distance(p, a + d * saturate(dot(p - a, d) / dot(d, d))); }
        static readonly float2[] lines = { new(-96, -9), new(-66, -14), new(-66, -14), new(-40, -9), new(-40, -9), new(-14, -14), new(-14, -14), new(12, -9), new(12, -9), new(34, -13), new(-14, -14), new(-19, 4), new(-19, 4), new(-7, 18), new(-7, 18), new(-12, 34), new(-66, -14), new(-72, 6), new(-72, 6), new(-62, 22) };
        /// <summary>교통호를 따라 한 사람씩 설 자리</summary>
        public static System.Collections.Generic.IEnumerable<float2> Trenches(float gap) { for (int k = 0; k < lines.Length; k += 2) { float l = distance(lines[k], lines[k + 1]); for (float d = gap * .5f; d < l; d += gap) yield return lerp(lines[k], lines[k + 1], d / l); } }
        /// <summary>교통호의 한가운데 줄에서 떨어진 거리. 앞쪽은 동서로 꺾이며 이어지고, 두 갈래가 북쪽으로 올라간다.</summary>
        public static float Trench(float2 p)
        {
            if (abs(p.x + 28f) > 90f || p.y < -40f || p.y > 58f) return 99f; float d = 99f;
            d = min(d, Along(p, float2(-96, -9), float2(-66, -14))); d = min(d, Along(p, float2(-66, -14), float2(-40, -9))); d = min(d, Along(p, float2(-40, -9), float2(-14, -14))); d = min(d, Along(p, float2(-14, -14), float2(12, -9))); d = min(d, Along(p, float2(12, -9), float2(34, -13)));
            d = min(d, Along(p, float2(-14, -14), float2(-19, 4))); d = min(d, Along(p, float2(-19, 4), float2(-7, 18))); d = min(d, Along(p, float2(-7, 18), float2(-12, 34)));
            d = min(d, Along(p, float2(-66, -14), float2(-72, 6))); return min(d, Along(p, float2(-72, 6), float2(-62, 22)));
        }

        /// <summary>교통호가 있는 전장에서 가장 가까운 교통호까지의 거리. 없으면 99</summary>
        public float Dug(float2 p) => map == Map.Valley ? Trench(p) : map == Map.Pass ? Ridge.Trench(p) : 99f;
        public static float2 Road(float z) => new float2(38f + 26f * sin(z * .011f + .6f) + 9f * sin(z * .031f), z);

        [BurstCompile] struct Shape : IJobParallelFor
        {
            [WriteOnly] public NativeArray<float> h;
            static float N(float2 p, float size, float2 shift) => noise.snoise(p / size + shift);
            static float Bump(float x, float width) => exp(-(x / width) * (x / width));
            /// 등성이가 뾰족하지 않게 둥글린 산줄기
            static float Crest(float n, float round) => 1f - sqrt(n * n + round);
            static float Base(float2 p)
            {
                float open = smoothstep(165f, 80f, abs(p.y));                                                // 골짜기 바닥은 거의 평평하다
                float y = N(p, 270, 3.1f) * lerp(3f, 1.5f, open) + N(p, 95, 7.7f) * lerp(1.3f, .42f, open) + N(p, 31, 1.3f) * lerp(.40f, .13f, open);
                float bend = 26f * N(float2(p.x, 0), 190, 11.3f);
                y += (12.5f + 3.5f * N(p, 120, 21.7f)) * Bump(p.y + 172f + bend, 44f) + (14.5f + 4f * N(p, 110, 31.1f)) * Bump(p.y - 190f + bend, 48f);          // 양편의 능선
                float outside = length(max(abs(p) - float2(318f, 296f), 0f)); float2 w = p + 36f * float2(N(p, 240, 5.5f), N(p, 240, 15.5f));
                return y + smoothstep(0f, 215f, outside) * (26f + 66f * Crest(N(w, 330, 2.5f), .05f) + 22f * Crest(N(w, 150, 8.1f), .07f) + 5f * N(w, 64, 9.1f));
            }
            public void Execute(int i)
            {
                float2 p = float2(i % Side, i / Side) - Size / 2; float y = Base(p);
                // 논: 평평한 칸과 둘레의 낮은 두렁
                float paddy = Paddy(p, out float2 mid, out float rim, out _); float flat = round(Base(mid) / .26f) * .26f - .10f + .33f * exp(-rim * rim / 1.1f) + .03f * N(p, 5f, 0);
                y = lerp(y, flat, paddy);
                // 길: 주위보다 조금 낮고 평평하다
                float away = abs(p.x - Road(p.y).x); float2 r = Road(p.y); y = lerp(y, Base(r) + .12f, smoothstep(6.5f, 2.6f, away) * step(abs(p.y), 420f));
                // 지휘소 마당은 고르고, 교통호는 가슴 높이로 파여 양옆에 흙이 쌓였다
                y = lerp(y, Base(Yard), smoothstep(30f, 17f, distance(p, Yard)) * smoothstep(3f, 7f, away));
                float dug = Trench(p); y += dug > 6f ? 0f : -1.12f * smoothstep(2.25f, .75f, dug) + .17f * exp(-(dug - 3.1f) * (dug - 3.1f) / .55f);
                h[i] = y + .055f * N(p, 3.7f, 4.4f) * (1f - paddy);
            }
        }

        [BurstCompile] struct Dig : IJob
        {
            public NativeArray<float> h; [ReadOnly] public NativeArray<float3> craters;
            public void Execute()
            {
                foreach (var c in craters)
                {
                    if (c.z <= 0) continue;
                    int2 lo = (int2)floor(c.xy - c.z * 1.9f) + Size / 2, hi = (int2)ceil(c.xy + c.z * 1.9f) + Size / 2;
                    for (int z = max(lo.y, 0); z <= min(hi.y, Size); z++) for (int x = max(lo.x, 0); x <= min(hi.x, Size); x++)
                    {
                        float d = distance(float2(x, z) - Size / 2, c.xy) / c.z; if (d > 1.9f) continue;
                        h[z * Side + x] += d < 1f ? c.z * (-.40f * (1f - d * d) + .10f * d * d) : c.z * .10f * smoothstep(1.9f, 1f, d);      // 움푹 파이고 둘레가 솟는다
                    }
                }
            }
        }

        public static float At(NativeArray<float> h, float2 p)
        {
            p = clamp(p + Size / 2, 0f, Size - .001f); int2 c = (int2)p; float2 f = p - c; int i = c.y * Side + c.x;
            return lerp(lerp(h[i], h[i + 1], f.x), lerp(h[i + Side], h[i + Side + 1], f.x), f.y);
        }
        public float Height(Vector3 p) => At(heights, float2(p.x, p.z));
        public Vector3 On(float x, float z, float up = 0) => new Vector3(x, At(heights, float2(x, z)) + up, z);

        // ---------------------------------------------------------------- 땅의 종류
        void Paint(NativeArray<float3> craters)
        {
            const int N = 1024; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, name = "땅의 종류" };
            var px = kinds = new NativeArray<Color32>(N * N, Allocator.Persistent); rice = new NativeArray<byte>(N * N, Allocator.Persistent); var fields = new NativeArray<Color32>(N * N, Allocator.TempJob); if (map == Map.City) new Pave { h = heights, wall = wall, px = px, craters = craters, n = N, bare = bare }.Schedule(N * N, 2048).Complete(); else if (map == Map.River) new River.Floor { h = heights, px = px, craters = craters, n = N, size = Size }.Schedule(N * N, 2048).Complete(); else if (map == Map.Pass) new Ridge.Floor { h = heights, px = px, craters = craters, n = N, size = Size }.Schedule(N * N, 2048).Complete(); else new Kinds { h = heights, px = px, rice = rice, fields = fields, craters = craters, n = N }.Schedule(N * N, 2048).Complete();
            tex.SetPixelData(px, 0); tex.Apply(true, true); var crop = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, name = "논" }; crop.SetPixelData(fields, 0); crop.Apply(true, true); fields.Dispose();
            ground = new Material(ground) { name = "전장 땅" }; ground.SetTexture("_Control", tex); ground.SetTexture("_Crop", crop); ground.SetVector("_Area", new Vector4(-Size / 2, -Size / 2, Size, Size));
        }

        [BurstCompile] struct Kinds : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<float3> craters; [WriteOnly] public NativeArray<Color32> px; [WriteOnly] public NativeArray<byte> rice; [WriteOnly] public NativeArray<Color32> fields; public int n;
            public void Execute(int i)
            {
                float2 p = (float2(i % n, i / n) + .5f) * Size / n - Size / 2; float a = noise.snoise(p / 47f), b = noise.snoise(p / 13f + 3f), c = noise.snoise(p / 5f + 9f);
                float grass = saturate(.62f + .45f * a + .35f * b), soot = 0, wet = saturate(.32f * noise.snoise(p / 38f + 5f) + .16f * b - .02f);
                float slope = length(float2(At(h, p + float2(1.5f, 0)) - At(h, p - float2(1.5f, 0)), At(h, p + float2(0, 1.5f)) - At(h, p - float2(0, 1.5f)))) / 3f; grass *= smoothstep(.62f, .34f, slope); wet *= smoothstep(.10f, .03f, slope);
                // 논: 벼가 선 칸, 베어 낸 칸, 물이 남은 칸, 묵힌 칸
                float paddy = Paddy(p, out _, out float rim, out float dice), bank = smoothstep(1.9f, .7f, rim); float crop = dice < .34f ? 1f : dice < .66f ? .30f + .22f * b : dice < .82f ? .12f + .2f * a : .70f + .3f * b, water = dice is >= .66f and < .82f ? .40f + .22f * b + .1f * c : dice < .34f ? .05f : .10f + .14f * a;
                grass = lerp(grass, lerp(saturate(crop), .92f, bank), paddy); wet = lerp(wet, saturate(water) * (1f - bank), paddy);
                float road = smoothstep(3.1f, 1.7f, abs(p.x - Road(p.y).x) + .7f * c + .4f * b) * step(abs(p.y), 420f) * .92f;
                foreach (var k in craters) { if (k.z <= 0) continue; float d = distance(p, k.xy) / k.z; if (d < 2.6f) { soot = max(soot, smoothstep(2.6f, .3f, d + .25f * c) * .85f); grass *= smoothstep(.8f, 1.7f, d + .2f * c); wet = max(wet, smoothstep(.62f, .1f, d) * .75f); } }
                float dug = Trench(p); if (dug < 4.4f) { float bare = smoothstep(4.4f, 2.4f, dug + .6f * c); grass *= 1f - bare; soot = max(soot, .30f * bare); wet = max(wet * (1f - bare), smoothstep(1.1f, .3f, dug) * .5f); }
                float yard = smoothstep(19f, 11f, distance(p, Yard) + 3f * b); grass *= 1f - .75f * yard; soot = max(soot, .16f * yard);
                rice[i] = (byte)(dug > 4.5f && paddy > .6f && dice < .34f && rim > 1.5f && soot < .12f && road < .1f ? 255 : 0);
                float still = saturate(1f - soot * 1.3f) * (1f - road) * (1f - bank) * smoothstep(.35f, .75f, paddy); fields[i] = new Color32((byte)(dice < .34f ? still * 255 : 0), (byte)(dice is >= .34f and < .66f ? still * 255 : dice is >= .66f and < .82f ? still * 130 : 0), 0, 255);
                px[i] = new Color32((byte)(grass * 255), (byte)(road * 255), (byte)(soot * 255), (byte)(wet * 255));
            }
        }

        // ---------------------------------------------------------------- 신도시: 곧은 길과 네모난 땅
        /// <summary>신도시의 길. 세로 길은 66 m마다 있고 가운데가 8차선, 가로 길은 76 m마다 있다.</summary>
        public static class Town_
        {
            public const float Gap = 66f, Row = 76f, First = -114f, Avenue = 14f, Lane = 4.5f, Cross = 5.5f;
            /// 가장 가까운 세로 길의 가운데와 반 너비
            public static float2 Along(float x) { float k = round(x / Gap); return float2(k * Gap, k == 0f ? Avenue : Lane); }
            /// 가장 가까운 가로 길의 가운데와 반 너비
            public static float2 Across(float z) => float2(First + round((z - First) / Row) * Row, Cross);
            public static bool In(float2 p) => abs(p.x) < 318f && abs(p.y) < 296f;
            /// <summary>길 가장자리까지의 거리. 길 위는 음수. walk는 그 길의 보도 너비</summary>
            public static float Edge(float2 p, out float walk) { float2 a = Along(p.x), b = Across(p.y); float da = abs(p.x - a.x) - a.y, db = abs(p.y - b.x) - b.y; walk = da < db ? (a.x == 0f ? 5f : 2.6f) : 2.8f; return min(da, db); }
            public const float Kerb = .13f;
        }
        [BurstCompile] struct Streets : IJobParallelFor
        {
            [WriteOnly] public NativeArray<float> h; static float N(float2 p, float size, float2 shift) => noise.snoise(p / size + shift); static float Crest(float n, float round) => 1f - sqrt(n * n + round);
            public void Execute(int i)
            {
                float2 p = float2(i % Side, i / Side) - Size / 2; float y = 1.1f * sin(p.y * .0105f + .4f) + .7f * sin(p.x * .009f + 1.2f), outside = length(max(abs(p) - float2(330f, 306f), 0f)); float2 w = p + 36f * float2(N(p, 240, 5.5f), N(p, 240, 15.5f));
                float edge = Town_.Edge(p, out _); if (outside <= 0f) y += edge > .3f ? Town_.Kerb : 0f; h[i] = y + smoothstep(0f, 190f, outside) * (18f + 58f * Crest(N(w, 330, 2.5f), .05f) + 20f * Crest(N(w, 150, 8.1f), .07f) + 5f * N(w, 64, 9.1f));
            }
        }
        [BurstCompile] struct Pave : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> h, wall; [ReadOnly] public NativeArray<float3> craters; [WriteOnly] public NativeArray<Color32> px; public int n; public float4 bare;
            public void Execute(int i)
            {
                float2 p = (float2(i % n, i / n) + .5f) * Size / n - Size / 2; float a = noise.snoise(p / 47f), b = noise.snoise(p / 13f + 3f), c = noise.snoise(p / 5f + 9f), soot = 0f, wet = saturate(.38f * noise.snoise(p / 30f + 5f) + .20f * b - .10f);
                bool town = Town_.In(p); float edge = Town_.Edge(p, out float walk), out_ = length(max(abs(p) - float2(318f, 296f), 0f)); float grass = town ? smoothstep(walk + .5f, walk + 2.5f, edge) * saturate(.50f + .5f * a + .4f * b) : saturate(.62f + .45f * a + .35f * b) * smoothstep(0f, 6f, out_), road = town ? smoothstep(walk + .6f, walk - .2f, edge) : 0f;
                // 단지 안: 반은 주차장처럼 포장되고 반은 풀밭
                float lot = town && edge > walk ? smoothstep(-.05f, .12f, noise.snoise(floor(p / 33f) * 3.7f + 11f) + .1f * c) : 0f; road = max(road, lot); grass *= 1f - lot; if (wall.Length > 0) { float near = At(wall, p); grass *= smoothstep(.4f, 1.6f, near); soot = max(soot, .22f * smoothstep(2.2f, .2f, near)); }
                foreach (var k in craters) { if (k.z <= 0) continue; float d = distance(p, k.xy) / k.z; if (d < 3f) { soot = max(soot, smoothstep(3f, .3f, d + .3f * c) * .9f); grass *= smoothstep(.8f, 1.7f, d + .2f * c); road *= smoothstep(.75f, 1.05f, d + .15f * c); wet = max(wet, smoothstep(.62f, .1f, d) * .6f); } }
                if (all(abs(p - bare.xy) < bare.zw)) { grass = 0f; road = 1f; }
                px[i] = new Color32((byte)(grass * 255), (byte)(road * 255), (byte)(soot * 255), (byte)(wet * 255));
            }
        }

        // ---------------------------------------------------------------- 충돌과 모양
        void Solid()
        {
            var norm = new float[Side, Side]; for (int z = 0; z < Side; z++) for (int x = 0; x < Side; x++) norm[z, x] = (heights[z * Side + x] - Bottom) / Range;
            var data = new TerrainData { heightmapResolution = Side, size = new Vector3(Size, Range, Size) }; data.SetHeights(0, 0, norm);
            var go = new GameObject("땅 충돌"); go.transform.SetParent(transform); go.transform.position = new Vector3(-Size / 2, Bottom, -Size / 2); go.AddComponent<TerrainCollider>().terrainData = data;
        }

        struct Vertex { public float3 position, normal; }

        void Build()
        {
            int n = Size / Chunk;
            for (int cz = 0; cz < n; cz++) for (int cx = 0; cx < n; cx++)
            {
                float2 mid = (float2(cx, cz) + .5f) * Chunk - Size / 2; bool far = cmax(abs(mid)) > 330f, paddy = abs(mid.x) < 310f && abs(mid.y) < 130f; var steps = new[] { 1, paddy ? 2 : 4, paddy ? 4 : 16 };
                var root = new GameObject($"땅 {cx} {cz}").transform; root.SetParent(transform); var lods = new System.Collections.Generic.List<LOD>();
                for (int k = far ? 1 : 0; k < steps.Length; k++)
                {
                    var r = new GameObject($"단계 {k}").AddComponent<MeshRenderer>(); r.transform.SetParent(root); r.gameObject.AddComponent<MeshFilter>().sharedMesh = Piece(cx * Chunk, cz * Chunk, steps[k]);
                    r.sharedMaterial = ground; r.shadowCastingMode = k == 2 ? ShadowCastingMode.Off : ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; lods.Add(new LOD(k == 0 ? .30f : k == 1 ? (far ? .07f : paddy ? .055f : .09f) : 0f, new Renderer[] { r }));
                }
                var group = root.gameObject.AddComponent<LODGroup>(); group.SetLODs(lods.ToArray()); group.RecalculateBounds();
            }
        }

        Mesh Piece(int x0, int z0, int step)
        {
            int m = Chunk / step + 3; var array = Mesh.AllocateWritableMeshData(1); var data = array[0];            // 둘레에 아래로 내린 치마 한 줄: 단계가 다른 칸 사이의 틈을 가린다
            data.SetVertexBufferParams(m * m, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal)); data.SetIndexBufferParams((m - 1) * (m - 1) * 6, IndexFormat.UInt16);
            new Fill { h = heights, v = data.GetVertexData<Vertex>(), t = data.GetIndexData<ushort>(), x0 = x0, z0 = z0, step = step, m = m }.Run();
            data.subMeshCount = 1; data.SetSubMesh(0, new SubMeshDescriptor(0, (m - 1) * (m - 1) * 6)); var mesh = new Mesh { name = "땅" }; Mesh.ApplyAndDisposeWritableMeshData(array, mesh); mesh.RecalculateBounds(); return mesh;
        }

        [BurstCompile] struct Fill : IJob
        {
            [ReadOnly] public NativeArray<float> h; [NativeDisableContainerSafetyRestriction] public NativeArray<Vertex> v; [NativeDisableContainerSafetyRestriction] public NativeArray<ushort> t; public int x0, z0, step, m;
            float H(int x, int z) => h[clamp(z, 0, Size) * Side + clamp(x, 0, Size)];
            public void Execute()
            {
                for (int j = 0; j < m; j++) for (int i = 0; i < m; i++)
                {
                    int x = x0 + clamp(i - 1, 0, m - 3) * step, z = z0 + clamp(j - 1, 0, m - 3) * step; bool skirt = i == 0 || j == 0 || i == m - 1 || j == m - 1; int s = max(1, step / 2);
                    v[j * m + i] = new Vertex { position = float3(x - Size / 2, H(x, z) - (skirt ? .4f + step * .35f : 0), z - Size / 2), normal = normalize(float3(H(x - s, z) - H(x + s, z), 2 * s, H(x, z - s) - H(x, z + s))) };
                }
                int k = 0;
                for (int j = 0; j < m - 1; j++) for (int i = 0; i < m - 1; i++) { int a = j * m + i; t[k++] = (ushort)a; t[k++] = (ushort)(a + m); t[k++] = (ushort)(a + 1); t[k++] = (ushort)(a + 1); t[k++] = (ushort)(a + m); t[k++] = (ushort)(a + m + 1); }
            }
        }
    }
}
