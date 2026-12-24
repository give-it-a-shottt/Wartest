using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Mathematics;
using Random = System.Random;

namespace WayHome.War.EditorTools
{
    /// <summary>면을 하나씩 쌓아 모양을 만든다. 재질 이름마다 한 덩어리이고, UV는 실제 크기(m)이다.</summary>
    sealed class Kit
    {
        sealed class Part { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector4> t = new(); public readonly List<Color32> c = new(); public readonly List<Vector2> uv = new(); public readonly List<int> i = new(); }
        readonly Dictionary<string, Part> parts = new(); Part At(string m) => parts.TryGetValue(m, out var p) ? p : parts[m] = new Part(); public bool Empty => parts.Count == 0; public int Triangles => parts.Values.Sum(p => p.i.Count / 3); public string[] Materials => parts.Keys.ToArray();
        public Matrix4x4 space = Matrix4x4.identity;
        public static Color Shade(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Soot(Color c, float dirt) { c.a = Mathf.Clamp01(c.a - dirt); return c; }

        /// a 왼쪽 아래, b 오른쪽 아래, c 오른쪽 위, d 왼쪽 위 (앞에서 볼 때). area를 주면 그림의 그 칸을 쓴다
        public void Quad(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Rect? area = null, float topSoot = 0f)
        {
            var p = At(m); a = space.MultiplyPoint3x4(a); b = space.MultiplyPoint3x4(b); c = space.MultiplyPoint3x4(c); d = space.MultiplyPoint3x4(d); Vector3 t = (b - a).normalized, n = Vector3.Cross(d - a, b - a).normalized; if (n == Vector3.zero) n = Vector3.Cross(c - b, b - a).normalized; Vector3 u = Vector3.Cross(t, n); int k = p.v.Count;
            // 방마다 다른 값을 칠해 두면 전기가 들어올 때 창이 따로따로 켜진다
            if (m == "Rooms") { Vector3 mid = (a + c) * .5f; float r = Mathf.Sin(mid.x * 12.9898f + mid.y * 78.233f + mid.z * 37.719f) * 43758.5453f; color = new Color(r - Mathf.Floor(r), 1, 1, 1); }
            Color32 low = color, high = topSoot > 0f ? Soot(color, topSoot) : color; foreach (var (q, s, w) in new[] { (a, 0f, 0f), (b, 1f, 0f), (c, 1f, 1f), (d, 0f, 1f) }) { p.v.Add(q); p.n.Add(n); p.t.Add(new Vector4(t.x, t.y, t.z, -1)); p.c.Add(w > 0 ? high : low); p.uv.Add(area.HasValue ? new Vector2(area.Value.x + area.Value.width * s, area.Value.y + area.Value.height * w) : new Vector2(Vector3.Dot(q, t), Vector3.Dot(q, u))); }
            p.i.AddRange(new[] { k, k + 3, k + 2, k, k + 2, k + 1 });
        }
        /// 바깥 방향이 out 쪽인 면
        public void Toward(string m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 out_, Color color, Rect? area = null) { if (Vector3.Dot(Vector3.Cross(d - a, b - a), out_) < 0f) (a, b, c, d) = (b, a, d, c); Quad(m, a, b, c, d, color, area); }
        /// 상자. skip에 넣은 면(0 -x, 1 +x, 2 -y, 3 +y, 4 -z, 5 +z)은 만들지 않는다
        public void Box(string m, Vector3 mid, Vector3 size, Color color, Quaternion? turn = null, string skip = "")
        {
            var r = turn ?? Quaternion.identity; Vector3 h = size / 2, X = r * Vector3.right * h.x, Y = r * Vector3.up * h.y, Z = r * Vector3.forward * h.z; for (int f = 0; f < 6; f++) { if (skip.IndexOf((char)('0' + f)) >= 0) continue; Vector3 n = f < 2 ? X : f < 4 ? Y : Z, a = f < 2 ? Z : f < 4 ? X : X, b = f < 2 ? Y : f < 4 ? Z : Y; if (f % 2 == 0) n = -n; Toward(m, mid + n - a - b, mid + n + a - b, mid + n + a + b, mid + n - a + b, n, color); }
        }
        /// 두 점을 잇는 막대 (네모기둥 또는 여러 모)
        public void Beam(string m, Vector3 a, Vector3 b, float w, float h, Color color) { Vector3 d = b - a; Box(m, (a + b) / 2, new Vector3(w, h, d.magnitude), color, Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > .98f ? Vector3.forward : Vector3.up)); }
        public void Tube(string m, Vector3 a, Vector3 b, float r0, float r1, Color color, int sides = 10, bool cap = false) { Vector3 d = (b - a).normalized; var q = Quaternion.LookRotation(d, Mathf.Abs(d.y) > .98f ? Vector3.forward : Vector3.up); Vector3 At(Vector3 o, float r, int k) => o + q * new Vector3(Mathf.Cos(k * 2 * Mathf.PI / sides), Mathf.Sin(k * 2 * Mathf.PI / sides)) * r; for (int k = 0; k < sides; k++) { Vector3 p = At(a, r0, k), s = At(a, r0, k + 1), e = At(b, r1, k + 1), f = At(b, r1, k); Toward(m, p, s, e, f, (p + s) / 2 - a, color); if (cap) { if (Vector3.Dot(Vector3.Cross(e - b, f - b), d) > 0f) Quad(m, b, f, e, b, color); else Quad(m, b, e, f, b, color); } } }

        /// 빛을 구울 UV까지 넣는다. 모든 면이 네 점짜리 하나라서 면마다 제 자리를 준다
        public Mesh BakeLit(string name, float perMetre = 8f)
        {
            var m = Bake(name); var all = parts.Values.ToArray(); var quads = new List<(int first, Vector2 size, Part p, int k)>(); int at = 0; foreach (var p in all) { for (int k = 0; k + 3 < p.v.Count; k += 4) quads.Add((at + k, new Vector2(Mathf.Max((p.v[k + 1] - p.v[k]).magnitude, (p.v[k + 2] - p.v[k + 3]).magnitude), Mathf.Max((p.v[k + 3] - p.v[k]).magnitude, (p.v[k + 2] - p.v[k + 1]).magnitude)) * perMetre, p, k)); at += p.v.Count; }
            const float Pad = 3f; double area = 0; float widest = 0; foreach (var q in quads) { area += (q.size.x + Pad) * (q.size.y + Pad); widest = Mathf.Max(widest, q.size.x + Pad); } float wide = Mathf.Max(widest, Mathf.Sqrt((float)area) * 1.06f), x = 0, y = 0, row = 0; var uv = new Vector2[at]; foreach (var q in quads.OrderByDescending(q => q.size.y))
            {
                if (x + q.size.x + Pad > wide) { x = 0; y += row; row = 0; } row = Mathf.Max(row, q.size.y + Pad); Vector2 o = new(x + Pad / 2, y + Pad / 2); uv[q.first] = o; uv[q.first + 1] = o + new Vector2(q.size.x, 0); uv[q.first + 2] = o + q.size; uv[q.first + 3] = o + new Vector2(0, q.size.y); x += q.size.x + Pad;
            }
            float side = Mathf.Max(wide, y + row); for (int i = 0; i < uv.Length; i++) uv[i] /= side; m.SetUVs(1, uv); return m;
        }

        public Mesh Bake(string name)
        {
            var all = parts.Values.ToArray(); int n = all.Sum(p => p.v.Count), at = 0, from = 0; var mesh = new Mesh { name = name, indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; var array = Mesh.AllocateWritableMeshData(1); var data = array[0];
            data.SetVertexBufferParams(n, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)); var v = data.GetVertexData<Vertex>(); int total = all.Sum(p => p.i.Count); data.SetIndexBufferParams(total, mesh.indexFormat); bool wide = n > 65000; var i32 = wide ? data.GetIndexData<uint>() : default; var i16 = wide ? default : data.GetIndexData<ushort>(); data.subMeshCount = all.Length; var box = new Bounds(all[0].v[0], Vector3.zero);
            static sbyte4 S(Vector3 a, float w) => new() { x = (sbyte)Mathf.RoundToInt(a.x * 127), y = (sbyte)Mathf.RoundToInt(a.y * 127), z = (sbyte)Mathf.RoundToInt(a.z * 127), w = (sbyte)(w * 127) };
            for (int s = 0; s < all.Length; s++) { var p = all[s]; for (int k = 0; k < p.v.Count; k++) { box.Encapsulate(p.v[k]); v[at + k] = new Vertex { position = p.v[k], normal = S(p.n[k], 0), tangent = S(p.t[k], p.t[k].w), color = p.c[k], uv = p.uv[k] }; } for (int k = 0; k < p.i.Count; k++) if (wide) i32[from + k] = (uint)(p.i[k] + at); else i16[from + k] = (ushort)(p.i[k] + at); data.SetSubMesh(s, new SubMeshDescriptor(from, p.i.Count), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); from += p.i.Count; at += p.v.Count; }
            Mesh.ApplyAndDisposeWritableMeshData(array, mesh, MeshUpdateFlags.DontRecalculateBounds); mesh.bounds = box; for (int s = 0; s < all.Length; s++) { var d = mesh.GetSubMesh(s); d.bounds = box; mesh.SetSubMesh(s, d, MeshUpdateFlags.DontRecalculateBounds); } return mesh;
        }
        struct sbyte4 { public sbyte x, y, z, w; }
        struct Vertex { public Vector3 position; public sbyte4 normal, tangent; public Color32 color; public Vector2 uv; }
    }

