using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using WayHome.EditorTools;
using Random = UnityEngine.Random;
using B = WayHome.EditorTools.PrototypeSceneBuilder;
using W = WayHome.War.EditorTools.BattleSceneBuilder;
using T = WayHome.War.Field.Town_;

namespace WayHome.War.EditorTools
{
    /// <summary>미션 4 "신도시": 8차선 대로와 아파트 단지. 건물은 몇 가지 본을 만들어 돌려 쓴다.</summary>
    static class CitySceneBuilder
    {
        public const string Path = "Assets/Game/War/City.unity"; const string Library = W.Baked + "/시가지.asset";
        sealed class Body { public Mesh near, far; public string[] nearMats, farMats; public List<(Vector3 at, Vector3 n)> holes; }
        static readonly Dictionary<string, Body> bodies = new(); static readonly List<Field.House> houses = new(); static readonly List<(string key, string name, Vector2 at, float yaw, int number)> plan = new(); static readonly List<Vector3> pits = new(); static CityMeshes shelf; static Transform level => W.level;
        /// 창가와 옥상에서 쏘는 자리 (x, 땅에서의 높이, z)
        static readonly List<Vector3> windows = new();

        static Mesh Keep(Kit k, string name) { var m = k.Bake(name); AssetDatabase.AddObjectToAsset(m, shelf); shelf.count++; return m; }
        static GameObject Show(string name, Mesh mesh, string[] mats, Transform parent, Vector3 at, float yaw = 0f, bool shadow = true) { var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); g.GetComponent<MeshFilter>().sharedMesh = mesh; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterials = mats.Select(SceneArt.Get).ToArray(); r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; return g; }

        // ---------------------------------------------------------------- 건물의 본
        static Body Get(string key)
        {
            if (bodies.TryGetValue(key, out var b)) return b; var p = key.Split('/'); b = new Body(); Kit Make(bool far)
            {
                var k = new Kit(); int I(int i) => int.Parse(p[i]); switch (p[0])
                {
                    case "flat": CityKit.Flat(k, far, I(1), CityKit.Flats[I(2)], I(3), I(4) == 1); break;
                    case "store": CityKit.Stores_(k, far, I(1), I(2), CityKit.Stores[I(3)], I(4), I(5) == 1); break;
                    case "pass": { float bw = 38f / 8; CityKit.Stores_(k, far, 38, 4, CityKit.Stores[0], 77, true, new Vector2(bw * 3, bw * 5)); if (!far) CityKit.Passage(k, -19 + bw * 3, -19 + bw * 5, 5); break; }
                    case "relay": CityKit.Stores_(k, far, 28, 4, CityKit.Stores[1], 31, false, null, true); break;
                    case "frame": CityKit.Skeleton(k, far, I(1), 3); break;
                } return k;
            }
            CityKit.Holes.Clear(); var a = Make(false); b.holes = CityKit.Holes.ToList(); var c = Make(true); b.near = Keep(a, key); b.nearMats = a.Materials; b.far = Keep(c, key + " 멀리"); b.farMats = c.Materials; Debug.Log($"[전장] {key}: 가까이 {a.Triangles}, 멀리 {c.Triangles}, 뚫린 칸 {b.holes.Count}"); return bodies[key] = b;
        }
        static (float l, float d, float h) Size(string key) { var p = key.Split('/'); return p[0] switch { "flat" => (44f, 11.6f, int.Parse(p[1]) * CityKit.Storey + 1.8f), "store" => (int.Parse(p[1]), CityKit.Deep, CityKit.Tall_(int.Parse(p[2])) + 1.1f), "pass" => (38f, CityKit.Deep, CityKit.Tall_(4) + 1.1f), "relay" => (28f, CityKit.Deep, CityKit.Tall_(4) + 1.1f), _ => (26f, 16f, int.Parse(p[1]) * 3.6f) }; }
        static void Add(string key, string name, float x, float z, float yaw, int number = 0)
        {
            plan.Add((key, name, new Vector2(x, z), yaw, number)); var (l, d, h) = Size(key); if (key == "pass") { var r = Quaternion.Euler(0, yaw, 0) * Vector3.right; foreach (int s in new[] { -1, 1 }) houses.Add(new Field.House { at = new Vector2(x + r.x * 11.875f * s, z + r.z * 11.875f * s), half = new Vector2(7.125f, d / 2), yaw = yaw, tall = h }); return; } houses.Add(new Field.House { at = new Vector2(x, z), half = new Vector2(l / 2, d / 2), yaw = yaw, tall = h });
        }

