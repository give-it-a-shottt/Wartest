using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    /// <summary>눈앞의 풀과 먼 산의 숲. 둘 다 게임 오브젝트 없이 표 하나로 그린다.</summary>
    public class Meadow : MonoBehaviour
    {
        struct Tuft { public float4 place, look; }          // 자리와 방향 / 크기, 색 변화, 벼, 0
        struct Tree { public float4 place, look; }          // 자리와 크기 / 그림 번호, 색 변화, 좌우 뒤집기, 0

        public Mesh[] tufts; public Material grass, forest; public float reach = 56f, step = .52f;
        NativeArray<Tuft> list, sorted; NativeArray<int> kind, count; NativeArray<float4> planes; GraphicsBuffer tuftBuffer, treeBuffer; readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[3]; MaterialPropertyBlock treeBlock; int trees; readonly Plane[] frustum = new Plane[6];
        public int Tufts { get; private set; } public int Trees => trees;

        void Start()
        {
            const int Room = 24000; for (int i = 0; i < 3; i++) blocks[i] = new MaterialPropertyBlock(); list = new(Room, Allocator.Persistent); sorted = new(Room, Allocator.Persistent); kind = new(Room, Allocator.Persistent); count = new(7, Allocator.Persistent); planes = new(6, Allocator.Persistent); tuftBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Room, 32);
            var found = new NativeList<Tree>(26000, Allocator.TempJob); new Plant { h = Field.I.heights, trees = found, pass = Field.I.map == Field.Map.Pass }.Run(); trees = found.Length; treeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, trees), 32); treeBuffer.SetData(found.AsArray()); found.Dispose(); treeBlock = new MaterialPropertyBlock(); treeBlock.SetBuffer("_Trees", treeBuffer);
        }

        void OnDestroy() { if (list.IsCreated) { list.Dispose(); sorted.Dispose(); kind.Dispose(); count.Dispose(); planes.Dispose(); } tuftBuffer?.Dispose(); treeBuffer?.Dispose(); }

        public void Draw(Camera cam)
        {
            var world = new Bounds(Vector3.zero, Vector3.one * 1200); Graphics.RenderPrimitives(new RenderParams(forest) { worldBounds = world, matProps = treeBlock, shadowCastingMode = ShadowCastingMode.Off }, MeshTopology.Triangles, 6, trees);
            GeometryUtility.CalculateFrustumPlanes(cam, frustum); for (int i = 0; i < 6; i++) planes[i] = float4(frustum[i].normal, frustum[i].distance);
            float zoom = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / .7265f;
            new Grow { h = Field.I.heights, kinds = Field.I.kinds, rice = Field.I.rice, planes = planes, list = list, sorted = sorted, kind = kind, count = count, eye = cam.transform.position, reach = min(reach / max(zoom, .3f), 110f), step = step }.Run();
            Tufts = count[6]; if (Tufts == 0) return; tuftBuffer.SetData(sorted, 0, 0, Tufts);
            for (int k = 0; k < 3; k++) { if (count[k] == 0) continue; blocks[k].SetBuffer("_Tufts", tuftBuffer); blocks[k].SetInteger("_First", count[3 + k]); Graphics.RenderMeshPrimitives(new RenderParams(grass) { worldBounds = world, matProps = blocks[k], shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }, tufts[k], 0, count[k]); }
        }

        static uint Hash(int x, int z) { uint n = (uint)x * 374761393u + (uint)z * 668265263u; n = (n ^ (n >> 13)) * 1274126177u; return n ^ (n >> 16); }

        [BurstCompile] struct Grow : IJob
        {
            [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<Color32> kinds; [ReadOnly] public NativeArray<byte> rice; [ReadOnly] public NativeArray<float4> planes; public NativeArray<Tuft> list, sorted; public NativeArray<int> kind, count; public float3 eye; public float reach, step;
            public void Execute()
            {
                int used = 0; for (int i = 0; i < count.Length; i++) count[i] = 0; int r = (int)ceil(reach / step); int2 mid = (int2)floor(eye.xz / step);
                for (int z = mid.y - r; z <= mid.y + r; z++) for (int x = mid.x - r; x <= mid.x + r; x++)
                {
                    uint s = Hash(x, z); float2 p = (float2(x, z) + float2(s & 255, (s >> 8) & 255) / 255f) * step; float d = distance(p, eye.xz); if (d > reach || abs(p.x) > 500f || abs(p.y) > 500f) continue;
                    // 화면 밖은 높이를 재기 전에 버린다
                    float3 at = float3(p.x, eye.y, p.y); bool seen = true; for (int i = 0; i < 4 && seen; i++) { float up = planes[i].y; seen = dot(planes[i].xz, p) + planes[i].w + up * eye.y + abs(up) * (6f + d * .35f) > -1f; } if (!seen) continue;
                    int c = clamp((int)(p.y + 512f), 0, 1023) * 1024 + clamp((int)(p.x + 512f), 0, 1023); var k = kinds[c]; bool crop = rice[c] > 128; float want = saturate(k.r / 255f * 1.35f - .30f) * (1f - k.g / 255f * 1.2f) * (1f - k.b / 255f * 1.25f) * (1f - saturate(k.a / 255f * 2.2f - .8f));
                    if (crop) want = max(want, .97f); want *= lerp(1f, .42f, saturate((d - 14f) / (reach - 14f))); if (((s >> 16) & 255) / 255f >= want) continue;
                    at.y = War.Height(h, p); for (int i = 0; i < 4 && seen; i++) seen = dot(planes[i].xyz, at) + planes[i].w > -1.1f; if (!seen) continue;
                    uint t = Hash(z + 7919, x); float a = (t & 255) / 255f, b = ((t >> 8) & 255) / 255f; float size = lerp(.62f, 1.18f, a) * (crop ? 1.55f : 1f) * (1f + .55f * d / reach) * smoothstep(reach, reach * .80f, d);
                    if (used >= list.Length) return; int w = (int)((t >> 16) % 3u); list[used] = new Tuft { place = float4(at - float3(0, .02f, 0), b * 6.283f), look = float4(size, (a - .5f) * .34f, crop ? 1f : 0f, 0) }; kind[used++] = w; count[w]++;
                }
                count[3] = 0; count[4] = count[0]; count[5] = count[0] + count[1]; count[6] = used; int3 next = int3(count[3], count[4], count[5]);
                for (int i = 0; i < used; i++) { int w = kind[i]; sorted[next[w]] = list[i]; next[w]++; }
            }
        }

        /// 싸움터 바깥의 산에 나무를 심는다
        [BurstCompile] struct Plant : IJob
        {
            [ReadOnly] public NativeArray<float> h; public NativeList<Tree> trees; public bool pass;
            public void Execute()
            {
                const float S = 5.0f; int n = (int)(508f / S);
                for (int z = -n; z <= n; z++) for (int x = -n; x <= n; x++)
                {
                    uint s = Hash(x + 31, z - 17); float2 p = (float2(x, z) + float2(s & 255, (s >> 8) & 255) / 255f) * S; float outside = length(max(abs(p) - float2(322f, 300f), 0f)); if (pass) { if (p.y > 262f && p.y < 436f && abs(p.x) < 300f) continue; float side = min(smoothstep(152f, 190f, abs(p.x)), smoothstep(-52f, -76f, p.y)); outside = max(outside, max(side * 26f, 30f * smoothstep(222f, 250f, abs(p.x)))); } if (outside < 3f) continue;
                    float thick = saturate(outside / 40f) * saturate(1.05f + .75f * noise.snoise(p / 85f) + .3f * noise.snoise(p / 24f)); uint t = Hash(z + 5, x + 77); if ((t & 255) / 255f > thick) continue;
                    float broad = noise.snoise(p / 60f + 40f) + (((t >> 8) & 255) / 255f - .5f) * 1.3f; float pick = broad > .42f ? 3 + ((t >> 16) & 1) : (t >> 16) % 3u;
                    trees.Add(new Tree { place = float4(p.x, War.Height(h, p) - 1.9f, p.y, lerp(.85f, 1.35f, ((s >> 16) & 255) / 255f)), look = float4(pick, (((t >> 20) & 255) / 255f - .5f) * .5f, (t >> 30) == 0 ? 1 : -1, 0) });
                }
            }
        }
    }
}