    /// <summary>벽 한 면: 밖에서 볼 때 왼쪽 아래가 원점, x 오른쪽, y 위, d 밖</summary>
    readonly struct Face
    {
        public readonly Vector3 o, r, n; public Face(Vector3 origin, Vector3 right, Vector3 outward) { o = origin; r = right; n = outward; }
        public Vector3 P(float x, float y, float d = 0) => o + r * x + Vector3.up * y + n * d;
        public void Rect(Kit k, string m, float x0, float y0, float x1, float y1, float d, Color c, Rect? area = null, float topSoot = 0f) { if (x1 - x0 > .001f && y1 - y0 > .001f) k.Quad(m, P(x0, y0, d), P(x1, y0, d), P(x1, y1, d), P(x0, y1, d), c, area, topSoot); }
        /// 벽에서 out만큼 나온 상자
        public void Slab(Kit k, string m, float x0, float y0, float x1, float y1, float d0, float d1, Color c, bool back = false) { Rect(k, m, x0, y0, x1, y1, d1, c); k.Toward(m, P(x0, y0, d0), P(x0, y0, d1), P(x0, y1, d1), P(x0, y1, d0), -r, c); k.Toward(m, P(x1, y0, d0), P(x1, y0, d1), P(x1, y1, d1), P(x1, y1, d0), r, c); k.Toward(m, P(x0, y1, d0), P(x1, y1, d0), P(x1, y1, d1), P(x0, y1, d1), Vector3.up, c); k.Toward(m, P(x0, y0, d0), P(x1, y0, d0), P(x1, y0, d1), P(x0, y0, d1), Vector3.down, c); if (back) k.Toward(m, P(x0, y0, d0), P(x1, y0, d0), P(x1, y1, d0), P(x0, y1, d0), -n, c); }
    }

    /// <summary>시가지의 건물과 거리 시설. 모두 원점이 땅에 닿은 가운데이고 앞은 -z이다.</summary>
    static partial class CityKit
    {
        static Color C(float r, float g, float b, float a = 1f) => new(r, g, b, a); static readonly Color White = C(1, 1, 1), Frame = C(.80f, .80f, .78f), Dark = C(.10f, .10f, .105f), Raw = C(.80f, .79f, .76f), Black = C(.05f, .05f, .05f);
        static float F(Random q, float a, float b) => a + (b - a) * (float)q.NextDouble();
        static T Pick<T>(Random q, params T[] a) => a[q.Next(a.Length)];

        // ---------------------------------------------------------------- 그림의 칸
        /// 창 하나의 크기(m)에 맞게 방 그림에서 잘라 쓴다
        static Rect Room(int i, float w, float h, float slide = .5f) { float tw = .25f, th = 1f / 6f, k = Mathf.Min(1f, w / 3.2f), j = Mathf.Min(1f, h / 2.13f); if (i is 0 or 1 or 4 or 15) k = j = 1f; return new Rect((i % 4) * tw + (tw * (1 - k)) * slide + .001f, 1f - (i / 4 + 1) * th + (th * (1 - j)) * .35f + .001f, tw * k - .002f, th * j - .002f); }
        public static Rect Shop(int i) => new((i % 3) * 682f / 2048f + .001f, 1f - (i / 3 + 1) * 114f / 2048f + .0008f, 682f / 2048f - .002f, 114f / 2048f - .0016f);
        public static Rect Tall(int i) => new(i * 113f / 2048f + .0006f, 1f - (1368f + 340f) / 2048f + .0008f, 113f / 2048f - .0012f, 340f / 2048f - .0016f);
        public static Rect Banner(int i) => new(.001f, 1f - (1708f + 102f * (i + 1)) / 2048f + .0008f, .998f, 102f / 2048f - .0016f);
        public static Rect Plate(int i) => new(i * .125f + .0008f, 1f - 2048f / 2048f + .0008f, .125f - .0016f, 136f / 2048f - .0016f);
        public static Rect Digit(int i) => new(i / 12f, 1f - 400f / 1024f, 1f / 12f, 260f / 1024f);
        public static Rect Arrow(int i) => new(i * .125f, .004f, .125f, .49f);
        public static Rect Paint(Random q, float w, float l) { float a = Mathf.Min(w / 1.2f, 1f) * .10f, b = Mathf.Min(l / 2.4f, 1f) * .46f; return new Rect(.885f + F(q, 0, .10f - a), .016f + F(q, 0, .46f - b), a, b); }

        // ---------------------------------------------------------------- 창
        enum Win { Living, Bed, Small, Office, Stair }
        static string Skin = "CityWall";      // 창 둘레 벽의 재질
        /// 벽 한 칸에 창 하나를 낸다. 가까이서는 벽 두께와 창틀이 있고, 멀리서는 벽 위에 얹은 판이다
        static void Window(Kit k, bool far, Face f, float x0, float y0, float x1, float y1, float a0, float b0, float a1, float b1, Win kind, int room, Color wall, float dirt, Random q)
        {
            float slide = F(q, 0, 1); var frame = kind == Win.Office ? C(.22f, .22f, .23f) : Frame; var view = Room(room, a1 - a0, b1 - b0, slide); if (dirt > .35f) frame = Kit.Shade(frame, .35f);
            if (far) { f.Rect(k, "CityMetal", a0, b0, a1, b1, .02f, frame); float m_ = (a0 + a1) / 2; f.Rect(k, "Rooms", a0 + .07f, b0 + .07f, m_ - .03f, b1 - .07f, .05f, White, new Rect(view.x, view.y, view.width / 2, view.height)); f.Rect(k, "Rooms", m_ + .03f, b0 + .07f, a1 - .07f, b1 - .07f, .05f, White, new Rect(view.x + view.width / 2, view.y, view.width / 2, view.height)); if (kind == Win.Living) f.Rect(k, "CityMetal", a0, b0 + .92f, a1, b0 + 1.0f, .08f, frame); return; }
            var low = Kit.Soot(wall, dirt); var up = Mathf.Min(.9f, dirt + (room >= 18 && room < 20 ? .55f : 0f)); f.Rect(k, Skin, x0, y0, x1, b0, 0, low); f.Rect(k, Skin, x0, b0, a0, b1, 0, low); f.Rect(k, Skin, a1, b0, x1, b1, 0, low); f.Rect(k, Skin, x0, b1, x1, y1, 0, Kit.Soot(wall, up));
            const float e = -.15f; var side = Kit.Shade(low, .86f); k.Toward(Skin, f.P(a0, b0, 0), f.P(a0, b0, e), f.P(a0, b1, e), f.P(a0, b1, 0), f.r, side); k.Toward(Skin, f.P(a1, b0, 0), f.P(a1, b0, e), f.P(a1, b1, e), f.P(a1, b1, 0), -f.r, side); k.Toward(Skin, f.P(a0, b1, 0), f.P(a1, b1, 0), f.P(a1, b1, e), f.P(a0, b1, e), Vector3.down, side);
            f.Slab(k, "CityConcrete", a0 - .04f, b0 - .07f, a1 + .04f, b0 + .005f, e, .05f, Kit.Soot(C(.86f, .85f, .82f), dirt));
            // 창틀: 테두리, 가운데, 두 짝의 살
            void Bar(float p0, float s0, float p1, float s1, float d) { f.Rect(k, "CityMetal", p0, s0, p1, s1, d, frame); if (p1 - p0 < s1 - s0) { k.Toward("CityMetal", f.P(p0, s0, d), f.P(p0, s0, e), f.P(p0, s1, e), f.P(p0, s1, d), -f.r, frame); k.Toward("CityMetal", f.P(p1, s0, d), f.P(p1, s0, e), f.P(p1, s1, e), f.P(p1, s1, d), f.r, frame); } else { k.Toward("CityMetal", f.P(p0, s1, d), f.P(p1, s1, d), f.P(p1, s1, e), f.P(p0, s1, e), Vector3.up, frame); k.Toward("CityMetal", f.P(p0, s0, d), f.P(p1, s0, d), f.P(p1, s0, e), f.P(p0, s0, e), Vector3.down, frame); } }
            const float g = .055f; float d0 = e + .06f, mid = (a0 + a1) / 2; Bar(a0, b0, a1, b0 + g, d0); Bar(a0, b1 - g, a1, b1, d0); Bar(a0, b0 + g, a0 + g, b1 - g, d0); Bar(a1 - g, b0 + g, a1, b1 - g, d0); if (a1 - a0 > .9f) Bar(mid - .035f, b0 + g, mid + .035f, b1 - g, d0 + .015f); if (kind == Win.Office) { Bar(a0 + g, b0 + (b1 - b0) * .30f, a1 - g, b0 + (b1 - b0) * .30f + .045f, d0); }
            f.Rect(k, "Rooms", a0 + g, b0 + g, a1 - g, b1 - g, e + .012f, White, view);
            if (kind == Win.Living)          // 바깥 난간
            {
                float t = b0 + 1.02f; f.Slab(k, "CityMetal", a0, t - .03f, a1, t + .02f, .02f, .07f, frame); f.Slab(k, "CityMetal", a0, b0 + .06f, a1, b0 + .10f, .02f, .06f, frame); int n = Mathf.RoundToInt((a1 - a0) / .155f); for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(a0 + .012f, a1 - .012f, (float)i / n); f.Rect(k, "CityMetal", x - .009f, b0 + .10f, x + .009f, t - .03f, .045f, frame); }
            }
        }

