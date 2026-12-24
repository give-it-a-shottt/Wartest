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
    /// <summary>미션 3의 전장: 밤의 소나무 숲, 바위 비탈, 능선의 벙커와 통신탑, 그 너머의 불 꺼진 신도시.</summary>
    static class PassSceneBuilder
    {
        public const string Path = "Assets/Game/War/Pass.unity"; const string Library = W.Baked + "/고갯마루.asset"; static CityMeshes shelf; static Transform level => W.level;
        static readonly Color grey = new(.60f, .59f, .55f, 1f), dark = new(.20f, .20f, .21f, 1f), timber = new(.42f, .33f, .25f, 1f), steel = new(.34f, .35f, .36f, 1f), red = new(.50f, .07f, .05f, 1f), white = new(.72f, .71f, .67f, 1f);

        static Mesh Keep(Kit k, string name) { var m = k.Bake(name); AssetDatabase.AddObjectToAsset(m, shelf); shelf.count++; return m; }
        static GameObject Show(string name, Kit k, Transform parent, Vector3 at, float yaw, bool solid) { var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); var mesh = Keep(k, name); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterials = k.Materials.Select(SceneArt.Get).ToArray(); if (solid) g.AddComponent<MeshCollider>().sharedMesh = mesh; return g; }
        static float Trail(float x, float z) => z > -190f && z < 84f ? Mathf.Abs(x - Ridge.Trail(z)) : 99f;
        static bool Near(float3 spot, float x, float z, float more) => math.distance(new float2(x, z), spot.xy) < spot.z + more;
        static bool Kept(float x, float z, float more) => Near(Ridge.Bunker, x, z, more) || Near(Ridge.Pavilion, x, z, more) || Near(Ridge.Tower, x, z, more) || Ridge.Trench(new float2(x, z)) < 3.4f + more || W.blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + more);

        [MenuItem("The Way Home/전투 시험/3  고갯마루 만들기")]
        public static void Build()
        {
            var (scene, systems, balance) = W.Begin(Field.Map.Pass, null, Pits(), 33);
            try
            {
                AssetDatabase.DeleteAsset(Library); shelf = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(shelf, Library); Carve(); Dawn(); Bunker(); Tower(); Pavilion(); Trail(); var perches = Perches(); Works(); Rocks(); Woods(); Town();
                var mission = W.Stage<Mission3>(systems, balance, "미션 3", W.On(Mission3.Begin3.x, Mission3.Begin3.y, .1f), "TankB", 5, 1.65f, 3.35f); mission.perches = perches; mission.story = Story(mission.rig, mission); EditorUtility.SetDirty(shelf); foreach (var t in level.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); W.Finish(scene, Path, false);
            }
            finally { W.Close(); }
        }

        static Vector3[] Pits()
        {
            var q = new System.Random(12); var list = new List<Vector3>(); float R(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble()); for (int i = 0; i < 4000 && list.Count < 210; i++) { float x = i % 3 == 0 ? R(-60, 60) : R(-230, 230), z = R(0, 1) < .3f ? R(-130, -56) : R(-50, 170), r = Mathf.Lerp(1.3f, 2.8f, Mathf.Pow(R(0, 1), 1.7f)); if (Trail(x, z) < r + .8f || Near(Ridge.Bunker, x, z, r + 1f) || Near(Ridge.Pavilion, x, z, r) || Near(Ridge.Tower, x, z, r) || Ridge.Trench(new float2(x, z)) < r + 3f || list.Any(p => new Vector2(p.x - x, p.y - z).magnitude < p.z + r + 3.5f)) continue; list.Add(new Vector3(x, z, r)); } return list.ToArray();
        }

        /// 새벽 해. 밤은 놀이가 시작될 때 Daylight가 만든다
        static void Dawn()
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/노을 하늘.mat"); RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0030f; RenderSettings.fogColor = new Color(.46f, .40f, .37f).gamma;
            var sun = new GameObject("새벽 해").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .70f, .45f).gamma; sun.intensity = 2.5f; sun.shadows = LightShadows.Soft; sun.lightmapBakeType = LightmapBakeType.Realtime; sun.transform.rotation = Quaternion.Euler(11f, 104f, 0); RenderSettings.sun = sun; var volume = new GameObject("화면 색감").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Game/Balance/PrototypeLook.asset");
        }

        // ---------------------------------------------------------------- 벙커: 앞은 총안, 뒤는 문. 앞이 -z
        static void Bunker()
        {
            const string C = "CityConcrete"; var k = new Kit(); const float X = 3.9f, Z = 2.8f, T = .5f, H = 2.25f, Sill = .74f, Top = 1.86f, Half = 2.4f; void Wall(float x0, float y0, float z0, float x1, float y1, float z1, Color c) => k.Box(C, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0), c);
            Color low = Kit.Soot(grey, .25f); Wall(-X, -.9f, -Z, X, Sill, -Z + T, low); Wall(-X, Top, -Z, X, H, -Z + T, grey); Wall(-X, Sill, -Z, -Half, Top, -Z + T, grey); Wall(Half, Sill, -Z, X, Top, -Z + T, grey);
            // 총안 바깥의 계단진 턱
            Wall(-Half - .35f, Sill - .22f, -Z - .16f, Half + .35f, Sill - .04f, -Z, Kit.Shade(grey, .9f)); Wall(-Half - .5f, Top + .06f, -Z - .30f, Half + .5f, Top + .24f, -Z, Kit.Shade(grey, .9f));
            foreach (int s in new[] { -1, 1 }) { float a = s < 0 ? -X : X - T, b = s < 0 ? -X + T : X; Wall(a, -.9f, -Z + T, b, 1.15f, Z - T, low); Wall(a, 1.62f, -Z + T, b, H, Z - T, grey); Wall(a, 1.15f, -Z + T, b, 1.62f, -.9f, grey); Wall(a, 1.15f, .5f, b, 1.62f, Z - T, grey); }
            Wall(-X, -.9f, Z - T, -.28f, H, Z, grey); Wall(1.0f, -.9f, Z - T, X, H, Z, grey); Wall(-.28f, 2.02f, Z - T, 1.0f, H, Z, grey); Wall(-X + T, -.06f, -Z + T, X - T, .025f, Z, Kit.Shade(grey, .7f));
            Wall(-X - .35f, H, -Z - .45f, X + .35f, H + .42f, Z + .35f, Kit.Shade(grey, .95f)); foreach (float y in new[] { H + .10f, H + .30f }) Wall(-X - .37f, y, -Z - .47f, X + .37f, y + .025f, Z + .37f, Kit.Shade(grey, .72f));
            // 지붕에 덮은 흙
            float r0 = H + .42f, r1 = H + .86f; Vector3 P(float x, float y, float z) => new(x, y, z); Vector3[] o = { P(-X, r0, -Z + .1f), P(X, r0, -Z + .1f), P(X, r0, Z), P(-X, r0, Z) }, i = { P(-X + 1.1f, r1, -Z + 1.2f), P(X - 1.1f, r1, -Z + 1.2f), P(X - 1.1f, r1, Z - 1f), P(-X + 1.1f, r1, Z - 1f) }; for (int e = 0; e < 4; e++) { int f = (e + 1) % 4; Vector3 m = (o[e] + o[f]) / 2; k.Toward("Rubble", o[e], o[f], i[f], i[e], new Vector3(m.x, 1f, m.z).normalized, Color.white); } k.Toward("Rubble", i[0], i[1], i[2], i[3], Vector3.up, Color.white);
            // 안: 선반, 탁자, 등
            k.Box("CityMetal", P(2.3f, .74f, 1.7f), new Vector3(1.5f, .05f, .7f), timber); foreach (float x in new[] { 1.65f, 2.95f }) foreach (float z in new[] { 1.45f, 1.95f }) k.Box("CityMetal", P(x, .36f, z), new Vector3(.06f, .72f, .06f), timber); k.Tube("CityMetal", P(.4f, H, .2f), P(.4f, 1.98f, .2f), .012f, .012f, dark, 5);
            float gx = Ridge.Bunker.x, gz = Ridge.Bunker.y; Vector3 at = W.On(gx, gz); var g = Show("벙커", k, level, at, 0f, true); var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(lamp.GetComponent<Collider>()); lamp.name = "등"; lamp.transform.SetParent(g.transform, false); lamp.transform.localPosition = P(.4f, 1.94f, .2f); lamp.transform.localScale = Vector3.one * .09f; lamp.GetComponent<MeshRenderer>().sharedMaterial = SceneArt.Get("LampLit"); lamp.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var light = new GameObject("등불").AddComponent<Light>(); light.transform.SetParent(g.transform, false); light.transform.localPosition = P(.4f, 1.8f, .2f); light.type = LightType.Point; light.range = 9f; light.intensity = 16f; light.color = new Color(1f, .74f, .42f); light.shadows = LightShadows.None;
            B.CrateBox(at + P(-2.7f, .02f, -1.2f), .5f); B.CrateBox(at + P(2.9f, .02f, -.6f), .55f); SceneArt.Place("Radio", level, at + P(2.2f, .77f, 1.7f), 200f);
            // 병사가 돌아갈 원: 벽을 따라. 문 앞은 비운다
            for (float x = -3.4f; x <= 3.5f; x += 1.7f) { W.Block(gx + x, gz - 2.6f, .9f); if (x < -1f || x > 1.8f) W.Block(gx + x, gz + 2.6f, .8f); } foreach (int s in new[] { -1, 1 }) for (float z = -1f; z <= 1.2f; z += 1.1f) W.Block(gx + s * 3.7f, gz + z, .8f);
        }

        // ---------------------------------------------------------------- 통신탑: 붉은 등이 멀리서도 보인다
        static void Tower()
        {
            var k = new Kit(); const float H = 27f; const int N = 9; float Half(float t) => Mathf.Lerp(1.7f, .36f, t); Vector3 L(int c, float t) => new((c is 0 or 3 ? -1 : 1) * Half(t), H * t, (c < 2 ? -1 : 1) * Half(t)); for (int c = 0; c < 4; c++) k.Box("CityConcrete", L(c, 0) + Vector3.up * .15f, new Vector3(.7f, .7f, .7f), grey);
            for (int s = 0; s < N; s++) { float a = s / (float)N, b = (s + 1f) / N; Color c = s % 2 == 0 ? red : white; for (int e = 0; e < 4; e++) { int f = (e + 1) % 4; k.Beam("CityMetal", L(e, a), L(e, b), .11f, .11f, c); k.Beam("CityMetal", L(e, a), L(f, b), .05f, .05f, c); k.Beam("CityMetal", L(f, a), L(e, b), .05f, .05f, c); k.Beam("CityMetal", L(e, b), L(f, b), .06f, .06f, c); } }
            k.Tube("CityMetal", new Vector3(0, H, 0), new Vector3(0, H + 4.5f, 0), .06f, .03f, white, 6); for (int l = 0; l < 26 * 3; l++) k.Box("CityMetal", new Vector3(-.0f, .4f + l * .34f, -Half((.4f + l * .34f) / H) - .02f), new Vector3(.42f, .03f, .03f), steel);
            foreach (var (y, yaw) in new[] { (19f, 40f), (21.5f, 200f), (15.5f, 120f) }) { var d = Quaternion.Euler(0, yaw, 0) * Vector3.forward; Vector3 p = new Vector3(0, y, 0) + d * (Half(y / H) + .25f); k.Tube("CityMetal", p, p + d * .28f, .62f, .74f, white, 16, true); }
            Vector3 at = W.On(Ridge.Tower.x, Ridge.Tower.y); var g = Show("통신탑", k, level, at, 8f, false); for (int c = 0; c < 4; c++) SceneArt.Solid("탑 다리", g.transform, L(c, .03f) + Vector3.up * .8f, new Vector3(.4f, 3f, .4f)); W.Block(Ridge.Tower.x, Ridge.Tower.y, 2.2f);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(bulb.GetComponent<Collider>()); bulb.name = "붉은 등"; bulb.transform.SetParent(g.transform, false); bulb.transform.localPosition = new Vector3(0, H + 4.6f, 0); bulb.transform.localScale = Vector3.one * .42f; bulb.GetComponent<MeshRenderer>().sharedMaterial = B.Mat("통신탑 등", new Color(.3f, .01f, .01f), 0, .6f, new Color(4f, .2f, .1f)); bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var light = new GameObject("붉은 빛").AddComponent<Light>(); light.transform.SetParent(g.transform, false); light.transform.localPosition = new Vector3(0, H + 4.2f, 0); light.type = LightType.Point; light.range = 60f; light.color = new Color(1f, .10f, .06f); light.shadows = LightShadows.None; light.intensity = 0f; var b_ = g.AddComponent<Beacon>(); b_.lamp = light; b_.bulb = bulb.GetComponent<Renderer>();
            // 기계실
            var h = new Kit(); h.Box("CityConcrete", new Vector3(0, 1.1f, 0), new Vector3(2.6f, 2.6f, 2.2f), grey); h.Box("CityConcrete", new Vector3(0, 2.48f, 0), new Vector3(3f, .18f, 2.6f), Kit.Shade(grey, .8f)); h.Box("CityMetal", new Vector3(-.4f, 1f, -1.12f), new Vector3(.85f, 1.95f, .05f), new Color(.20f, .27f, .24f, 1f)); h.Box("CityMetal", new Vector3(.75f, 1.5f, -1.12f), new Vector3(.6f, .5f, .05f), dark); float hx = Ridge.Tower.x + 5.6f, hz = Ridge.Tower.y + 1.2f; Show("기계실", h, level, W.On(hx, hz), -12f, true); W.Block(hx, hz, 1.8f);
        }

        // ---------------------------------------------------------------- 정자: 비탈 아래의 쉼터
        static void Pavilion()
        {
            var k = new Kit(); const float R = 2.05f, Eave = 3.2f, Low = 2.95f, Peak = 1.75f; Color wood = new(.36f, .15f, .09f, 1f), tile = new(.15f, .155f, .165f, 1f), green = new(.10f, .24f, .19f, 1f);
            k.Box("CityStone", new Vector3(0, .02f, 0), new Vector3(5.6f, .70f, 5.6f), new Color(.62f, .60f, .56f, 1f)); k.Box("CityStone", new Vector3(0, .02f, -3.1f), new Vector3(1.7f, .34f, .7f), new Color(.55f, .53f, .50f, 1f)); k.Box("CityMetal", new Vector3(0, .42f, 0), new Vector3(4.7f, .10f, 4.7f), timber);
            for (int c = 0; c < 4; c++) { float x = c is 0 or 3 ? -R : R, z = c < 2 ? -R : R; k.Tube("CityStone", new Vector3(x, .35f, z), new Vector3(x, .60f, z), .23f, .20f, new Color(.6f, .58f, .54f, 1f), 10, true); k.Tube("CityMetal", new Vector3(x, .60f, z), new Vector3(x, 2.85f, z), .135f, .125f, wood, 12); }
            for (int e = 0; e < 4; e++) { var q = Quaternion.Euler(0, 90 * e, 0); k.Box("CityMetal", q * new Vector3(0, 2.72f, -R), e % 2 == 0 ? new Vector3(4.6f, .24f, .15f) : new Vector3(.15f, .24f, 4.6f), wood); k.Box("CityMetal", q * new Vector3(0, 2.88f, -R), e % 2 == 0 ? new Vector3(4.9f, .09f, .22f) : new Vector3(.22f, .09f, 4.9f), green); if (e == 0) continue; foreach (float y in new[] { .72f, 1.02f }) k.Box("CityMetal", q * new Vector3(0, y, -R), e % 2 == 0 ? new Vector3(4.1f, .07f, .07f) : new Vector3(.07f, .07f, 4.1f), wood); for (float u = -1.6f; u < 1.7f; u += .4f) k.Box("CityMetal", q * new Vector3(u, .74f, -R), new Vector3(.05f, .56f, .05f), wood); }
            // 지붕: 네 면이 가운데로 모이고 처마 끝이 들린다
            Vector3 S(int e, float u, float t, float down = 0f) { float r = Mathf.Lerp(Eave, .10f, t), y = Low + Peak * (.52f * t + .48f * t * t) + .34f * Mathf.Pow(Mathf.Abs(u), 3f) * (1 - t) * (1 - t) - down; return Quaternion.Euler(0, 90 * e, 0) * new Vector3(u * r, y, -r); }
            for (int e = 0; e < 4; e++) { var out_ = Quaternion.Euler(0, 90 * e, 0) * new Vector3(0, 1f, -.6f); for (int t = 0; t < 7; t++) for (int u = 0; u < 10; u++) { float t0 = t / 7f, t1 = (t + 1) / 7f, u0 = u / 5f - 1f, u1 = (u + 1) / 5f - 1f; k.Toward("CityConcrete", S(e, u0, t0), S(e, u1, t0), S(e, u1, t1), S(e, u0, t1), out_, tile); k.Toward("CityMetal", S(e, u0, t0, .10f), S(e, u1, t0, .10f), S(e, u1, t1, .10f), S(e, u0, t1, .10f), -out_, timber); } for (int u = -8; u <= 8; u++) for (int t = 0; t < 6; t++) { float a = u / 8.5f; k.Beam("CityConcrete", S(e, a, t / 6f, -.015f), S(e, a, (t + 1) / 6f, -.015f), .085f, .06f, Kit.Shade(tile, 1.25f)); } for (int u = 0; u < 10; u++) k.Beam("CityConcrete", S(e, u / 5f - 1f, 0, .05f), S(e, (u + 1) / 5f - 1f, 0, .05f), .10f, .13f, Kit.Shade(tile, .8f)); for (int t = 0; t < 7; t++) k.Beam("CityConcrete", S(e, 1f, t / 7f, -.07f), S(e, 1f, (t + 1) / 7f, -.07f), .17f, .18f, Kit.Shade(tile, 1.1f)); }
            k.Tube("CityConcrete", new Vector3(0, Low + Peak - .1f, 0), new Vector3(0, Low + Peak + .5f, 0), .20f, .08f, tile, 10, true); float px = Ridge.Pavilion.x, pz = Ridge.Pavilion.y; Show("정자", k, level, W.On(px, pz), 4f, true); W.Block(px, pz, 3.6f);
        }

        // ---------------------------------------------------------------- 등산로: 비탈에 묻은 통나무 계단, 갈림길의 푯말
        static void Trail()
        {
            var k = new Kit(); var q = new System.Random(5); float J(float a) => ((float)q.NextDouble() - .5f) * a; int n = 0; for (float z = -52f; z < 72f; z += .95f)
            {
                float x = Ridge.Trail(z), rise = W.H(x, z + 1.2f) - W.H(x, z - 1.2f); if (rise < .62f || q.Next(9) == 0) continue; float slip = (Ridge.Trail(z + 1f) - Ridge.Trail(z - 1f)) / 2f; Vector3 along = new Vector3(1, 0, -slip).normalized, m = new Vector3(x + J(.3f), 0, z); Vector3 a = m - along * (.72f + J(.2f)), b = m + along * (.72f + J(.2f)); a = W.On(a.x, a.z, .04f); b = W.On(b.x, b.z, .04f); if (Mathf.Abs(a.y - b.y) > .5f) continue; k.Tube("CityMetal", a, b, .085f, .08f, Kit.Shade(timber, 1f + J(.5f)), 7, true); n++;
            }
            foreach (var (x, z, yaw, h) in new[] { (Ridge.Trail(-120f) + 2.2f, -120f, 20f, 2.1f), (Ridge.Trail(-56f) + 2.4f, -57f, -30f, 2.1f) }) { Vector3 p = W.On(x, z); var r = Quaternion.Euler(0, yaw, 0); k.Tube("CityMetal", p - Vector3.up * .3f, p + Vector3.up * h, .06f, .055f, timber, 8, true); foreach (var (y, s) in new[] { (h - .25f, 1f), (h - .62f, .86f) }) k.Box("CityMetal", p + r * new Vector3(.12f, y, -.07f), new Vector3(.95f * s, .26f, .05f), new Color(.44f, .33f, .22f, 1f), r); }
            Show("등산로", k, level, Vector3.zero, 0f, false); Debug.Log($"[전장] 통나무 계단 {n}");
        }

        // ---------------------------------------------------------------- 저격수의 자리: 비탈이 가장 잘 내려다보이는 곳
        static readonly List<Vector2> lairs = new();
        static Vector3[] Perches()
        {
            lairs.Clear(); var targets = new List<Vector3>(); for (float x = -30f; x <= 30f; x += 10f) for (float z = -50f; z <= -2f; z += 6f) targets.Add(W.On(x, z, 1.1f)); bool Sees(Vector3 a, Vector3 b) { for (int i = 1; i < 44; i++) { Vector3 p = Vector3.Lerp(a, b, i / 44f); if (W.H(p.x, p.z) > p.y - .02f) return false; } return true; }
            var found = new List<(Vector2 at, int sees)>(); for (float x = -60f; x <= 60f; x += 3f) for (float z = 9f; z <= 60f; z += 1.5f) { if (Trail(x, z) < 2.5f) continue; Vector3 eye = W.On(x, z, 1.12f); found.Add((new Vector2(x, z), targets.Count(t => Sees(eye, t)))); }
            var all = new List<Vector3>(); foreach (var (lo, hi) in new[] { (-60f, -17f), (-16f, 17f), (18f, 60f) }) { var mine = new List<Vector2>(); foreach (var f in found.Where(f => f.at.x >= lo && f.at.x <= hi).OrderByDescending(f => f.sees - Mathf.Abs(f.at.y - 26f) * .12f)) { if (mine.Count == Marksmen.Spots) break; if (mine.Any(m => Vector2.Distance(m, f.at) < 8f)) continue; mine.Add(f.at); Debug.Log($"[전장] 저격수 자리 {f.at:F0}: {f.sees}/{targets.Count}곳이 보인다"); } while (mine.Count < Marksmen.Spots) mine.Add(mine[^1]); all.AddRange(mine.Select(m => new Vector3(m.x, 0, m.y))); lairs.AddRange(mine); }
            foreach (var l in lairs) { Rock(l.x + Random.Range(-.2f, .2f), l.y - 1.25f, .92f, 2.4f); if (Random.value < .7f) Rock(l.x + (Random.value < .5f ? -1.9f : 1.9f), l.y + .3f, 1.5f, 1.8f); } return all.ToArray();
        }

        // ---------------------------------------------------------------- 화강암 바위: 둥근 덩어리를 결을 따라 깎는다
        static readonly List<(Mesh near, Mesh far, Mesh hull, Vector3 size)> boulders = new();
        static void Carve()
        {
            boulders.Clear(); for (int s = 0; s < 7; s++) { var near = Boulder(s, 4); var far = Boulder(s, 2); var hull = Boulder(s, 2); near.name = $"바위 {s}"; far.name = $"바위 {s} 멀리"; hull.name = $"바위 {s} 충돌"; foreach (var m in new[] { near, far, hull }) { AssetDatabase.AddObjectToAsset(m, shelf); shelf.count++; } boulders.Add((near, far, hull, near.bounds.size)); }
        }
        static Mesh Boulder(int seed, int level_)
        {
            // 정이십면체를 나눈다
            float g = (1 + Mathf.Sqrt(5)) / 2; var v = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) }; for (int i = 0; i < 12; i++) v[i] = v[i].normalized; var t = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int l = 0; l < level_; l++) { var mid = new Dictionary<(int, int), int>(); int M(int a, int b) { var k = a < b ? (a, b) : (b, a); if (mid.TryGetValue(k, out int m)) return m; v.Add(((v[a] + v[b]) / 2).normalized); return mid[k] = v.Count - 1; } var n = new List<int>(); for (int i = 0; i < t.Count; i += 3) { int a = M(t[i], t[i + 1]), b = M(t[i + 1], t[i + 2]), c = M(t[i + 2], t[i]); n.AddRange(new[] { t[i], a, c, t[i + 1], b, a, t[i + 2], c, b, a, b, c }); } t = n; }
            var q = new System.Random(seed * 71 + 5); float R(float a, float b) => Mathf.Lerp(a, b, (float)q.NextDouble()); var cut = new List<(Vector3 n, float d)>(); for (int i = 0; i < 9; i++) cut.Add((new Vector3(R(-1, 1), R(-.35f, .9f), R(-1, 1)).normalized, R(.62f, .92f))); Vector3 shape = new(R(.85f, 1.25f), R(.62f, .95f), R(.75f, 1.05f)); float3 o = new(seed * 13.1f, seed * 7.7f, 3f);
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 p = v[i]; float r = 1f + .16f * noise.snoise((float3)p * 1.3f + o); p *= r; foreach (var (n, d) in cut) { float over = Vector3.Dot(p, n) - d; if (over > 0f) p -= n * (over * .90f); }                // 납작하게 떨어져 나간 면
                float fine = .035f * noise.snoise((float3)p * 4.2f + o) + .016f * noise.snoise((float3)p * 9.5f + o), crack = Mathf.Exp(-Mathf.Pow(noise.snoise((float3)p * 1.7f + o + 5f) * 9f, 2f)); p += p.normalized * (fine - .045f * crack); p = Vector3.Scale(p, shape); if (p.y < -.45f) p.y = -.45f - (-.45f - p.y) * .3f; v[i] = p;
            }
            var nor = new Vector3[v.Count]; for (int i = 0; i < t.Count; i += 3) { Vector3 f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); for (int k = 0; k < 3; k++) nor[t[i + k]] += f; }
            // 면이 향한 쪽에서 무늬를 입힌다. 향한 쪽이 다른 면은 점을 따로 쓴다
            var pos = new List<Vector3>(); var no = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var seen = new Dictionary<(int, int), int>(); for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); int axis = Mathf.Abs(f.y) > Mathf.Abs(f.x) && Mathf.Abs(f.y) > Mathf.Abs(f.z) ? 1 : Mathf.Abs(f.x) > Mathf.Abs(f.z) ? 0 : 2; for (int k = 0; k < 3; k++) { int a = t[i + k]; if (!seen.TryGetValue((a, axis), out int at)) { at = pos.Count; seen[(a, axis)] = at; Vector3 p = v[a]; pos.Add(p); no.Add(nor[a].normalized); uv.Add((axis == 1 ? new Vector2(p.x, p.z) : axis == 0 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) * 1.35f + new Vector2(seed * .37f, axis * .29f)); } tri.Add(at); }
            }
            var mesh = new Mesh(); mesh.SetVertices(pos); mesh.SetNormals(no); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }

        /// 땅 위로 tall만큼 나오는 바위. wide를 주면 옆으로 늘린다
        static void Rock(float x, float z, float tall, float wide)
        {
            var (near, far, hull, s) = boulders[Random.Range(0, boulders.Count)]; float up = tall / near.bounds.max.y, across = wide / Mathf.Max(s.x, s.z); var g = new GameObject("바위"); g.transform.SetParent(level); float dx = W.H(x + 1f, z) - W.H(x - 1f, z), dz = W.H(x, z + 1f) - W.H(x, z - 1f); g.transform.SetPositionAndRotation(W.On(x, z, -.10f), Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, new Vector3(-dx, 2f, -dz).normalized), .55f) * Quaternion.Euler(0, Random.Range(0f, 360f), 0)); g.transform.localScale = new Vector3(across, Mathf.Lerp(up, across, .25f), across);
            Renderer Part(string n, Mesh m) { var p = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); p.transform.SetParent(g.transform, false); p.GetComponent<MeshFilter>().sharedMesh = m; var r = p.GetComponent<MeshRenderer>(); r.sharedMaterial = SceneArt.Get("Granite"); return r; } var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.10f, new[] { Part("가까이", near) }), new LOD(.006f, new[] { Part("멀리", far) }) }); lod.RecalculateBounds(); g.AddComponent<MeshCollider>().sharedMesh = hull; W.Block(x, z, Mathf.Clamp(wide * .42f, .6f, 2.4f));
        }
        static void Rocks()
        {
            int n = 0; void Try(float x, float z, float tall, float wide) { if (Trail(x, z) < wide * .5f + .9f || Kept(x, z, wide * .5f + .2f) || lairs.Any(l => Mathf.Abs(l.x - x) < 3.2f && z < l.y + 1f && z > l.y - 9f)) return; Rock(x, z, tall, wide); n++; }
            // 벙커를 올려다보며 싸우는 자리: 서면 넘겨 쏘고 앉으면 숨는 바위가 네 줄로 놓인다
            Try(7f, 50.4f, .8f, 3.0f); for (int row = 0; row < 4; row++) for (float x = -27f + 3f * (row % 2); x < 40f; x += 7.5f) Try(x + Random.Range(-1.6f, 1.6f), 27f + row * 9f + Random.Range(-1.6f, 1.6f), Random.Range(.72f, .98f), Random.Range(2.4f, 3.4f)); n = 0;
            // 플레이어가 오르는 가운데에는 몸을 숨길 바위가 촘촘하다
            for (int i = 0; i < 900 && n < 120; i++) { float x = Random.Range(-52f, 52f), z = Random.Range(-40f, 72f); bool steep = Mathf.Abs(W.H(x, z + 2f) - W.H(x, z - 2f)) > 1.1f; if (!steep && Random.value < .45f) continue; Try(x, z, Random.Range(.8f, 1.7f), Random.Range(1.5f, 3.2f)); }
            int mid = n; for (int i = 0; i < 1500 && n < mid + 170; i++) { float s = Random.value < .5f ? -1f : 1f, x = s * Random.Range(52f, 285f), z = Random.Range(-46f, 160f); Try(x, z, Random.Range(.7f, 2.4f), Random.Range(1.4f, 4.6f)); } for (int i = 0; i < 60; i++) Try(Random.Range(-70f, 70f), Random.Range(-150f, -56f), Random.Range(.6f, 1.2f), Random.Range(1.2f, 2.2f)); for (int i = 0; i < 40; i++) Try(Random.Range(-60f, 60f), Random.Range(104f, 165f), Random.Range(.7f, 1.4f), Random.Range(1.4f, 2.8f)); Debug.Log($"[전장] 바위 {n}");
        }

        // ---------------------------------------------------------------- 진지: 모래주머니, 철조망, 보급, 불
        static void Works()
        {
            void Bags(float x, float z, float width, float yaw) { B.Sandbags(W.On(x, z, -.06f), width, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; float k = width * .27f; W.Block(x + q.x * k, z + q.z * k, .8f); W.Block(x - q.x * k, z - q.z * k, .8f); }
            foreach (var (x, z, w, yaw) in new[] { (-3f, -53f, 3.2f, 6f), (-15f, -53f, 3.2f, -8f), (4f, -50f, 3f, 14f), (-22f, -49f, 3.2f, -10f), (12f, -48f, 3.2f, 6f), (-30f, -51f, 3.2f, 4f), (20f, -49.5f, 3.2f, -6f) }) Bags(x, z, w, yaw);        // 정자 앞
            foreach (var (x, z, w, yaw) in new[] { (-2.4f, 78f, 3.2f, 4f), (14.6f, 78f, 3.2f, -4f), (-8f, 77.4f, 3.2f, -4f), (20f, 77.4f, 3.2f, 6f), (-14f, 76.4f, 3.2f, 8f), (26f, 76.6f, 3.2f, -6f), (-21f, 77.6f, 3.2f, 0f), (-34f, 77.4f, 3.2f, 6f), (39f, 76.8f, 3.2f, 3f), (46f, 77.6f, 3.2f, -4f) }) Bags(x, z, w, yaw);      // 벙커 양옆
            for (float x = -58f; x < 62f; x += 6.4f) { float z = 0, best = 99f; for (float t = 90f; t < 100f; t += .2f) { float d = Ridge.Trench(new float2(x, t)); if (d < best) { best = d; z = t; } } if (Random.value < .82f) Bags(x, z + 2.9f, 3f, 180f + Random.Range(-8f, 8f)); }                                                              // 교통호의 북쪽 벽
            for (int side = 0; side < 2; side++) for (int i = 0; i < 17; i++) { float x = -285f + 570f * (i + .5f) / 17f + Random.Range(-5f, 5f), z = side == 0 ? -46f : 78f; if (Mathf.Abs(x) < 54f || Kept(x, z, 2f)) continue; Bags(x, z + Random.Range(-3f, 3f), 3.4f, Random.Range(-10f, 10f)); }
            foreach (var (z0, a, b) in new[] { (-62f, -120f, 120f), (62f, -120f, 120f), (116f, -110f, 110f) }) for (float x = a; x < b; x += 9f) { float px = x + Random.Range(-2f, 2f), pz = z0 + Random.Range(-2.4f, 2.4f); if (Trail(px, pz) < 4.4f || Kept(px, pz, 2f) || Random.value < .3f) continue; float up = Mathf.Atan2(W.H(px + 2, pz) - W.H(px - 2, pz), 4f) * Mathf.Rad2Deg; var c = SceneArt.Place("Coil", level, W.On(px, pz), Random.Range(-10f, 10f), 1, false); c.transform.rotation = Quaternion.Euler(0, 0, up) * c.transform.rotation; SceneArt.FadeAway(c, .02f); foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }
            foreach (var (x, z, opens) in new[] { (7.6f, -157.4f, 0), (-52f, -92f, 0), (48f, -96f, 0), (-6.4f, -56.6f, 1), (34f, -44f, 1), (-7f, -3f, 2), (-1.4f, 66.5f, 3), (8.8f, 88.6f, 3), (-9f, 94.2f, 3) }) { var c = B.Crate(W.On(x, z)); var go = c.gameObject; Object.DestroyImmediate(c); go.AddComponent<Supply>().opens = opens; }
            B.Fire(W.On(-46f, -40f, .1f), level, .9f); B.Fire(W.On(58f, 20f, .1f), level, 1f); B.Fire(W.On(-88f, 60f, .1f), level, 1.2f); B.Fire(W.On(96f, 82f, .1f), level, 1.2f); B.Fire(W.On(140f, -30f, .1f), level, 1.1f); B.Fire(W.On(-150f, 10f, .1f), level, 1.2f);
        }

        // ---------------------------------------------------------------- 소나무 숲
        static void Woods()
        {
            string[] pines = { "PineA", "PineB", "PineC", "PineA", "PineC" }, oaks = { "OakA", "OakB" }; int made = 0; var grid = new Dictionary<(int, int), List<Vector2>>(); bool Crowded(float x, float z, float r) { int cx = Mathf.FloorToInt(x / 8), cz = Mathf.FloorToInt(z / 8); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (grid.TryGetValue((cx + i, cz + j), out var l) && l.Any(p => Vector2.Distance(p, new Vector2(x, z)) < r)) return true; return false; }
            for (int i = 0; i < 26000 && made < 1700; i++)
            {
                float x = Random.Range(-300f, 300f), z = Random.Range(-262f, 250f), side = Mathf.Abs(x), keep = z < -58f ? side < 90f ? 1f : side < 165f ? .5f : .10f : z < 74f ? side < 64f ? .07f : .34f : z < 104f ? side < 60f ? .02f : .16f : side < 70f ? .10f : .34f;
                if (Random.value > keep || z < -58f && Mathf.PerlinNoise(x * .03f + 7f, z * .03f + 3f) < .27f || Trail(x, z) < 2.4f || new Vector2(x - Mission3.Begin3.x, z - Mission3.Begin3.y).magnitude < 7.5f || z > 74f && z < 150f && Mathf.Abs(x + 4f) < 30f || Kept(x, z, 1.8f) || Crowded(x, z, z < -58f ? 4.2f : 6f)) continue;
                float s = Random.Range(.85f, 1.3f) * (z > -40f && z < 110f ? .78f : 1f); bool oak = Random.value < (z < -58f ? .10f : .05f); SceneArt.Tree(oak ? oaks[Random.Range(0, 2)] : pines[Random.Range(0, 5)], level, W.On(x, z, -.06f), Random.Range(0f, 360f), s, true); W.Block(x, z, .32f * s); var key = (Mathf.FloorToInt(x / 8), Mathf.FloorToInt(z / 8)); if (!grid.TryGetValue(key, out var list)) grid[key] = list = new(); list.Add(new Vector2(x, z)); made++;
            }
            // 떨기나무: 작은 참나무. 몸은 막지 않는다
            int low = 0; for (int i = 0; i < 9000 && low < 620; i++) { float x = Random.Range(-150f, 150f), z = Random.Range(-200f, 190f); if (Trail(x, z) < 1.8f || new Vector2(x - Mission3.Begin3.x, z - Mission3.Begin3.y).magnitude < 5f || Mathf.PerlinNoise(x * .06f + 1f, z * .06f + 9f) < .42f || Kept(x, z, .9f) || lairs.Any(l => Mathf.Abs(l.x - x) < 2.6f && z < l.y + 1f && z > l.y - 7f) || Mathf.Abs(x) > 60f && Random.value < .4f) continue; SceneArt.Tree(oaks[Random.Range(0, 2)], level, W.On(x, z, -.35f), Random.Range(0f, 360f), Random.Range(.16f, .30f), false); low++; }
            Debug.Log($"[전장] 나무 {made}, 떨기나무 {low}");
        }

        // ---------------------------------------------------------------- 능선 너머의 도시: 먼 모양만 있다
        static void Town()
        {
            var q = new System.Random(8); var k = new Kit(); int n = 0; string[] far = { "flat" }; for (int r = 0; r < 5; r++) for (int c = -6; c <= 6; c++)
            {
                if (q.Next(8) == 0) continue; float x = c * 46f + (q.Next(5) - 2) * 3f + (r % 2) * 14f, z = 300f + r * 27f + (q.Next(5) - 2); if (Mathf.Abs(x) > 296f || Mathf.Abs(x - 24f) < 13f) continue; int floors = r == 0 ? 6 + q.Next(7) : 12 + q.Next(12); k.space = Matrix4x4.TRS(W.On(x, z, -.5f), Quaternion.Euler(0, q.Next(4) == 0 ? 90f : 0f, 0), Vector3.one); CityKit.Flat(k, true, floors, CityKit.Flats[q.Next(3)], q.Next(100), false); n++;
            }
            k.space = Matrix4x4.identity; var g = Show("먼 도시", k, level, Vector3.zero, 0f, false); town = g.GetComponent<Renderer>(); g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; Debug.Log($"[전장] 먼 아파트 {n}동, 삼각형 {k.Triangles}");
        }

        static Renderer town;
        static Story3 Story(PlayerRig rig, Mission3 mission)
        {
            B.Film(rig); var root = new GameObject("이야기").transform; var s = root.gameObject.AddComponent<Story3>(); s.mission = mission; s.sky = mission.sky = root.gameObject.AddComponent<Daylight>(); s.sky.sun = RenderSettings.sun; s.hero = B.Player(root, "정현우", "Sejin", "Rifle"); s.sejin = B.Player(root, "오세진", "ManOh", "Rifle"); s.doyun = B.Player(root, "박도윤", "ManDoyun", "Rifle"); s.haram = B.Player(root, "이하람", "ManHaram", "Rifle"); s.geonu = B.Player(root, "최건우", "ManGeonu", "MachineGun"); s.jiho = B.Player(root, "한지호", "ManJiho", "Sniper"); s.taesik = B.Player(root, "문태식", "ManTaesik", "Launcher"); s.phone = B.HandPhone(s.hero); mission.town = town; mission.shadow = B.Mat("밤의 도시", new Color(.004f, .005f, .008f), 0, .05f); mission.boy = B.Player(root, "어린 병사", "ManFoeE", "EnemyRifle"); return s;
        }
    }
}
