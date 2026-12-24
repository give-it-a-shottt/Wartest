using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Mathematics;
using WayHome.EditorTools;
using B = WayHome.EditorTools.PrototypeSceneBuilder;
using W = WayHome.War.EditorTools.BattleSceneBuilder;
using Random = UnityEngine.Random;

namespace WayHome.War.EditorTools
{
    /// <summary>미션 5의 전장: 새벽의 강변 벌판, 둑 위의 검문소, 가운데가 끊어진 한강 다리, 강 건너의 불 꺼진 도시.</summary>
    static class BridgeSceneBuilder
    {
        public const string Path = "Assets/Game/War/Bridge.unity"; const string Library = W.Baked + "/한강 다리.asset"; static CityMeshes shelf; static Transform level => W.level;
        static readonly Color grey = new(.60f, .59f, .55f, 1f), pale = new(.70f, .69f, .65f, 1f), dark = new(.20f, .20f, .21f, 1f), steel = new(.33f, .43f, .47f, 1f), rust = new(.34f, .20f, .12f, 1f), white = new(.74f, .73f, .69f, 1f), yellow = new(.72f, .52f, .12f, 1f);
        /// <summary>난간 바깥까지의 반 너비, 트러스의 앞과 끝, 한 칸, 위 가로대의 높이</summary>
        const float Edge = 10.05f, TrussA = 56f, TrussB = 146f, Panel = 9f, Tall = 8.2f, Nest_ = Tall + 1.35f;

        static Mesh Keep(Kit k, string name) { var m = k.Bake(name); AssetDatabase.AddObjectToAsset(m, shelf); shelf.count++; return m; }
        static GameObject Show(string name, Kit k, Transform parent, Vector3 at, float yaw, bool solid) { var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); var mesh = Keep(k, name); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterials = k.Materials.Select(SceneArt.Get).ToArray(); if (solid) g.AddComponent<MeshCollider>().sharedMesh = mesh; return g; }
        static float Y(float z) => River.Deck(z); static Vector3 D(float x, float up, float z) => new(x, Y(z) + up, z);
        static bool OnWay(float x, float z, float reach) { var p = new float2(x, z); foreach (var w in Mission5.Roads) for (int i = 0; i + 1 < w.Length; i++) { float2 a = w[i], b = w[i + 1], d = b - a; float t = math.saturate(math.dot(p - a, d) / math.dot(d, d)); if (math.distance(p, a + d * t) < reach) return true; } return false; }

        [MenuItem("The Way Home/전투 시험/5  한강 다리 만들기")]
        public static void Build()
        {
            var (scene, systems, balance) = W.Begin(Field.Map.River, null, Pits(), 51);
            try
            {
                AssetDatabase.DeleteAsset(Library); shelf = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(shelf, Library); spans.Clear(); Dawn(); Water(); Bridge(); Broken(); Fences(); Wrecks(); Checkpoint(); Plain(); Far();
                var mission = W.Stage<Mission5>(systems, balance, "미션 5", W.On(Mission5.Begin5.x, Mission5.Begin5.y, .1f), "TankB", 5, 1.65f, 3.35f); mission.perches = Perches(); mission.story = Story(mission.rig, mission); EditorUtility.SetDirty(shelf); foreach (var t in level.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); W.Finish(scene, Path, false);
            }
            finally { W.Close(); }
        }