        /// 벽에 단 에어컨 바깥 기계
        static void Cooler(Kit k, Face f, float x, float y, Random q) { var c = Kit.Shade(C(.82f, .82f, .78f), F(q, .8f, 1f)); f.Slab(k, "CityMetal", x, y, x + .82f, y + .62f, .10f, .42f, c); f.Rect(k, "CityMetal", x + .08f, y + .07f, x + .54f, y + .55f, .425f, C(.10f, .10f, .10f)); f.Rect(k, "CityMetal", x + .11f, y + .29f, x + .51f, y + .33f, .43f, c); f.Rect(k, "CityMetal", x + .29f, y + .10f, x + .33f, y + .52f, .43f, c); f.Slab(k, "CityMetal", x + .06f, y - .05f, x + .11f, y, 0, .44f, Dark); f.Slab(k, "CityMetal", x + .70f, y - .05f, x + .75f, y, 0, .44f, Dark); f.Slab(k, "CityMetal", x + .84f, y - .9f, x + .88f, y + .3f, 0, .05f, C(.75f, .73f, .68f)); }

        /// 마지막으로 만든 건물에서 뚫린 칸의 바닥 (건물 안의 자리, 바깥쪽 방향). 창가의 사수가 선다
        public static readonly List<(Vector3 at, Vector3 n)> Holes = new();
        /// 포탄에 뚫린 칸: 부서진 바닥판과 그을린 안쪽
        static void Hole(Kit k, bool far, Face f, float x0, float y0, float x1, float y1, Color wall, Random q)
        {
            if (!far) Holes.Add((f.P((x0 + x1) / 2, y0, -1.1f), f.n)); float D = far ? 2.2f : 4.6f; var burnt = C(.36f, .34f, .32f, .25f); f.Rect(k, "CityWall", x0, y0, x1, y1, -D, burnt); k.Toward("CityConcrete", f.P(x0, y0, 0), f.P(x1, y0, 0), f.P(x1, y0, -D), f.P(x0, y0, -D), Vector3.up, C(.5f, .48f, .46f, .4f)); k.Toward("CityConcrete", f.P(x0, y1, 0), f.P(x1, y1, 0), f.P(x1, y1, -D), f.P(x0, y1, -D), Vector3.down, C(.4f, .39f, .38f, .3f)); if (far) return;
            foreach (var (x, n) in new[] { (x0, f.r), (x1, -f.r) }) k.Toward("CityWall", f.P(x, y0, 0), f.P(x, y0, -D), f.P(x, y1, -D), f.P(x, y1, 0), n, burnt);
            f.Slab(k, "CityConcrete", x0, y0 - .24f, x1, y0, -.4f, F(q, -.25f, .05f), C(.62f, .60f, .57f, .7f)); for (float x = x0 + F(q, .05f, .4f); x < x1; x += F(q, .3f, .9f)) { Vector3 a = f.P(x, y0 - .10f, -.2f), b = a + f.n * F(q, .3f, .9f) + f.r * F(q, -.2f, .2f) + Vector3.down * F(q, -.1f, .5f); k.Beam("CityMetal", a, b, .018f, .018f, C(.30f, .17f, .10f)); }
            for (int i = 0; i < 9; i++) { float s = F(q, .12f, .55f); k.Box("CityConcrete", f.P(F(q, x0, x1), y0 + s * .3f, F(q, -2.6f, -.15f)), new Vector3(s, s * F(q, .4f, .8f), s * F(q, .5f, 1.1f)), C(.62f, .60f, .57f, F(q, .5f, .9f)), Quaternion.Euler(F(q, -25, 25), F(q, 0, 360), F(q, -25, 25))); }
            for (int i = 0; i < 5; i++) { float s = F(q, .15f, .5f), side = q.Next(2) == 0 ? x0 : x1; k.Box("CityConcrete", f.P(side + F(q, -.15f, .15f), F(q, y0, y1), F(q, -.18f, .02f)), new Vector3(s, s * 1.3f, .22f), Kit.Soot(wall, F(q, .2f, .6f)), Quaternion.LookRotation(f.n) * Quaternion.Euler(0, 0, F(q, 0, 90))); }
        }

        struct Bite { public int face; public float x, y, r; }
        /// 칸의 가운데가 부서진 자리에서 얼마나 떨어졌나. 0보다 작으면 뚫렸다
        static float Bitten(Bite[] bites, int face, float x, float y, int salt) { float d = 99f; if (bites != null) foreach (var b in bites) if (b.face == face) d = Mathf.Min(d, new Vector2(x - b.x, y - b.y).magnitude - b.r - .9f * Mathf.Sin(salt * 12.9f)); return d; }
        /// 가까운 벽은 어디까지 그을렸나: 불은 위로 번진다
        static float Scorch(Bite[] bites, int face, float x, float y) { float s = 0; if (bites != null) foreach (var b in bites) if (b.face == face) { float dx = (x - b.x) / b.r, dy = (y - b.y) / b.r; dy = dy > 0 ? dy * .42f : dy; s = Mathf.Max(s, Mathf.Clamp01(1.75f - Mathf.Sqrt(dx * dx + dy * dy)) * .8f); } return s; }

        // ---------------------------------------------------------------- 아파트
        public sealed class Look { public Color wall, band, foot, mark; }
        public static readonly Look[] Flats = { new() { wall = C(.90f, .88f, .83f), band = C(.52f, .47f, .41f), foot = C(.40f, .36f, .33f), mark = C(.16f, .20f, .30f) }, new() { wall = C(.86f, .88f, .90f), band = C(.36f, .46f, .56f), foot = C(.46f, .47f, .48f), mark = C(.10f, .24f, .42f) }, new() { wall = C(.92f, .90f, .86f), band = C(.70f, .42f, .26f), foot = C(.44f, .38f, .34f), mark = C(.42f, .18f, .10f) } };
        public const float Storey = 2.85f;

