using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>
    /// 미션 5의 땅: 강변 벌판, 둑, 한강, 다리, 남쪽 둑. 앞(+z)이 강 건너이다.
    /// 다리의 길바닥은 높이표에 둑길처럼 솟은 띠로 적어 둔다. 그래서 병사의 발밑, 눈길, 총알이 다른 땅과 똑같이 맞는다.
    /// 그 띠의 땅은 그리지 않고, 다리 모형이 대신 보인다.
    /// </summary>
    public static class River
    {
        /// <summary>물의 높이, 강바닥, 둑마루의 높이</summary>
        public const float Water = -5.2f, Bed = -8.6f, Crest = 5.4f;
        /// <summary>둑의 앞 끝과 뒤 끝, 다리의 시작과 끝 (z)</summary>
        public const float Dike = -23f, From = -13f, To = 247f, Shore = 13f, South = 229f;
        /// <summary>난간 안쪽까지의 반 너비, 그리지 않는 띠의 반 너비</summary>
        public const float Half = 9.2f, Hole = 11.02f;
        /// <summary>끊어져 내려앉은 곳: 시작, 가장 낮은 곳의 처음과 끝, 다시 올라선 곳</summary>
        public const float GapA = 150f, LowA = 171f, LowB = 179f, GapB = 201f; public const float Low = Water + .75f;

        /// <summary>길바닥의 높이. 가운데가 조금 높고, 끊어진 곳에서는 물 가까이까지 내려앉는다</summary>
        public static float Deck(float z)
        {
            float y = Crest + 2.1f * sin(PI * saturate((z - From) / (To - From))); if (z <= GapA || z >= GapB) return y; float a = Crest + 2.1f * sin(PI * (GapA - From) / (To - From)) - .55f, b = Crest + 2.1f * sin(PI * (GapB - From) / (To - From)) - .5f;
            return z < LowA ? lerp(a, Low, (z - GapA) / (LowA - GapA)) : z > LowB ? lerp(Low, b, (z - LowB) / (GapB - LowB)) : Low + .25f * sin((z - LowA) * 1.9f);
        }
        /// <summary>다리 위인가. more만큼 넉넉하게 본다</summary>
        public static bool On(float x, float z, float more = 0f) => abs(x) < Half + more && z > From && z < To;
        /// <summary>둑으로 오르는 길까지의 거리</summary>
        static float Ramp(float2 p) => abs(p.x - 2.2f * sin(p.y * .021f));
        public static float2 Road(float z) => float2(2.2f * sin(z * .021f), z);

        static float N(float2 p, float size, float2 shift) => noise.snoise(p / size + shift);
        static float Crest_(float n, float round) => 1f - sqrt(n * n + round);
        /// <summary>다리를 뺀 땅</summary>
        public static float Ground(float2 p)
        {
            float north = .75f * N(p, 120, 3.1f) + .38f * N(p, 46, 7.7f) + .10f * N(p, 17, 1.3f), z = p.y; float edge = 1.4f * N(float2(p.x, 0), 80, 4.2f) * smoothstep(12f, 40f, abs(p.x));
            // 벌판에 남은 낮은 둔덕과 물길: 전차도 몸을 숨길 수 있다
            north += 1.7f * smoothstep(.30f, .75f, N(p, 62, 21.5f)) * smoothstep(-34f, -58f, z) - 1.1f * exp(-pow((z + 128f + 14f * N(float2(p.x, 0), 90, 9.4f)) / 4.6f, 2f)) * smoothstep(5f, 11f, Ramp(p));
            float up = smoothstep(-43f, Dike, z - edge) * (1f - smoothstep(-13f, 0f, z)), y = lerp(north * smoothstep(4f, -40f, z), Crest, up);                                   // 북쪽 둑
            y = lerp(y, .15f, smoothstep(-2f, 2f, z)); y = lerp(y, Bed, smoothstep(9.5f, 18.5f, z + edge * .6f)); y = lerp(y, .2f, smoothstep(222f, 231f, z + edge)); y = lerp(y, Crest, smoothstep(233f, 245f, z));                 // 물가, 강바닥, 남쪽 둑
            float ramp = smoothstep(8.5f, 4.6f, Ramp(p)); if (z < -12f) y = lerp(y, lerp(north * .35f, Crest, smoothstep(-86f, Dike, z)), ramp * step(-330f, z));
            // 둘레: 북쪽과 북쪽의 양옆은 낮은 산, 강과 남쪽은 트여 있다
            float2 w = p + 36f * float2(N(p, 240, 5.5f), N(p, 240, 15.5f)); float out_ = length(float2(max(abs(p.x) - 330f, 0f), max(-z - 286f, 0f))) * smoothstep(-20f, -90f, z);
            return y + smoothstep(0f, 190f, out_) * (14f + 46f * Crest_(N(w, 330, 2.5f), .05f) + 18f * Crest_(N(w, 150, 8.1f), .07f) + 4f * N(w, 64, 9.1f)) + (z > 262f ? 1.2f * N(p, 90, 6.6f) * smoothstep(262f, 300f, z) : 0f);
        }

        [BurstCompile] public struct Shape : IJobParallelFor
        {
            [WriteOnly] public NativeArray<float> h; public int side, size;
            public void Execute(int i) { float2 p = float2(i % side, i / side) - size / 2; h[i] = abs(p.x) < 10.6f && p.y > From && p.y < To ? Deck(p.y) : Ground(p); }
        }

        /// 땅의 종류: 벌판의 마른 풀과 진흙, 둑길, 물가의 젖은 돌
        [BurstCompile] public struct Floor : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<float3> craters; [WriteOnly] public NativeArray<Color32> px; public int n, size;
            public void Execute(int i)
            {
                float2 p = (float2(i % n, i / n) + .5f) * size / n - size / 2; float a = noise.snoise(p / 47f), b = noise.snoise(p / 13f + 3f), c = noise.snoise(p / 5f + 9f); float grass = saturate(.60f + .46f * a + .36f * b), soot = 0f, wet = saturate(.40f * noise.snoise(p / 34f + 5f) + .18f * b + .02f);
                float slope = length(float2(Field.At(h, p + float2(1.5f, 0)) - Field.At(h, p - float2(1.5f, 0)), Field.At(h, p + float2(0, 1.5f)) - Field.At(h, p - float2(0, 1.5f)))) / 3f; grass *= smoothstep(1.05f, .62f, slope); grass = max(grass, .72f * smoothstep(.16f, .34f, slope) * smoothstep(1.0f, .6f, slope) * saturate(.75f + .5f * b)); if (abs(p.x) < 11.4f && p.y > From - 1f && p.y < To + 1f) { px[i] = new Color32(0, 255, 0, 0); return; } wet *= smoothstep(.12f, .03f, slope);
                float road = p.y < -11f ? smoothstep(4.4f, 3.0f, Ramp(p) + .5f * c + .3f * b) * .94f : 0f; road = max(road, smoothstep(2.6f, 1.7f, abs(p.y + 18f) + .25f * c) * .9f); road = max(road, smoothstep(3.2f, 2.2f, abs(p.y - 249f) + .25f * c) * .9f);       // 오르는 길과 둑마루 길
                if (p.y > 3f && p.y < 232f) { grass *= smoothstep(9f, 4f, p.y) + smoothstep(226f, 231f, p.y); wet = max(wet, smoothstep(9f, 13f, p.y) * smoothstep(233f, 229f, p.y)); }
                foreach (var k in craters) { if (k.z <= 0) continue; float d = distance(p, k.xy) / k.z; if (d < 2.8f) { soot = max(soot, smoothstep(2.8f, .3f, d + .25f * c) * .85f); grass *= smoothstep(.8f, 1.7f, d + .2f * c); road *= smoothstep(.75f, 1.05f, d + .15f * c); wet = max(wet, smoothstep(.62f, .1f, d) * .8f); } }
                px[i] = new Color32((byte)(saturate(grass) * 255), (byte)(road * 255), (byte)(soot * 255), (byte)(saturate(wet) * 255));
            }
        }
    }
}
