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

    /// <summary>보이는 병사만 골라 거리별 묶음으로 나눈다. 묶음: 사람 종류 x 3단계, 아주 먼 사람(편마다 하나), 그림자를 드리우는 가까운 사람(종류마다 하나), 먼 그림자</summary>
    [BurstCompile]
    struct Gather : IJob
    {
        public const int Kinds = Cast.Looks, Speck = Kinds * 3, Shadow = Speck + 2, Blob = Shadow + Kinds, Buckets = Blob + 1;
        [ReadOnly] public NativeArray<Man> men; [ReadOnly] public NativeArray<Death> bodies; [ReadOnly] public NativeArray<float> h; [ReadOnly] public NativeArray<int4> clips; [ReadOnly] public NativeArray<float4> planes;
        public NativeArray<ManGpu> gpu, temp; public NativeArray<int> key, first, count; public float3 eye; public float zoom, time, casting, reach, bodyLife, blind; public float4 steps; int used;

        public void Execute()
        {
            used = 0; for (int i = 0; i < Buckets; i++) count[i] = 0;
            for (int i = 0; i < men.Length; i++) { var m = men[i]; if (m.alive == 0 || m.size <= 0f) continue; var c = clips[m.clip]; float f = m.phase * c.y; int a = min((int)f, c.y - 1); Add(m.pos, 0, m.yaw, m.team, float4(c.x + a, c.x + (a + 1) % c.y, f - a, 0), float4(m.last, smoothstep(0, 1, m.fade), 0, 0), m.tint, Cast.Look(m.kind, m.tint), m.size, m.lift); }
            for (int i = 0; i < bodies.Length; i++)
            {
                var d = bodies[i]; float age = time - d.time; if (d.team > 1 || age > bodyLife) continue; var c = clips[d.clip]; float f = min(age * 30f, c.y - 1); int a = (int)f; var was = clips[d.was];
                Add(d.pos, -max(0, age - bodyLife + 5f) * .10f, d.yaw, d.team, float4(c.x + a, c.x + min(a + 1, c.y - 1), f - a, 0), float4(was.x + min((int)(d.phase * was.y), was.y - 1), smoothstep(0, 1, 1f - age * 7f), 0, 0), d.tint, Cast.Look(d.kind, d.tint), d.size, d.lift);
            }
            int at = 0; for (int i = 0; i < Buckets; i++) { first[i] = at; at += count[i]; count[i] = 0; }
            for (int i = 0; i < used; i++) { int k = key[i], b = k & 255; if (b < 255) Put(b, i); if ((k & 256) != 0) Put(Shadow + (k >> 10), i); if ((k & 512) != 0) Put(Blob, i); }
        }

        void Put(int bucket, int i) { gpu[first[bucket] + count[bucket]++] = temp[i]; }

        void Add(float2 p, float sink, float yaw, int team, float4 pose, float4 last, float tint, int kind, float size, float lift)
        {
            float3 at = float3(p.x, War.Height(h, p) + sink + lift, p.y); float3 to = at + float3(0, .9f, 0) - eye; float d = length(to); if (d > reach) return;
            bool seen = true, near = true; for (int i = 0; i < 6; i++) { float s = dot(planes[i].xyz, at + float3(0, .9f, 0)) + planes[i].w; if (s < -1.5f) seen = false; if (s < -11f) near = false; } if (team == 0 && d < blind) seen = false;   // 조준경을 가리는 코앞의 아군
            bool cast = d < casting; if (!seen && !cast && !near) return;
            float far = d * zoom; int lod = far < steps.x ? 0 : far < steps.y ? 1 : far < steps.z ? 2 : 3, own = lod < 3 ? kind * 3 + lod : Speck + team, k = seen ? own : 255; if (cast) k |= 256; if (near && d > casting * .72f && lift <= 0f) k |= 512; k |= kind << 10; pose.w = size;
            float2 slope = float2(War.Height(h, p + float2(.7f, 0)) - War.Height(h, p - float2(.7f, 0)), War.Height(h, p + float2(0, .7f)) - War.Height(h, p - float2(0, .7f))) / 1.4f;
            slope = lift > 0f ? 0f : clamp(slope, -.5f, .5f); temp[used] = new ManGpu { place = float4(at, yaw), pose = pose, last = last, look = float4(tint, slope, saturate((d - casting * .72f) / (casting * .24f))) }; key[used++] = k;
            if (seen) count[own]++; if (cast) count[Shadow + kind]++; if ((k & 512) != 0) count[Blob]++;
        }
    }

    /// <summary>군중을 그린다. 거리마다 한 번의 명령으로 수백 명씩.</summary>
    sealed class Crowd : IDisposable
    {
        const int Room = 9000;
        readonly CrowdBody[] teams; readonly Material shade; readonly GraphicsBuffer men; readonly GraphicsBuffer[] bones = new GraphicsBuffer[2]; readonly CrowdBody.Kind[] kinds;
        NativeArray<ManGpu> gpu, temp; NativeArray<int> key, first, count; NativeArray<float4> planes; public NativeArray<int4> clips; readonly Plane[] frustum = new Plane[6]; readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[Gather.Kinds * 9 + 4];
        public int Drawn { get; private set; } public int Triangles { get; private set; }

        public Crowd(CrowdBody ally, CrowdBody foe, Material shade, int people, Texture height)
        {
            teams = new[] { ally, foe }; this.shade = shade; men = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Room, 64);
            for (int t = 0; t < 2; t++) { bones[t] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, teams[t].table.Length, 16); bones[t].SetData(teams[t].table); } kinds = new CrowdBody.Kind[Gather.Kinds]; for (int k = 0; k < kinds.Length; k++) kinds[k] = k < Cast.AllyLooks ? ally.kinds[k] : foe.kinds[k - Cast.AllyLooks];
            clips = Table(ally);
            gpu = new NativeArray<ManGpu>(Room, Allocator.Persistent); temp = new NativeArray<ManGpu>(people, Allocator.Persistent); key = new NativeArray<int>(people, Allocator.Persistent); first = new NativeArray<int>(Gather.Buckets, Allocator.Persistent); count = new NativeArray<int>(Gather.Buckets, Allocator.Persistent); planes = new NativeArray<float4>(6, Allocator.Persistent);
            for (int i = 0; i < blocks.Length; i++) blocks[i] = new MaterialPropertyBlock(); shade.SetTexture("_Height", height); shade.SetVector("_HeightArea", new Vector4(-Field.Size / 2, -Field.Size / 2, 1f / Field.Side, Field.Side));
        }

        public static NativeArray<int4> Table(CrowdBody body) { var t = new NativeArray<int4>(body.clips.Length, Allocator.Persistent); for (int i = 0; i < t.Length; i++) { var c = body.clips[i]; t[i] = int4(c.start, c.count, c.loop ? 1 : 0, asint(c.seconds)); } return t; }
        public void Dispose() { men.Dispose(); foreach (var b in bones) b.Dispose(); gpu.Dispose(); temp.Dispose(); key.Dispose(); first.Dispose(); count.Dispose(); planes.Dispose(); clips.Dispose(); }

        public void Draw(Camera cam, NativeArray<Man> people, NativeArray<Death> bodies, NativeArray<float> heights, float casting, Vector3 sun)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustum); for (int i = 0; i < 6; i++) planes[i] = float4(frustum[i].normal, frustum[i].distance);
            new Gather { men = people, bodies = bodies, h = heights, clips = clips, planes = planes, gpu = gpu, temp = temp, key = key, first = first, count = count, eye = cam.transform.position, zoom = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / .7265f, time = Time.time, casting = casting, reach = 640f, bodyLife = Battle.BodyLife, steps = float4(8.5f, 30f, 85f, 0), blind = Battle.I.View == null && Roles.I != null && Roles.I.Scoped ? 8f : .5f }.Run();
            int total = first[Gather.Buckets - 1] + count[Gather.Buckets - 1]; if (total == 0) return; men.SetData(gpu, 0, 0, total);
            var bounds = new Bounds(new Vector3(0, 20, 0), new Vector3(800, 200, 800)); int b = 0; Drawn = 0; Triangles = 0;
            for (int k = 0; k < kinds.Length; k++)
            {
                var q = kinds[k]; int t = k < Cast.AllyLooks ? 0 : 1;
                for (int lod = 0; lod < 3; lod++) { int at = k * 3 + lod; if (count[at] == 0) continue; Drawn += count[at]; var mesh = lod == 0 ? q.near : lod == 1 ? q.mid : q.far; for (int s = 0; s < mesh.subMeshCount; s++) One(ref b, t, mesh, s, at, lod, s == 0 ? q.body : s == 1 ? q.gear : q.gun, ShadowCastingMode.Off, bounds); }
                One(ref b, t, q.cast, 0, Gather.Shadow + k, 1, q.body, ShadowCastingMode.ShadowsOnly, bounds);
            }
            for (int t = 0; t < 2; t++) { Drawn += count[Gather.Speck + t]; One(ref b, t, teams[t].speck, 0, Gather.Speck + t, 2, teams[t].body, ShadowCastingMode.Off, bounds); }
            if (count[Gather.Blob] > 0) { var p = blocks[b++]; p.SetBuffer("_Men", men); p.SetInteger("_First", first[Gather.Blob]); p.SetVector("_Sun", sun); Graphics.RenderPrimitives(new RenderParams(shade) { worldBounds = bounds, matProps = p, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, MeshTopology.Triangles, 30, count[Gather.Blob]); }
        }

        void One(ref int b, int team, Mesh mesh, int part, int bucket, int detail, Material skin, ShadowCastingMode cast, Bounds bounds)
        {
            int n = count[bucket]; if (n == 0) return; var p = blocks[b++]; p.SetBuffer("_Men", men); p.SetBuffer("_Bones", bones[team]); p.SetInteger("_First", first[bucket]); p.SetInteger("_BoneCount", teams[team].bones); p.SetFloat("_Detail", detail); Triangles += n * (int)mesh.GetIndexCount(part) / 3;
            Graphics.RenderMeshPrimitives(new RenderParams(skin) { worldBounds = bounds, matProps = p, shadowCastingMode = cast, receiveShadows = true }, mesh, part, n);
        }
    }
}