        /// 한 층에 네 집인 판 모양 아파트. 길이 44, 두께 11.6
        public static void Flat(Kit k, bool far, int floors, Look s, int seed, bool hurt)
        {
            var q = new Random(seed); const float L = 44f, W = 11.6f, B = -1.2f; float H = floors * Storey + .5f, top = H + .15f; var bites = !hurt ? null : new[] { new Bite { face = 0, x = F(q, 10, 34), y = F(q, .45f, .75f) * H, r = F(q, 3.6f, 5.2f) }, new Bite { face = 0, x = F(q, 4, 40), y = F(q, .2f, .4f) * H, r = F(q, 1.6f, 2.4f) }, new Bite { face = 1, x = F(q, 8, 36), y = F(q, .3f, .8f) * H, r = F(q, 2.2f, 3.6f) } };
            var front = new Face(new Vector3(-L / 2, 0, -W / 2), Vector3.right, Vector3.back); var rear = new Face(new Vector3(L / 2, 0, W / 2), Vector3.left, Vector3.forward);
            float[] xs = { 0, 3.1f, 7.9f, 11f }; if (far) for (int side = 0; side < 2; side++) { var f = side == 0 ? front : rear; f.Rect(k, "CityWall", 0, Storey * 2 + .5f, L, H, 0, s.wall); f.Rect(k, "CityStone", 0, B, L, Storey * 2 + .5f, 0, s.foot); }
            front.Rect(k, "CityStone", 0, B, L, .5f, .02f, s.foot); rear.Rect(k, "CityStone", 0, B, L, .5f, .02f, s.foot);
            for (int e = 0; e < floors; e++)
            {
                float y0 = .5f + e * Storey, y1 = y0 + Storey; var w0 = e < 2 ? s.foot : s.wall; if (e >= floors - 1) w0 = s.band;
                for (int u = 0; u < 4; u++) for (int c = 0; c < 3; c++)
                {
                    float x0 = u * 11f + xs[c], x1 = u * 11f + xs[c + 1], mx = (x0 + x1) / 2, my = (y0 + y1) / 2; int salt = e * 97 + u * 13 + c + seed; if (Bitten(bites, 0, mx, my, salt) < 0f) { Hole(k, far, front, x0, y0, x1, y1, w0, q); continue; }
                    float dirt = Scorch(bites, 0, mx, my); int room = dirt > .35f ? 18 + q.Next(2) : dirt > .02f || q.Next(9) == 0 ? 16 + q.Next(2) : c == 1 ? Pick(q, 0, 0, 2, 3, 5, 5, 6, 8, 8, 13, 11, 12, 14, 14, 15, 1) : Pick(q, 0, 1, 1, 2, 3, 4, 7, 9, 10, 11, 12, 14, 15); var wall = Kit.Shade(c == 1 && e >= 2 ? Color.Lerp(w0, White, .3f) : w0, F(q, .97f, 1.02f));
                    if (c == 1) Window(k, far, front, x0, y0, x1, y1, x0 + .35f, y0 + .16f, x1 - .35f, y0 + 2.42f, Win.Living, room, wall, dirt, q); else Window(k, far, front, x0, y0, x1, y1, mx - .95f, y0 + .85f, mx + .95f, y0 + 2.30f, Win.Bed, room, wall, dirt, q);
                }
                // 뒤: 부엌, 작은방, 두 집마다 계단
                for (int c = 0; c < 12; c++)
                {
                    const float w = L / 12; float x0 = c * w, x1 = x0 + w, mx = (x0 + x1) / 2, my = (y0 + y1) / 2; bool stair = c % 6 == 2; if (Bitten(bites, 1, mx, my, e * 31 + c + seed) < 0f) { Hole(k, far, rear, x0, y0, x1, y1, w0, q); continue; } float dirt = Scorch(bites, 1, mx, my); int room = dirt > .35f ? 18 + q.Next(2) : dirt > .02f ? 16 : Pick(q, 0, 1, 3, 4, 6, 9, 10, 11, 12, 14, 15, 11); var wall = stair && e >= 2 ? s.band : w0;
                    if (stair) Window(k, far, rear, x0, y0, x1, y1, mx - .75f, y0 + 1.15f, mx + .75f, y0 + 2.25f, Win.Stair, 11, wall, dirt, q); else if (c % 3 == 0) Window(k, far, rear, x0, y0, x1, y1, mx - .62f, y0 + 1.25f, mx + .62f, y0 + 2.15f, Win.Small, room, wall, dirt, q); else Window(k, far, rear, x0, y0, x1, y1, mx - .9f, y0 + .95f, mx + .9f, y0 + 2.25f, Win.Bed, room, wall, dirt, q);
                    if (!far && !stair && q.Next(4) == 0 && dirt < .1f) Cooler(k, rear, mx + .95f, y0 + .35f, q);
                }
            }
            if (!far) { for (int u = 1; u < 4; u++) front.Slab(k, "CityWall", u * 11f - .14f, .5f, u * 11f + .14f, H, 0, .32f, s.band); foreach (float x in new[] { 3.4f, 18f, 25.4f, 40f }) rear.Slab(k, "CityMetal", x, 0, x + .07f, H - 1f, .04f, .11f, C(.66f, .46f, .06f)); foreach (float x in new[] { .3f, 21.9f, 43.5f }) { front.Slab(k, "CityMetal", x, 0, x + .10f, H, .02f, .12f, C(.72f, .71f, .67f)); rear.Slab(k, "CityMetal", x, 0, x + .10f, H, .02f, .12f, C(.72f, .71f, .67f)); } }
            // 입구: 계단마다 하나, 처마와 유리문
            for (int c = 0; c < 2; c++) { float mx = (c * 6 + 2.5f) * L / 12; rear.Slab(k, "CityConcrete", mx - 2.0f, 2.75f, mx + 2.0f, 2.98f, 0, 2.2f, C(.80f, .79f, .76f)); foreach (int g in new[] { -1, 1 }) rear.Slab(k, "CityStone", mx + g * 1.8f - .16f, B, mx + g * 1.8f + .16f, 2.75f, 0, 2.0f, s.foot); rear.Rect(k, "Rooms", mx - 1.55f, .0f, mx + 1.55f, 2.70f, .06f, White, Room(23, 3f, 2.1f)); foreach (float x in new[] { -1.6f, -.03f, 1.54f }) rear.Slab(k, "CityMetal", mx + x, 0, mx + x + .06f, 2.72f, .05f, .11f, Dark); }
            // 옆벽: 큰 동 번호
            foreach (int g in new[] { 0, 1 }) { var f = g == 0 ? new Face(new Vector3(-L / 2, 0, W / 2), Vector3.back, Vector3.left) : new Face(new Vector3(L / 2, 0, -W / 2), Vector3.forward, Vector3.right); f.Rect(k, "CityStone", 0, B, W, Storey * 2 + .5f, 0, s.foot); f.Rect(k, "CityWall", 0, Storey * 2 + .5f, W, H - Storey, 0, s.wall); f.Rect(k, "CityWall", 0, H - Storey, W, H, 0, s.band); f.Rect(k, "CityWall", W * .5f - .55f, Storey * 2 + .5f, W * .5f + .55f, H - Storey - 13f, .015f, s.band); f.Rect(k, "Marks", W / 2 - 1.5f, H - Storey - 5.2f, W / 2 + 1.5f, H - Storey - 1.2f, .03f, s.band, new Rect(11f / 12f, 1f - 400f / 1024f, 1f / 12f, 300f / 1024f)); }
            Roof(k, far, L, W, H, top, s, q); if (!far) foreach (float x in new[] { -11f, 11f }) { k.Box("CityWall", new Vector3(x, top + 1.6f, 1.6f), new Vector3(6.4f, 3.2f, 5.4f), s.band, null, "2"); k.Box("CityConcrete", new Vector3(x, top + 3.3f, 1.6f), new Vector3(6.9f, .22f, 5.9f), Raw); k.Tube("CityMetal", new Vector3(x + 2, top + 3.3f, 2), new Vector3(x + 2, top + 7.2f, 2), .03f, .015f, Dark, 5); } else foreach (float x in new[] { -11f, 11f }) k.Box("CityWall", new Vector3(x, top + 1.7f, 1.6f), new Vector3(6.4f, 3.4f, 5.4f), s.band, null, "2");
        }
        /// 난간벽과 옥상 바닥
        static void Roof(Kit k, bool far, float L, float W, float H, float top, Look s, Random q, float rail = 1.15f, Color? floor = null, bool door = false)
        {
            Color cap = C(.74f, .73f, .70f), deck = floor ?? C(.52f, .53f, .50f); float t = .22f; k.Toward("CityConcrete", new Vector3(-L / 2, top, -W / 2), new Vector3(L / 2, top, -W / 2), new Vector3(L / 2, top, W / 2), new Vector3(-L / 2, top, W / 2), Vector3.up, deck);
            foreach (var (x, z, sx, sz) in new[] { (0f, -W / 2 + t / 2, L, t), (0f, W / 2 - t / 2, L, t), (-L / 2 + t / 2, 0f, t, W), (L / 2 - t / 2, 0f, t, W) }) { float cut = door && x < -1f ? 1.55f : 0f; if (cut > 0f) k.Box("CityWall", new Vector3(x, (H + top) / 2, z), new Vector3(sx, top - H, sz), s.band); k.Box("CityWall", new Vector3(x, (H + top + rail) / 2, z + cut / 2), new Vector3(sx, top + rail - H, sz - cut), s.band, null, "2"); if (!far) k.Box("CityConcrete", new Vector3(x, top + rail + .05f, z + cut / 2), new Vector3(sx + .1f, .1f, sz + .1f - cut), cap); }
        }
        /// 아파트 번호 세 자리 (옆벽 두 곳)
        public static Kit Number(int number, int floors, Look s) { var k = new Kit(); float H = floors * Storey + .5f, W = 11.6f; foreach (int g in new[] { 0, 1 }) { var f = g == 0 ? new Face(new Vector3(-22, 0, W / 2), Vector3.back, Vector3.left) : new Face(new Vector3(22, 0, -W / 2), Vector3.forward, Vector3.right); string t = number.ToString(); for (int i = 0; i < t.Length; i++) f.Rect(k, "Marks", W / 2 - 3.6f + i * 2.4f, H - Storey - 10.6f, W / 2 - 1.2f + i * 2.4f, H - Storey - 6.6f, .03f, s.mark, Digit(t[i] - '0')); } return k; }

        // ---------------------------------------------------------------- 상가
        public static readonly Look[] Stores = { new() { wall = C(.62f, .36f, .26f), band = C(.40f, .25f, .19f), foot = C(.46f, .42f, .38f) }, new() { wall = C(.80f, .76f, .68f), band = C(.50f, .46f, .40f), foot = C(.42f, .39f, .35f) }, new() { wall = C(.34f, .36f, .39f), band = C(.22f, .23f, .25f), foot = C(.30f, .30f, .31f) }, new() { wall = C(.88f, .88f, .86f), band = C(.44f, .50f, .54f), foot = C(.50f, .50f, .50f) } };
        public const float Ground = 4.2f, Upper = 3.4f, Deep = 14f; public static float Tall_(int floors) => Ground + (floors - 1) * Upper + .2f;