        /// 거리의 짜임: 대로 양옆은 상가, 그 뒤와 바깥 구역은 아파트 단지
        static void Layout()
        {
            plan.Clear(); houses.Clear(); pits.Clear(); windows.Clear(); bodies.Clear(); var q = new System.Random(9); string[] stores = { "store/27/4/1/11/0", "store/27/5/2/12/0", "store/27/4/0/13/1", "store/27/6/3/14/0", "store/23/4/2/15/1", "store/23/5/1/16/0", "store/14/3/3/17/0", "store/27/5/3/18/1" }; string[] flats = { "flat/15/0/21/0", "flat/18/1/22/0", "flat/12/2/23/0", "flat/15/2/24/1", "flat/18/0/25/1", "flat/15/1/26/0" };
            float East = 19f + CityKit.Deep / 2; for (int r = -2; r <= 3; r++)
            {
                float zc = r * 76f; foreach (int s in new[] { 1, -1 })
                {
                    float x = East * s, yaw = 90f * s; if (r == 0 && s > 0) { Add("pass", "뚫린 상가", x, -10f, yaw); Add("store/14/3/3/17/0", "상가", x, 21.8f, yaw); continue; } if (r == 1 && s < 0) { Add("store/23/4/2/15/1", "상가", x, zc - 17.7f, yaw); Add("relay", "중계기 건물", x, 92f, yaw); }
                    else { int a = q.Next(8), b = q.Next(8); if (r is 0 or 1 or -1) { a = r == -1 ? s > 0 ? 2 : 4 : r == 0 ? 7 : 4; b = s > 0 ? r == 1 ? 2 : 5 : r == -1 ? 1 : 3; } Add(stores[a], "상가", x, zc - 16.1f, yaw); Add(stores[b], "상가", x, zc + 16.1f, yaw); }
                    if (q.Next(3) > 0) Add(stores[q.Next(4)], "뒷길 상가", 51.8f * s, zc + (q.Next(2) == 0 ? 14f : -14f), -yaw);
                }
            }
            int number = 101; foreach (int c in new[] { 1, -1, 2, -2, 3, -3, 4, -4 }) for (int r = -3; r <= 3; r++)
            {
                float xc = Mathf.Sign(c) * (33f + 66f * Mathf.Abs(c)), zc = r * 76f; if (Mathf.Abs(c) == 4) xc = Mathf.Sign(c) * 294.5f; if (c == -1 && r == 0) { Add("frame/7", "공사장", xc - 4f, zc + 6f, 0); continue; } if (c == 2 && r == 1) continue;
                int near = Mathf.Abs(r) <= 1 && Mathf.Abs(c) == 1 ? 3 : 0; Add(flats[(q.Next(3) + near) % 6], "아파트", xc + (q.Next(3) - 1) * 2f, zc - 17f, 0, number++); if (q.Next(6) > 0) Add(flats[q.Next(6)], "아파트", xc + (q.Next(3) - 1) * 2f, zc + 17f, 0, number++); if (number % 100 > 12) number = (number / 100 + 1) * 100 + 1;
            }
            // 포탄 자국: 대로와 옆길에 많고 단지 안에 조금
            for (int i = 0; i < 1500 && pits.Count < 150; i++) { float x, z = Mathf.Lerp(-200f, 230f, (float)q.NextDouble()); if (i % 2 == 0) x = Mathf.Lerp(-15f, 15f, (float)q.NextDouble()); else x = Mathf.Lerp(-230f, 230f, (float)q.NextDouble()); float rad = Mathf.Lerp(1.2f, 2.7f, Mathf.Pow((float)q.NextDouble(), 1.6f)); if (z < -126f && Mathf.Abs(x) < 20f || Mathf.Abs(z + 60f) < 8f && Mathf.Abs(x) < 24f || OnWay(x, z, 2.2f + rad) || pits.Any(p => new Vector2(p.x - x, p.y - z).magnitude < p.z + rad + 5f) || houses.Any(h => Gap(h, x, z) < rad + 1.2f) || x is > 18f and < 34f && z is > -17f and < -3f) continue; pits.Add(new Vector3(x, z, rad)); }
        }
        static float Gap(Field.House h, float x, float z) { float a = h.yaw * Mathf.Deg2Rad, dx = x - h.at.x, dz = z - h.at.y, u = Mathf.Abs(dx * Mathf.Cos(a) - dz * Mathf.Sin(a)) - h.half.x, v = Mathf.Abs(dx * Mathf.Sin(a) + dz * Mathf.Cos(a)) - h.half.y; return new Vector2(Mathf.Max(u, 0), Mathf.Max(v, 0)).magnitude + Mathf.Min(Mathf.Max(u, v), 0); }
        static float Gap(float x, float z) { float d = 99f; foreach (var h in houses) d = Mathf.Min(d, Gap(h, x, z)); return d; }
        static bool OnWay(float x, float z, float reach) { var p = new float2(x, z); foreach (var w in Mission4.Roads) for (int i = 0; i + 1 < w.Length; i++) { float2 a = w[i], b = w[i + 1], d = b - a; float t = math.saturate(math.dot(p - a, d) / math.dot(d, d)); if (math.distance(p, a + d * t) < reach) return true; } return false; }
        static bool InPit(float x, float z, float more) => pits.Any(p => new Vector2(p.x - x, p.y - z).magnitude < p.z + more);

        [MenuItem("The Way Home/전투 시험/4  신도시 만들기")]
        public static void Build()
        {
            Layout(); var (scene, systems, balance) = W.Begin(Field.Map.City, houses.ToArray(), pits.ToArray(), 44);
            try
            {
                AssetDatabase.DeleteAsset(Library); shelf = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(shelf, Library); var look = level.gameObject.AddComponent<City>(); Sky(look); Raise(look); Streets(); Bridge(); Relay(look); Props(look); Cars(); Green(); Cover();
                var mission = W.Stage<Mission4>(systems, balance, "미션 4", W.On(Mission4.Begin4.x, Mission4.Begin4.y, .1f), "Apc", 4, 1.42f, 3.7f); mission.city = look; mission.windows = windows.ToArray(); mission.tanks[1].Label = "장갑차"; Van(mission); mission.battle.corners = Corners(); Object.FindAnyObjectByType<Field>().bare = new Vector4(26f, -10f, 8f, 5.5f); mission.story = Story(mission.rig, mission); EditorUtility.SetDirty(shelf); W.Finish(scene, Path, false);
            }
            finally { W.Close(); }
        }

