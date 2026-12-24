using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Unity.Mathematics.math;

namespace WayHome.War
{
    public struct ManGpu { public float4 place, pose, last, look; }

    /// <summary>보이는 병사만 골라 거리별 묶음으로 나눈다. 묶음: 편 x 4단계 + 거리(0~7), 그림자를 드리우는 가까운 사람(8, 9), 먼 그림자(10)</summary>
    [BurstCompile]
    struct Gather : IJob
    {
        public const int Buckets = 11;
        [ReadOnly] public NativeArray<Man> men; [ReadOnly] public NativeArray<Death> bodies; [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<int4> clips; [ReadOnly] public NativeArray<float4> planes;
        public NativeArray<ManGpu> gpu, temp; public NativeArray<int> key, first, count; public float3 eye; public float zoom, time, casting, reach, bodyLife; public float4 steps; int used;

        public void Execute()
        {
            used = 0; for (int i = 0; i < Buckets; i++) count[i] = 0;
            for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; var c = clips[m.clip]; float f = m.phase * c.y; int a = min((int)f, c.y - 1); Add(m.pos, 0, m.yaw, m.team, float4(c.x + a, c.x + (a + 1) % c.y, f - a, 0), float4(m.last, smoothstep(0, 1, m.fade), 0, 0), m.tint); }
            for (int i = 0; i < bodies.Length; i++)
            {
                var d = bodies[i]; float age = time - d.time; if (d.team > 1 || age > bodyLife) continue; var c = clips[d.clip]; float f = min(age * 30f, c.y - 1); int a = (int)f; var was = clips[d.was];
                Add(d.pos, -max(0, age - bodyLife + 5f) * .10f, d.yaw, d.team, float4(c.x + a, c.x + min(a + 1, c.y - 1), f - a, 0), float4(was.x + min((int)(d.phase * was.y), was.y - 1), smoothstep(0, 1, 1f - age * 7f), 0, 0), d.tint);
            }
            int at = 0; for (int i = 0; i < Buckets; i++) { first[i] = at; at += count[i]; count[i] = 0; }
            for (int i = 0; i < used; i++) { int k = key[i], b = k & 15; if (b < 8) Put(b, i); if ((k & 16) != 0) Put(8 + (k >> 6), i); if ((k & 32) != 0) Put(10, i); }
        }

        void Put(int bucket, int i) { gpu[first[bucket] + count[bucket]++] = temp[i]; }

        void Add(float2 p, float sink, float yaw, int team, float4 pose, float4 last, float tint)
        {
            float3 at = float3(p.x, War.Height(h, p) + sink, p.y); float3 to = at + float3(0, .9f, 0) - eye; float d = length(to); if (d > reach) return;
            bool seen = true, near = true; for (int i = 0; i < 6; i++) { float s = dot(planes[i].xyz, at + float3(0, .9f, 0)) + planes[i].w; if (s < -1.5f) seen = false; if (s < -11f) near = false; }
            bool cast = d < casting; if (!seen && !cast && !near) return;
            float far = d * zoom; int lod = far < steps.x ? 0 : far < steps.y ? 1 : far < steps.z ? 2 : 3, k = seen ? team * 4 + lod : 15; if (cast) k |= 16; if (near && d > casting * .72f) k |= 32; k |= team << 6;
            float2 slope = float2(War.Height(h, p + float2(.7f, 0)) - War.Height(h, p - float2(.7f, 0)), War.Height(h, p + float2(0, .7f)) - War.Height(h, p - float2(0, .7f))) / 1.4f;
            temp[used] = new ManGpu { place = float4(at, yaw), pose = pose, last = last, look = float4(tint, slope, saturate((d - casting * .72f) / (casting * .24f))) }; key[used++] = k;
            if (seen) count[team * 4 + lod]++; if (cast) count[8 + team]++; if ((k & 32) != 0) count[10]++;
        }
    }

    /// <summary>군중을 그린다. 거리마다 한 번의 명령으로 수백 명씩.</summary>
    sealed class Crowd : IDisposable
    {
        const int Room = 9000;
        readonly CrowdBody[] teams; readonly Material shade; readonly GraphicsBuffer men; readonly GraphicsBuffer[] bones = new GraphicsBuffer[2]; readonly Material[][] skins = new Material[2][];
        NativeArray<ManGpu> gpu, temp; NativeArray<int> key, first, count; NativeArray<float4> planes; public NativeArray<int4> clips; readonly Plane[] frustum = new Plane[6]; readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[32];
        public int Drawn { get; private set; } public int Triangles { get; private set; }