        /// 거리에 붙은 상가. 앞(-z)에 가게와 간판이 있다. gap을 주면 1층의 그 구간(왼쪽 끝에서 잰 m)이 앞뒤로 뚫린다
        public static void Stores_(Kit k, bool far, float L, int floors, Look s, int seed, bool hurt, Vector2? gap = null, bool door = false)
        {
            var q = new Random(seed); const float W = Deep, B = -1.2f; float H = Tall_(floors) - .2f, top = H + .15f; int bays = Mathf.RoundToInt(L / 4.6f); float bw = L / bays; var bites = !hurt ? null : new[] { new Bite { face = 0, x = F(q, .2f, .8f) * L, y = F(q, .55f, .85f) * H, r = F(q, 2.4f, 3.6f) }, new Bite { face = 1, x = F(q, .2f, .8f) * L, y = F(q, .5f, .8f) * H, r = F(q, 1.8f, 2.6f) } };
            var front = new Face(new Vector3(-L / 2, 0, -W / 2), Vector3.right, Vector3.back); var rear = new Face(new Vector3(L / 2, 0, W / 2), Vector3.left, Vector3.forward); bool Open(float x) => gap.HasValue && x > gap.Value.x && x < gap.Value.y; if (far) { front.Rect(k, "CityWall", 0, Ground, L, H, 0, s.wall); rear.Rect(k, "CityWall", 0, gap.HasValue ? Ground : B, L, H, 0, s.wall); }
            // 1층 가게
            for (int c = 0; c < bays; c++)
            {
                float x0 = c * bw, x1 = x0 + bw, a0 = x0 + .32f, a1 = x1 - .32f; int sign = q.Next(36); bool shut = q.Next(3) == 0, open = Open((x0 + x1) / 2); front.Rect(k, "CityStone", x0, 3.05f, x1, Ground, 0, s.foot);
                if (!open)
                {
                    front.Rect(k, "CityStone", x0, B, a0, 3.05f, 0, s.foot); front.Rect(k, "CityStone", a1, B, x1, 3.05f, 0, s.foot); front.Rect(k, "CityStone", a0, B, a1, .12f, 0, s.foot); const float e = -.35f; if (!far) { k.Toward("CityStone", front.P(a0, .12f, 0), front.P(a0, .12f, e), front.P(a0, 3.05f, e), front.P(a0, 3.05f, 0), front.r, s.foot); k.Toward("CityStone", front.P(a1, .12f, 0), front.P(a1, .12f, e), front.P(a1, 3.05f, e), front.P(a1, 3.05f, 0), -front.r, s.foot); k.Toward("CityStone", front.P(a0, .12f, 0), front.P(a1, .12f, 0), front.P(a1, .12f, e), front.P(a0, .12f, e), Vector3.up, C(.6f, .58f, .55f)); k.Toward("CityStone", front.P(a0, 3.05f, 0), front.P(a1, 3.05f, 0), front.P(a1, 3.05f, e), front.P(a0, 3.05f, e), Vector3.down, s.foot); }
                    float d = far ? .02f : e; if (shut) { var c0 = Kit.Shade(Pick(q, C(.62f, .64f, .64f), C(.50f, .56f, .60f), C(.66f, .62f, .52f)), F(q, .8f, 1f)); if (far) front.Rect(k, "CityMetal", a0, .12f, a1, 3.05f, d, c0); else for (int i = 0; i < 24; i++) { float y = .12f + i * .122f; k.Quad("CityMetal", front.P(a0, y, d), front.P(a1, y, d), front.P(a1, y + .122f, d + (i % 2 == 0 ? .035f : -.035f)), front.P(a0, y + .122f, d + (i % 2 == 0 ? .035f : -.035f)), c0); } }
                    else { bool broken = hurt || q.Next(3) == 0; int room = broken ? Pick(q, 16, 17, 23) : Pick(q, 20, 20, 21, 21, 23, 14, 22); front.Rect(k, "Rooms", a0, .12f, a1, 3.05f, d + .01f, White, Room(room, 3.2f, 2.13f)); if (!far) { void Post(float p0, float s0, float p1, float s1) => front.Slab(k, "CityMetal", p0, s0, p1, s1, d, d + .07f, Dark); Post(a0, .12f, a1, .28f); Post(a0, 2.95f, a1, 3.05f); Post(a0, .28f, a0 + .06f, 2.95f); Post(a1 - .06f, .28f, a1, 2.95f); float m1 = a0 + (a1 - a0) * .36f, m2 = a0 + (a1 - a0) * .64f; Post(m1 - .03f, .28f, m1 + .03f, 2.95f); Post(m2 - .03f, .28f, m2 + .03f, 2.95f); Post(a0, 2.32f, a1, 2.37f); front.Slab(k, "CityMetal", m1 + .10f, .95f, m1 + .13f, 1.55f, d + .07f, d + .11f, C(.8f, .8f, .8f)); } }
                }
                // 간판
                float tilt = !far && hurt && q.Next(3) == 0 ? F(q, -.35f, .35f) : 0f; front.Slab(k, "CityMetal", x0 + .10f, 3.15f, x1 - .10f, 3.98f, 0, far ? .1f : .22f, C(.20f, .20f, .20f)); Vector3 a = front.P(x0 + .12f, 3.17f - tilt, .23f), b = front.P(x1 - .12f, 3.17f + tilt, .23f); k.Quad("Signs", a, b, b + Vector3.up * .79f, a + Vector3.up * .79f, White, Shop(sign));
            }
            // 위층: 칸마다 넓은 창, 층 사이에 간판
            for (int e = 1; e < floors; e++)
            {
                float y0 = Ground + (e - 1) * Upper, y1 = y0 + Upper; for (int c = 0; c < bays; c++)
                {
                    float x0 = c * bw, x1 = x0 + bw, mx = (x0 + x1) / 2, my = (y0 + y1) / 2; if (Bitten(bites, 0, mx, my, e * 17 + c + seed) < 0f) { Hole(k, far, front, x0, y0, x1, y1, s.wall, q); continue; } float dirt = Scorch(bites, 0, mx, my); int room = dirt > .35f ? 18 + q.Next(2) : dirt > .02f ? 16 + q.Next(2) : Pick(q, 22, 22, 10, 9, 5, 11, 14, 14, 15, 4, 16, 21); Window(k, far, front, x0, y0, x1, y1, x0 + .30f, y0 + 1.12f, x1 - .30f, y0 + 2.92f, Win.Office, room, s.wall, dirt, q);
                    if (q.Next(10) < 6 && dirt < .3f) { front.Slab(k, "CityMetal", x0 + .22f, y0 + .16f, x1 - .22f, y0 + .90f, 0, .16f, C(.22f, .22f, .22f)); front.Rect(k, "Signs", x0 + .24f, y0 + .18f, x1 - .24f, y0 + .88f, .165f, White, Shop(q.Next(36))); }
                }
            }
            // 튀어나온 세로 간판
            foreach (float x in new[] { .35f, L - .35f }) for (int e = 1; e < floors; e++) { if (q.Next(5) == 0) continue; float y = Ground + (e - 1) * Upper + .5f; int i = q.Next(18); foreach (int g in new[] { -1, 1 }) k.Toward("Signs", front.P(x + g * .09f, y, .20f), front.P(x + g * .09f, y, 1.05f), front.P(x + g * .09f, y + 2.55f, 1.05f), front.P(x + g * .09f, y + 2.55f, .20f), front.r * g, White, Tall(i)); if (!far) { k.Toward("CityMetal", front.P(x - .09f, y, 1.05f), front.P(x + .09f, y, 1.05f), front.P(x + .09f, y + 2.55f, 1.05f), front.P(x - .09f, y + 2.55f, 1.05f), front.n, Dark); k.Toward("CityMetal", front.P(x - .09f, y, .2f), front.P(x + .09f, y, .2f), front.P(x + .09f, y, 1.05f), front.P(x - .09f, y, 1.05f), Vector3.down, Dark); foreach (float g in new[] { .4f, 2.1f }) front.Slab(k, "CityMetal", x - .03f, y + g, x + .03f, y + g + .06f, 0, .22f, Dark); } }
            // 뒤: 작은 창, 에어컨, 배관
            int rb = Mathf.RoundToInt(L / 3.4f); float rw = L / rb; for (int e = 0; e < floors; e++) for (int c = 0; c < rb; c++)
            {
                float x0 = c * rw, x1 = x0 + rw, mx = (x0 + x1) / 2, y0 = e == 0 ? 0 : Ground + (e - 1) * Upper, y1 = e == 0 ? Ground : y0 + Upper; if (e == 0 && gap.HasValue && Open(L - mx)) { rear.Rect(k, "CityWall", x0, 3.05f, x1, Ground, 0, s.wall); continue; } if (e == 0 && !far) rear.Rect(k, "CityWall", x0, B, x1, 0, 0, s.wall); if (e == 0 && far && gap.HasValue) rear.Rect(k, "CityWall", x0, B, x1, Ground, 0, s.wall); if (Bitten(bites, 1, mx, (y0 + y1) / 2, e * 19 + c) < 0f) { Hole(k, far, rear, x0, y0, x1, y1, s.wall, q); continue; } float dirt = Scorch(bites, 1, mx, (y0 + y1) / 2);
                Window(k, far, rear, x0, y0, x1, y1, mx - .7f, y0 + 1.25f, mx + .7f, y0 + 2.35f, Win.Small, dirt > .3f ? 18 : Pick(q, 11, 9, 4, 15, 16, 12), s.wall, dirt, q); if (!far && q.Next(5) < 2 && x1 - mx > 1.5f) Cooler(k, rear, mx + .78f, y0 + .5f, q);
            }
            if (!far) foreach (float x in new[] { .5f, L * .52f, L - .7f }) rear.Slab(k, "CityMetal", x, gap.HasValue && Open(L - x) ? Ground : 0, x + .11f, H, .03f, .14f, C(.58f, .57f, .54f));
            foreach (int g in new[] { 0, 1 }) { var f = g == 0 ? new Face(new Vector3(-L / 2, 0, W / 2), Vector3.back, Vector3.left) : new Face(new Vector3(L / 2, 0, -W / 2), Vector3.forward, Vector3.right); f.Rect(k, "CityWall", 0, B, W, H, 0, Kit.Shade(s.wall, .95f)); for (int e = 1; e < floors; e++) { float y = Ground + (e - 1) * Upper; var v = Room(Pick(q, 11, 9, 15, 4), 1.4f, 1.1f); foreach (float x in new[] { 3.6f, 9.4f }) { f.Rect(k, "CityMetal", x, y + 1.2f, x + 1.4f, y + 2.35f, .02f, Frame); f.Rect(k, "Rooms", x + .06f, y + 1.26f, x + 1.34f, y + 2.29f, .03f, White, v); if (!far) f.Slab(k, "CityConcrete", x - .05f, y + 1.13f, x + 1.45f, y + 1.2f, 0, .06f, Raw); } } }
            // 옥상: 초록 방수칠, 계단실, 물탱크, 기계
            Roof(k, far, L, W, H, top, s, q, 1.1f, C(.20f, .38f, .26f), door); k.Box("CityWall", new Vector3(L / 2 - 3.2f, top + 1.35f, 3.6f), new Vector3(4.2f, 2.7f, 5f), s.wall, null, "2"); k.Box("CityConcrete", new Vector3(L / 2 - 3.2f, top + 2.78f, 3.6f), new Vector3(4.6f, .18f, 5.4f), Raw); if (far) return;
            k.Box("CityMetal", new Vector3(L / 2 - 5.33f, top + 1.05f, 3.4f), new Vector3(.06f, 2.05f, .95f), C(.35f, .42f, .46f)); k.Tube("CityMetal", new Vector3(L / 2 - 3.6f, top + 2.9f, 3.4f), new Vector3(L / 2 - 3.6f, top + 4.7f, 3.4f), 1.0f, 1.0f, Pick(q, C(.72f, .60f, .12f), C(.16f, .32f, .52f)), 16, true); for (int i = 0; i < 4; i++) { float x = -L / 2 + 2.2f + i * 1.7f, z = W / 2 - 1.4f; k.Box("CityMetal", new Vector3(x, top + .5f, z), new Vector3(1.0f, .95f, .75f), Kit.Shade(C(.78f, .78f, .74f), F(q, .8f, 1f)), null, "2"); k.Tube("CityMetal", new Vector3(x, top + .97f, z), new Vector3(x, top + 1.03f, z), .34f, .34f, Dark, 14, true); }
        }
        /// 뚫린 1층의 안쪽: 기둥, 벽, 천장의 배선, 쓰러진 진열대
        public static void Passage(Kit k, float x0, float x1, int seed)
        {
            var q = new Random(seed); float W = Deep, h = 3.05f; Color wall = C(.74f, .73f, .69f, .8f), floor = C(.60f, .59f, .56f, .8f); k.Toward("CityStone", new Vector3(x0, .10f, -W / 2), new Vector3(x1, .10f, -W / 2), new Vector3(x1, .10f, W / 2), new Vector3(x0, .10f, W / 2), Vector3.up, floor); k.Toward("CityWall", new Vector3(x0, h, -W / 2), new Vector3(x1, h, -W / 2), new Vector3(x1, h, W / 2), new Vector3(x0, h, W / 2), Vector3.down, C(.66f, .66f, .64f, .6f));
            k.Toward("CityWall", new Vector3(x0, -1, -W / 2), new Vector3(x0, -1, W / 2), new Vector3(x0, h, W / 2), new Vector3(x0, h, -W / 2), Vector3.right, wall); k.Toward("CityWall", new Vector3(x1, -1, -W / 2), new Vector3(x1, -1, W / 2), new Vector3(x1, h, W / 2), new Vector3(x1, h, -W / 2), Vector3.left, wall);
            foreach (float z in new[] { -2.4f, 2.6f }) { k.Box("CityStone", new Vector3((x0 + x1) / 2, h / 2, z), new Vector3(.55f, h, .55f), C(.70f, .68f, .64f, .75f), null, "23"); }
            // 천장 틀과 매달린 전선, 꺼진 등
            for (float z = -W / 2 + .6f; z < W / 2; z += 1.2f) if (q.Next(3) > 0) k.Box("CityMetal", new Vector3((x0 + x1) / 2, h - .02f, z), new Vector3(x1 - x0, .025f, .03f), C(.75f, .75f, .73f)); for (int i = 0; i < 6; i++) { float x = F(q, x0 + .6f, x1 - .6f), z = F(q, -W / 2 + 1, W / 2 - 1); k.Box("CityMetal", new Vector3(x, h - .10f - (i % 3 == 0 ? .3f : 0), z), new Vector3(1.2f, .06f, .24f), C(.86f, .86f, .84f), Quaternion.Euler(0, 0, i % 3 == 0 ? 17 : 0)); if (i % 2 == 0) k.Beam("CityMetal", new Vector3(x, h, z), new Vector3(x + F(q, -.3f, .3f), h - F(q, .5f, 1.1f), z + F(q, -.3f, .3f)), .012f, .012f, Black); }
            // 벽에 붙은 진열대와 바닥에 흩어진 것들
            foreach (var (x, z, turn) in new[] { (x0 + .28f, -3.4f, 90f), (x0 + .28f, -.9f, 90f), (x1 - .28f, .6f, -90f), (x1 - .28f, 3.4f, -90f) }) Shelf(k, new Vector3(x, .03f, z), Quaternion.Euler(0, turn, 0), q); Shelf(k, new Vector3(x0 + 2.0f, .03f, 4.6f), Quaternion.Euler(0, 24, 0) * Quaternion.Euler(-78, 0, 0), q);
            k.Box("CityStone", new Vector3(x1 - 1.3f, .52f, -4.6f), new Vector3(2.2f, 1.0f, .65f), C(.48f, .36f, .26f, .8f)); k.Box("CityMetal", new Vector3(x1 - 1.0f, 1.17f, -4.6f), new Vector3(.36f, .30f, .06f), Dark, Quaternion.Euler(-12, 14, 0)); for (int i = 0; i < 70; i++) { float s = F(q, .05f, .22f); var c = Pick(q, C(.70f, .16f, .10f), C(.80f, .64f, .18f), C(.18f, .36f, .60f), C(.80f, .78f, .72f), C(.52f, .50f, .47f), C(.52f, .50f, .47f)); k.Box(q.Next(3) == 0 ? "CityConcrete" : "CityMetal", new Vector3(F(q, x0 + .3f, x1 - .3f), .10f + s * .3f, F(q, -W / 2, W / 2)), new Vector3(s, s * .6f, s * F(q, .6f, 1.8f)), Kit.Soot(c, .2f), Quaternion.Euler(F(q, -14, 14), F(q, 0, 360), F(q, -14, 14))); }
        }
        static void Shelf(Kit k, Vector3 at, Quaternion turn, Random q) { var keep = k.space; k.space = keep * Matrix4x4.TRS(at, turn, Vector3.one); foreach (float x in new[] { -1.1f, 1.1f }) k.Box("CityMetal", new Vector3(x, .9f, 0), new Vector3(.03f, 1.8f, .42f), C(.80f, .80f, .78f)); k.Box("CityMetal", new Vector3(0, .9f, .2f), new Vector3(2.2f, 1.8f, .02f), C(.76f, .76f, .73f)); for (int i = 0; i < 5; i++) { float y = .1f + i * .4f; k.Box("CityMetal", new Vector3(0, y, 0), new Vector3(2.2f, .025f, .42f), C(.82f, .82f, .80f)); float x = -1.05f; while (x < 1f) { float w = F(q, .07f, .16f), h = F(q, .12f, .28f); if (q.Next(3) == 0) { k.Box("CityMetal", new Vector3(x + w / 2, y + h / 2, -.05f), new Vector3(w * .92f, h, .18f), Pick(q, C(.70f, .14f, .10f), C(.80f, .62f, .16f), C(.16f, .36f, .62f), C(.82f, .80f, .74f), C(.18f, .48f, .26f))); } x += w; } } k.space = keep; }