        static void Sky(City look)
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/흐린 하늘.mat") ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/노을 하늘.mat"); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0034f; RenderSettings.fogColor = new Color(.44f, .46f, .48f).gamma;
            var sun = new GameObject("흐린 해").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .87f, .70f).gamma; sun.intensity = 2.2f; sun.shadows = LightShadows.Soft; sun.lightmapBakeType = LightmapBakeType.Realtime; sun.transform.rotation = Quaternion.Euler(27f, 62f, 0); RenderSettings.sun = sun; var volume = new GameObject("화면 색감").AddComponent<UnityEngine.Rendering.Volume>(); volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Game/Balance/PrototypeLook.asset");
        }

        /// 건물을 세운다. 총알과 몸은 가까운 모양 그대로 막힌다
        static void Raise(City look)
        {
            var root = new GameObject("건물").transform; root.SetParent(level); var lit = new List<Renderer>(); foreach (var (key, name, at, yaw, number) in plan)
            {
                var b = Get(key); var (l, d, h) = Size(key); var g = new GameObject(name).transform; g.SetParent(root); g.SetPositionAndRotation(new Vector3(at.x, W.H(at.x, at.y), at.y), Quaternion.Euler(0, yaw, 0)); var near = Show("가까이", b.near, b.nearMats, g, g.position, yaw); var far = Show("멀리", b.far, b.farMats, g, g.position, yaw); near.AddComponent<MeshCollider>().sharedMesh = b.near;
                var nears = new List<Renderer> { near.GetComponent<Renderer>() }; if (number > 0) { var p = key.Split('/'); var k = CityKit.Number(number, int.Parse(p[1]), CityKit.Flats[int.Parse(p[2])]); var n = Show("동 번호", Keep(k, number + "동"), k.Materials, g, g.position, yaw, false); nears.Add(n.GetComponent<Renderer>()); }
                var lod = g.gameObject.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(key[0] == 'f' ? .34f : .15f, nears.ToArray()), new LOD(.004f, number > 0 ? new[] { far.GetComponent<Renderer>(), nears[1] } : new[] { far.GetComponent<Renderer>() }) }); lod.RecalculateBounds();
                foreach (var (p, n) in b.holes) { Vector3 w = g.TransformPoint(p), o = g.TransformDirection(n); float up = w.y - W.H(w.x, w.z); if (up > 2f && up < 24f && Mathf.Abs(w.x) < 130f) windows.Add(new Vector3(w.x, up, w.z)); }
            }
            Debug.Log($"[전장] 건물 {plan.Count}, 창가 자리 {windows.Count}: {string.Join(" ", windows.Where(w => Mathf.Abs(w.x) < 60f).Select(w => $"({w.x:0},{w.y:0},{w.z:0})"))}");
        }

        // ---------------------------------------------------------------- 길바닥
        static void Streets()
        {
            var root = new GameObject("길").transform; root.SetParent(level); Color white = new(.86f, .86f, .84f), yellow = new(.80f, .55f, .10f); var q = new System.Random(4); Vector3 G(float x, float z, float up) => new(x, W.H(x, z) + up, z);
            for (int cz = -4; cz <= 4; cz++) for (int side = -1; side <= 1; side++)
            {
                var k = new Kit(); float z0 = cz * 66f - 33f, z1 = z0 + 66f; bool Mine(float x, float z) => z >= z0 && z < z1 && (side == 0 ? Mathf.Abs(x) < 40f : x * side >= 40f && Mathf.Abs(x) < 172f);
                void Strip(float x0, float a0, float x1, float a1, Color c, float up = .012f) { float mx = (x0 + x1) / 2, mz = (a0 + a1) / 2; if (!Mine(mx, mz) || InPit(mx, mz, .3f)) return; k.Quad("Marks", G(x0, a0, up), G(x1, a0, up), G(x1, a1, up), G(x0, a1, up), c, CityKit.Paint(q, x1 - x0, a1 - a0)); }
                bool Cross(float z, float more) => Mathf.Abs(z - T.Across(z).x) < T.Cross + more; bool Along(float x, float more) { var s = T.Along(x); return Mathf.Abs(x - s.x) < s.y + more; }
                // 대로: 가운데 두 줄, 차로 점선, 가장자리
                if (side == 0) for (float z = Mathf.Max(z0, -290f); z < Mathf.Min(z1, 290f); z += 2f) { if (Cross(z + 1, 4.4f)) continue; foreach (float x in new[] { -.16f, .16f }) Strip(x - .06f, z, x + .06f, z + 2f, yellow); foreach (int s in new[] { -1, 1 }) { Strip(s * 13.55f - .06f, z, s * 13.55f + .06f, z + 2f, white); if (Mathf.Repeat(z, 8f) < 3.9f) foreach (float x in new[] { 3.4f, 6.8f, 10.2f }) Strip(s * x - .06f, z, s * x + .06f, z + 2f, white); } }
                // 건널목과 정지선
                for (int r = -2; r <= 5; r++)
                {
                    float c = T.First + 76f * r; foreach (int s in new[] { -1, 1 })
                    {
                        float at = c + s * (T.Cross + 1.2f); for (float x = -13.2f; x < 13.4f; x += .95f) Strip(x, Mathf.Min(at, at + s * 3.4f), x + .48f, Mathf.Max(at, at + s * 3.4f), white); float stop = c + s * (T.Cross + 5.9f); float a = s > 0 ? -13.4f : .4f; for (float x = a; x < a + 13f; x += 2.6f) Strip(x, stop - .18f, x + 2.6f, stop + .18f, white);
                        for (int l = 0; l < 4; l++) { float x = -s * (1.7f + 3.4f * l), z = stop + s * 6.5f; if (!Mine(x, z) || InPit(x, z, 1.6f)) continue; var area = CityKit.Arrow(l == 0 ? 2 : l == 3 ? 1 : 0); Vector3 u = new(0, 0, -s * 2.1f), w = new(-s * .55f * -1f, 0, 0); w = Vector3.Cross(Vector3.up, u).normalized * .55f; Vector3 m = new(x, 0, z); Vector3 P(Vector3 o) { var t = m + o; return G(t.x, t.z, .012f); } k.Quad("Marks", P(-u - w), P(-u + w), P(u + w), P(u - w), white, area); }
                        foreach (int g in new[] { -1, 1 }) { float x = g * (T.Avenue + 1.1f); for (float z = c - 5f; z < c + 5f; z += .95f) Strip(Mathf.Min(x, x + g * 3f), z, Mathf.Max(x, x + g * 3f), z + .48f, white); }
                    }
                    if (side != 0) for (float x = 26f; x < 170f; x += 2.4f) if (!Along(x * side, 4f)) Strip(side * x - 1.2f, c - .07f, side * x + 1.2f, c + .07f, yellow);
                }
                if (side != 0) for (float z = Mathf.Max(z0, -290f); z < Mathf.Min(z1, 290f); z += 2.4f) { if (Cross(z + 1.2f, 3f)) continue; foreach (float x in new[] { 66f, 132f }) Strip(side * x - .07f, z, side * x + .07f, z + 2.4f, yellow); }
                // 보도블록과 경계석: 땅의 1 m 칸에 맞춰 깐다
                for (int z = (int)z0; z < (int)z1; z++) for (int x = -172; x < 172; x++)
                {
                    float mx = x + .5f, mz = z + .5f; if (!Mine(mx, mz) || Mathf.Abs(mz) > 292f) continue; float e = T.Edge(new float2(mx, mz), out float walk); if (e < .45f || e > walk + .1f || InPit(mx, mz, .5f)) continue; bool vertical = Mathf.Abs(mx - T.Along(mx).x) - T.Along(mx).y < Mathf.Abs(mz - T.Across(mz).x) - T.Cross == false; Color c = new(1, 1, 1, 1f - .3f * Mathf.PerlinNoise(x * .13f + 50f, z * .13f + 50f)); const float up = .028f; if (vertical) k.Quad("CityPaver", G(x, z, up), G(x + 1, z, up), G(x + 1, z + 1, up), G(x, z + 1, up), c); else k.Quad("CityPaver", G(x + 1, z, up), G(x + 1, z + 1, up), G(x, z + 1, up), G(x, z, up), c);
                }
                void Kerb(Vector2 a, Vector2 b) { int n = Mathf.CeilToInt((b - a).magnitude); for (int i = 0; i < n; i++) { Vector2 p = Vector2.Lerp(a, b, (float)i / n), r = Vector2.Lerp(a, b, (i + 1f) / n), m = (p + r) / 2; if (!Mine(m.x, m.y) || InPit(m.x, m.y, .4f)) continue; k.Beam("CityConcrete", new Vector3(p.x, W.H(p.x, p.y) + .02f, p.y), new Vector3(r.x, W.H(r.x, r.y) + .02f, r.y), .17f, .30f, new Color(.80f, .79f, .76f) * (.92f + .1f * (i % 3))); } }
                for (int r = -2; r <= 4; r++) { float a = T.First + 76f * r + T.Cross, b = a + 76f - 2 * T.Cross; foreach (float x in side == 0 ? new[] { -14f, 14f } : new[] { side * 61.5f, side * 70.5f, side * 127.5f, side * 136.5f }) Kerb(new Vector2(x + Mathf.Sign(x) * (side == 0 ? .25f : (Mathf.Abs(x) - Mathf.Abs(T.Along(x).x) > 0 ? .25f : -.25f)), a), new Vector2(x + Mathf.Sign(x) * (side == 0 ? .25f : (Mathf.Abs(x) - Mathf.Abs(T.Along(x).x) > 0 ? .25f : -.25f)), b)); }
                for (int r = -2; r <= 5; r++) foreach (int g in new[] { -1, 1 }) { float z = T.First + 76f * r + g * (T.Cross + .25f); if (side == 0) foreach (int s in new[] { -1, 1 }) Kerb(new Vector2(s * 14f, z), new Vector2(s * 40f, z)); else { Kerb(new Vector2(side * 40f, z), new Vector2(side * 61.5f, z)); Kerb(new Vector2(side * 70.5f, z), new Vector2(side * 127.5f, z)); Kerb(new Vector2(side * 136.5f, z), new Vector2(side * 172f, z)); } }
                // 구덩이 둘레의 깨진 아스팔트
                foreach (var p in pits) if (Mine(p.x, p.y)) for (int i = 0; i < 16; i++) { float a = (float)q.NextDouble() * 6.28f, r = p.z * (1f + (float)q.NextDouble() * .9f), s = .12f + .38f * (float)q.NextDouble() * (float)q.NextDouble() * 2f; float x = p.x + Mathf.Cos(a) * r, z = p.y + Mathf.Sin(a) * r; k.Box("CityConcrete", new Vector3(x, W.H(x, z) + s * .14f, z), new Vector3(s, s * .42f, s * (.6f + (float)q.NextDouble() * .7f)), new Color(.30f, .30f, .30f, .8f), Quaternion.Euler((float)q.NextDouble() * 50 - 25, (float)q.NextDouble() * 360, (float)q.NextDouble() * 50 - 25)); }
                if (!k.Empty) Show($"길 {cz} {side}", Keep(k, $"길 {cz} {side}"), k.Materials, root, Vector3.zero, 0, false);
            }
        }

        // ---------------------------------------------------------------- 육교
        static void Bridge()
        {
            var k = new Kit(); CityKit.Overpass(k); float z = Mission4.Bridge.y, y = W.H(0, z); var g = Show("육교", Keep(k, "육교"), k.Materials, level, new Vector3(0, y, z)); float h = CityKit.DeckHigh, w = CityKit.DeckWide, half = CityKit.DeckHalf; SceneArt.Solid("다리판", g.transform, new Vector3(0, h - .29f, 0), new Vector3(half * 2, .58f, w)); foreach (float x in new[] { -14.6f, 0, 14.6f }) { SceneArt.Solid("기둥", g.transform, new Vector3(x, h / 2 - .4f, 0), new Vector3(.8f, h, 1.5f)); W.Block(x, z, 1.0f); }
            SceneArt.Solid("난간", g.transform, new Vector3(0, h + .55f, w / 2), new Vector3(half * 2, 1.1f, .08f)); SceneArt.Solid("난간", g.transform, new Vector3(0, h + .55f, -w / 2), new Vector3(half * 2 - 4.2f, 1.1f, .08f)); foreach (int s in new[] { -1, 1 })
            {
                SceneArt.Solid("난간", g.transform, new Vector3(s * half, h + .55f, 0), new Vector3(.08f, 1.1f, w)); float x = s * (half - 1.15f), run = CityKit.StairRun, len = Mathf.Sqrt(run * run + h * h), pitch = Mathf.Atan2(h, run) * Mathf.Rad2Deg; var ramp = SceneArt.Solid("계단", g.transform, new Vector3(x, h / 2 - .02f, -w / 2 - run / 2), new Vector3(1.9f, .3f, len + .3f), 0, -pitch); ramp.transform.position += Vector3.down * .15f; foreach (float e in new[] { -.95f, .95f }) SceneArt.Solid("계단 난간", g.transform, new Vector3(x + e, h / 2 + .6f, -w / 2 - run / 2), new Vector3(.08f, 1.1f, len), 0, -pitch); for (int i = 0; i < 4; i++) W.Block(x, z - 2.6f - i * 2.7f, .95f);
            }
            // 기관총 둘레의 모래주머니
            foreach (var (x, dz, width, yaw) in new[] { (0f, -1.05f, 3.0f, 0f), (-2.6f, -1.0f, 2.2f, 4f), (2.6f, -1.0f, 2.2f, -4f), (-7f, -1.0f, 2.6f, 0f), (7f, -1.0f, 2.6f, 0f) }) { B.Sandbags(new Vector3(x, y + h - .28f, z + dz), width, yaw); }
        }

        // ---------------------------------------------------------------- 중계기 옥상
        static void Relay(City look)
        {
            Vector3 c = new(-26f, 0, 92f); c.y = W.H(c.x, c.z); var g = new GameObject("중계기").transform; g.SetParent(level); g.SetPositionAndRotation(c, Quaternion.Euler(0, -90f, 0)); var k = new Kit(); k.space = Matrix4x4.Translate(new Vector3(-14f - .02f, 0, -7f)); CityKit.Stairs(k, 4); Show("비상계단", Keep(k, "비상계단"), k.Materials, g, g.position, -90f); float roof = Mission4.Roof;
            var q = new GameObject("계단 판정").transform; q.SetParent(g, false); q.localPosition = new Vector3(-14.02f, 0, -7f); float w = CityKit.StairWide, run = CityKit.StairLong - 2.6f; foreach (var (y0, y1, ahead, inner) in CityKit.Flights(4))
            {
                float x = -(inner ? w * .5f + .1f : w * 1.5f + .25f), len = Mathf.Sqrt(run * run + (y1 - y0) * (y1 - y0)), pitch = Mathf.Atan2(y1 - y0, run) * Mathf.Rad2Deg; SceneArt.Solid("경사", q, new Vector3(x, (y0 + y1) / 2 - .08f, 1.3f + run / 2), new Vector3(w, .16f, len + .1f), 0, ahead ? -pitch : pitch); SceneArt.Solid("층계참", q, new Vector3(-(w + .18f), y1 - .08f, ahead ? 1.3f + run + .65f : .65f), new Vector3(w * 2 + .35f, .16f, 1.3f)); SceneArt.Solid("난간", q, new Vector3(-(w * 2 + .33f), (y0 + y1) / 2 + .9f, CityKit.StairLong / 2), new Vector3(.08f, y1 - y0 + 1.3f, CityKit.StairLong)); if (ahead) SceneArt.Solid("난간", q, new Vector3(-(w + .18f), y1 + .55f, CityKit.StairLong), new Vector3(w * 2 + .3f, 1.2f, .08f)); else SceneArt.Solid("난간", q, new Vector3(-(w + .18f), y1 + .55f, -.03f), new Vector3(w * 2 + .3f, 1.2f, .08f)); SceneArt.Solid("가운데 난간", q, new Vector3(-(w + .18f), (y0 + y1) / 2 + .45f, 1.3f + run / 2), new Vector3(.06f, .9f, len), 0, ahead ? -pitch : pitch);
            }
            for (int i = 0; i < 3; i++) W.Block(-20.2f - i * 2.6f, 76.2f, 1.5f); var t = new Kit(); CityKit.Relay(t); Vector3 at = new(Mission4.Relay.x, c.y + roof, Mission4.Relay.y); Show("안테나와 기계함", Keep(t, "중계기"), t.Materials, level, at, 90f); foreach (var (x, z, s) in new[] { (-2.85f, 0f, new Vector3(2.1f, 1.9f, .8f)), (2.5f, .1f, new Vector3(1.6f, 1.1f, .9f)), (0f, 0f, new Vector3(1.0f, 3f, 1.0f)) }) SceneArt.Solid("기계", level, at + Quaternion.Euler(0, 90, 0) * new Vector3(x, s.y / 2, z), s, 90f);
            // 옥상의 엄폐물과 보급
            foreach (var (x, z, width, yaw) in new[] { (-20.6f, 87f, 3f, 90f), (-20.6f, 95f, 3f, 90f), (-23.4f, 104.4f, 3.2f, 180f), (-24.5f, 83.6f, 2.6f, 20f) }) B.Sandbags(new Vector3(x, c.y + roof - .04f, z), width, yaw); foreach (var (x, z, s) in new[] { (-30f, 84f, .8f), (-30.9f, 84.6f, .6f), (-22f, 99f, .8f) }) B.CrateBox(new Vector3(x, c.y + roof, z), s);
            var led = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(led.GetComponent<Collider>()); led.name = "켜진 불"; led.transform.SetParent(level); led.transform.position = at + Quaternion.Euler(0, 90, 0) * new Vector3(-2.3f, 1.62f, -.40f); led.transform.localScale = new Vector3(.03f, .04f, .5f); led.GetComponent<Renderer>().sharedMaterial = SceneArt.Get("LedGreen"); led.SetActive(false); look.relayLight = led;
        }

        // ---------------------------------------------------------------- 거리의 물건
        static void Props(City look)
        {
            var root = new GameObject("거리").transform; root.SetParent(level); Mesh Of(string name, System.Action<Kit> make, out string[] mats) { var k = new Kit(); make(k); mats = k.Materials; return Keep(k, name); } Mesh lamp = Of("가로등", CityKit.Lamp, out var lampM), glow = Of("가로등 빛", CityKit.Glow, out var glowM), signal = Of("신호등", CityKit.Signal, out var signalM), stop = Of("정류장", CityKit.BusStop, out var stopM), barrier = Of("방벽", CityKit.Barrier, out var barrierM), hedge = Of("장애물", CityKit.Hedgehog, out var hedgeM), crane = Of("기중기", CityKit.Crane, out var craneM);
            var lights = new List<Renderer>(); void Post(string n, Mesh m, string[] mats, float x, float z, float yaw, float r, float cull) { if (Gap(x, z) < .4f || InPit(x, z, .2f)) return; var g = Show(n, m, mats, root, W.On(x, z), yaw); SceneArt.Solid("기둥", g.transform, new Vector3(0, 2f, 0), new Vector3(.3f, 4f, .3f)); if (n == "가로등") { var l = Show("빛", glow, glowM, g.transform, g.transform.position, yaw, false); l.SetActive(false); lights.Add(l.GetComponent<Renderer>()); } SceneArt.FadeAway(g, cull); W.Block(x, z, r); }
            for (float z = -228f; z <= 262f; z += 30f) foreach (int s in new[] { -1, 1 }) if (Mathf.Abs(z - T.Across(z).x) > 9f && Mathf.Abs(z - Mission4.Bridge.y) > 13f) Post("가로등", lamp, lampM, s * 14.9f, z, 90f * s, .25f, .010f); for (float z = -200f; z <= 240f; z += 38f) foreach (float x in new[] { -70.9f, 70.9f, -127.1f, 127.1f }) if (Mathf.Abs(z - T.Across(z).x) > 9f) Post("가로등", lamp, lampM, x, z, x is 70.9f or -127.1f ? 90f : -90f, .25f, .012f);
            for (int r = -1; r <= 4; r++) { float c = T.First + 76f * r; Post("신호등", signal, signalM, -14.8f + 29.6f, c + 6.4f, 0f, .3f, .012f); Post("신호등", signal, signalM, -14.8f, c - 6.4f, 180f, .3f, .012f); }
            foreach (var (x, z, yaw) in new[] { (17.6f, -136f, 90f), (-17.6f, -84f, -90f), (17.6f, 60f, 90f), (-17.6f, 132f, -90f), (17.6f, 176f, 90f) }) { var g = Show("정류장", stop, stopM, root, W.On(x, z), yaw); SceneArt.Solid("뒷판", g.transform, new Vector3(0, 1.2f, 1.33f), new Vector3(4.6f, 2f, .1f)); SceneArt.Solid("지붕", g.transform, new Vector3(0, 2.56f, .55f), new Vector3(5.4f, .14f, 2f)); W.Block(x, z - 1.6f, 1.0f); W.Block(x, z + 1.6f, 1.0f); }
            void Row(Mesh m, string[] mats, string n, float x, float z, float yaw, Vector3 size, float r) { if (OnWay(x, z, 2.6f) || InPit(x, z, .4f)) return; var g = Show(n, m, mats, root, W.On(x, z), yaw); SceneArt.Solid(n, g.transform, new Vector3(0, size.y / 2, 0), size); W.Block(x, z, r); SceneArt.FadeAway(g, .008f); }
            // 양편이 길을 막은 자리: 콘크리트 방벽과 쇠 장애물. 사이로 사람과 차가 지난다
            foreach (var (z, from, to) in new[] { (-128f, -13f, 13f), (-44f, -13f, 13f), (62f, -13f, 13f), (117f, -13f, 13f) }) for (float x = from; x <= to; x += 3.3f) if (Random.value < .72f) Row(barrier, barrierM, "방벽", x, z + Random.Range(-1.2f, 1.2f), z < -100 ? 180f + Random.Range(-14f, 14f) : Random.Range(-14f, 14f), new Vector3(3f, .9f, .5f), 1.15f);
            foreach (var (x, z) in new[] { (-9f, -98f), (9.5f, -90f), (-4.4f, -33f), (9f, -28f), (-11f, 24f), (10f, 22f), (-9.5f, 31f), (12f, 52f), (-8f, 54f), (3.8f, 74f), (-6f, 128f), (8f, 134f), (30f, 36f), (-30f, 41f), (52f, 40f), (-52f, 36f) }) Row(hedge, hedgeM, "쇠 장애물", x, z, Random.Range(0f, 360f), new Vector3(1.4f, 1.2f, 1.4f), .9f);
            var cr = Show("탑 기중기", crane, craneM, root, W.On(-118f, 26f), 28f); cr.isStatic = false; W.Block(-118f, 26f, 1.4f); look.lamps = lights.ToArray();
        }

        static readonly string[] paints = { "CarPaint0", "CarPaint0", "CarPaint1", "CarPaint2", "CarPaint2", "CarPaint3", "CarPaint4" };
        /// 버리고 간 차 한 대
        static void Car(string model, float x, float z, float yaw, bool burnt = false, bool must = false)
        {
            burnt &= must || z > -120f;       // 시작하는 자리의 시야를 연기가 가리지 않게 한다
            float half = model == "Bus" ? 5.5f : 2.4f, wide = model == "Bus" ? 1.25f : .92f, tall = model == "Bus" ? 3.2f : model == "Van" ? 1.9f : model == "Suv" ? 1.7f : 1.45f; var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; for (float d = -half; d <= half; d += half) { Vector2 p = new(x + f.x * d, z + f.z * d); if (!must && (OnWay(p.x, p.y, 2.0f + wide) || InPit(p.x, p.y, .5f)) || Gap(p.x, p.y) < wide + .3f || W.blocks.Any(b => new Vector2(b.x - p.x, b.y - p.y).magnitude < b.z + wide + .1f)) return; }
            if (!must && x is > -4f and < 15f && z is > -178f and < -136f) return;       // 분대가 걸어 들어오는 자리
            var g = new GameObject("버려진 차").transform; g.SetParent(level); Vector3 at = W.On(x, z), a = W.On(x + f.x * half * .7f, z + f.z * half * .7f), c = W.On(x - f.x * half * .7f, z - f.z * half * .7f); at.y = (a.y + c.y) / 2; g.SetPositionAndRotation(at + Vector3.down * (burnt ? .10f : 0f), Quaternion.LookRotation(a - c)); var body = SceneArt.Place(model, g, Vector3.zero, 0, 1, false); string paint = model == "Bus" ? Random.value < .5f ? "BusBlue" : "BusGreen" : model == "Van" ? Random.value < .5f ? "CarPaint3" : "CarPaint0" : paints[Random.Range(0, paints.Length)];
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => burnt ? SceneArt.Get(m.name is "GlassDark" or "GlassLamp" or "GlassRed" or "Rubber" or "Dark" ? "Dark" : "CarBurnt") : m.name == "CarPaint" ? SceneArt.Get(paint) : m).ToArray(); var lod = body.GetComponent<LODGroup>(); if (lod != null) { var l = lod.GetLODs(); l[0].screenRelativeTransitionHeight = model == "Bus" ? .20f : .13f; l[^1].screenRelativeTransitionHeight = .005f; lod.SetLODs(l); }
            if (model == "Bus") SceneArt.Solid("차", g, new Vector3(0, 1.75f, 0), new Vector3(2.5f, 2.9f, 11f)); else if (model == "Van") { SceneArt.Solid("차", g, new Vector3(0, 1.15f, 1.6f), new Vector3(1.75f, 1.6f, 1.75f)); SceneArt.Solid("차", g, new Vector3(0, .75f, -1.05f), new Vector3(1.75f, .9f, 3.4f)); } else { SceneArt.Solid("차", g, new Vector3(0, tall * .40f, 0), new Vector3(1.8f, tall * .52f, 4.7f)); SceneArt.Solid("차", g, new Vector3(0, tall * .80f, model == "Suv" ? -.7f : -.4f), new Vector3(1.4f, tall * .40f, model == "Suv" ? 3.0f : 2.1f)); }
            int n = model == "Bus" ? 5 : 2; for (int i = 0; i < n; i++) { float d = Mathf.Lerp(-half, half, (i + .5f) / n); W.Block(x + f.x * d, z + f.z * d, model == "Bus" ? 1.45f : 1.15f); } if (burnt && Random.value < .5f) B.Fire(at + Vector3.up * .8f, level, Random.Range(.8f, 1.2f));
        }
        /// 이미 만들어 둔 신도시에 피란 차만 넣는다
        internal static void AddVan()
        {
            var s = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Path); shelf = AssetDatabase.LoadAssetAtPath<CityMeshes>(Library); foreach (var old in AssetDatabase.LoadAllAssetsAtPath(Library)) if (old is Mesh && old.name == "피란 차의 짐") Object.DestroyImmediate(old, true); Van(Object.FindAnyObjectByType<Mission4>(FindObjectsInactive.Include)); EditorUtility.SetDirty(shelf); AssetDatabase.SaveAssets(); UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(s); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(s);
        }
        /// 흰 천을 단 피란 차의 본. 여러 번 불러도 하나만 남는다
        internal static void Van(Mission4 m)
        {
            if (m.van != null) Object.DestroyImmediate(m.van); var root = new GameObject("피란 차 본"); var body = SceneArt.Place("Van", root.transform, Vector3.zero, 0, 1, false); foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(x => x.name == "CarPaint" ? SceneArt.Get("CarPaint0") : x).ToArray(); var lod = body.GetComponent<LODGroup>(); if (lod != null) { var l = lod.GetLODs(); l[0].screenRelativeTransitionHeight = .10f; l[^1].screenRelativeTransitionHeight = .004f; lod.SetLODs(l); }
            // 짐칸에 씌운 포장, 그 위에 묶은 짐, 옆과 앞에 붙인 흰 천
            var k = new Kit(); Color cloth = new(.95f, .94f, .90f, 1f), tarp = new(.50f, .49f, .40f, 1f), rope = new(.30f, .27f, .22f, 1f); k.Box("HomeCloth", new Vector3(0, 1.42f, -1.02f), new Vector3(1.74f, 1.10f, 2.72f), tarp); k.Box("HomeCloth", new Vector3(0, 2.05f, -1.02f), new Vector3(1.42f, .20f, 2.64f), tarp * .96f); foreach (float z in new[] { -2.1f, -1.2f, -.3f }) k.Box("HomeCloth", new Vector3(0, 1.44f, z), new Vector3(1.77f, 1.12f, .05f), rope);
            foreach (int s in new[] { -1, 1 }) k.Box("CarPaint0", new Vector3(.895f * s, 1.52f, -.98f), new Vector3(.02f, .62f, 1.05f), cloth); k.Box("CityMetal", new Vector3(-.92f, 1.98f, .75f), new Vector3(.03f, 1.0f, .03f), rope); k.Box("CarPaint0", new Vector3(-.92f, 2.26f, .42f), new Vector3(.02f, .44f, .62f), cloth); foreach (var (x, z, w, h, d, c) in new[] { (-.30f, -.5f, .62f, .26f, .85f, new Color(.42f, .30f, .22f, 1f)), (.36f, -.8f, .52f, .30f, .7f, new Color(.24f, .30f, .42f, 1f)), (.0f, -1.75f, .9f, .22f, .7f, new Color(.60f, .52f, .40f, 1f)) }) k.Box("HomeCloth", new Vector3(x, 2.15f + h / 2, z), new Vector3(w, h, d), c);
            var g = Show("짐", Keep(k, "피란 차의 짐"), k.Materials, root.transform, Vector3.zero, 0f); foreach (var t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) { r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; r.receiveGI = ReceiveGI.LightProbes; }
            SceneArt.Solid("차", root.transform, new Vector3(0, 1.05f, 0), new Vector3(1.75f, 1.6f, 4.6f)); root.SetActive(false); m.van = root; EditorUtility.SetDirty(m);
        }
        static void Cars()
        {
            string Any() => Random.value switch { < .52f => "Sedan", < .80f => "Suv", _ => "Van" };
            // 정해 둔 버스: 길을 비스듬히 막아 몸을 숨길 자리를 만든다
            foreach (var (x, z, yaw, burnt) in new[] { (-8.5f, -112f, 196f, false), (-6.8f, -76f, 168f, true), (9.2f, -36f, 24f, false), (-9.6f, 6f, 184f, false), (7.6f, 82f, -18f, true), (-9f, 146f, 178f, false), (64f, 14f, 6f, false), (-68f, -58f, 176f, false) }) Car("Bus", x, z, yaw, burnt, true);
            // 남쪽으로 빠져나가던 차의 줄 (서쪽 차로), 반대쪽은 드문드문
            foreach (float x in new[] { -1.9f, -5.1f, -8.5f, -11.8f }) for (float z = -196f; z < 236f; z += Random.Range(6.2f, 13f)) if (Random.value < (z < -120f ? .35f : .62f)) Car(Any(), x + Random.Range(-.35f, .35f), z, 180f + (Random.value < .2f ? Random.Range(-38f, 38f) : Random.Range(-5f, 5f)), Random.value < .22f); foreach (float x in new[] { 5.1f, 8.5f, 11.8f }) for (float z = -190f; z < 236f; z += Random.Range(14f, 40f)) Car(Any(), x, z, Random.Range(-30f, 30f), Random.value < .35f);
            foreach (float x0 in new[] { -132f, -66f, 66f, 132f }) for (float z = -210f; z < 230f; z += Random.Range(9f, 26f)) Car(Any(), x0 + (Random.value < .5f ? -3.1f : 3.1f), z, Random.value < .5f ? 180f : 0f, Random.value < .2f); for (int r = -1; r <= 3; r++) for (float x = -170f; x < 170f; x += Random.Range(12f, 30f)) Car(Any(), x, T.First + 76f * r + (Random.value < .5f ? 2.9f : -2.9f), 90f + Random.Range(-8f, 8f), Random.value < .2f);
            // 단지 안 주차장
            for (int i = 0; i < 900; i++) { float x = Random.Range(-300f, 300f), z = Random.Range(-230f, 250f); if (T.Edge(new float2(x, z), out float walk) < walk + 3f || Gap(x, z) is < 2.6f or > 9f || Random.value < .4f || new Vector2(x - 46f, z + 2f).magnitude < 9f || x is > 17f and < 40f && z is > -18f and < -2f) continue; Car(Any(), Mathf.Round(x / 2.7f) * 2.7f, z, Random.value < .5f ? 0f : 180f, Random.value < .08f); }
        }

        // ---------------------------------------------------------------- 나무와 숨을 곳
        static void Green()
        {
            void Ginkgo(string model, float x, float z, float s) { var t = SceneArt.Tree(model, level, W.On(x, z, -.05f), Random.Range(0f, 360f), s, true); foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => m.name == "Leaf" ? SceneArt.Get("LeafGinkgo") : m.name == "LeafFar" ? SceneArt.Get("LeafGinkgoFar") : m).ToArray(); W.Block(x, z, .32f * s); }
            for (float z = -218f; z < 250f; z += 11f) foreach (int s in new[] { -1, 1 }) { float x = s * 15.7f, d = z + (s > 0 ? 3f : 0f); if (Mathf.Abs(d - T.Across(d).x) < 11f || d is > -78f and < -55f || s > 0 && d is > -17f and < -3f || s < 0 && d is > 70f and < 80f || InPit(x, d, .6f) || W.blocks.Any(b => new Vector2(b.x - x, b.y - d).magnitude < b.z + .7f) || Random.value < .16f) continue; Ginkgo(Random.value < .5f ? "OakA" : "OakB", x, d, Random.Range(.62f, .80f)); }
            int n = 0; for (int i = 0; i < 4000 && n < 230; i++) { float x = Random.Range(-310f, 310f), z = Random.Range(-288f, 288f); if (T.Edge(new float2(x, z), out float walk) < walk + 1.6f || Gap(x, z) < 4.6f || InPit(x, z, 1f) || new Vector2(x - 46f, z + 2f).magnitude < 7f || W.blocks.Any(b => new Vector2(b.x - x, b.y - z).magnitude < b.z + 2.6f)) continue; if (Random.value < .35f) Ginkgo("OakA", x, z, Random.Range(.6f, .85f)); else { SceneArt.Tree(new[] { "OakA", "OakB", "PineA", "PineB" }[i % 4], level, W.On(x, z, -.05f), Random.Range(0f, 360f), Random.Range(.55f, .85f), true); W.Block(x, z, .3f); } n++; }
        }
        static void Cover()
        {
            // 모래주머니 진지: 대로와 옆길, 안마당
            foreach (var (x, z, w, yaw) in new[] { (-3.5f, -141f, 3.2f, 0f), (4f, -140.4f, 3.2f, 8f), (12f, -104f, 3.2f, 0f), (-12.4f, -100f, 3.2f, 0f), (16.6f, -82f, 2.8f, 10f), (-16.8f, -70f, 2.8f, -8f), (12f, -26f, 3.2f, 184f), (-4f, 12f, 3.2f, 180f), (12.6f, 27f, 3.2f, 176f), (-13f, 28f, 3.2f, 184f), (17f, 48f, 3f, 200f), (-16f, 47f, 3f, 160f), (10.5f, 100f, 3.2f, 180f), (-4f, 104f, 3.2f, 180f), (40f, 9f, 3.2f, 200f), (50f, 13f, 3.2f, 176f), (43f, -21f, 3.2f, 20f), (54.5f, -9f, 3f, 95f), (37.5f, -1f, 2.6f, 80f), (66f, -26f, 3.4f, 180f), (-66f, -30f, 3.4f, 180f), (66f, 50f, 3.4f, 180f), (-66f, 52f, 3.4f, 180f), (66f, -96f, 3.4f, 0f), (-66f, -98f, 3.4f, 0f), (132f, -50f, 3.4f, 0f), (-132f, -52f, 3.4f, 0f), (132f, 12f, 3.4f, 180f), (-132f, 14f, 3.4f, 180f), (198f, -44f, 3.4f, 0f), (-198f, -44f, 3.4f, 0f), (198f, 14f, 3.4f, 180f), (-198f, 14f, 3.4f, 180f) }) { if (OnWay(x, z, 2.6f)) continue; B.Sandbags(W.On(x, z, -.05f), w, yaw); var r = Quaternion.Euler(0, yaw, 0) * Vector3.right; W.Block(x + r.x * w * .27f, z + r.z * w * .27f, .85f); W.Block(x - r.x * w * .27f, z - r.z * w * .27f, .85f); }
            foreach (var (x, z, opens) in new[] { (-6.4f, -146f, 0), (13.6f, -108f, 0), (-66f, -70f, 0), (60f, -84f, 0), (16.6f, -49f, 1), (39.5f, -16f, 1), (47.4f, 9.6f, 2), (17.2f, 30f, 2), (-17.4f, 51f, 3), (-29f, 73f, 3) }) { var c = B.Crate(W.On(x, z)); var go = c.gameObject; Object.DestroyImmediate(c); go.AddComponent<Supply>().opens = opens; } var top = B.Crate(new Vector3(-30.2f, W.H(-26, 92) + Mission4.Roof, 97f)); var up = top.gameObject; Object.DestroyImmediate(top); up.AddComponent<Supply>().opens = 3;
            foreach (var (x, z, s) in new[] { (38f, -9f, .9f), (38.8f, -8.4f, .7f), (52f, 2f, .9f), (45f, -15f, .8f), (20.4f, 11.6f, .8f) }) { B.CrateBox(W.On(x, z), s); W.Block(x, z, .7f); } foreach (var (x, z) in new[] { (35.6f, 25f), (56f, -24f), (-24f, 70f), (-20f, 34f), (21f, -46f), (-21f, 8f) }) { W.Put(Random.value < .5f ? "RubbleA" : "RubbleB", x, z, Random.Range(0, 360)); W.Block(x, z, 1.8f); }
            foreach (var (x, z, s) in new[] { (-22f, -46f, 1.2f), (62f, 90f, 1.4f), (-96f, 60f, 1.5f), (104f, -40f, 1.4f), (-40f, 140f, 1.3f), (150f, 60f, 1.5f), (-170f, -30f, 1.4f) }) B.Fire(W.On(x, z, .1f), level, s);
        }
        /// 병사가 붙어서 쏠 건물 모퉁이
        static Vector2[] Corners()
        {
            var list = new List<Vector2>(); foreach (var h in houses) { if (Mathf.Abs(h.at.x) > 240f) continue; float a = h.yaw * Mathf.Deg2Rad; foreach (int u in new[] { -1, 1 }) foreach (int v in new[] { -1, 1 }) { float lx = u * (h.half.x + .55f), lz = v * (h.half.y - .35f); Vector2 p = h.at + new Vector2(lx * Mathf.Cos(a) + lz * Mathf.Sin(a), -lx * Mathf.Sin(a) + lz * Mathf.Cos(a)); if (Gap(p.x, p.y) > .3f && !W.blocks.Any(b => new Vector2(b.x - p.x, b.y - p.y).magnitude < b.z + .3f)) list.Add(p); } } return list.ToArray();
        }

        static Story4 Story(PlayerRig rig, Mission4 mission)
        {
            B.Film(rig); var root = new GameObject("이야기").transform; var s = root.gameObject.AddComponent<Story4>(); s.mission = mission; s.sky = root.gameObject.AddComponent<Daylight>(); s.sky.sun = RenderSettings.sun; s.hero = B.Player(root, "정현우", "Sejin", "Rifle"); s.sejin = B.Player(root, "오세진", "ManOh", "Rifle"); s.doyun = B.Player(root, "박도윤", "ManDoyun", "Rifle"); s.haram = B.Player(root, "이하람", "ManHaram", "Rifle"); s.geonu = B.Player(root, "최건우", "ManGeonu", "MachineGun"); s.jiho = B.Player(root, "한지호", "ManJiho", "Sniper"); s.taesik = B.Player(root, "문태식", "ManTaesik", "Launcher"); s.phone = B.HandPhone(s.hero); return s;
        }
    }
}
