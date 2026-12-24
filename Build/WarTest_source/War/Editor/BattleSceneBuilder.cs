using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WayHome.EditorTools;
using Random = UnityEngine.Random;
using B = WayHome.EditorTools.PrototypeSceneBuilder;

namespace WayHome.War.EditorTools
{
    /// <summary>1000 대 1000 시험 장면. 있는 모델만 써서 골짜기의 전장을 꾸민다.</summary>
    static class BattleSceneBuilder
    {
        public const string Path = "Assets/Game/War/War.unity"; const string Baked = "Assets/Game/War/Baked";
        static NativeArray<float> h; static readonly List<Vector3> blocks = new(); static Transform level;
        static float H(float x, float z) => Field.At(h, new float2(x, z));
        static Vector3 On(float x, float z, float up = 0) => new Vector3(x, H(x, z) + up, z);
        static void Block(float x, float z, float r) => blocks.Add(new Vector3(x, z, r));

        [MenuItem("The Way Home/전투 시험/2  전장 만들기")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Random.InitState(41); blocks.Clear(); h = Field.Make(Allocator.Persistent, out var craters); craters.Dispose();
            try
            {
                var source = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/Game/Balance/GameBalance.asset"); string path = $"{Baked}/전장 수치.asset"; AssetDatabase.DeleteAsset(path); var balance = Object.Instantiate(source); AssetDatabase.CreateAsset(balance, path);
                balance.regenCap = 100; balance.regenDelay = 4f; balance.regenPerSecond = 14f; balance.maxCarriedRounds = 420; balance.startBandages = 2; balance.oldRifle.range = 420f; balance.oldRifle.bodyDamage = 60f; balance.oldRifle.hipSpread = 1.5f; EditorUtility.SetDirty(balance);

                var systems = new GameObject("시스템"); var fx = systems.AddComponent<Fx>(); fx.particleMaterial = B.Sprite("입자"); fx.softMaterial = SceneArt.Particle("입자 먼지", "Fx_Smoke", 0, 0, .25f); fx.flashMaterial = SceneArt.Particle("입자 화염", "Fx_Flash", 14f, .8f, 0); fx.fireMaterial = SceneArt.Particle("입자 폭발", "Fx_Fire", 9f, .6f, .8f);
                fx.shellMaterial = B.Mat("탄피", new Color(.50f, .36f, .14f), .85f, .45f); fx.ammoMaterial = B.Mat("탄약", new Color(.78f, .6f, .2f), .3f, .4f, new Color(.22f, .15f, .03f)); systems.AddComponent<SoundBank>();
                var field = new GameObject("땅").AddComponent<Field>(); field.ground = Make("전장 땅", "WayHome/WarGround"); var soil = SceneArt.Get("Ground"); foreach (string n in soil.GetTexturePropertyNames()) if (field.ground.HasTexture(n)) field.ground.SetTexture(n, soil.GetTexture(n)); field.ground.SetVector("_Meters", soil.GetVector("_Meters")); B.level = level = new GameObject("맵").transform;
                Light(); Village(); Posts(); Lines(); Straw(); Nature();

                var rig = B.BuildPlayer(balance); rig.transform.SetPositionAndRotation(On(-8, -146, .1f), Quaternion.identity); rig.controller.cam.farClipPlane = 1100; rig.controller.cam.nearClipPlane = .03f; systems.AddComponent<GameSession>().rig = rig; var hud = new GameObject("화면 표시").AddComponent<Hud>(); hud.rig = rig; hud.interactor = rig.GetComponent<PlayerInteractor>();
                var battle = new GameObject("전투").AddComponent<Battle>(); battle.rig = rig; battle.ally = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Sejin.asset"); battle.foe = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Soldier.asset"); battle.sun = RenderSettings.sun.transform; battle.obstacles = blocks.ToArray();
                battle.shotMaterial = Make("총알", "WayHome/Shots"); battle.shotMaterial.SetTexture("_Flash", Tex("Fx_Flash")); battle.shotMaterial.SetTexture("_Puff", Tex("Fx_Smoke")); battle.shadeMaterial = Make("먼 그림자", "WayHome/Shade"); new GameObject("전투 정보").AddComponent<BattleHud>(); systems.AddComponent<Roles>().rig = rig; var mission = new GameObject("미션 2").AddComponent<Mission2>(); mission.rig = rig; mission.battle = battle; mission.gun = Gun(); battle.grenade = B.Mat("수류탄", new Color(.075f, .085f, .045f), .3f, .35f); battle.mission = mission; battle.lethal = .007f;
                var meadow = battle.meadow = new GameObject("풀과 숲").AddComponent<Meadow>(); meadow.tufts = Tufts(); meadow.grass = Make("전장 풀", "WayHome/Grass"); var card = SceneArt.Get("GrassCard"); foreach (string n in new[] { "_BaseMap", "_NormalMap" }) meadow.grass.SetTexture(n, card.GetTexture(n)); meadow.grass.SetColor("_Tint", card.GetColor("_Tint")); meadow.grass.SetFloat("_Cutoff", card.GetFloat("_Cutoff")); meadow.grass.SetFloat("_Wind", card.GetFloat("_Wind")); meadow.grass.SetColor("_Rice", new Color(1.30f, 1.16f, .66f));
                meadow.forest = Make("먼 숲", "WayHome/Forest"); meadow.forest.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ForestBaker.Path)); meadow.forest.SetFloat("_Size", ForestBaker.Size);