        // ---------------------------------------------------------------- 옥상 중계기와 바깥 계단
        /// 상가의 왼쪽 옆벽(-x)에 붙는 철제 비상계단. 원점은 벽 아래의 앞쪽 모서리이고 +z로 뻗는다. 층마다 두 번 꺾인다
        public const float StairLong = 7.6f, StairWide = 1.45f, StairOut = 3.2f;
        /// 계단의 층계참 높이들: (시작 높이, 끝 높이, 앞으로 가는가, 안쪽 줄인가)
        public static List<(float y0, float y1, bool ahead, bool inner)> Flights(int floors) { var list = new List<(float, float, bool, bool)>(); float y = 0; for (int e = 0; e < floors; e++) { float rise = (e == 0 ? Ground : Upper) / 2 + (e == floors - 1 ? .35f / 2 : 0); list.Add((y, y + rise, true, false)); y += rise; list.Add((y, y + rise, false, true)); y += rise; } return list; }
        public static void Stairs(Kit k, int floors)
        {
            var steel = C(.33f, .36f, .37f); var rust = C(.42f, .30f, .23f); float w = StairWide, run = StairLong - 2.6f; foreach (var (y0, y1, ahead, inner) in Flights(floors))
            {
                float x = -(inner ? w * .5f + .1f : w * 1.5f + .25f), z0 = ahead ? 1.3f : 1.3f + run, z1 = ahead ? 1.3f + run : 1.3f; int n = Mathf.RoundToInt((y1 - y0) / .19f); for (int i = 0; i < n; i++) { float t = (i + .5f) / n; k.Box("CityMetal", new Vector3(x, Mathf.Lerp(y0, y1, (i + 1f) / n) - .02f, Mathf.Lerp(z0, z1, t)), new Vector3(w - .12f, .035f, run / n + .03f), steel); }
                foreach (float s in new[] { -w / 2 + .03f, w / 2 - .03f }) { k.Beam("CityMetal", new Vector3(x + s, y0 - .06f, z0), new Vector3(x + s, y1 - .06f, z1), .05f, .24f, rust); k.Beam("CityMetal", new Vector3(x + s, y0 + 1.0f, z0), new Vector3(x + s, y1 + 1.0f, z1), .045f, .045f, steel); for (int i = 0; i <= 5; i++) { float t = i / 5f; Vector3 p = new(x + s, Mathf.Lerp(y0, y1, t), Mathf.Lerp(z0, z1, t)); k.Box("CityMetal", p + Vector3.up * .5f, new Vector3(.03f, 1f, .03f), steel); } }
                float zl = ahead ? 1.3f + run + .65f : .65f; k.Box("CityMetal", new Vector3(-(w + .18f), y1 - .04f, zl), new Vector3(w * 2 + .25f, .06f, 1.3f), steel); float ze = ahead ? 1.3f + run + 1.27f : .03f; foreach (float h in new[] { .55f, 1.0f }) { k.Box("CityMetal", new Vector3(-(w + .18f), y1 + h, ze), new Vector3(w * 2 + .25f, .04f, .04f), steel); k.Box("CityMetal", new Vector3(-(w * 2 + .28f), y1 + h, zl), new Vector3(.04f, .04f, 1.3f), steel); }
            }
            float H = Flights(floors)[^1].y1; foreach (float x in new[] { -.08f, -(w * 2 + .30f) }) foreach (float z in new[] { .08f, StairLong - .08f }) k.Box("CityMetal", new Vector3(x, H / 2 - .3f, z), new Vector3(.11f, H + .6f, .11f), rust);
        }
        /// 옥상의 이동통신 중계기: 삼각 철탑, 안테나, 기계함 두 개, 발전기
        public static void Relay(Kit k)
        {
            var steel = C(.78f, .77f, .74f); for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3; Vector3 p = new(Mathf.Cos(a) * .55f, 0, Mathf.Sin(a) * .55f), r = new(Mathf.Cos(a + Mathf.PI * 2 / 3) * .55f, 0, Mathf.Sin(a + Mathf.PI * 2 / 3) * .55f); k.Tube("CityMetal", p, p + Vector3.up * 11f, .045f, .04f, steel, 8); for (int j = 0; j < 11; j++) { k.Beam("CityMetal", p + Vector3.up * j, r + Vector3.up * (j + 1), .03f, .03f, steel); k.Beam("CityMetal", p + Vector3.up * (j + 1), r + Vector3.up * (j + 1), .03f, .03f, steel); } }
            for (int i = 0; i < 6; i++) { var t = Quaternion.Euler(0, i * 60 + 15, 0); k.Box("CityMetal", Vector3.up * (i % 2 == 0 ? 9.6f : 7.4f) + t * new Vector3(0, 0, 1.0f), new Vector3(.28f, 1.7f, .12f), C(.86f, .86f, .84f), t * Quaternion.Euler(4, 0, 0)); k.Beam("CityMetal", Vector3.up * (i % 2 == 0 ? 9.6f : 7.4f), Vector3.up * (i % 2 == 0 ? 9.6f : 7.4f) + t * new Vector3(0, 0, .95f), .05f, .05f, steel); }
            k.Tube("CityMetal", new Vector3(.2f, 5.6f, .75f), new Vector3(.2f, 5.6f, 1.05f), .5f, .42f, C(.84f, .84f, .82f), 18, true); k.Tube("CityMetal", new Vector3(0, 11f, 0), new Vector3(0, 13.2f, 0), .03f, .012f, C(.7f, .2f, .15f), 6);
            foreach (var (x, h, c) in new[] { (-2.3f, 1.75f, C(.72f, .73f, .70f)), (-3.4f, 1.55f, C(.66f, .68f, .66f)) }) { k.Box("CityMetal", new Vector3(x, h / 2 + .1f, 0), new Vector3(.95f, h, .75f), c); k.Box("CityMetal", new Vector3(x, h / 2 + .1f, -.385f), new Vector3(.86f, h - .1f, .02f), Kit.Shade(c, .92f)); k.Box("CityMetal", new Vector3(x + .32f, h * .55f, -.41f), new Vector3(.04f, .18f, .03f), Dark); for (int i = 0; i < 6; i++) k.Box("CityMetal", new Vector3(x, .32f + i * .05f, -.40f), new Vector3(.6f, .015f, .015f), Dark); k.Box("CityConcrete", new Vector3(x, .05f, 0), new Vector3(1.15f, .1f, .95f), Raw); }
            k.Box("CityMetal", new Vector3(2.5f, .55f, .1f), new Vector3(1.5f, .75f, .8f), C(.70f, .46f, .08f)); k.Box("CityMetal", new Vector3(2.5f, .12f, .1f), new Vector3(1.7f, .12f, .95f), Dark); for (int i = 0; i < 8; i++) k.Box("CityMetal", new Vector3(2.1f + i * .055f, .55f, -.31f), new Vector3(.02f, .5f, .015f), Dark); k.Box("CityMetal", new Vector3(2.95f, .72f, -.31f), new Vector3(.34f, .26f, .02f), Dark); k.Tube("CityMetal", new Vector3(3.1f, .9f, .3f), new Vector3(3.1f, 1.35f, .3f), .04f, .04f, Dark, 8); Vector3 a0 = new(1.8f, .1f, .1f), b0 = new(-1.8f, .13f, .1f); k.Beam("CityMetal", a0, b0, .05f, .05f, Black);
        }

        // ---------------------------------------------------------------- 거리
        public const float DeckHigh = 5.4f, DeckHalf = 18.6f, DeckWide = 3.2f, StairRun = 10.2f;
        /// 길을 가로지르는 육교. 가운데가 원점, x로 뻗고 양 끝에 남쪽(-z)으로 내려가는 계단
        public static void Overpass(Kit k)
        {
            var c = C(.80f, .80f, .77f); var rail = C(.30f, .46f, .52f); float h = DeckHigh, w = DeckWide; k.Box("CityConcrete", new Vector3(0, h - .30f, 0), new Vector3(DeckHalf * 2, .55f, w), c); k.Toward("CityPaver", new Vector3(-DeckHalf, h + .002f, -w / 2), new Vector3(DeckHalf, h + .002f, -w / 2), new Vector3(DeckHalf, h + .002f, w / 2), new Vector3(-DeckHalf, h + .002f, w / 2), Vector3.up, C(.9f, .9f, .9f));
            foreach (float x in new[] { -14.6f, 0f, 14.6f }) { k.Box("CityConcrete", new Vector3(x, (h - .6f) / 2 - .5f, 0), new Vector3(.8f, h + .4f, 1.5f), Kit.Shade(c, .93f)); k.Box("CityConcrete", new Vector3(x, h - .78f, 0), new Vector3(1.4f, .5f, w - .1f), c); }
            foreach (int s in new[] { -1, 1 }) { float z = s * (w / 2 - .06f); for (float x = -DeckHalf; x <= DeckHalf + .01f; x += .14f) { if (s < 0 && Mathf.Abs(x) > DeckHalf - 2.1f && Mathf.Abs(x) < DeckHalf - .25f) continue; k.Box("CityMetal", new Vector3(x, h + .55f, z), new Vector3(.022f, 1.0f, .022f), rail, null, "23"); } foreach (float y in new[] { .06f, 1.08f }) { if (s > 0) k.Box("CityMetal", new Vector3(0, h + y, z), new Vector3(DeckHalf * 2, .06f, .06f), rail); else k.Box("CityMetal", new Vector3(0, h + y, z), new Vector3(DeckHalf * 2 - 4.2f, .06f, .06f), rail); } }
            foreach (int s in new[] { -1, 1 }) { k.Box("CityMetal", new Vector3(s * DeckHalf, h + .55f, 0), new Vector3(.05f, 1.05f, w), rail); k.Quad("Signs", new Vector3(-12.5f, h - 1.02f + 1.02f, -w / 2 - .05f), new Vector3(12.5f, h, -w / 2 - .05f), new Vector3(12.5f, h + 1.12f, -w / 2 - .05f), new Vector3(-12.5f, h + 1.12f, -w / 2 - .05f), White, Banner(0)); if (s > 0) k.Quad("Signs", new Vector3(12.5f, h, w / 2 + .05f), new Vector3(-12.5f, h, w / 2 + .05f), new Vector3(-12.5f, h + 1.12f, w / 2 + .05f), new Vector3(12.5f, h + 1.12f, w / 2 + .05f), White, Banner(1)); }
            const float run = StairRun; int n = 32; foreach (int s in new[] { -1, 1 }) { float x = s * (DeckHalf - 1.15f); for (int i = 0; i < n; i++) { float t = (i + .5f) / n, y = h * (1f - (i + 1f) / n); k.Box("CityConcrete", new Vector3(x, y + .05f, -w / 2 - t * run), new Vector3(1.8f, .24f, run / n + .02f), c); } foreach (float e in new[] { -.95f, .95f }) { k.Beam("CityConcrete", new Vector3(x + e, h - .2f, -w / 2), new Vector3(x + e, -.2f, -w / 2 - run), .12f, .5f, c); k.Beam("CityMetal", new Vector3(x + e, h + 1.05f, -w / 2), new Vector3(x + e, 1.05f, -w / 2 - run), .05f, .05f, rail); for (int i = 0; i <= 24; i++) { float t = i / 24f; k.Box("CityMetal", new Vector3(x + e, h * (1 - t) + .5f, -w / 2 - t * run), new Vector3(.025f, 1.05f, .025f), rail, null, "23"); } } }
        }
        public static void Lamp(Kit k) { var c = C(.36f, .38f, .39f); k.Tube("CityMetal", Vector3.zero, Vector3.up * 8.6f, .095f, .06f, c, 8); k.Box("CityMetal", Vector3.up * .3f, new Vector3(.34f, .6f, .34f), c); k.Tube("CityMetal", new Vector3(0, 8.5f, 0), new Vector3(0, 9.1f, -2.3f), .05f, .04f, c, 6); k.Box("CityMetal", new Vector3(0, 9.12f, -2.7f), new Vector3(.32f, .11f, .95f), c); k.Quad("CityMetal", new Vector3(-.13f, 9.06f, -3.1f), new Vector3(-.13f, 9.06f, -2.3f), new Vector3(.13f, 9.06f, -2.3f), new Vector3(.13f, 9.06f, -3.1f), C(.7f, .7f, .68f)); }
        public static void Glow(Kit k) => k.Box("LampLit", new Vector3(0, 9.055f, -2.7f), new Vector3(.27f, .03f, .85f), White);
        /// 신호등: 기둥에서 길 위로 뻗은 팔 (앞 -z가 오는 차를 본다)
        public static void Signal(Kit k) { var c = C(.40f, .42f, .43f); k.Tube("CityMetal", Vector3.zero, Vector3.up * 6.6f, .12f, .09f, c, 8); k.Tube("CityMetal", new Vector3(0, 6.2f, 0), new Vector3(-7.4f, 6.5f, 0), .07f, .045f, c, 6); foreach (float x in new[] { -4.2f, -6.8f }) { k.Box("CityMetal", new Vector3(x, 6.42f, -.12f), new Vector3(1.35f, .42f, .24f), C(.09f, .10f, .10f)); int i = 0; foreach (var l in new[] { C(.30f, .03f, .02f), C(.32f, .22f, .03f), C(.03f, .26f, .16f), C(.03f, .26f, .16f) }) { float px = x - .48f + i++ * .32f; k.Tube("CityMetal", new Vector3(px, 6.42f, -.24f), new Vector3(px, 6.42f, -.25f), .125f, .125f, l, 14, true); } } k.Quad("Signs", new Vector3(-3.1f, 6.7f, -.08f), new Vector3(-.9f, 6.7f, -.08f), new Vector3(-.9f, 7.85f, -.08f), new Vector3(-3.1f, 7.85f, -.08f), White, Plate(1)); k.Box("CityMetal", new Vector3(-2f, 7.27f, -.05f), new Vector3(2.26f, 1.2f, .04f), c); k.Box("CityMetal", new Vector3(0, 2.6f, -.2f), new Vector3(.32f, .72f, .26f), C(.09f, .10f, .10f)); }
        public static void BusStop(Kit k) { var c = C(.24f, .27f, .29f); foreach (float x in new[] { -2.4f, 2.4f }) foreach (float z in new[] { -.1f, 1.3f }) k.Box("CityMetal", new Vector3(x, 1.25f, z), new Vector3(.09f, 2.5f, .09f), c); k.Box("CityMetal", new Vector3(0, 2.56f, .55f), new Vector3(5.4f, .12f, 2f), c); k.Quad("Signs", new Vector3(-1.1f, 2.62f, -.47f), new Vector3(1.1f, 2.62f, -.47f), new Vector3(1.1f, 3.2f, -.47f), new Vector3(-1.1f, 3.2f, -.47f), White, Plate(2)); k.Box("CityMetal", new Vector3(0, .46f, 1f), new Vector3(3.6f, .07f, .42f), C(.50f, .34f, .22f)); foreach (float x in new[] { -1.5f, 0, 1.5f }) k.Box("CityMetal", new Vector3(x, .22f, 1f), new Vector3(.08f, .45f, .36f), c); foreach (var (x, i) in new[] { (-1.6f, 4), (1.6f, 6) }) { k.Box("CityMetal", new Vector3(x, 1.5f, 1.31f), new Vector3(1.36f, .80f, .05f), c); k.Quad("Signs", new Vector3(x - .64f, 1.13f, 1.28f), new Vector3(x + .64f, 1.13f, 1.28f), new Vector3(x + .64f, 1.86f, 1.28f), new Vector3(x - .64f, 1.86f, 1.28f), White, Plate(i)); } }
        /// 콘크리트 방벽 3 m
        public static void Barrier(Kit k) { var c = C(.80f, .79f, .75f); float[] y = { -.1f, .12f, .38f, .85f }, d = { .30f, .30f, .14f, .09f }; for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) k.Toward("CityConcrete", new Vector3(-1.5f, y[i], d[i] * s), new Vector3(1.5f, y[i], d[i] * s), new Vector3(1.5f, y[i + 1], d[i + 1] * s), new Vector3(-1.5f, y[i + 1], d[i + 1] * s), new Vector3(0, .2f, s), i == 2 && s < 0 ? C(.86f, .66f, .16f) : c); k.Toward("CityConcrete", new Vector3(-1.5f, .85f, -.09f), new Vector3(1.5f, .85f, -.09f), new Vector3(1.5f, .85f, .09f), new Vector3(-1.5f, .85f, .09f), Vector3.up, c); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) k.Toward("CityConcrete", new Vector3(1.5f * s, y[i], -d[i]), new Vector3(1.5f * s, y[i], d[i]), new Vector3(1.5f * s, y[i + 1], d[i + 1]), new Vector3(1.5f * s, y[i + 1], -d[i + 1]), new Vector3(s, 0, 0), c); }
        /// 쇠기둥을 엇갈려 붙인 대전차 장애물
        public static void Hedgehog(Kit k) { var c = C(.36f, .24f, .17f); foreach (var d in new[] { new Vector3(1, .82f, .1f), new Vector3(-.62f, .82f, .80f), new Vector3(-.4f, .82f, -.92f) }) { var n = d.normalized * .85f; k.Beam("CityMetal", Vector3.up * .62f - n, Vector3.up * .62f + n, .13f, .04f, c); k.Beam("CityMetal", Vector3.up * .62f - n, Vector3.up * .62f + n, .04f, .15f, c); } }

        /// 짓다 만 건물: 기둥과 바닥판, 안전 그물, 철근
        public static void Skeleton(Kit k, bool far, int floors, int seed)
        {
            var q = new Random(seed); var c = C(.74f, .73f, .70f); const float L = 26f, W = 16f, h = 3.6f; for (int e = 0; e <= floors; e++) { float y = e * h; if (e > 0) k.Box("CityConcrete", new Vector3(0, y - .13f, 0), new Vector3(L, .26f, W), Kit.Shade(c, F(q, .92f, 1f))); if (e == floors) break; for (int i = 0; i <= 4; i++) for (int j = 0; j <= 2; j++) k.Box("CityConcrete", new Vector3(-L / 2 + .5f + i * (L - 1) / 4, y + h / 2 - .1f, -W / 2 + .5f + j * (W - 1) / 2), new Vector3(.62f, h, .62f), c, null, "23"); k.Box("CityConcrete", new Vector3(6.4f, y + h / 2, 0), new Vector3(5f, h, 5f), Kit.Shade(c, .9f), null, "23"); }
            if (!far) { for (int i = 0; i <= 4; i++) for (int j = 0; j <= 2; j++) for (int r = 0; r < 4; r++) k.Box("CityMetal", new Vector3(-L / 2 + .5f + i * (L - 1) / 4 + (r % 2 - .5f) * .4f, floors * h + .6f, -W / 2 + .5f + j * (W - 1) / 2 + (r / 2 - .5f) * .4f), new Vector3(.03f, F(q, .9f, 1.5f), .03f), C(.40f, .25f, .17f)); }
            // 비계와 가림막: 앞과 옆의 반쯤
            var net = C(.16f, .36f, .24f); for (int e = 0; e < floors; e++) for (int i = 0; i < 8; i++) { if (q.Next(4) == 0) continue; float x0 = -L / 2 + i * L / 8, y = e * h; k.Quad("CityMetal", new Vector3(x0, y + .1f, -W / 2 - 1.1f), new Vector3(x0 + L / 8, y + .1f, -W / 2 - 1.1f), new Vector3(x0 + L / 8, y + h, -W / 2 - 1.1f + F(q, -.15f, .15f)), new Vector3(x0, y + h, -W / 2 - 1.1f), Kit.Shade(net, F(q, .75f, 1.1f))); k.Toward("CityMetal", new Vector3(x0, y + .1f, -W / 2 - 1.09f), new Vector3(x0 + L / 8, y + .1f, -W / 2 - 1.09f), new Vector3(x0 + L / 8, y + h, -W / 2 - 1.09f), new Vector3(x0, y + h, -W / 2 - 1.09f), Vector3.forward, Kit.Shade(net, .8f)); } if (far) return;
            for (int i = 0; i <= 8; i++) k.Box("CityMetal", new Vector3(-L / 2 + i * L / 8, floors * h / 2, -W / 2 - 1.15f), new Vector3(.06f, floors * h + 1.6f, .06f), C(.60f, .58f, .52f)); for (int e = 0; e < floors; e++) k.Box("CityMetal", new Vector3(0, e * h + 1.8f, -W / 2 - 1.15f), new Vector3(L, .06f, .06f), C(.60f, .58f, .52f));
        }
        /// 탑 기중기: 높이 48 m, 팔 42 m
        public static void Crane(Kit k)
        {
            var y = C(.72f, .50f, .08f); const float H = 48f; void Truss(Vector3 a, Vector3 b, float w, int n) { Vector3 d = (b - a) / n; var t = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > .9f ? Vector3.forward : Vector3.up); var c = new[] { new Vector3(-w, -w), new Vector3(w, -w), new Vector3(w, w), new Vector3(-w, w) }; for (int i = 0; i < 4; i++) k.Beam("CityMetal", a + t * c[i], b + t * c[i], .12f, .12f, y); for (int s = 0; s < n; s++) for (int i = 0; i < 4; i++) { Vector3 p = a + d * s + t * c[i], r = a + d * (s + 1) + t * c[(i + 1) % 4]; k.Beam("CityMetal", p, r, .055f, .055f, y); } }
            Truss(Vector3.zero, Vector3.up * H, .85f, 24); Truss(new Vector3(0, H + 1, 0), new Vector3(42, H + 1, 0), .6f, 26); Truss(new Vector3(0, H + 1, 0), new Vector3(-13, H + 1, 0), .6f, 8); Truss(new Vector3(0, H, 0), new Vector3(0, H + 8, 0), .5f, 4); k.Box("CityMetal", new Vector3(1.6f, H - .4f, 1.4f), new Vector3(1.6f, 2.1f, 1.5f), C(.80f, .80f, .78f)); k.Box("CityConcrete", new Vector3(-11.5f, H - .6f, 0), new Vector3(2.4f, 2.6f, 1.4f), Raw); foreach (float x in new[] { 30f, 16f, -12f }) k.Beam("CityMetal", new Vector3(0, H + 8, 0), new Vector3(x, H + 1.6f, 0), .05f, .05f, Dark); k.Beam("CityMetal", new Vector3(27, H + .4f, 0), new Vector3(27, H - 17, 0), .04f, .04f, Dark); k.Box("CityMetal", new Vector3(27, H - 17.4f, 0), new Vector3(.4f, .8f, .4f), C(.7f, .2f, .1f));
        }
    }
}
