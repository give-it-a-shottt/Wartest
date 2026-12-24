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
                balance.regenCap = 100; balance.regenDelay = 4f; balance.regenPerSecond = 14f; balance.maxCarriedRounds = 420; balance.startBandages = 5; balance.oldRifle.range = 420f; balance.oldRifle.bodyDamage = 60f; balance.oldRifle.hipSpread = 1.5f; EditorUtility.SetDirty(balance);

                var systems = new GameObject("시스템"); var fx = systems.AddComponent<Fx>(); fx.particleMaterial = B.Sprite("입자"); fx.softMaterial = SceneArt.Particle("입자 먼지", "Fx_Smoke", 0, 0, .25f); fx.flashMaterial = SceneArt.Particle("입자 화염", "Fx_Flash", 14f, .8f, 0); fx.fireMaterial = SceneArt.Particle("입자 폭발", "Fx_Fire", 9f, .6f, .8f);
                fx.shellMaterial = B.Mat("탄피", new Color(.50f, .36f, .14f), .85f, .45f); fx.ammoMaterial = B.Mat("탄약", new Color(.78f, .6f, .2f), .3f, .4f, new Color(.22f, .15f, .03f)); systems.AddComponent<SoundBank>();
                var field = new GameObject("땅").AddComponent<Field>(); field.ground = Make("전장 땅", "WayHome/WarGround"); var soil = SceneArt.Get("Ground"); foreach (string n in soil.GetTexturePropertyNames()) if (field.ground.HasTexture(n)) field.ground.SetTexture(n, soil.GetTexture(n)); field.ground.SetVector("_Meters", soil.GetVector("_Meters")); B.level = level = new GameObject("맵").transform;
                Light(); Village(); Lines(); Nature();

                var rig = B.BuildPlayer(balance); rig.transform.SetPositionAndRotation(On(-8, -146, .1f), Quaternion.identity); rig.controller.cam.farClipPlane = 1100; rig.controller.cam.nearClipPlane = .03f; systems.AddComponent<GameSession>().rig = rig; var hud = new GameObject("화면 표시").AddComponent<Hud>(); hud.rig = rig; hud.interactor = rig.GetComponent<PlayerInteractor>();
                var battle = new GameObject("전투").AddComponent<Battle>(); battle.rig = rig; battle.ally = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Sejin.asset"); battle.foe = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Soldier.asset"); battle.sun = RenderSettings.sun.transform; battle.obstacles = blocks.ToArray();
                battle.shotMaterial = Make("총알", "WayHome/Shots"); battle.shotMaterial.SetTexture("_Flash", Tex("Fx_Flash")); battle.shotMaterial.SetTexture("_Puff", Tex("Fx_Smoke")); battle.shadeMaterial = Make("먼 그림자", "WayHome/Shade"); new GameObject("전투 정보").AddComponent<BattleHud>(); systems.AddComponent<Roles>().rig = rig;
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
            foreach (var (z0, face, count) in new[] { (-55f, 0f, 19), (-90f, 0f, 13), (56f, 180f, 19), (91f, 180f, 13) })
                for (int i = 0; i < count; i++) { float x = -285f + 570f * (i + .5f) / count + Random.Range(-6f, 6f), z = z0 + Random.Range(-3f, 3f); if (Mathf.Abs(x - Field.Road(z).x) < 6f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 4f)) continue; float yaw = face + Random.Range(-12f, 12f); B.Sandbags(On(x, z, -.06f), 3.4f, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; Block(x + q.x * .9f, z + q.z * .9f, .85f); Block(x - q.x * .9f, z - q.z * .9f, .85f); }
            foreach (float z0 in new[] { -30f, 31f }) for (int i = 0; i < 26; i++) { float x = -280f + i * 22f + Random.Range(-5f, 5f), z = z0 + Random.Range(-4f, 4f); if (Mathf.Abs(x - Field.Road(z).x) < 7f) continue; var c = Put("Coil", x, z, Random.Range(-10f, 10f)); SceneArt.FadeAway(c, .02f); foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }
            // 플레이어가 시작하는 능선의 참호
            foreach (var (x, z, yaw) in new[] { (-11f, -141.2f, 0f), (-4.6f, -141.0f, 6f), (-17.5f, -142f, -14f), (3f, -142.6f, 18f) }) { B.Sandbags(On(x, z, -.05f), 3.2f, yaw); Block(x, z, 1.5f); }
            foreach (var (x, z) in new[] { (-3.4f, -145f), (-60f, -60f), (40f, -61f), (100f, -62f), (-130f, -58f) }) B.Crate(On(x, z)); B.CrateBox(On(-14.6f, -145.4f), 1f); B.CrateBox(On(-15.7f, -145.0f), .8f);
        }

        static void Nature()
        {
            string[] trees = { "PineA", "PineB", "PineC", "OakA", "OakB", "PineA", "PineB" }; int made = 0;
            for (int i = 0; i < 6000 && made < 620; i++)
            {
                float x = Random.Range(-430f, 430f), z = Random.Range(-430f, 430f); float outside = Mathf.Max(Mathf.Abs(x) - 300f, Mathf.Abs(z) - 210f), ridge = Mathf.Abs(Mathf.Abs(z) - 185f); float keep = outside > 0 ? .9f : ridge < 34f ? .34f : Mathf.Abs(z) < 118f ? .030f : .16f; if (Mathf.Abs(x) > 326f || Mathf.Abs(z) > 304f) continue;
                if (Random.value > keep || Mathf.PerlinNoise(x * .019f + 40f, z * .019f + 40f) < .40f && Mathf.Abs(z) > 130f || Mathf.Abs(x - Field.Road(z).x) < 7f || new Vector2(x + 8f, z + 146f).magnitude < 14f || Mathf.Abs(x + 8f) < 46f && z is > -150f and < -62f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 1.6f)) continue;
                float s = Random.Range(.85f, 1.3f); SceneArt.Tree(trees[Random.Range(0, trees.Length)], level, On(x, z, -.05f), Random.Range(0f, 360f), s, true); if (Mathf.Abs(x) < 330f && Mathf.Abs(z) < 270f) Block(x, z, .3f * s); made++;
            }
            for (int i = 0; i < 70; i++) { float x = Random.Range(-300f, 300f), z = Random.Range(-230f, 230f), s = Random.Range(.6f, 1.6f); if (Mathf.Abs(x - Field.Road(z).x) < 6f || new Vector2(x + 8f, z + 146f).magnitude < 8f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 2f)) continue; var g = Put(new[] { "RockA", "RockB", "RockC" }[i % 3], x, z, Random.Range(0, 360), s, .1f); Block(x, z, .8f * s); foreach (var m in g.GetComponentsInChildren<MeshFilter>()) if (!m.name.EndsWith("_LOD1")) m.gameObject.AddComponent<MeshCollider>(); }
            Debug.Log($"[전장] 나무 {made}");
        }
    }
}