        public Crowd(CrowdBody ally, CrowdBody foe, Material shade, int people, Texture height)
        {
            teams = new[] { ally, foe }; this.shade = shade; men = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Room, 64);
            for (int t = 0; t < 2; t++) { bones[t] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, teams[t].table.Length, 16); bones[t].SetData(teams[t].table); skins[t] = new[] { teams[t].body, teams[t].gun }; }
            clips = Table(ally);
            gpu = new NativeArray<ManGpu>(Room, Allocator.Persistent); temp = new NativeArray<ManGpu>(people, Allocator.Persistent); key = new NativeArray<int>(people, Allocator.Persistent); first = new NativeArray<int>(Gather.Buckets, Allocator.Persistent); count = new NativeArray<int>(Gather.Buckets, Allocator.Persistent); planes = new NativeArray<float4>(6, Allocator.Persistent);
            for (int i = 0; i < blocks.Length; i++) blocks[i] = new MaterialPropertyBlock(); shade.SetTexture("_Height", height); shade.SetVector("_HeightArea", new Vector4(-Field.Size / 2, -Field.Size / 2, 1f / Field.Side, Field.Side));
        }

        public static NativeArray<int4> Table(CrowdBody body) { var t = new NativeArray<int4>(body.clips.Length, Allocator.Persistent); for (int i = 0; i < t.Length; i++) { var c = body.clips[i]; t[i] = int4(c.start, c.count, c.loop ? 1 : 0, asint(c.seconds)); } return t; }
        public void Dispose() { men.Dispose(); foreach (var b in bones) b.Dispose(); gpu.Dispose(); temp.Dispose(); key.Dispose(); first.Dispose(); count.Dispose(); planes.Dispose(); clips.Dispose(); }

        public void Draw(Camera cam, NativeArray<Man> people, NativeArray<Death> bodies, NativeArray<float> heights, float casting, Vector3 sun)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustum); for (int i = 0; i < 6; i++) planes[i] = float4(frustum[i].normal, frustum[i].distance);
            new Gather { men = people, bodies = bodies, h = heights, clips = clips, planes = planes, gpu = gpu, temp = temp, key = key, first = first, count = count, eye = cam.transform.position, zoom = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / .7265f, time = Time.time, casting = casting, reach = 640f, bodyLife = Battle.BodyLife, steps = float4(8.5f, 30f, 85f, 0) }.Run();
            int total = first[Gather.Buckets - 1] + count[Gather.Buckets - 1]; if (total == 0) return; men.SetData(gpu, 0, 0, total);
            var bounds = new Bounds(new Vector3(0, 20, 0), new Vector3(800, 200, 800)); int b = 0; Drawn = 0; Triangles = 0;
            for (int t = 0; t < 2; t++)
            {
                for (int lod = 0; lod < 4; lod++) { int k = t * 4 + lod; Drawn += count[k]; for (int s = 0; s < teams[t].shapes[lod].subMeshCount; s++) One(ref b, t, teams[t].shapes[lod], s, k, lod < 2 ? lod : 2, ShadowCastingMode.Off, bounds); }
                One(ref b, t, teams[t].shapes[2], 0, 8 + t, 1, ShadowCastingMode.ShadowsOnly, bounds);
            }
            if (count[10] > 0) { var p = blocks[b++]; p.SetBuffer("_Men", men); p.SetInteger("_First", first[10]); p.SetVector("_Sun", sun); Graphics.RenderPrimitives(new RenderParams(shade) { worldBounds = bounds, matProps = p, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, MeshTopology.Triangles, 30, count[10]); }
        }

        void One(ref int b, int team, Mesh mesh, int part, int bucket, int detail, ShadowCastingMode cast, Bounds bounds)
        {
            int n = count[bucket]; if (n == 0) return; var p = blocks[b++]; p.SetBuffer("_Men", men); p.SetBuffer("_Bones", bones[team]); p.SetInteger("_First", first[bucket]); p.SetInteger("_BoneCount", teams[team].bones); p.SetFloat("_Detail", detail); Triangles += n * (int)mesh.GetIndexCount(part) / 3;
            Graphics.RenderMeshPrimitives(new RenderParams(skins[team][part]) { worldBounds = bounds, matProps = p, shadowCastingMode = cast, receiveShadows = true }, mesh, part, n);
        }
    }
}