        static Vector3[] Pits()
        {
            var q = new System.Random(27); var list = new List<Vector3>(); float R(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble());
            for (int i = 0; i < 5000 && list.Count < 230; i++) { float x = i % 3 == 0 ? R(-55, 55) : R(-235, 235), z = R(-170, -46), r = Mathf.Lerp(1.3f, 3.0f, Mathf.Pow(R(0, 1), 1.6f)); if (OnWay(x, z, r + 2.2f) || math.distance(River.Road(z), new float2(x, z)) < r + 3f || list.Any(p => new Vector2(p.x - x, p.y - z).magnitude < p.z + r + 3.2f)) continue; list.Add(new Vector3(x, z, r)); } return list.ToArray();
        }
        static void Dawn()
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/노을 하늘.mat"); RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0026f; RenderSettings.fogColor = new Color(.46f, .40f, .37f).gamma;
            var sun = new GameObject("새벽 해").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .70f, .45f).gamma; sun.intensity = 2.5f; sun.shadows = LightShadows.Soft; sun.lightmapBakeType = LightmapBakeType.Realtime; sun.transform.rotation = Quaternion.Euler(11f, 104f, 0); RenderSettings.sun = sun; var volume = new GameObject("화면 색감").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Game/Balance/PrototypeLook.asset");
        }

        // ---------------------------------------------------------------- 강
        static void Water()
        {
            var m = new Mesh { name = "강물" }; const float X = 1500f; m.SetVertices(new[] { new Vector3(-X, 0, -2f), new Vector3(X, 0, -2f), new Vector3(X, 0, 246f), new Vector3(-X, 0, 246f) }); m.SetNormals(Enumerable.Repeat(Vector3.up, 4).ToArray()); m.SetTangents(Enumerable.Repeat(new Vector4(1, 0, 0, -1), 4).ToArray()); m.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }); m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); m.RecalculateBounds(); AssetDatabase.AddObjectToAsset(m, shelf); shelf.count++;
            var g = new GameObject("강물", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(level, false); g.transform.position = Vector3.up * River.Water; g.GetComponent<MeshFilter>().sharedMesh = m; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = W.Make("강물 물결", "WayHome/Water"); r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- 다리: 토막마다 따로 두어서, 이야기의 끝에 하나씩 떨어진다
        static readonly List<Transform> spans = new();
        static void Bridge()
        {
            var q = new System.Random(4); float F(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble());
            // z0에서 z1까지의 길바닥과 옆면과 밑면
            void Run(Kit k, float z0, float z1, float deep)
            {
                float[] xs = { -9.34f, -8.1f, -4.0f, 0f, 4.0f, 8.1f, 9.34f }; int n = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 3f)); for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(z0, z1, i / (float)n), b = Mathf.Lerp(z0, z1, (i + 1f) / n); for (int c = 0; c < xs.Length - 1; c++) { bool gutter = c == 0 || c == xs.Length - 2; float soot = Mathf.Clamp01(F(-.5f, .35f) + Mathf.InverseLerp(120f, 150f, b) * .6f + Mathf.InverseLerp(222f, 201f, a) * .6f); k.Toward(gutter ? "CityConcrete" : "HomeRoad", D(xs[c], 0, a), D(xs[c + 1], 0, a), D(xs[c + 1], 0, b), D(xs[c], 0, b), Vector3.up, Kit.Soot(gutter ? grey : Color.white, soot * .7f)); }
                    foreach (int s in new[] { -1, 1 }) k.Toward("CityConcrete", D(s * Edge, .02f, a), D(s * Edge, .02f, b), D(s * Edge, -deep, b), D(s * Edge, -deep, a), new Vector3(s, 0, 0), Kit.Soot(pale, F(0, .2f))); k.Toward("CityConcrete", D(-Edge, -deep, a), D(Edge, -deep, a), D(Edge, -deep, b), D(-Edge, -deep, b), Vector3.down, Kit.Shade(grey, .8f));
                }
                foreach (var (z, d) in new[] { (z0, -1f), (z1, 1f) }) k.Toward("CityConcrete", D(-Edge, 0, z), D(Edge, 0, z), D(Edge, -deep, z), D(-Edge, -deep, z), new Vector3(0, 0, d), grey); k.Toward("CityMetal", D(-9.3f, .012f, z0 + .02f), D(9.3f, .012f, z0 + .02f), D(9.3f, .012f, z0 + .30f), D(-9.3f, .012f, z0 + .30f), Vector3.up, dark);
                // 차선
                void Strip(float x, float a, float b, float wide, Color c) { float m = (a + b) / 2; k.Toward("Marks", D(x - wide, .013f, a), D(x + wide, .013f, a), D(x + wide, .013f + 0f, b), D(x - wide, .013f, b), Vector3.up, c, CityKit.Paint(q, wide * 2, b - a)); }
                for (float z = z0 + .5f; z < z1 - 2.6f; z += 2.5f) { foreach (int s in new[] { -1, 1 }) { Strip(s * .13f, z, z + 2.5f, .06f, yellow); Strip(s * 7.7f, z, z + 2.5f, .07f, white); } if (Mathf.Repeat(z - z0, 7.5f) < 2.5f) foreach (int s in new[] { -1, 1 }) Strip(s * 3.9f, z, z + 2.5f, .07f, white); }
            }
            // 콘크리트 난간과 그 위의 쇠 가로대. 몸과 총알을 막는다
            void Rail(Kit k, float z0, float z1)
            {
                float[] y = { 0f, .24f, .46f, .94f }, d = { 9.30f, 9.38f, 9.56f, 9.62f }; int n = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 3f)); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(z0, z1, i / (float)n), b = Mathf.Lerp(z0, z1, (i + 1f) / n); bool bitten = z0 > 12f && z1 < 245f && q.Next(11) == 0; var c = Kit.Soot(pale, bitten ? .5f : F(0, .22f)); float top = bitten ? .52f : .94f; for (int e = 0; e < 3; e++) k.Toward("CityConcrete", D(s * d[e], Mathf.Min(y[e], top), a), D(s * d[e], Mathf.Min(y[e], top), b), D(s * d[e + 1], Mathf.Min(y[e + 1], top), b), D(s * d[e + 1], Mathf.Min(y[e + 1], top), a), new Vector3(-s, .1f, 0), c);
                    k.Toward("CityConcrete", D(s * 9.60f, top, a), D(s * 9.60f, top, b), D(s * Edge, top, b), D(s * Edge, top, a), Vector3.up, c); k.Toward("CityConcrete", D(s * Edge, 0, a), D(s * Edge, 0, b), D(s * Edge, top, b), D(s * Edge, top, a), new Vector3(s, 0, 0), c); if (bitten) { for (int j = 0; j < 4; j++) k.Tube("CityMetal", D(s * F(9.6f, 9.95f), .5f, F(a, b)), D(s * F(9.3f, 10.2f), F(.7f, 1.0f), F(a, b)), .012f, .012f, rust, 5); continue; }
                    k.Tube("CityMetal", D(s * 9.82f, top, a), D(s * 9.82f, 1.30f, a), .035f, .035f, steel, 6); k.Tube("CityMetal", D(s * 9.82f, 1.28f, a), D(s * 9.82f, 1.28f, b), .04f, .04f, steel, 6);
                }
            }
            void Pier(Kit k, float z, float under, float x) { float top = Y(z) - under; foreach (int s in new[] { -1, 1 }) { k.Tube("CityConcrete", new Vector3(s * x, River.Bed - 1f, z), new Vector3(s * x, top - 1.3f, z), 1.25f, 1.15f, Kit.Soot(grey, .12f), 16); k.Tube("CityConcrete", new Vector3(s * x, River.Bed - 1f, z), new Vector3(s * x, River.Water + .55f, z), 1.75f, 1.65f, Kit.Shade(grey, .72f), 16, true); } k.Box("CityConcrete", new Vector3(0, top - .75f, z), new Vector3(x * 2 + 3.6f, 1.5f, 2.7f), grey); }
            void Girders(Kit k, float z0, float z1) { int n = 6; foreach (float x in new[] { -5.4f, 0f, 5.4f }) for (int i = 0; i < n; i++) { float a = Mathf.Lerp(z0 + .3f, z1 - .3f, i / (float)n), b = Mathf.Lerp(z0 + .3f, z1 - .3f, (i + 1f) / n); k.Beam("CityConcrete", D(x, -1.75f, a), D(x, -1.75f, b), 2.6f, 1.6f, Kit.Shade(grey, .9f)); } }

            // 양 끝: 둑에서 물까지 이어지는 꽉 찬 콘크리트 받침
            foreach (var (z0, z1, name) in new[] { (River.From, 17f, "북쪽 받침"), (228f, River.To, "남쪽 받침") })
            {
                var k = new Kit(); Run(k, z0, z1, 1.1f); foreach (int s in new[] { -1, 1 }) k.Box("CityConcrete", new Vector3(s * (Edge - .3f), Y((z0 + z1) / 2) - 9.4f, (z0 + z1) / 2), new Vector3(.7f, 16.8f, z1 - z0), Kit.Soot(grey, .1f)); float face = z0 < 0 ? z1 : z0, d = z0 < 0 ? -1f : 1f; k.Box("CityConcrete", new Vector3(0, Y(face) - 9.4f, face + d * .5f), new Vector3(Edge * 2, 16.8f, 1f), Kit.Soot(grey, .16f)); k.Box("CityConcrete", new Vector3(0, River.Bed + 1.2f, face - d * .9f), new Vector3(Edge * 2 + 2.4f, 5.6f, 3f), Kit.Shade(grey, .7f)); Show(name, k, level, Vector3.zero, 0, false); var r = new Kit(); Rail(r, z0, z1); Show(name + " 난간", r, level, Vector3.zero, 0, true);
            }
            // 토막들
            void Span(string name, float z0, float z1, bool truss)
            {
                Vector3 mid = D(0, 0, (z0 + z1) / 2); var root = new GameObject(name).transform; root.SetParent(level, false); root.position = mid; spans.Add(root); var k = new Kit { space = Matrix4x4.Translate(-mid) }; Run(k, z0, z1, 1.1f); if (truss) for (float z = z0; z <= z1 + .1f; z += Panel) k.Beam("CityMetal", D(-Edge, -1.5f, Mathf.Min(z, z1)), D(Edge, -1.5f, Mathf.Min(z, z1)), .4f, .8f, steel); else Girders(k, z0, z1); Show(name + " 길", k, root, mid, 0, false);
                var r = new Kit { space = Matrix4x4.Translate(-mid) }; Rail(r, z0, z1); if (truss) Truss(r, Mathf.Max(z0, TrussA), Mathf.Min(z1, TrussB)); Show(name + " 난간", r, root, mid, 0, true);
            }
            Span("첫 토막", 17f, TrussA, false); Span("트러스 하나", TrussA, 83f, true); Span("트러스 둘", 83f, 119f, true); Span("트러스 셋", 119f, River.GapA, true); { var root = new GameObject("남쪽 토막").transform; root.SetParent(level, false); var k = new Kit(); Run(k, River.GapB, 228f, 1.1f); Girders(k, River.GapB + 1f, 228f); Show("남쪽 토막 길", k, root, Vector3.zero, 0, false); var r = new Kit(); Rail(r, River.GapB, 228f); Show("남쪽 토막 난간", r, root, Vector3.zero, 0, true); }
            var p = new Kit(); Pier(p, 37f, 2.6f, 5.4f); Pier(p, TrussA, 2.0f, 6.6f); Pier(p, 101f, 2.0f, 6.6f); Pier(p, 147f, 2.0f, 6.6f); Pier(p, 204f, 2.6f, 5.4f); Show("교각", p, level, Vector3.zero, 0, false);
            Gantry(33f, 0); Lamps();
        }
        /// 저격수가 서는 발판이 있는 마디
        static bool Stands(int s, int i) => s < 0 ? i is 1 or 3 or 5 or 8 : i is 2 or 4 or 7 or 9;
        /// 쇠 트러스: 양옆의 세모 뼈대, 머리 위의 가로대와 가새
        static void Truss(Kit k, float z0, float z1)
        {
            int a = Mathf.RoundToInt((z0 - TrussA) / Panel), b = Mathf.RoundToInt((z1 - TrussA) / Panel); Vector3 L(int s, int i, float up) => D(s * 9.84f, up, TrussA + Panel * i); int last = Mathf.RoundToInt((TrussB - TrussA) / Panel); bool End(int i) => i == 0 || i == last;
            for (int i = a; i <= b; i++)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    if (!End(i)) k.Beam("CityMetal", L(s, i, .2f), L(s, i, Tall), .34f, .40f, steel); if (i == b) continue; bool climbs = i == 0, falls = i == last - 1; if (climbs) k.Beam("CityMetal", L(s, i, .3f), L(s, i + 1, Tall), .46f, .46f, steel); else if (falls) k.Beam("CityMetal", L(s, i, Tall), L(s, i + 1, .3f), .46f, .46f, steel); else { k.Beam("CityMetal", L(s, i, Tall), L(s, i + 1, Tall), .46f, .50f, steel); k.Beam("CityMetal", i % 2 == 0 ? L(s, i, .3f) : L(s, i, Tall), i % 2 == 0 ? L(s, i + 1, Tall) : L(s, i + 1, .3f), .28f, .34f, steel); }
                    // 이음판과 위를 걷는 좁은 발판
                    if (!End(i)) k.Box("CityMetal", L(s, i, Tall), new Vector3(.52f, 1.0f, 1.5f), Kit.Shade(steel, .92f)); if (!End(i) && Stands(s, i)) { Vector3 o = L(s, i, Nest_) + Vector3.left * (s * .75f); k.Box("CityMetal", o - Vector3.up * .04f, new Vector3(1.5f, .07f, 1.9f), dark); k.Box("CityMetal", o + new Vector3(0, .16f, -.92f), new Vector3(1.4f, .36f, .05f), Kit.Shade(steel, .6f)); foreach (float u in new[] { -.68f, .68f }) foreach (float w in new[] { -.85f, .85f }) k.Beam("CityMetal", o + new Vector3(u, -1.3f, w), o + new Vector3(u, 0f, w), .06f, .06f, steel); }
                }
                if (End(i)) continue; k.Beam("CityMetal", L(-1, i, Tall - .1f), L(1, i, Tall - .1f), .36f, .60f, steel); if (i % 2 == 1) k.Beam("CityMetal", L(-1, i, Tall - 1.3f), L(1, i, Tall - 1.3f), .22f, .26f, steel); if (i < b && i != last - 1) { k.Beam("CityMetal", L(-1, i, Tall), L(1, i + 1, Tall), .18f, .18f, steel); k.Beam("CityMetal", L(1, i, Tall), L(-1, i + 1, Tall), .18f, .18f, steel); }
            }
        }
        /// 길 위의 표지판
        static void Gantry(float z, int look)
        {
            var k = new Kit(); foreach (int s in new[] { -1, 1 }) { k.Tube("CityMetal", D(s * 9.85f, .8f, z), D(s * 9.85f, 7.2f, z), .16f, .14f, steel, 10); } foreach (float y in new[] { 6.3f, 7.1f }) k.Beam("CityMetal", D(-9.85f, y, z), D(9.85f, y, z), .14f, .14f, steel); for (float x = -9f; x < 9f; x += 1.5f) k.Beam("CityMetal", D(x, 6.3f, z), D(x + .75f, 7.1f, z), .06f, .06f, steel);
            foreach (float x in new[] { -4.6f, 4.0f }) { k.Box("CityMetal", D(x, 6.7f, z - .2f), new Vector3(5.6f, 2.5f, .08f), new Color(.05f, .20f, .13f, .9f)); foreach (float e in new[] { -1f, 1f }) { k.Box("CityMetal", D(x, 6.7f + e * 1.17f, z - .25f), new Vector3(5.4f, .05f, .02f), white); k.Box("CityMetal", D(x + e * 2.7f, 6.7f, z - .25f), new Vector3(.05f, 2.36f, .02f), white); } foreach (float u in new[] { -1.5f, 1.5f }) { var r = CityKit.Arrow(0); k.Quad("Marks", D(x + u - .55f, 5.9f, z - .26f), D(x + u + .55f, 5.9f, z - .26f), D(x + u + .55f, 7.5f, z - .26f), D(x + u - .55f, 7.5f, z - .26f), white, r); } }
            Show("표지판", k, level, Vector3.zero, 0, false);
        }
        static void Lamps()
        {
            foreach (var (z, root) in new[] { (24f, 0), (44f, 0), (212f, -1), (238f, -1) }) foreach (int s in new[] { -1, 1 }) { if (z == 212f && s > 0) continue; var k = new Kit(); CityKit.Lamp(k); var g = Show("가로등", k, root < 0 ? level : spans[root], D(s * 9.82f, .9f, z), s < 0 ? -90f : 90f, false); }
        }

        // ---------------------------------------------------------------- 끊어진 곳: 물속으로 내려앉은 두 판과 그 사이의 잔해
        static void Broken()
        {
            var q = new System.Random(9); float F(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble()); var k = new Kit(); Vector3 S(float x, float up, float z) => new(x, Y(z) + up, z);
            void Slab(float z0, float z1, float sheer)
            {
                float[] xs = { -9.4f, -8.1f, -5.2f, -2.4f, 0f, 2.6f, 5.4f, 8.1f, 9.4f }; int n = 8; Vector3 P(int c, int i) { bool edge = c == 0 || c == xs.Length - 1; float jag = i == n && !edge ? F(-.2f, .2f) : 0f; float z = Mathf.Lerp(z0, z1, i / (float)n); return S(xs[c], 0f, z) + new Vector3(0, 0, jag); } var grid = new Vector3[xs.Length, n + 1]; for (int c = 0; c < xs.Length; c++) for (int i = 0; i <= n; i++) grid[c, i] = P(c, i);
                for (int c = 0; c < xs.Length - 1; c++) for (int i = 0; i < n; i++) { bool gutter = c == 0 || c == xs.Length - 2, bare = F(0, 1) < .16f; k.Toward(gutter || bare ? "CityConcrete" : "HomeRoad", grid[c, i], grid[c + 1, i], grid[c + 1, i + 1], grid[c, i + 1], Vector3.up, Kit.Soot(gutter || bare ? grey : Color.white, F(.15f, .6f))); }
                for (int i = 0; i < n; i++) foreach (int s in new[] { -1, 1 }) { float a = Mathf.Lerp(z0, z1, i / (float)n), b = Mathf.Lerp(z0, z1, (i + 1f) / n); k.Toward("CityConcrete", S(s * 9.4f, 0, a), S(s * 9.4f, 0, b), S(s * 9.5f, -1.2f, b), S(s * 9.5f, -1.2f, a), new Vector3(s, 0, 0), Kit.Soot(grey, .3f)); if (F(0, 1) < .7f) { float top = F(.35f, .95f); k.Box("CityConcrete", (S(s * 9.66f, top / 2 - .1f, a) + S(s * 9.66f, top / 2 - .1f, b)) / 2, new Vector3(.4f, top + .3f, Vector3.Distance(S(0, 0, a), S(0, 0, b))), Kit.Soot(pale, F(.1f, .5f)), Quaternion.LookRotation(S(0, 0, b) - S(0, 0, a))); } }
                float cut = z0 < 160f ? z0 : z1, d = z0 < 160f ? 1f : -1f; for (float x = -9.2f; x < 9.3f; x += .34f) { Vector3 o = S(x + F(-.1f, .1f), F(-.75f, -.1f), cut); k.Tube("CityMetal", o - Vector3.forward * (d * .4f), o + new Vector3(F(-.25f, .25f), F(-.05f, .5f), d * F(.2f, .9f)), .014f, .012f, rust, 5); } k.Box("CityConcrete", S(0, -.62f, cut) - Vector3.forward * (d * .2f), new Vector3(Edge * 2, 1.2f, .5f), Kit.Soot(grey, .5f));
            }
            Slab(River.GapA, River.LowA, 1f); Slab(River.LowB, River.GapB, -1f);
            // 다리의 윗토막이 끊긴 면: 남은 다리의 끝
            foreach (var (z, d) in new[] { (River.GapA - .4f, 1f), (River.GapB + .4f, -1f) }) for (int i = 0; i < 26; i++) k.Box("CityConcrete", new Vector3(F(-9.6f, 9.6f), Y(z) + F(-1.1f, -.15f), z + d * F(-.1f, .5f)), new Vector3(F(.4f, 1.2f), F(.3f, .8f), F(.4f, 1f)), Kit.Soot(grey, F(.2f, .6f)), Quaternion.Euler(F(-30, 30), F(0, 90), F(-30, 30)));
            // 잔해 섬
            for (float z = River.LowA - 1.5f; z < River.LowB + 1.5f; z += 1f) for (int c = -5; c < 5; c++) { float x0 = c * 2.12f, x1 = x0 + 2.12f; k.Toward("RubbleBurnt", S(x0, .01f, z), S(x1, .01f, z), S(x1, .01f, z + 1f), S(x0, .01f, z + 1f), Vector3.up, Color.white); } foreach (int s in new[] { -1, 1 }) for (float z = River.LowA - 2f; z < River.LowB + 2f; z += 1.4f) k.Toward("RubbleBurnt", S(s * 10.6f, .01f, z), S(s * 10.6f, .01f, z + 1.4f), S(s * 13.5f, -3f, z + 1.4f), S(s * 13.5f, -3f, z), new Vector3(s, .8f, 0), Color.white);
            for (int i = 0; i < 90; i++) { bool side = i < 58; float x = side ? (q.Next(2) == 0 ? -1 : 1) * F(9.8f, 14f) : F(-9f, 9f), z = side ? F(156f, 196f) : F(168f, 182f), y = side ? River.Water + F(-.5f, .7f) : Y(z) + F(-.2f, .06f); float s = side ? F(.8f, 2.8f) : F(.4f, 1.1f); k.Box("CityConcrete", new Vector3(x, y, z), new Vector3(s, s * F(.25f, .5f), s * F(.5f, 1f)), Kit.Soot(grey, F(.05f, .5f)), Quaternion.Euler(F(-28, 28), F(0, 180), F(-28, 28))); }
            foreach (var (x, z, lean) in new[] { (-6.6f, 175f, 12f), (6.8f, 176f, -8f) }) k.Tube("CityConcrete", new Vector3(x, River.Bed - 1f, z), new Vector3(x + lean * .08f, River.Water + 2.6f, z + lean * .1f), 1.25f, 1.2f, Kit.Soot(grey, .3f), 14, true); var g = Show("끊어진 판", k, level, Vector3.zero, 0, false);
            // 몸을 숨길 콘크리트 덩어리: 내려가는 길과 바닥, 올라가는 길
            foreach (var (x, z, w, h, yaw) in new[] { (-4.8f, 148.6f, 2.6f, 1.05f, 8f), (4.4f, 147.8f, 2.8f, 1.0f, -10f), (0f, 152.6f, 2.0f, .95f, 4f), (-6f, 157.5f, 2.2f, 1.1f, 20f), (5.8f, 158.6f, 2.4f, 1.1f, -14f), (-1.6f, 164f, 2.6f, 1.1f, -8f), (4f, 172f, 2.4f, 1.0f, 12f), (-5f, 178f, 2.4f, 1.0f, 0f), (1.6f, 188f, 2.4f, 1.0f, 10f), (-6.2f, 194f, 2.2f, 1.0f, -12f), (6.4f, 197f, 2.2f, 1.0f, 8f), (-1.2f, 200.4f, 2.6f, .95f, -4f) }) Chunk(x, z, w, h, yaw);
        }
        static int chunks;
        /// 뜯겨 나온 길바닥 한 덩이
        static void Chunk(float x, float z, float wide, float tall, float yaw)
        {
            var k = new Kit(); var q = new System.Random(chunks * 7 + 3); float F(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble()); k.Box("CityConcrete", new Vector3(0, tall / 2 - .15f, 0), new Vector3(wide, tall + .3f, .75f), Kit.Soot(grey, .25f), Quaternion.Euler(F(-14, 14), 0, F(-5, 5))); k.Box("CityConcrete", new Vector3(F(-.4f, .4f), tall * .22f, .5f), new Vector3(wide * .7f, tall * .7f, .7f), Kit.Soot(grey, .35f), Quaternion.Euler(F(10, 30), F(-20, 20), F(-10, 10))); k.Box("CityConcrete", new Vector3(wide * .46f, tall * .16f, -.3f), new Vector3(.8f, tall * .6f, .7f), Kit.Soot(grey, .3f), Quaternion.Euler(F(-20, 20), F(0, 60), F(-20, 20))); for (int i = 0; i < 7; i++) { Vector3 o = new(F(-wide / 2, wide / 2), tall * F(.6f, .95f), F(-.2f, .2f)); k.Tube("CityMetal", o, o + new Vector3(F(-.3f, .3f), F(.1f, .55f), F(-.3f, .3f)), .012f, .012f, rust, 5); }
            Show($"덩어리 {chunks++}", k, level, W.On(x, z), yaw, true); var r = Quaternion.Euler(0, yaw, 0) * Vector3.right; W.Block(x + r.x * wide * .25f, z + r.z * wide * .25f, .75f); W.Block(x - r.x * wide * .25f, z - r.z * wide * .25f, .75f);
        }
        /// 보이지 않는 담: 다리 밖과 물속으로 떨어지지 않게 한다. 총알은 지나간다
        static void Fences()
        {
            var root = new GameObject("담").transform; root.SetParent(level, false); void Wall(Vector3 at, Vector3 size) { var g = SceneArt.Solid("담", root, at, size); g.layer = 2; } foreach (int s in new[] { -1, 1 }) { for (float z = River.From; z < River.To; z += 6.5f) Wall(new Vector3(s * 9.75f, Y(z + 3.2f) + 2f, z + 3.25f), new Vector3(.6f, 14f, 6.7f)); Wall(new Vector3(s * 175f, 1f, 9.8f), new Vector3(328f, 14f, .8f)); Wall(new Vector3(s * 175f, 5f, 232f), new Vector3(328f, 14f, .8f)); }
        }

        // ---------------------------------------------------------------- 버리고 간 차
        static readonly string[] paints = { "CarPaint0", "CarPaint0", "CarPaint1", "CarPaint2", "CarPaint2", "CarPaint3", "CarPaint4" };
        static void Car(string model, float x, float z, float yaw, bool burnt = false, bool fire = false)
        {
            float half = model == "Bus" ? 5.5f : 2.4f, tall = model == "Bus" ? 3.2f : model == "Van" ? 1.9f : model == "Suv" ? 1.7f : 1.45f; var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; Transform home = level; for (int i = 0; i < spans.Count; i++) { float[] ends = { 17f, TrussA, 83f, 119f, River.GapA }; if (z > ends[i] && z <= ends[i + 1]) home = spans[i]; }
            var g = new GameObject("버려진 차").transform; g.SetParent(home); Vector3 at = W.On(x, z), a = W.On(x + f.x * half * .7f, z + f.z * half * .7f), c = W.On(x - f.x * half * .7f, z - f.z * half * .7f); at.y = (a.y + c.y) / 2; g.SetPositionAndRotation(at + Vector3.down * (burnt ? .10f : 0f), Quaternion.LookRotation(a - c)); var body = SceneArt.Place(model, g, Vector3.zero, 0, 1, false); string paint = model == "Bus" ? Random.value < .5f ? "BusBlue" : "BusGreen" : model == "Van" ? Random.value < .5f ? "CarPaint3" : "CarPaint0" : paints[Random.Range(0, paints.Length)];
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => burnt ? SceneArt.Get(m.name is "GlassDark" or "GlassLamp" or "GlassRed" or "Rubber" or "Dark" ? "Dark" : "CarBurnt") : m.name == "CarPaint" ? SceneArt.Get(paint) : m).ToArray(); var lod = body.GetComponent<LODGroup>(); if (lod != null) { var l = lod.GetLODs(); l[0].screenRelativeTransitionHeight = model == "Bus" ? .20f : .13f; l[^1].screenRelativeTransitionHeight = .005f; lod.SetLODs(l); }
            if (model == "Bus") SceneArt.Solid("차", g, new Vector3(0, 1.75f, 0), new Vector3(2.5f, 2.9f, 11f)); else if (model == "Van") { SceneArt.Solid("차", g, new Vector3(0, 1.15f, 1.6f), new Vector3(1.75f, 1.6f, 1.75f)); SceneArt.Solid("차", g, new Vector3(0, .75f, -1.05f), new Vector3(1.75f, .9f, 3.4f)); } else { SceneArt.Solid("차", g, new Vector3(0, tall * .40f, 0), new Vector3(1.8f, tall * .52f, 4.7f)); SceneArt.Solid("차", g, new Vector3(0, tall * .80f, model == "Suv" ? -.7f : -.4f), new Vector3(1.4f, tall * .40f, model == "Suv" ? 3.0f : 2.1f)); }
            int n = model == "Bus" ? 5 : 2; for (int i = 0; i < n; i++) { float d = Mathf.Lerp(-half, half, (i + .5f) / n); W.Block(x + f.x * d, z + f.z * d, model == "Bus" ? 1.45f : 1.15f); } if (fire) B.Fire(at + Vector3.up * .8f, home, Random.Range(.8f, 1.1f));
        }
        static void Wrecks()
        {
            // 다리 위: 버스가 길을 비스듬히 막고, 승용차가 두 줄로 서 있다. 가운데로 지그재그 길이 난다
            foreach (var (m, x, z, yaw, burnt, fire) in new[]
            {
                ("Sedan", 4.4f, 1f, 176f, false, false), ("Suv", -5.6f, 6f, -12f, false, false), ("Bus", -4.6f, 21f, 24f, false, false), ("Sedan", 5.8f, 17f, 188f, true, false), ("Van", 1.6f, 31f, 164f, false, false), ("Sedan", 6.6f, 38f, 180f, false, false), ("Suv", -6.4f, 41f, 6f, false, false), ("Sedan", -1.6f, 47f, 28f, true, true),
                ("Bus", 5.2f, 58f, 160f, true, false), ("Sedan", -5.8f, 56f, -4f, false, false), ("Van", -2.2f, 67f, -30f, false, false), ("Sedan", 6.4f, 73f, 176f, false, false), ("Suv", -6.6f, 78f, 10f, false, false), ("Sedan", 1.4f, 82f, 150f, false, false), ("Bus", -5.0f, 94f, -18f, false, false), ("Sedan", 5.6f, 91f, 184f, true, false), ("Suv", 2.2f, 101f, 204f, false, false), ("Van", 6.8f, 107f, 178f, false, false),
                ("Sedan", -6.4f, 110f, 2f, true, true), ("Sedan", -1.4f, 117f, 40f, false, false), ("Bus", 4.8f, 127f, 158f, true, false), ("Suv", -6.2f, 127f, -8f, false, false), ("Sedan", -2.4f, 137f, -26f, false, false), ("Sedan", 6.6f, 142f, 186f, false, false),
                ("Sedan", 2.8f, 166f, 172f, true, false), ("Van", -7.4f, 170f, 30f, true, false), ("Sedan", 7.2f, 184f, 196f, true, false), ("Suv", -3.4f, 203.5f, 14f, true, false), ("Sedan", 6.4f, 219f, 190f, false, false), ("Suv", -6.2f, 222f, -6f, false, false), ("Sedan", 1.8f, 228f, 160f, false, false)
            }) Car(m, x, z, yaw, burnt, fire);
            foreach (var (x, z, w, yaw) in new[] { (-6.6f, 88f, 2.8f, 0f), (3.4f, 111f, 3f, 6f), (-5.4f, 124.4f, 3f, -6f), (1.0f, 131f, 2.8f, 0f), (5.8f, 137.6f, 3f, 4f), (-1.6f, 145.4f, 3f, 0f), (-6.8f, 143.6f, 2.8f, 0f), (-.2f, 207.9f, 3.2f, 0f), (-3.2f, 208.3f, 2.6f, 10f), (3.0f, 208.3f, 2.6f, -10f), (-6.8f, 209.4f, 2.8f, 0f), (6.8f, 208.8f, 2.8f, 0f), (-5.6f, 232.4f, 3f, 0f), (4.8f, 233f, 3f, 0f), (0.4f, 236.4f, 3f, 0f) }) Bags(x, z, w, yaw);
            foreach (var (x, z, opens) in new[] { (7.6f, 51f, 2), (-7.8f, 101f, 2), (7.8f, 122f, 2), (-7.8f, 140.6f, 3), (7.4f, 151f, 3), (6.8f, 212f, 4), (-7.6f, 229.6f, 4) }) Crate(x, z, opens);
        }
        static void Bags(float x, float z, float width, float yaw) { B.Sandbags(W.On(x, z, -.05f), width, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; float k = width * .27f; W.Block(x + q.x * k, z + q.z * k, .82f); W.Block(x - q.x * k, z - q.z * k, .82f); }
        static void Crate(float x, float z, int opens) { var c = B.Crate(W.On(x, z)); var go = c.gameObject; Object.DestroyImmediate(c); go.AddComponent<Supply>().opens = opens; }

        // ---------------------------------------------------------------- 다리 어귀의 검문소
        static void Checkpoint()
        {
            foreach (var (x, z, w, yaw) in new[] { (-7.4f, -24.6f, 3.2f, 6f), (7.6f, -24.4f, 3.2f, -6f), (-12f, -23.8f, 3.2f, 10f), (12.4f, -23.6f, 3.2f, -8f), (-18f, -23f, 3.2f, 4f), (18.6f, -22.6f, 3.2f, -4f), (-5.4f, -14.8f, 3f, 180f), (6f, -15.0f, 3f, 180f), (-26f, -23.4f, 3.2f, 0f), (27f, -23.2f, 3.2f, 2f) }) Bags(x, z, w, yaw);
            // 전차를 막는 콘크리트 블록: 사람만 사이로 지나간다
            int n = 0; foreach (var (x, z, yaw) in new[] { (-7.5f, -12.6f, 4f), (-4.2f, -12.4f, -3f), (.4f, -10.4f, 2f), (3.8f, -12.6f, 5f), (7.2f, -12.4f, -4f) }) { var k = new Kit(); CityKit.Barrier(k); var g = Show($"막이 {n++}", k, level, W.On(x, z), yaw, true); g.AddComponent<Firm>(); W.Block(x - .8f, z, .7f); W.Block(x + .8f, z, .7f); }
            foreach (var (x, z) in new[] { (-11.4f, -27.4f), (11.0f, -27.6f), (-15.6f, -28f), (15.4f, -27.8f), (-21f, -27.4f), (21.6f, -27.6f) }) { var k = new Kit(); CityKit.Hedgehog(k); Show($"고슴도치 {n++}", k, level, W.On(x, z), Random.Range(0f, 90f), true).AddComponent<Firm>(); W.Block(x, z, 1.0f); }
            // 초소와 차단기, 꺼진 안내판
            { var k = new Kit(); k.Box("CityMetal", new Vector3(0, 1.25f, 0), new Vector3(1.9f, 2.5f, 1.9f), new Color(.55f, .56f, .53f, .8f)); k.Box("CityMetal", new Vector3(0, 2.62f, 0), new Vector3(2.4f, .16f, 2.4f), new Color(.14f, .20f, .30f, 1f)); foreach (var (d, w) in new[] { (Vector3.forward, 1.5f), (Vector3.back, 1.5f), (Vector3.left, 1.5f), (Vector3.right, 1.5f) }) k.Box("GlassDark", new Vector3(0, 1.65f, 0) + d * .96f, new Vector3(Mathf.Abs(d.z) > .5f ? w : .04f, .85f, Mathf.Abs(d.z) > .5f ? .04f : w), Color.white); Show("초소", k, level, W.On(8.8f, -18.6f), 6f, true).AddComponent<Firm>(); W.Block(8.8f, -18.6f, 1.6f); }
            { var k = new Kit(); k.Box("CityMetal", new Vector3(0, .55f, 0), new Vector3(.4f, 1.1f, .4f), yellow); k.Beam("CityMetal", new Vector3(0, 1.02f, 0), new Vector3(3.6f, 2.9f, .3f), .09f, .12f, white); Show("차단기", k, level, W.On(-6.2f, -17.6f), 0f, false); }
            B.CrateBox(W.On(-9.8f, -19.6f), .8f); W.Block(-9.8f, -19.6f, .7f); B.CrateBox(W.On(-9.2f, -18.6f), .6f); B.Fire(W.On(13.6f, -17.6f, .1f), level, .9f); Crate(-8.4f, -16.8f, 1); Crate(5.0f, -17.8f, 1);
            // 다리 남쪽 끝: 우리 편의 작업등과 모래주머니
            foreach (var (x, z, w, yaw) in new[] { (-6f, 252f, 3.4f, 0f), (6f, 252f, 3.4f, 0f), (-12f, 251f, 3.4f, 8f), (12f, 251f, 3.4f, -8f) }) Bags(x, z, w, yaw); foreach (int s in new[] { -1, 1 }) { var k = new Kit(); k.Tube("CityMetal", Vector3.zero, Vector3.up * 4.4f, .06f, .05f, steel, 8); foreach (float a in new[] { 0f, 120f, 240f }) k.Beam("CityMetal", Vector3.up * 1.2f, Quaternion.Euler(0, a, 0) * Vector3.forward * .9f, .04f, .04f, steel); k.Box("CityMetal", new Vector3(0, 4.5f, 0), new Vector3(.9f, .5f, .2f), yellow); k.Box("LampLit", new Vector3(0, 4.5f, -.12f), new Vector3(.8f, .4f, .04f), Color.white); var g = Show($"작업등 {s}", k, level, W.On(s * 9.6f, 250f), s * 10f, false); var l = new GameObject("불빛").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(0, 4.5f, -.4f); l.transform.localRotation = Quaternion.Euler(16f, 180f, 0); l.type = LightType.Spot; l.spotAngle = 96f; l.range = 46f; l.intensity = 260f; l.color = new Color(1f, .86f, .62f); l.shadows = LightShadows.None; }
        }

        // ---------------------------------------------------------------- 벌판
        static void Plain()
        {
            var used = new List<Vector3>(); bool Free(float x, float z, float r) { if (OnWay(x, z, r + 2.6f) || math.distance(River.Road(z), new float2(x, z)) < r + 2.6f || W.blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + r + .4f) || used.Any(u => Vector2.Distance(new Vector2(u.x, u.y), new Vector2(x, z)) < u.z + r + 1f)) return false; used.Add(new Vector3(x, z, r)); return true; }
            foreach (var (z, step) in new[] { (-168f, 17f), (-134f, 19f), (-100f, 16f), (-70f, 15f), (-46f, 14f) }) for (float x = -225f; x < 226f; x += step) { float px = x + Random.Range(-4f, 4f), pz = z + Random.Range(-5f, 5f); if (Free(px, pz, 1.6f)) Bags(px, pz, 3.2f, Random.Range(-14f, 14f)); }
            // 물길 옆의 나무 몇 그루와 부서진 둑의 콘크리트
            for (int i = 0; i < 400 && used.Count(u => u.z == .5f) < 60; i++) { float x = Random.Range(-240f, 240f), z = Random.Range(-245f, -52f); if (Mathf.Abs(x) < 26f && z < -160f || !Free(x, z, .5f)) continue; float s = Random.Range(.7f, 1.15f); SceneArt.Tree(Random.value < .6f ? "OakA" : "OakB", level, W.On(x, z, -.06f), Random.Range(0f, 360f), s, true); W.Block(x, z, .34f * s); }
            foreach (var (x, z, yaw) in new[] { (-34f, -126f, 60f), (42f, -118f, -24f), (-88f, -84f, 100f), (96f, -92f, 30f) }) if (Free(x, z, 3f)) { B.Truck(W.On(x, z), yaw); W.Block(x, z, 2.2f); }
            // 뼈대만 남은 비닐하우스
            foreach (var (x, z, yaw, len) in new[] { (-118f, -146f, 12f, 30f), (-128f, -144f, 12f, 30f), (112f, -150f, -8f, 34f), (124f, -152f, -8f, 26f), (150f, -110f, 82f, 28f) }) { var k = new Kit(); var c = new Color(.62f, .64f, .64f, 1f); for (float d = -len / 2; d <= len / 2; d += 1.6f) { float lean = Random.value < .2f ? Random.Range(-.7f, .7f) : 0f; Vector3 P(float a) => new(Mathf.Cos(a) * 3.2f + lean * Mathf.Sin(a), Mathf.Sin(a) * 2.7f - .1f, d + lean * .5f * Mathf.Sin(a)); for (int i = 0; i < 8; i++) k.Tube("CityMetal", P(Mathf.PI * i / 8f), P(Mathf.PI * (i + 1) / 8f), .022f, .022f, c, 5); } foreach (float a in new[] { .8f, Mathf.PI / 2, Mathf.PI - .8f }) k.Tube("CityMetal", new Vector3(Mathf.Cos(a) * 3.2f, Mathf.Sin(a) * 2.7f - .1f, -len / 2), new Vector3(Mathf.Cos(a) * 3.2f, Mathf.Sin(a) * 2.7f - .1f, len / 2), .02f, .02f, c, 5); Show($"비닐하우스 {x}", k, level, W.On(x, z), yaw, false); }
            foreach (var (x, z, opens) in new[] { (-6f, -198.6f, 0), (-26f, -160f, 0), (24f, -140f, 0), (-14f, -92f, 1), (16f, -78f, 1) }) Crate(x, z, opens);
            foreach (var (x, z, s) in new[] { (-60f, -96f, 1.2f), (84f, -72f, 1.4f), (-140f, -120f, 1.5f), (168f, -84f, 1.5f), (-200f, -60f, 1.4f), (30f, -60f, 1.0f), (210f, -140f, 1.5f), (-96f, -30f, 1.3f) }) B.Fire(W.On(x, z, .1f), level, s);
            for (int i = 0; i < 90; i++) { float s = Random.value < .5f ? -1f : 1f, x = s * Random.Range(12f, 230f), z = Random.Range(4f, 11f); W.Put(new[] { "RockA", "RockB", "RockC", "Stones" }[Random.Range(0, 4)], x, z, Random.Range(0f, 360f), Random.Range(.8f, 1.8f), .1f); }
        }

        // ---------------------------------------------------------------- 강 건너: 불 꺼진 도시와 먼저 끊어진 다리
        static Renderer town;
        static void Far()
        {
            var q = new System.Random(18); var k = new Kit(); var lit = new Kit(); int n = 0; for (int r = 0; r < 4; r++) for (int c = -8; c <= 8; c++)
            {
                if (q.Next(9) == 0) continue; float x = c * 44f + (q.Next(5) - 2) * 3f + (r % 2) * 13f, z = 312f + r * 30f + (q.Next(5) - 2) * 2f; if (Mathf.Abs(x) > 372f || Mathf.Abs(x) < 15f || z > 378f) continue; int floors = r == 0 ? 10 + q.Next(6) : 14 + q.Next(12); var m = k.space = lit.space = Matrix4x4.TRS(new Vector3(x, W.H(Mathf.Clamp(x, -370f, 370f), z) - .5f, z), Quaternion.Euler(0, q.Next(5) == 0 ? 90f : 0f, 0), Vector3.one); CityKit.Flat(k, true, floors, CityKit.Flats[q.Next(3)], q.Next(100), false); n++;
                for (int w = q.Next(4); w > 0; w--) { float u = -20f + q.Next(12) * 3.5f, v = 3f + q.Next(floors - 1) * CityKit.Storey; lit.Box("LampLit", new Vector3(u, v, -5.9f), new Vector3(1.5f, 1.1f, .06f), Color.white); }
            }
            k.space = lit.space = Matrix4x4.identity; var g = Show("강 건너 도시", k, level, Vector3.zero, 0f, false); town = g.GetComponent<Renderer>(); g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; var w_ = Show("켜진 창", lit, level, Vector3.zero, 0f, false); w_.GetComponent<MeshRenderer>().sharedMaterial = B.Mat("먼 창", new Color(.1f, .08f, .05f), 0, .1f, new Color(1.5f, 1.05f, .55f)); w_.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (var (x, z) in new[] { (-300f, 270f), (318f, 262f) }) { var b = new Kit(); CityKit.Broken(b); Show($"먼 다리 {x}", b, level, new Vector3(x, -3.6f, z), x < 0 ? 5f : -4f, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; } Debug.Log($"[전장] 강 건너 아파트 {n}동, 삼각형 {k.Triangles}");
        }

        /// 저격수의 자리: 트러스 위의 발판 여덟 곳과 길바닥 네 곳
        static Vector3[] Perches()
        {
            Vector3 T(int s, int i) => new(s * 9.0f, Nest_, TrussA + Panel * i); return new[] { T(-1, 1), T(-1, 3), T(-1, 5), T(-1, 8), T(1, 2), T(1, 4), T(1, 7), T(1, 9), new Vector3(-5.0f, 3.12f, 94f), new Vector3(4.8f, 3.12f, 127f), new Vector3(0, Tall + .22f, 110f), new Vector3(1.4f, Tall + .22f, 83f) };
        }
        static Story5 Story(PlayerRig rig, Mission5 mission)
        {
            B.Film(rig); var root = new GameObject("이야기").transform; var s = root.gameObject.AddComponent<Story5>(); s.mission = mission; s.sky = mission.sky = root.gameObject.AddComponent<Daylight>(); s.sky.sun = RenderSettings.sun; s.hero = B.Player(root, "정현우", "Sejin", "Rifle"); s.sejin = B.Player(root, "오세진", "ManOh", "Rifle"); s.doyun = B.Player(root, "박도윤", "ManDoyun", "Rifle"); s.haram = B.Player(root, "이하람", "ManHaram", "Rifle"); s.jiho = B.Player(root, "한지호", "ManJiho", "Sniper"); s.taesik = B.Player(root, "문태식", "ManTaesik", "Launcher"); s.phone = B.HandPhone(s.hero); s.spans = spans.ToArray(); mission.town = town; mission.shadow = B.Mat("밤의 도시", new Color(.004f, .005f, .008f), 0, .05f); return s;
        }
    }
}