                foreach (var t in level.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic); EditorSceneManager.SaveScene(scene, Path); if (System.Environment.GetEnvironmentVariable("WAR_NO_BAKE") == null) SceneArt.Bake(Path); EditorSceneManager.SaveScene(scene, Path); AssetDatabase.SaveAssets();
                Debug.Log($"[전장] 만듦: 물건 {level.childCount}, 장애물 {blocks.Count}, 플레이어 {rig.transform.position:F1}, 높이 {h.Min():0.0} ~ {h.Max():0.0}");
            }
            finally { h.Dispose(); }
        }

        /// 풀 모델을 똑바로 세운 모양으로 다시 저장한다
        static Mesh[] Tufts()
        {
            string path = $"{Baked}/풀.asset"; AssetDatabase.DeleteAsset(path); var list = new List<Mesh>();
            for (int k = 0; k < 3; k++) { var f = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/Models/Grass{k}.fbx").GetComponentInChildren<MeshFilter>(); var m = new Mesh { name = $"풀 {k}" }; m.CombineMeshes(new[] { new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix } }, true, true); if (k == 0) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path); list.Add(m); Debug.Log($"[전장] 풀 {k} 크기 {m.bounds.size:F2} 접선 {m.tangents.Length}"); }
            return list.ToArray();
        }

        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/{n}.png");
        static Material Make(string name, string shader) { string path = $"{Baked}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); } m.shader = Shader.Find(shader); EditorUtility.SetDirty(m); return m; }

        static void Light()
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/노을 하늘.mat"); RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0026f; RenderSettings.fogColor = new Color(.40f, .345f, .29f).gamma;
            var sun = new GameObject("저녁 해").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .67f, .36f).gamma; sun.intensity = 2.7f; sun.shadows = LightShadows.Soft; sun.lightmapBakeType = LightmapBakeType.Realtime; sun.transform.rotation = Quaternion.Euler(11f, 104f, 0); RenderSettings.sun = sun;
            var volume = new GameObject("화면 색감").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Game/Balance/PrototypeLook.asset");
        }

        static GameObject Put(string model, float x, float z, float yaw, float scale = 1, float sink = 0) => SceneArt.Place(model, level, On(x, z, -sink), yaw, scale, false);

        static void Village()
        {
            // 부서진 건물: 바닥을 땅에 맞추고, 길이를 따라 병사가 돌아갈 원을 둔다
            foreach (var (model, x, z, yaw) in new[] { ("BarracksRuin", 88f, -22f, 74f), ("BarracksHurt", 116f, 26f, 12f), ("BarracksRuin", 72f, 34f, 158f), ("BarracksRuin", -196f, 34f, 84f), ("BarracksHurt", -214f, -46f, 8f), ("BarracksRuin", 226f, 8f, 96f) })
            {
                var g = Put(model, x, z, yaw, 1, .12f); var b = g.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; }); var q = Quaternion.Euler(0, yaw, 0); float half = 8f;
                for (float d = -half; d <= half; d += 4f) { Vector3 p = new Vector3(x, 0, z) + q * new Vector3(0, 0, d); Block(p.x, p.z, 5.2f); } foreach (var r in g.GetComponentsInChildren<MeshFilter>()) if (!r.name.EndsWith("_LOD1")) r.gameObject.AddComponent<MeshCollider>();
                Debug.Log($"[전장] {model} 크기 {b.size:F1}");
            }
            foreach (var (x, z) in new[] { (100f, 2f), (84f, 14f), (128f, -14f), (-180f, -8f), (-206f, 6f), (214f, -20f) }) { Put(Random.value < .5f ? "RubbleA" : "RubbleB", x, z, Random.Range(0, 360)); Block(x, z, 2.2f); }
            // 길 위에서 멈춘 트럭과 불
            int k = 0; foreach (float z in new[] { -78f, -31f, 9f, 47f, 88f, 140f }) { Vector2 r = Field.Road(z); float side = k % 2 == 0 ? 1.6f : -2.2f, dir = Mathf.Atan2(Field.Road(z + 2).x - r.x, 2f) * Mathf.Rad2Deg; float x = r.x + side; B.Truck(On(x, z, .02f), dir + (k % 3 - 1) * 16f + (k % 2) * 180f); Block(x, z - 2.2f, 1.6f); Block(x, z, 1.6f); Block(x, z + 2.2f, 1.6f); if (k is 1 or 2 or 4) B.Fire(On(x, z, 1.1f), level, 1.25f); k++; }
            foreach (var (x, z, s) in new[] { (92f, -20f, 1.3f), (-196f, 34f, 1.5f), (-92f, 70f, 1.0f), (224f, 10f, 1.4f), (-52f, 128f, 1.2f), (150f, 112f, 1.3f), (-160f, 150f, 1.2f) }) B.Fire(On(x, z, .1f), level, s);
            for (float z = -230; z <= 230; z += 46f) { Vector2 r = Field.Road(z); Put("Pole", r.x + 5.4f, z, 0); Block(r.x + 5.4f, z, .3f); }
        }

        static void Lines()
        {
            // 모래주머니 진지와 철조망
            bool Taken(float x, float z) => Field.Trench(new float2(x, z)) < 4f || new Vector2(x - Mission2.Gun.x, z - Mission2.Gun.z).magnitude < 15f || new Vector2(x - Field.Yard.x, z - Field.Yard.y).magnitude < 22f;
            foreach (var (z0, face, count) in new[] { (-55f, 0f, 19), (-90f, 0f, 13), (56f, 180f, 19), (91f, 180f, 13) })
                for (int i = 0; i < count; i++) { float x = -285f + 570f * (i + .5f) / count + Random.Range(-6f, 6f), z = z0 + Random.Range(-3f, 3f); if (Mathf.Abs(x - Field.Road(z).x) < 6f || Taken(x, z) || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 4f)) continue; float yaw = face + Random.Range(-12f, 12f); B.Sandbags(On(x, z, -.06f), 3.4f, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; Block(x + q.x * .9f, z + q.z * .9f, .85f); Block(x - q.x * .9f, z - q.z * .9f, .85f); }
            foreach (float z0 in new[] { -30f, 31f }) for (int i = 0; i < 26; i++) { float x = -280f + i * 22f + Random.Range(-5f, 5f), z = z0 + Random.Range(-4f, 4f); if (Mathf.Abs(x - Field.Road(z).x) < 7f || Taken(x, z)) continue; var c = Put("Coil", x, z, Random.Range(-10f, 10f)); SceneArt.FadeAway(c, .02f); foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }
            // 플레이어가 시작하는 능선의 참호
            foreach (var (x, z, yaw) in new[] { (-11f, -141.2f, 0f), (-4.6f, -141.0f, 6f), (-17.5f, -142f, -14f), (3f, -142.6f, 18f) }) { B.Sandbags(On(x, z, -.05f), 3.2f, yaw); Block(x, z, 1.5f); }
            foreach (var (x, z, opens) in new[] { (-3.4f, -145f, 0), (-60f, -60f, 0), (-12f, -62f, 0), (40f, -61f, 0), (100f, -62f, 0), (-130f, -58f, 0), (-17f, -18.6f, 1), (31f, 59.4f, 2), (18f, 134f, 3) }) { var c = B.Crate(On(x, z)); var go = c.gameObject; Object.DestroyImmediate(c); go.AddComponent<Supply>().opens = opens; } B.CrateBox(On(-14.6f, -145.4f), 1f); B.CrateBox(On(-15.7f, -145.0f), .8f);
        }

        /// 진지의 기관총. 총구가 도는 것이 멀리서도 보이게 길고 또렷하게 만든다. 가운데가 받침, +z가 총구
        static Transform Gun()
        {
            var steel = B.Mat("기관총 쇠", new Color(.055f, .055f, .06f), .75f, .42f); var wood = B.Mat("기관총 나무", new Color(.20f, .115f, .055f), 0, .30f); var root = new GameObject("진지 기관총").transform;
            void Part(PrimitiveType shape, Vector3 at, Vector3 size, Vector3 turn, Material m) { var g = GameObject.CreatePrimitive(shape); Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(root, false); g.transform.localPosition = at; g.transform.localEulerAngles = turn; g.transform.localScale = size; g.GetComponent<MeshRenderer>().sharedMaterial = m; }
            var along = new Vector3(90, 0, 0); Part(PrimitiveType.Cylinder, new(0, 0, .52f), new(.034f, .42f, .034f), along, steel); Part(PrimitiveType.Cylinder, new(0, 0, .30f), new(.066f, .20f, .066f), along, steel); Part(PrimitiveType.Cylinder, new(0, 0, .95f), new(.052f, .05f, .052f), along, steel); Part(PrimitiveType.Cylinder, new(0, -.055f, .40f), new(.026f, .30f, .026f), along, steel);
            Part(PrimitiveType.Cube, new(0, -.01f, -.10f), new(.075f, .115f, .42f), default, steel); Part(PrimitiveType.Cube, new(0, .058f, -.06f), new(.085f, .03f, .24f), default, steel); Part(PrimitiveType.Cube, new(0, -.05f, -.47f), new(.05f, .12f, .32f), new(6, 0, 0), wood); Part(PrimitiveType.Cube, new(0, -.13f, -.20f), new(.04f, .13f, .05f), new(-18, 0, 0), wood); Part(PrimitiveType.Cube, new(-.12f, -.09f, -.04f), new(.13f, .15f, .20f), default, B.Mat("탄통", new Color(.10f, .115f, .06f), .1f, .3f)); Part(PrimitiveType.Cube, new(0, .075f, .72f), new(.012f, .07f, .012f), default, steel);
            foreach (int s in new[] { -1, 1 }) Part(PrimitiveType.Cylinder, new(s * .075f, -.13f, .62f), new(.018f, .15f, .018f), new(0, 0, s * 30f), steel); return root;
        }

        /// 기관총 진지와 지휘소
        static void Posts()
        {
            void Bags(float x, float z, float width, float yaw) { B.Sandbags(On(x, z, -.05f), width, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; float k = width * .27f; Block(x + q.x * k, z + q.z * k, .8f); Block(x - q.x * k, z - q.z * k, .8f); }
            float gx = Mission2.Gun.x, gz = Mission2.Gun.z; Bags(gx, gz - .75f, 3.2f, 0); Bags(gx - 2.7f, gz + .1f, 3f, -38f); Bags(gx + 2.7f, gz + .1f, 3f, 38f); Bags(gx - 4.1f, gz + 2.5f, 3f, -82f); Bags(gx - 7.5f, gz + .2f, 3f, 6f); Bags(gx + 8f, gz - .4f, 3f, -8f); B.CrateBox(On(gx - 2.4f, gz + 3.2f), .7f); B.CrateBox(On(gx - 1.6f, gz + 3.6f), .55f);
            float cx = Field.Yard.x, cz = Field.Yard.y; for (int i = 0; i < 12; i++) { if (i is 0 or 3 or 7 or 9) continue; float a = (i * 30f + 8f) * Mathf.Deg2Rad; Bags(cx + Mathf.Sin(a) * 13.5f, cz - Mathf.Cos(a) * 11.5f, 3.4f, -i * 30f); }
            var hut = Put("Guardpost", cx + 3f, cz + 6f, 188f); foreach (var r in hut.GetComponentsInChildren<MeshFilter>()) if (!r.name.EndsWith("_LOD1")) r.gameObject.AddComponent<MeshCollider>(); Block(cx + 3f, cz + 6f, 2.4f); Debug.Log($"[전장] 초소 크기 {hut.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; }).size:F1}");
            Put("Pole", cx + 7f, cz + 7.5f, 20f); Block(cx + 7f, cz + 7.5f, .3f); foreach (var (x, z, s) in new[] { (cx - 1f, cz + 1f, .9f), (cx - .1f, cz + 1.2f, .7f), (cx - 8f, cz - 2f, .8f), (cx + 9f, cz - 3f, .9f) }) { B.CrateBox(On(x, z), s); Block(x, z, .7f); } SceneArt.Place("Radio", level, On(cx - 1f, cz + 1f, .9f), 200f); Put("Drum", cx + 9.6f, cz + 1f, 0); Block(cx + 9.6f, cz + 1f, .4f);
            foreach (var (model, x, z, yaw) in new[] { ("BarracksHurt", -16f, 150f, 96f), ("BarracksRuin", 78f, 146f, 8f) }) { var g = Put(model, x, z, yaw, 1, .25f); var q = Quaternion.Euler(0, yaw, 0); for (float d = -8f; d <= 8f; d += 4f) { Vector3 p = new Vector3(x, 0, z) + q * new Vector3(0, 0, d); Block(p.x, p.z, 5.2f); } foreach (var r in g.GetComponentsInChildren<MeshFilter>()) if (!r.name.EndsWith("_LOD1")) r.gameObject.AddComponent<MeshCollider>(); }
            foreach (var (x, z, width, yaw) in new[] { (2f, 88f, 3.4f, 8f), (44f, 84f, 3.4f, -12f), (24f, 98f, 3.4f, 4f), (6f, 112f, 3.4f, 14f), (40f, 110f, 3.4f, -6f) }) Bags(x, z, width, yaw);
        }

        /// 논에 남은 볏짚 더미: 흰 비닐로 감은 둥근 덩어리. 몸을 숨길 자리가 된다
        static void Straw()
        {
            string path = $"{Baked}/볏짚.asset"; AssetDatabase.DeleteAsset(path); var mesh = Bale(); AssetDatabase.CreateAsset(mesh, path); var white = B.Mat("볏짚 비닐", new Color(.56f, .555f, .52f), 0, .34f); int n = 0;
            void One(float x, float z) { if (Field.Trench(new float2(x, z)) < 3.6f || Mathf.Abs(x - Field.Road(z).x) < 6f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 1.2f)) return; var go = new GameObject("볏짚 더미", typeof(MeshFilter), typeof(MeshRenderer), typeof(CapsuleCollider)); go.transform.SetParent(level); bool side = n % 4 == 3; float s = Random.Range(.94f, 1.08f); go.transform.SetPositionAndRotation(On(x, z, side ? .60f * s : -.05f), Quaternion.Euler(0, Random.Range(0, 360f), side ? 90f : Random.Range(-3f, 3f))); if (side) go.transform.position -= go.transform.up * .66f * s; go.transform.localScale = Vector3.one * s; go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = white; Object.DestroyImmediate(go.GetComponent<CapsuleCollider>()); var hit = go.AddComponent<MeshCollider>(); hit.sharedMesh = mesh; hit.convex = true; Block(x, z, .85f); n++; }
            foreach (var (x, z) in new[] { (-24f, -104f), (6f, -98f), (-14f, -84f), (-34f, -76f), (4f, -72f), (-22f, -62f), (-2f, -57f), (-15f, -50f), (12f, -48f), (-32f, -46f), (-6f, -41f), (4f, -34f), (-20f, -34f), (-34f, -29f), (-9f, -27f), (15f, -27f), (6f, 6f), (18f, 14f), (2f, 27f), (14f, 33f), (24f, 26f), (-2f, 42f), (10f, 47f), (20f, 42f), (46f, 34f), (33f, 74f), (16f, 78f), (34f, 92f), (14f, 104f), (30f, 116f), (12f, 119f), (48f, 100f), (-4f, 100f), (-12f, 74f) }) One(x, z);
            for (int i = 0; i < 420 && n < 150; i++) { float x = Random.Range(-285f, 175f), z = Random.Range(-104f, 104f); if (Mathf.Abs(x + 4f) < 50f || Field.Paddy(new float2(x, z), out _, out _, out float dice) < .7f || dice < .34f) continue; One(x, z); if (Random.value < .6f) One(x + Random.Range(1.8f, 3.2f), z + Random.Range(-2.4f, 2.4f)); }
            Debug.Log($"[전장] 볏짚 더미 {n}");
        }
        static Mesh Bale()
        {
            const int A = 28; var ring = new[] { (0f, 0f), (.52f, 0f), (.62f, .05f), (.655f, .16f), (.665f, .42f), (.655f, .68f), (.668f, .94f), (.655f, 1.18f), (.62f, 1.28f), (.52f, 1.32f), (0f, 1.33f) }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < ring.Length; i++) for (int a = 0; a <= A; a++) { float w = a * Mathf.PI * 2 / A, wr = 1f + .018f * Mathf.Sin(w * 5 + i * 1.7f) + .012f * Mathf.Sin(w * 11 - i * 2.3f); v.Add(new Vector3(Mathf.Cos(w) * ring[i].Item1 * wr, ring[i].Item2 + (i > 7 ? .012f * Mathf.Sin(w * 3 + i) : 0), Mathf.Sin(w) * ring[i].Item1 * wr)); uv.Add(new Vector2((float)a / A * 4f, ring[i].Item2)); }
            for (int i = 0; i < ring.Length - 1; i++) for (int a = 0; a < A; a++) { int p = i * (A + 1) + a, q = p + A + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            var m = new Mesh { name = "볏짚" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }

        static void Nature()
        {
            string[] trees = { "PineA", "PineB", "PineC", "OakA", "OakB", "PineA", "PineB" }; int made = 0;
            for (int i = 0; i < 6000 && made < 620; i++)
            {
                float x = Random.Range(-430f, 430f), z = Random.Range(-430f, 430f); float outside = Mathf.Max(Mathf.Abs(x) - 300f, Mathf.Abs(z) - 210f), ridge = Mathf.Abs(Mathf.Abs(z) - 185f); float keep = outside > 0 ? .9f : ridge < 34f ? .34f : Mathf.Abs(z) < 118f ? .030f : .16f; if (Mathf.Abs(x) > 326f || Mathf.Abs(z) > 304f) continue;
                if (Random.value > keep || Mathf.PerlinNoise(x * .019f + 40f, z * .019f + 40f) < .40f && Mathf.Abs(z) > 130f || Mathf.Abs(x - Field.Road(z).x) < 7f || new Vector2(x + 8f, z + 146f).magnitude < 14f || Mathf.Abs(x + 8f) < 46f && z is > -150f and < -62f || Field.Trench(new float2(x, z)) < 4f || new Vector2(x - Field.Yard.x, z - Field.Yard.y).magnitude < 20f || new Vector2(x - Mission2.Gun.x, z - Mission2.Gun.z).magnitude < 12f || Mathf.Abs(x - 20f) < 26f && z is > 60f and < 126f && Random.value < .6f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 1.6f)) continue;
                float s = Random.Range(.85f, 1.3f); SceneArt.Tree(trees[Random.Range(0, trees.Length)], level, On(x, z, -.05f), Random.Range(0f, 360f), s, true); if (Mathf.Abs(x) < 330f && Mathf.Abs(z) < 270f) Block(x, z, .3f * s); made++;
            }
            for (int i = 0; i < 70; i++) { float x = Random.Range(-300f, 300f), z = Random.Range(-230f, 230f), s = Random.Range(.6f, 1.6f); if (Mathf.Abs(x - Field.Road(z).x) < 6f || new Vector2(x + 8f, z + 146f).magnitude < 8f || Field.Trench(new float2(x, z)) < 4f + s || new Vector2(x - Field.Yard.x, z - Field.Yard.y).magnitude < 16f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 2f)) continue; var g = Put(new[] { "RockA", "RockB", "RockC" }[i % 3], x, z, Random.Range(0, 360), s, .1f); Block(x, z, .8f * s); foreach (var m in g.GetComponentsInChildren<MeshFilter>()) if (!m.name.EndsWith("_LOD1")) m.gameObject.AddComponent<MeshCollider>(); }
            Debug.Log($"[전장] 나무 {made}");
        }
    }
}
