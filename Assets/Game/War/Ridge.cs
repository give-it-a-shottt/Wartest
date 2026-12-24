using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>고갯마루의 땅: 남쪽 숲에서 계단처럼 올라가 능선을 이루고, 너머로 내려가면 신도시가 있는 분지이다. z가 커질수록 집에 가깝다.</summary>
    public static class Ridge
    {
        /// <summary>능선 위의 교통호가 지나는 자리</summary>
        static readonly float2[] lines = { new(-62, 97), new(-34, 93), new(-34, 93), new(-10, 97.5f), new(-10, 97.5f), new(14, 94), new(14, 94), new(38, 98), new(38, 98), new(64, 94), new(6, 88.4f), new(5, 95.4f) };
        static float Along(float2 p, float2 a, float2 b) { float2 d = b - a; return distance(p, a + d * saturate(dot(p - a, d) / dot(d, d))); }
        /// <summary>교통호의 한가운데 줄에서 떨어진 거리</summary>
        public static float Trench(float2 p)
        {
            if (abs(p.x) > 74f || p.y < 80f || p.y > 106f) return 99f; float d = min(Along(p, float2(-62, 97), float2(-34, 93)), Along(p, float2(-34, 93), float2(-10, 97.5f))); d = min(d, min(Along(p, float2(-10, 97.5f), float2(14, 94)), Along(p, float2(14, 94), float2(38, 98)))); return min(d, min(Along(p, float2(38, 98), float2(64, 94)), Along(p, float2(6, 88.4f), float2(5, 95.4f))));
        }
        public static IEnumerable<float2> Posts(float gap) { for (int k = 0; k < lines.Length; k += 2) { float l = distance(lines[k], lines[k + 1]); for (float d = gap * .5f; d < l; d += gap) yield return lerp(lines[k], lines[k + 1], d / l); } }

        /// <summary>등산로의 가운데 (x). 비탈에서는 갈지자로 오른다</summary>
        public static float Trail(float z) => 4f + (13f * sin(z * .052f + 1.1f) + 3f * sin(z * .021f)) * smoothstep(-172f, -120f, z) * smoothstep(82f, 60f, z);
        /// <summary>벙커, 정자, 통신탑이 서는 고른 터 (x, z, 반지름)</summary>
        public static readonly float3 Bunker = new(6, 82, 6f), Pavilion = new(-9, -47, 8.5f), Tower = new(33, 88.5f, 5f);

        /// 꺾인 선을 앞뒤로 조금씩 흐려서 둥글린 단면
        static float Cut(float z)
        {
            float a = Raw(z - 7f) + Raw(z - 3.5f) * 2f + Raw(z) * 2.6f + Raw(z + 3.5f) * 2f + Raw(z + 7f); return a / 8.6f;
        }
        static float Go(float z, float z0, float h0, float z1, float h1) => lerp(h0, h1, saturate((z - z0) / (z1 - z0)));
        static float Raw(float z)
        {
            if (z < -150f) return z < -210f ? Go(z, -300f, 24f, -210f, 6f) : Go(z, -210f, 6f, -150f, 1f); if (z < -54f) return z < -96f ? Go(z, -150f, 1f, -96f, 3f) : Go(z, -96f, 3f, -54f, 12f); if (z < -14f) return z < -38f ? Go(z, -54f, 12f, -38f, 13f) : Go(z, -38f, 13f, -14f, 24f);
            if (z < 18f) return z < -2f ? Go(z, -14f, 24f, -2f, 25f) : Go(z, -2f, 25f, 18f, 36f); if (z < 58f) return z < 31f ? Go(z, 18f, 36f, 31f, 37.5f) : Go(z, 31f, 37.5f, 58f, 46.4f); if (z < 102f) return z < 74f ? Go(z, 58f, 46.4f, 74f, 54f) : Go(z, 74f, 54f, 102f, 54.6f);
            if (z < 175f) return z < 128f ? Go(z, 102f, 54.6f, 128f, 44f) : Go(z, 128f, 44f, 175f, 25f); if (z < 262f) return z < 215f ? Go(z, 175f, 25f, 215f, 11f) : Go(z, 215f, 11f, 262f, 0f); return z < 425f ? Go(z, 262f, 0f, 300f, -3f) : Go(z, 425f, -3f, 512f, 42f);
        }
        static float N(float2 p, float size, float2 shift) => noise.snoise(p / size + shift); static float Peak(float n, float round) => 1f - sqrt(n * n + round);
        /// 비탈인 정도: 숲과 능선 위는 0
        public static float Slope(float z) => smoothstep(-52f, -34f, z) * smoothstep(74f, 56f, z);
        static float Base(float2 p)
        {
            // 능선은 옆으로 가며 앞뒤로 휘고, 골과 등이 번갈아 나온다. 플레이어가 지나는 가운데는 곧다
            float side = smoothstep(46f, 150f, abs(p.x)), bend = side * (16f * sin(p.x * .017f + .6f) + 7f * N(float2(p.x, 0), 60, 3.3f)), hill = smoothstep(-90f, -20f, p.y) * smoothstep(215f, 130f, p.y);
            float y = Cut(p.y + bend) + side * hill * 5.5f * N(float2(p.x, p.y * .35f), 74, 8.1f) + N(p, 95, 7.7f) * lerp(1.4f, 1.9f, hill) * smoothstep(290f, 230f, p.y) + N(p, 31, 1.3f) * lerp(.45f, .70f, hill) * smoothstep(290f, 230f, p.y);
            // 비탈에는 바위가 받친 턱이 있다. 그 뒤가 숨을 자리이다
            float rough = Slope(p.y + bend); y += rough * (.95f * smoothstep(.10f, .66f, N(p, 19, 4.9f)) + .22f * N(p, 7.5f, 14.2f));
            float2 far = float2(max(abs(p.x) - 316f, 0f), max(-p.y - 292f, 0f)); float outside = length(far); float2 w = p + 36f * float2(N(p, 240, 5.5f), N(p, 240, 15.5f)); y += smoothstep(0f, 215f, outside) * (30f + 62f * Peak(N(w, 330, 2.5f), .05f) + 22f * Peak(N(w, 150, 8.1f), .07f)) * lerp(1f, .55f, smoothstep(120f, 330f, p.y));
            return y + smoothstep(420f, 512f, p.y) * (16f * N(w, 150, 6.1f) + 7f * N(w, 60, 2.2f));
        }

        [BurstCompile] public struct Hill : IJobParallelFor
        {
            [WriteOnly] public NativeArray<float> h; public int side, size;
            public void Execute(int i)
            {
                float2 p = float2(i % side, i / side) - size / 2; float y = Base(p);
                // 등산로는 주위보다 고르고, 건물 터는 평평하다
                float t = Trail(p.y), way = smoothstep(4.2f, 1.6f, abs(p.x - t)) * step(-190f, p.y) * step(p.y, 84f); if (way > 0f) y = lerp(y, .5f * (Base(float2(t, p.y - 2f)) + Base(float2(t, p.y + 2f))) - .10f, way * .85f);
                y = Flat(p, Pavilion, y, .15f); y = Flat(p, Tower, y, 0f); y = Flat(p, Bunker, y, .85f);
                float dug = Trench(p); y += dug > 6f ? 0f : -1.15f * smoothstep(2.25f, .75f, dug) + .20f * exp(-(dug - 3.1f) * (dug - 3.1f) / .55f); h[i] = y + .05f * N(p, 3.7f, 4.4f);
            }
            static float Flat(float2 p, float3 spot, float y, float up) { float k = smoothstep(spot.z * 1.55f, spot.z * .9f, distance(p, spot.xy)); return k > 0f ? lerp(y, Base(spot.xy) + up, k) : y; }
        }

        /// 솔잎이 깔린 숲 바닥, 마른 풀, 드러난 돌비탈
        [BurstCompile] public struct Floor : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<float3> craters; [WriteOnly] public NativeArray<Color32> px; public int n, size;
            public void Execute(int i)
            {
                float2 p = (float2(i % n, i / n) + .5f) * size / n - size / 2; float a = noise.snoise(p / 41f), b = noise.snoise(p / 13f + 3f), c = noise.snoise(p / 5f + 9f), soot = 0f, wet = saturate(.22f * noise.snoise(p / 34f + 5f) + .10f * b - .06f);
                float slope = length(float2(Field.At(h, p + float2(1.5f, 0)) - Field.At(h, p - float2(1.5f, 0)), Field.At(h, p + float2(0, 1.5f)) - Field.At(h, p - float2(0, 1.5f)))) / 3f, wood = smoothstep(-44f, -62f, p.y), city = smoothstep(262f, 292f, p.y) * step(abs(p.x), 300f);
                float grass = lerp(saturate(.70f + .38f * a + .35f * b), saturate(.46f + .42f * a + .34f * b), wood) * smoothstep(.72f, .44f, slope); wet *= smoothstep(.16f, .05f, slope);
                float t = abs(p.x - Trail(p.y)) + .5f * c; if (p.y > -190f && p.y < 84f) grass *= smoothstep(1.0f, 2.4f, t);
                foreach (var k in craters) { if (k.z <= 0) continue; float d = distance(p, k.xy) / k.z; if (d < 2.6f) { soot = max(soot, smoothstep(2.6f, .3f, d + .25f * c) * .85f); grass *= smoothstep(.8f, 1.7f, d + .2f * c); wet = max(wet, smoothstep(.62f, .1f, d) * .5f); } }
                float dug = Trench(p); if (dug < 4.4f) { float bare = smoothstep(4.4f, 2.4f, dug + .6f * c); grass *= 1f - bare; soot = max(soot, .22f * bare); } grass *= smoothstep(3f, 8f, distance(p, Bunker.xy) + b) * smoothstep(4f, 7.5f, distance(p, Pavilion.xy) + b);
                float road = city * step(.25f, noise.snoise(floor(p / 26f) * 3.7f + 5f) + .55f); px[i] = new Color32((byte)(grass * (1f - road) * 255), (byte)(road * 255), (byte)(soot * 255), (byte)(wet * 255));
            }
        }
    }
}
