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
    /// <summary>들판의 싸움 장면. 있는 모델만 써서 골짜기의 전장을 꾸민다.</summary>
    static class BattleSceneBuilder
    {
        public const string Path = "Assets/Game/War/War.unity"; internal const string Baked = "Assets/Game/War/Baked";
        internal static NativeArray<float> h; internal static readonly List<Vector3> blocks = new(); internal static Transform level;
        internal static float H(float x, float z) => Field.At(h, new float2(x, z));
        internal static Vector3 On(float x, float z, float up = 0) => new Vector3(x, H(x, z) + up, z);
        internal static void Block(float x, float z, float r) => blocks.Add(new Vector3(x, z, r));
        /// 전차가 지나갈 길에서 reach 안쪽인가
        static bool OnWay(float x, float z, float reach = 4.2f) { var p = new float2(x, z); foreach (var w in Mission2.Roads) for (int i = 0; i + 1 < w.Length; i++) { float2 a = w[i], b = w[i + 1], d = b - a; float t = math.saturate(math.dot(p - a, d) / math.dot(d, d)); if (math.distance(p, a + d * t) < reach) return true; } return guns.Any(g => Vector2.Distance(g, new Vector2(x, z)) < 9f); }
        internal static readonly List<Vector2> guns = new();

        /// 새 장면을 열고 어느 전장에나 있는 것을 놓는다: 수치, 효과, 소리, 땅
        internal static (UnityEngine.SceneManagement.Scene scene, GameObject systems, GameBalance balance) Begin(Field.Map map, Field.House[] houses, Vector3[] pits, int seed)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Random.InitState(seed); blocks.Clear(); guns.Clear(); h = Field.Make(map, pits, Allocator.Persistent, out var craters); craters.Dispose();
            var source = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/Game/Balance/GameBalance.asset"); string path = $"{Baked}/전장 수치.asset"; var balance = AssetDatabase.LoadAssetAtPath<GameBalance>(path); if (balance == null) { balance = Object.Instantiate(source); AssetDatabase.CreateAsset(balance, path); } else { string name = balance.name; EditorUtility.CopySerialized(source, balance); balance.name = name; }
            balance.regenCap = 100; balance.regenDelay = 4f; balance.regenPerSecond = 14f; balance.maxCarriedRounds = 420; balance.startBandages = 2; balance.oldRifle.range = 420f; balance.oldRifle.bodyDamage = 60f; balance.oldRifle.hipSpread = 1.5f; EditorUtility.SetDirty(balance);

            var systems = new GameObject("시스템"); var fx = systems.AddComponent<Fx>(); fx.particleMaterial = B.Sprite("입자"); fx.softMaterial = SceneArt.Particle("입자 먼지", "Fx_Smoke", 0, 0, .25f); fx.flashMaterial = SceneArt.Particle("입자 화염", "Fx_Flash", 14f, .8f, 0); fx.fireMaterial = SceneArt.Particle("입자 폭발", "Fx_Fire", 9f, .6f, .8f); fx.blastMaterial = SceneArt.Particle("입자 불덩이", "Fx_Blast", 7.5f, .12f, .8f);
            fx.shellMaterial = B.Mat("탄피", new Color(.50f, .36f, .14f), .85f, .45f); fx.ammoMaterial = B.Mat("탄약", new Color(.78f, .6f, .2f), .3f, .4f, new Color(.22f, .15f, .03f)); systems.AddComponent<SoundBank>();
            var field = new GameObject("땅").AddComponent<Field>(); field.map = map; field.houses = houses ?? new Field.House[0]; field.pits = pits ?? new Vector3[0]; field.ground = Make("전장 땅", "WayHome/WarGround"); var soil = SceneArt.Get("Ground"); foreach (string n in soil.GetTexturePropertyNames()) if (field.ground.HasTexture(n)) field.ground.SetTexture(n, soil.GetTexture(n)); field.ground.SetVector("_Meters", soil.GetVector("_Meters")); B.level = level = new GameObject("맵").transform; return (scene, systems, balance);
        }

        /// 플레이어, 전투, 미션, 화면 표시, 포병, 풀과 숲. 어느 전장에서나 같다
        internal static T Stage<T>(GameObject systems, GameBalance balance, string name, Vector3 at, string foeTank, int foeWheels, float foeWide, float foeHalf) where T : Operation
        {
            var rig = B.BuildPlayer(balance); rig.transform.SetPositionAndRotation(at, Quaternion.identity); rig.controller.cam.farClipPlane = 1100; rig.controller.cam.nearClipPlane = .03f; systems.AddComponent<GameSession>().rig = rig; var hud = new GameObject("화면 표시").AddComponent<Hud>(); hud.rig = rig; hud.interactor = rig.GetComponent<PlayerInteractor>();
            var battle = new GameObject("전투").AddComponent<Battle>(); battle.rig = rig; battle.ally = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Sejin.asset"); battle.foe = AssetDatabase.LoadAssetAtPath<CrowdBody>($"{Baked}/Soldier.asset"); battle.sun = RenderSettings.sun.transform; battle.obstacles = blocks.ToArray();
            battle.shotMaterial = Make("총알", "WayHome/Shots"); battle.shotMaterial.SetTexture("_Flash", Tex("Fx_Flash")); battle.shotMaterial.SetTexture("_Puff", Tex("Fx_Smoke")); battle.shadeMaterial = Make("먼 그림자", "WayHome/Shade"); new GameObject("전투 정보").AddComponent<BattleHud>(); systems.AddComponent<Roles>().rig = rig; var mission = new GameObject(name).AddComponent<T>(); mission.rig = rig; mission.battle = battle; mission.gun = Gun(); battle.grenade = B.Mat("수류탄", new Color(.075f, .085f, .045f), .3f, .35f); battle.mission = mission; battle.lethal = .007f;
            Models(rig.GetComponentInChildren<WeaponView>(true)); var look = SceneArt.Place("Launcher", null, Vector3.zero, 0, 1, false); foreach (var r in look.GetComponentsInChildren<Renderer>(true)) if (r.name is not ("Rocket" or "Fins")) r.gameObject.SetActive(false); look.name = "로켓 본"; look.SetActive(false); battle.rocketLook = look; mission.tanks = new[] { Armor("TankA", 0, 7, 1.75f, 3.75f), Armor(foeTank, 1, foeWheels, foeWide, foeHalf) };
            var arty = battle.guns = mission.guns = new GameObject("포병").AddComponent<Artillery>(); arty.battle = battle; arty.rig = rig; arty.streak = B.Sprite("포탄 줄기"); arty.guns = guns.Select(Howitzer).ToArray();
            var meadow = battle.meadow = new GameObject("풀과 숲").AddComponent<Meadow>(); meadow.tufts = Tufts(); meadow.grass = Make("전장 풀", "WayHome/Grass"); var card = SceneArt.Get("GrassCard"); foreach (string n in new[] { "_BaseMap", "_NormalMap" }) meadow.grass.SetTexture(n, card.GetTexture(n)); meadow.grass.SetColor("_Tint", card.GetColor("_Tint")); meadow.grass.SetFloat("_Cutoff", card.GetFloat("_Cutoff")); meadow.grass.SetFloat("_Wind", card.GetFloat("_Wind")); meadow.grass.SetColor("_Rice", new Color(1.30f, 1.16f, .66f));
            meadow.forest = Make("먼 숲", "WayHome/Forest"); meadow.forest.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ForestBaker.Path)); meadow.forest.SetFloat("_Size", ForestBaker.Size); return mission;
        }

        internal static void Finish(UnityEngine.SceneManagement.Scene scene, string path, bool batch = true)
        {
            if (batch) foreach (var t in level.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic); WayHome.EditorTools.Precise.Fix(); EditorSceneManager.SaveScene(scene, path); if (System.Environment.GetEnvironmentVariable("WAR_NO_BAKE") == null) SceneArt.Bake(path); WayHome.EditorTools.Precise.Fix(); EditorSceneManager.SaveScene(scene, path); AssetDatabase.SaveAssets(); Debug.Log($"[전장] 만듦: {path}, 물건 {level.childCount}, 장애물 {blocks.Count}, 높이 {h.Min():0.0} ~ {h.Max():0.0}");
        }
        internal static void Close() { if (h.IsCreated) h.Dispose(); }

        [MenuItem("The Way Home/전투 시험/2  전장 만들기")]
        public static void Build()
        {
            var (scene, systems, balance) = Begin(Field.Map.Valley, null, null, 41);
            try { Light(); Spots(); Village(); Posts(); Farm.Build(OnWay); Lines(); Straw(); Nature(); var mission = Stage<Mission2>(systems, balance, "미션 2", On(-8, -146, .1f), "TankB", 5, 1.65f, 3.35f); mission.story = Story(mission.rig, mission); Finish(scene, Path); }
            finally { Close(); }
        }

        /// 이야기 장면의 배우와 쉴 때 앉는 상자. 모두 꺼 둔다
        static Story2 Story(PlayerRig rig, Mission2 mission)
        {
            B.Film(rig); var root = new GameObject("이야기").transform; var s = root.gameObject.AddComponent<Story2>(); s.mission = mission; s.sky = root.gameObject.AddComponent<Daylight>(); s.sky.sun = RenderSettings.sun;
            s.hero = B.Player(root, "정현우", "Sejin", "Rifle"); s.sejin = B.Player(root, "오세진", "ManOh", "Rifle"); s.doyun = B.Player(root, "박도윤", "ManDoyun", "Rifle"); s.haram = B.Player(root, "이하람", "ManHaram", "Rifle"); s.geonu = B.Player(root, "최건우", "ManGeonu", "MachineGun"); s.jiho = B.Player(root, "한지호", "ManJiho", "Sniper"); s.taesik = B.Player(root, "문태식", "ManTaesik", "Launcher");
            s.seats = Enumerable.Range(0, 3).Select(i => { var g = new GameObject("앉는 상자").transform; g.SetParent(root, false); SceneArt.Place("Crate", g, Vector3.zero, i * 37f, .46f, false); g.gameObject.SetActive(false); return g; }).ToArray(); return s;
        }

        /// 곡사포를 놓을 자리: 뒤쪽 능선에서 가장 평평한 곳. 플레이어가 시작하는 자리의 양쪽이다
        static void Spots()
        {
            guns.Clear(); foreach (float x in new[] { -62f, -43f, -25f, 13f, 31f, 62f }) { Vector2 best = default; float least = 1e9f; for (float dx = -7f; dx <= 7f; dx += 1f) for (float z = -176f; z <= -152f; z += 1f) { float px = x + dx, a = H(px - 2, z - 2), b = H(px + 2, z - 2), c = H(px - 2, z + 3), d = H(px + 2, z + 3), rough = Mathf.Max(a, b, c, d) - Mathf.Min(a, b, c, d) + Mathf.Abs(z + 160f) * .012f; if (guns.Any(g => Vector2.Distance(g, new Vector2(px, z)) < 13f) || new Vector2(px + 8f, z + 146f).magnitude < 15f || OnWay(px, z, 5f)) continue; if (rough < least) { least = rough; best = new Vector2(px, z); } } guns.Add(best); Block(best.x, best.y, 2f); Debug.Log($"[전장] 곡사포 자리 {best:F0} 기복 {least:0.00}"); }
        }
        internal static Howitzer Howitzer(Vector2 at)
        {
            var root = new GameObject("곡사포"); root.transform.SetPositionAndRotation(On(at.x, at.y, -.04f), Quaternion.Euler(0, Random.Range(-5f, 5f), 0)); var body = SceneArt.Place("Howitzer", root.transform, Vector3.zero, 0, 1, false); var all = body.GetComponentsInChildren<Transform>(true); Transform F(string n) => all.First(t => t.name == n); var h = root.AddComponent<Howitzer>(); h.gun = Pivot(root.transform, F("Gun").position, F("Gun")); h.muzzle = new GameObject("포구").transform; h.muzzle.SetParent(h.gun, false); h.muzzle.position = F("At_muzzle").position; h.raise = Random.Range(28f, 38f); SceneArt.Solid("포가", root.transform, new Vector3(0, .8f, -.4f), new Vector3(2f, 1.6f, 2.4f)); SceneArt.FadeAway(root, .012f);
            for (int i = 0; i < 3; i++) { Vector3 p = root.transform.TransformPoint(new Vector3(2.6f + i * .7f, 0, -1.4f)); B.CrateBox(On(p.x, p.z), .55f); } return h;
        }
        static Transform Pivot(Transform parent, Vector3 at, params Transform[] parts) { var p = new GameObject("축").transform; p.SetParent(parent, false); p.position = at; foreach (var t in parts) t.SetParent(p, true); return p; }

        /// 전차 본 하나. 미션이 필요할 때 복사해서 쓴다. 왼쪽 바퀴는 오른쪽 것을 돌려 단다
        internal static Tank Armor(string model, int team, int wheels, float wide, float half)
        {
            var root = new GameObject(model + " 본"); var body = SceneArt.Place(model, root.transform, Vector3.zero, 0, 1, false); PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); var all = body.GetComponentsInChildren<Transform>(true); Transform F(string n) => all.First(t => t.name == n); var tank = root.AddComponent<Tank>(); tank.team = team; tank.wide = wide; tank.half = half; tank.pace = team == 0 ? 3.1f : 3.4f;
            Transform turret = tank.turret = Pivot(root.transform, F("At_turret").position, F("Turret"), F("Turret_Far")), gun = tank.gun = Pivot(turret, F("At_gun").position, F("Gun"), F("Gun_Far")); turret.name = "포탑"; gun.name = "포"; tank.home = gun.localPosition; tank.turretHome = turret.localPosition; tank.muzzle = new GameObject("포구").transform; tank.muzzle.SetParent(gun, false); tank.muzzle.position = F("At_muzzle").position;
            var spin = new List<Transform>(); var radii = new List<float>(); float big = model == "TankA" ? .33f : model == "Apc" ? .585f : .40f; void Wheel(Transform at, string shape, float scale, float r) { foreach (int s in new[] { 1, -1 }) { var g = Object.Instantiate(F(shape).gameObject, root.transform); g.name = "바퀴"; Vector3 p = root.transform.InverseTransformPoint(at.position); p.x = Mathf.Abs(p.x) * s; g.transform.localPosition = p; g.transform.localScale *= scale; var axle = Pivot(root.transform, g.transform.position); g.transform.SetParent(axle, true); spin.Add(axle); radii.Add(r); } }
            foreach (var t in all) if (t.name.StartsWith("At_wheel")) Wheel(t, "Wheel", t.name == "At_wheelEnd" ? .72f : 1f, t.name == "At_wheelEnd" ? big * .72f : big); else if (t.name == "At_sprocketEnd") Wheel(t, "Sprocket", 1f, big * .85f); F("Wheel").gameObject.SetActive(false); all.FirstOrDefault(t => t.name == "Sprocket")?.gameObject.SetActive(false); tank.light = model == "Apc";
            tank.wheels = spin.ToArray(); tank.radii = radii.ToArray(); tank.tracks = all.Where(t => t.name.StartsWith("Track")).Select(t => t.GetComponent<Renderer>()).ToArray(); var skin = root.GetComponentsInChildren<Renderer>(); tank.far = skin.Where(r => r.name.EndsWith("_Far")).ToArray(); tank.near = skin.Except(tank.far).Except(tank.tracks).ToArray();
            tank.lod = root.AddComponent<LODGroup>(); tank.lod.SetLODs(new[] { new LOD(.085f, tank.near.Concat(tank.tracks).ToArray()), new LOD(.004f, tank.far.Concat(tank.tracks).ToArray()) }); tank.lod.RecalculateBounds(); root.AddComponent<Rigidbody>().isKinematic = true;
            SceneArt.Solid("차체 충돌", root.transform, new Vector3(0, .92f, 0), new Vector3(wide * 2 - .1f, 1.25f, half * 2)); SceneArt.Solid("포탑 충돌", turret, new Vector3(0, .42f, -.1f), tank.light ? new Vector3(1.6f, .6f, 1.8f) : new Vector3(2.3f, .85f, 3f)); Debug.Log($"[전장] {model}: 바퀴 {spin.Count}, 가까이 {tank.near.Length}, 멀리 {tank.far.Length}, 크기 {tank.lod.size:0.0}"); root.SetActive(false); return tank;
        }

        /// 1인칭 총 네 가지. 모두 총열 중심선과 몸통 앞면이 만나는 곳이 원점이라 손이 같은 자리를 쥔다
        static void Models(WeaponView view)
        {
            var list = new List<WeaponView.Model> { new() { root = view.transform.Find("Rifle").gameObject, magazine = view.magazine, muzzle = view.weapon.muzzle } }; foreach (var (name, mag, bolt, kick) in new[] { ("Sniper", "Magazine", "Bolt", 1.5f), ("MachineGun", "Magazine", null, .62f), ("Launcher", "Rocket", null, 1.7f) })
            {
                var g = SceneArt.Place(name, view.transform, Vector3.zero, 0, 1, false); Transform Find(string n) => g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n); foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; if (r.name.EndsWith("_Far") || r.name == "Fins") r.gameObject.SetActive(false); } list.Add(new() { root = g, magazine = Find(mag), bolt = bolt == null ? null : Find(bolt), muzzle = Find("At_muzzle"), launcher = name == "Launcher", kick = kick }); g.SetActive(false);
            }
            view.models = list.ToArray();
        }

        /// 풀 모델을 똑바로 세운 모양으로 다시 저장한다
        static Mesh[] Tufts()
        {
            string path = $"{Baked}/풀.asset"; var list = new List<Mesh>(); var kept = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderBy(m => m.name).ToArray(); if (kept.Length == 3) return kept;       // 여러 전장이 같은 풀을 쓴다. 다시 만들면 다른 장면의 풀이 사라진다
            AssetDatabase.DeleteAsset(path);
            for (int k = 0; k < 3; k++) { var f = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/Models/Grass{k}.fbx").GetComponentInChildren<MeshFilter>(); var m = new Mesh { name = $"풀 {k}" }; m.CombineMeshes(new[] { new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix } }, true, true); if (k == 0) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path); list.Add(m); Debug.Log($"[전장] 풀 {k} 크기 {m.bounds.size:F2} 접선 {m.tangents.Length}"); }
            return list.ToArray();
        }

        internal static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/{n}.png");
        internal static Material Make(string name, string shader) { string path = $"{Baked}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); } m.shader = Shader.Find(shader); EditorUtility.SetDirty(m); return m; }

        static void Light()
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/노을 하늘.mat"); RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0026f; RenderSettings.fogColor = new Color(.40f, .345f, .29f).gamma;
            var sun = new GameObject("저녁 해").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .67f, .36f).gamma; sun.intensity = 2.7f; sun.shadows = LightShadows.Soft; sun.lightmapBakeType = LightmapBakeType.Realtime; sun.transform.rotation = Quaternion.Euler(11f, 104f, 0); RenderSettings.sun = sun;
            var volume = new GameObject("화면 색감").AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Game/Balance/PrototypeLook.asset");
        }

        internal static GameObject Put(string model, float x, float z, float yaw, float scale = 1, float sink = 0) => SceneArt.Place(model, level, On(x, z, -sink), yaw, scale, false);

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
                for (int i = 0; i < count; i++) { float x = -285f + 570f * (i + .5f) / count + Random.Range(-6f, 6f), z = z0 + Random.Range(-3f, 3f); if (Mathf.Abs(x - Field.Road(z).x) < 6f || Taken(x, z) || OnWay(x, z, 5f) || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 4f)) continue; float yaw = face + Random.Range(-12f, 12f); B.Sandbags(On(x, z, -.06f), 3.4f, yaw); var q = Quaternion.Euler(0, yaw, 0) * Vector3.right; Block(x + q.x * .9f, z + q.z * .9f, .85f); Block(x - q.x * .9f, z - q.z * .9f, .85f); }
            foreach (float z0 in new[] { -30f, 31f }) for (int i = 0; i < 26; i++) { float x = -280f + i * 22f + Random.Range(-5f, 5f), z = z0 + Random.Range(-4f, 4f); if (Mathf.Abs(x - Field.Road(z).x) < 7f || Taken(x, z) || OnWay(x, z, 5.5f)) continue; var c = Put("Coil", x, z, Random.Range(-10f, 10f)); SceneArt.FadeAway(c, .02f); foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }
            // 플레이어가 시작하는 능선의 참호
            foreach (var (x, z, yaw) in new[] { (-11f, -141.2f, 0f), (-4.6f, -141.0f, 6f), (-17.5f, -142f, -14f), (3f, -142.6f, 18f) }) { B.Sandbags(On(x, z, -.05f), 3.2f, yaw); Block(x, z, 1.5f); }
            foreach (var (x, z, opens) in new[] { (-3.4f, -145f, 0), (-60f, -60f, 0), (-12f, -62f, 0), (40f, -61f, 0), (100f, -62f, 0), (-130f, -58f, 0), (-17f, -18.6f, 1), (31f, 59.4f, 2), (18f, 134f, 3), (13.5f, 126.5f, 2) }) { var c = B.Crate(On(x, z)); var go = c.gameObject; Object.DestroyImmediate(c); go.AddComponent<Supply>().opens = opens; } B.CrateBox(On(-14.6f, -145.4f), 1f); B.CrateBox(On(-15.7f, -145.0f), .8f);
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
            string path = $"{Baked}/볏짚.asset"; AssetDatabase.DeleteAsset(path); var mesh = Bale(); AssetDatabase.CreateAsset(mesh, path); var white = B.Mat("볏짚 비닐", new Color(.93f, .925f, .90f), 0, .46f); Texture2D Film(string t) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/Bale_{t}.png"); white.SetTexture("_BaseMap", Film("Color")); white.SetTexture("_BumpMap", Film("Normal")); white.SetFloat("_BumpScale", .34f); white.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(white); int n = 0;
            void One(float x, float z) { if (OnWay(x, z, 3.4f) || Field.Trench(new float2(x, z)) < 3.6f || Mathf.Abs(x - Field.Road(z).x) < 6f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 1.2f)) return; var go = new GameObject("볏짚 더미", typeof(MeshFilter), typeof(MeshRenderer), typeof(CapsuleCollider)); go.transform.SetParent(level); bool side = n % 4 == 3; float s = Random.Range(.94f, 1.08f); go.transform.SetPositionAndRotation(On(x, z, side ? .60f * s : -.05f), Quaternion.Euler(0, Random.Range(0, 360f), side ? 90f : Random.Range(-3f, 3f))); if (side) go.transform.position -= go.transform.up * .66f * s; go.transform.localScale = Vector3.one * s; go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = white; Object.DestroyImmediate(go.GetComponent<CapsuleCollider>()); var hit = go.AddComponent<MeshCollider>(); hit.sharedMesh = mesh; hit.convex = true; Block(x, z, .85f); n++; }
            foreach (var (x, z) in new[] { (-24f, -104f), (6f, -98f), (-14f, -84f), (-34f, -76f), (4f, -72f), (-22f, -62f), (-2f, -57f), (-15f, -50f), (12f, -48f), (-32f, -46f), (-6f, -41f), (4f, -34f), (-20f, -34f), (-34f, -29f), (-9f, -27f), (15f, -27f), (6f, 6f), (18f, 14f), (2f, 27f), (14f, 33f), (24f, 26f), (-2f, 42f), (10f, 47f), (20f, 42f), (46f, 34f), (33f, 74f), (16f, 78f), (34f, 92f), (14f, 104f), (30f, 116f), (12f, 119f), (48f, 100f), (-4f, 100f), (-12f, 74f) }) One(x, z);
            for (int i = 0; i < 420 && n < 150; i++) { float x = Random.Range(-285f, 175f), z = Random.Range(-104f, 104f); if (Mathf.Abs(x + 4f) < 50f || Field.Paddy(new float2(x, z), out _, out _, out float dice) < .7f || dice < .34f) continue; One(x, z); if (Random.value < .6f) One(x + Random.Range(1.8f, 3.2f), z + Random.Range(-2.4f, 2.4f)); }
            Debug.Log($"[전장] 볏짚 더미 {n}");
        }
        static Mesh Bale()
        {
            const int A = 48; var ring = new[] { (.50f, 0f), (.575f, .012f), (.632f, .05f), (.662f, .12f), (.672f, .24f), (.668f, .42f), (.655f, .60f), (.664f, .80f), (.668f, .96f), (.660f, 1.12f), (.640f, 1.22f), (.600f, 1.285f), (.545f, 1.315f), (.47f, 1.325f) }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < ring.Length; i++) for (int a = 0; a <= A; a++) { float w = a * Mathf.PI * 2 / A, wr = 1f + .012f * Mathf.Sin(w * 3 + i * .5f) + .007f * Mathf.Sin(w * 7 - i * .7f) + .004f * Mathf.Sin(w * 13 + i * 1.1f); v.Add(new Vector3(Mathf.Cos(w) * ring[i].Item1 * wr, ring[i].Item2 + (i > 10 ? .014f * Mathf.Sin(w * 3 + .6f) : 0), Mathf.Sin(w) * ring[i].Item1 * wr)); uv.Add(new Vector2((float)a / A * 3f, ring[i].Item2 / 1.33f)); }
            for (int i = 0; i < ring.Length - 1; i++) for (int a = 0; a < A; a++) { int p = i * (A + 1) + a, q = p + A + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            foreach (bool up in new[] { false, true })      // 마구리: 위에서 본 그대로 무늬를 편다
            {
                int from = up ? (ring.Length - 1) * (A + 1) : 0, c = v.Count; v.Add(new Vector3(0, up ? 1.318f : 0, 0)); uv.Add(new Vector2(.5f, .62f)); for (int a = 0; a <= A; a++) { Vector3 e = v[from + a]; v.Add(e); uv.Add(new Vector2(.5f + e.x * .75f, .62f + e.z * .62f)); }
                for (int a = 0; a < A; a++) t.AddRange(up ? new[] { c, c + a + 2, c + a + 1 } : new[] { c, c + a + 1, c + a + 2 });
            }
            var m = new Mesh { name = "볏짚" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }

        static void Nature()
        {
            string[] trees = { "PineA", "PineB", "PineC", "OakA", "OakB", "PineA", "PineB" }; int made = 0;
            for (int i = 0; i < 6000 && made < 620; i++)
            {
                float x = Random.Range(-430f, 430f), z = Random.Range(-430f, 430f); float outside = Mathf.Max(Mathf.Abs(x) - 300f, Mathf.Abs(z) - 210f), ridge = Mathf.Abs(Mathf.Abs(z) - 185f); float keep = outside > 0 ? .9f : ridge < 34f ? .34f : Mathf.Abs(z) < 118f ? .030f : .16f; if (Mathf.Abs(x) > 326f || Mathf.Abs(z) > 304f) continue;
                if (Random.value > keep || OnWay(x, z) || Mathf.PerlinNoise(x * .019f + 40f, z * .019f + 40f) < .40f && Mathf.Abs(z) > 130f || Mathf.Abs(x - Field.Road(z).x) < 7f || new Vector2(x + 8f, z + 146f).magnitude < 14f || Mathf.Abs(x + 8f) < 46f && z is > -150f and < -62f || Field.Trench(new float2(x, z)) < 4f || new Vector2(x - Field.Yard.x, z - Field.Yard.y).magnitude < 20f || new Vector2(x - Mission2.Gun.x, z - Mission2.Gun.z).magnitude < 12f || Mathf.Abs(x - 20f) < 26f && z is > 60f and < 126f && Random.value < .6f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 1.6f)) continue;
                float s = Random.Range(.85f, 1.3f); SceneArt.Tree(trees[Random.Range(0, trees.Length)], level, On(x, z, -.05f), Random.Range(0f, 360f), s, true); if (Mathf.Abs(x) < 330f && Mathf.Abs(z) < 270f) Block(x, z, .3f * s); made++;
            }
            for (int i = 0; i < 70; i++) { float x = Random.Range(-300f, 300f), z = Random.Range(-230f, 230f), s = Random.Range(.6f, 1.6f); if (OnWay(x, z, 4.5f) || Mathf.Abs(x - Field.Road(z).x) < 6f || new Vector2(x + 8f, z + 146f).magnitude < 8f || Field.Trench(new float2(x, z)) < 4f + s || new Vector2(x - Field.Yard.x, z - Field.Yard.y).magnitude < 16f || blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < b.z + 2f)) continue; var g = Put(new[] { "RockA", "RockB", "RockC" }[i % 3], x, z, Random.Range(0, 360), s, .1f); Block(x, z, .8f * s); foreach (var m in g.GetComponentsInChildren<MeshFilter>()) if (!m.name.EndsWith("_LOD1")) m.gameObject.AddComponent<MeshCollider>(); }
            Debug.Log($"[전장] 나무 {made}");
        }
    }
}
