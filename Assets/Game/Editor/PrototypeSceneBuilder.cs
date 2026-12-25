using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WayHome.EditorTools
{
    /// <summary>
    /// 1단계 프로토타입 장면(미션 1의 회색 상자 맵)을 코드로 만든다.
    /// 메뉴: The Way Home > 프로토타입 장면 다시 만들기. 장면을 손으로 고친 내용은 사라진다.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        const string Root = "Assets/Game";
        public const string ScenePath = Root + "/Scenes/Prototype.unity";

        [NoAutoStaticsCleanup] static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        [NoAutoStaticsCleanup] internal static Transform level;
        [NoAutoStaticsCleanup] static Mission1 mission;                       // 미션 1의 진행. 만드는 동안 물건을 하나씩 연결한다
        [NoAutoStaticsCleanup] static readonly List<Component> once = new List<Component>();
        [NoAutoStaticsCleanup] static readonly List<GameObject> unbaked = new List<GameObject>();   // 빛을 구울 때 잠시 끄는 것

        [MenuItem("The Way Home/바로 플레이 %#p", priority = 0)]
        static void PlayNow() => Play(-1);
        [MenuItem("The Way Home/중간부터 플레이/1  정전 뒤 사격장", priority = 1)] static void PlayRange() => Play((int)MissionStep.Range);
        [MenuItem("The Way Home/중간부터 플레이/2  포격 직후", priority = 2)] static void PlayAttack() => Play((int)MissionStep.Attack);
        [MenuItem("The Way Home/중간부터 플레이/3  연병장", priority = 3)] static void PlayYard() => Play((int)MissionStep.Yard);
        [MenuItem("The Way Home/중간부터 플레이/4  뒷산", priority = 4)] static void PlayHill() => Play((int)MissionStep.Hill);

        static void Play(int step)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPaused = false;   // 일시정지 버튼이 켜져 있으면 첫 화면에서 멈춘다
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            SessionState.SetInt(Mission1.StartKey, step);
            EditorApplication.EnterPlaymode();
        }

        /// 에디터를 켰을 때 Unity 기본 빈 장면이 열려 있으면 게임 장면으로 바꾼다. 한 번 켤 때 한 번만 한다.
        [InitializeOnLoadMethod]
        static void OpenOnFirstLoad()
        {
            const string key = "wayhome.openedPrototype";
            if (Application.isBatchMode || SessionState.GetBool(key, false)) return;
            SessionState.SetBool(key, true);
            EditorApplication.delayCall += ReplaceSampleScene;
        }

        static void ReplaceSampleScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.sceneCount > 1 || scene.isDirty
                || scene.path != "Assets/Scenes/SampleScene.unity" || !File.Exists(ScenePath)) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPaused = false;
        }

        [MenuItem("The Way Home/프로토타입 장면 다시 만들기", priority = 40)]
        static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("프로토타입 장면", "Prototype 장면을 새로 만듭니다. 이 장면을 손으로 고친 내용은 사라집니다.", "새로 만들기", "취소")) return;
            Build();
        }

        [MenuItem("The Way Home/프로토타입 장면 열기", priority = 20)]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("The Way Home/플레이 기록 폴더 열기", priority = 21)]
        static void OpenLogs() { Directory.CreateDirectory(Telemetry.Folder); EditorUtility.RevealInFinder(Telemetry.Folder); }

        public static void Build()
        {
            foreach (var d in new[] { "Scenes", "Materials", "Balance" }) Directory.CreateDirectory($"{Root}/{d}");
            AssetDatabase.Refresh();
            materials.Clear(); once.Clear(); unbaked.Clear();
            SceneArt.Begin();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var balance = LoadOrCreate<GameBalance>($"{Root}/Balance/GameBalance.asset");

            var systems = new GameObject("시스템");
            systems.AddComponent<RuntimeNavMesh>();
            var fx = systems.AddComponent<Fx>();
            fx.particleMaterial = Sprite("입자");
            fx.softMaterial = SceneArt.Particle("입자 먼지", "Fx_Smoke", 0, 0, .25f);
            fx.flashMaterial = SceneArt.Particle("입자 화염", "Fx_Flash", 14f, .8f, 0);
            fx.fireMaterial = SceneArt.Particle("입자 폭발", "Fx_Fire", 9f, .6f, .8f); fx.blastMaterial = SceneArt.Particle("입자 불덩이", "Fx_Blast", 7.5f, .12f, .8f);
            fx.shellMaterial = Mat("탄피", new Color(.50f, .36f, .14f), .85f, .45f);
            fx.ammoMaterial = Mat("탄약", new Color(.78f, .6f, .2f), .3f, .4f, new Color(.22f, .15f, .03f));
            systems.AddComponent<SoundBank>();

            level = new GameObject("맵").transform;
            mission = new GameObject("미션 1").AddComponent<Mission1>();
            mission.secondBarracks = new Mission1.Change(); mission.rangeWall = new Mission1.Change();
            BuildEnvironment();
            BuildGround();
            BuildRange();
            BuildBarracks();
            BuildYard();
            BuildGateAndHill();
            BuildChanges();

            var rig = BuildPlayer(balance);
            Trigger("독백: 배수로", new Vector3(-28, 1.5f, 40), new Vector3(7, 3, 2), "이쪽 담은 낮다. 숙이고 가면 안 보일 것이다.", default);

            systems.AddComponent<GameSession>().rig = rig;

            var hud = new GameObject("화면 표시").AddComponent<Hud>();
            hud.rig = rig;
            hud.interactor = rig.GetComponent<PlayerInteractor>();

            mission.rig = rig; mission.phoneView = rig.GetComponentInChildren<PhoneView>();
            mission.destination = Marker("목적지", mission.hill);
            BuildSejin(); BuildStory(rig);
            mission.enemies = BuildEnemies(balance);
            once.AddRange(mission.enemies.GetComponentsInChildren<EnemyAI>(true));
            mission.once = once.ToArray();

            // 빛은 전쟁 전의 막사와 전쟁 뒤의 바깥으로 굽는다. 저장하는 장면은 전쟁 뒤의 모습이고, 시작할 때 이야기가 되돌린다
            foreach (var g in unbaked) g.SetActive(false);
            Precise.Fix(); EditorSceneManager.SaveScene(scene, ScenePath);
            if (System.Environment.GetEnvironmentVariable("WAYHOME_NO_BAKE") == null && !SceneArt.Bake(ScenePath)) Debug.LogError("빛 굽기에 실패했습니다.");
            foreach (var change in new[] { mission.secondBarracks, mission.rangeWall })
            {
                foreach (var g in change.before) g.SetActive(false);
                foreach (var g in change.after) g.SetActive(true);
            }
            Precise.Fix(); EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"프로토타입 장면을 만들었습니다: {ScenePath}");
        }

        // ---------------------------------------------------------------- 환경
        // 하늘 그림(Art/blender/sky.py)에 그려진 해의 방향과 같아야 한다
        static readonly Vector3 SunAngles = new Vector3(11f, 104f, 0);

        static void BuildEnvironment()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Art/Textures/DuskSky.exr");
            var skybox = Asset("노을 하늘", "Skybox/Panoramic");
            skybox.SetTexture("_MainTex", sky); skybox.SetFloat("_Exposure", 1f); skybox.SetFloat("_Rotation", 0); skybox.SetColor("_Tint", new Color(.5f, .5f, .5f, .5f));
            EditorUtility.SetDirty(skybox);
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0062f;
            RenderSettings.fogColor = new Color(.36f, .315f, .27f).gamma;

            var sun = new GameObject("저녁 해").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .67f, .36f).gamma;
            sun.intensity = 2.7f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 1;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.transform.rotation = Quaternion.Euler(SunAngles);
            RenderSettings.sun = sun;

            var war = new GameObject("먼 포격");
            war.transform.position = new Vector3(0, 10, 60);
            var blast = new GameObject("섬광").AddComponent<Light>();
            blast.transform.SetParent(war.transform);
            blast.type = LightType.Directional; blast.color = new Color(1f, .62f, .38f); blast.intensity = 0;
            mission.war = war.AddComponent<DistantWar>(); mission.war.sky = blast;

            // 첫 섬광: 북서쪽 하늘에서 창문으로 들어와 방 안에 창틀 그림자를 남긴다
            var flash = new GameObject("첫 섬광").AddComponent<Light>();
            flash.transform.position = new Vector3(-60, 45, 130); flash.transform.LookAt(new Vector3(20, 1.5f, 36));
            flash.type = LightType.Spot; flash.spotAngle = 16; flash.innerSpotAngle = 14; flash.range = 400; flash.color = new Color(1f, .90f, .76f);
            flash.shadows = LightShadows.Soft; flash.shadowNearPlane = 60; flash.enabled = false;
            mission.windowFlash = flash;

            string path = $"{Root}/Balance/PrototypeLook.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var tone = profile.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var color = profile.Add<ColorAdjustments>(true); color.postExposure.value = .8f; color.contrast.value = 2f; color.saturation.value = -14f;
            var bloom = profile.Add<Bloom>(true); bloom.intensity.value = .35f; bloom.threshold.value = 1.1f; bloom.scatter.value = .72f;
            var vig = profile.Add<Vignette>(true); vig.intensity.value = .26f; vig.smoothness.value = .45f;
            var white = profile.Add<WhiteBalance>(true); white.temperature.value = 9f; white.tint.value = 2f;
            var grain = profile.Add<FilmGrain>(true); grain.type.value = FilmGrainLookup.Medium1; grain.intensity.value = .22f; grain.response.value = .8f;
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var volume = new GameObject("화면 색감").AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = profile;
            SceneArt.Probes(level);
        }

        static void BuildGround()
        {
            SceneArt.Nature(level);
            Solid("땅", new Vector3(0, -.5f, 52), new Vector3(72, 1, 150));
            SceneArt.Wall("서쪽 담", level, new Vector3(-32, 0, -10), new Vector3(-32, 0, 90), 3, .4f, "Block", true);
            SceneArt.Wall("동쪽 담", level, new Vector3(32, 0, -10), new Vector3(32, 0, 90), 3, .4f, "Block", true);
            SceneArt.Wall("남쪽 담", level, new Vector3(-32, 0, -10), new Vector3(32, 0, -10), 3, .4f, "Block", true);
            foreach (float z in new[] { -4f, 22f, 48f, 74f })
            {
                SceneArt.Place("Pole", level, new Vector3(30.6f, 0, z), 0);
                Post("전봇대 판정", new Vector3(30.6f, 2, z), .16f, 4);
            }
        }

        static void BuildRange()
        {
            SceneArt.Place("RangeShed", level, new Vector3(-2, 0, 0)); SceneArt.Place("RangeNumbers", level, new Vector3(-2, 0, 0));
            Solid("사대", new Vector3(-3.25f, .5f, 3), new Vector3(15.5f, 1, .7f));
            foreach (float x in new[] { -11.5f, -4f, 3.5f }) { Solid("사대 기둥", new Vector3(x, 1.5f, 3.2f), new Vector3(.2f, 3, .2f)); Solid("사대 뒷기둥", new Vector3(x, 1.5f, -3.2f), new Vector3(.15f, 3, .15f)); }
            // 서쪽 벽은 포격 때 한 칸(z 23.5~27) 뚫린다: 싸우지 않고 지나갈 길. BuildChanges에서 만든다
            SceneArt.Wall("사격장 서벽", level, new Vector3(-12, 0, -10), new Vector3(-12, 0, 23.5f), 2.6f, .3f, "Block", false, 3.75f);
            SceneArt.Wall("사격장 서벽 끝", level, new Vector3(-12, 0, 27), new Vector3(-12, 0, 32), 2.6f, .3f, "Block", false, 5);
            SceneArt.Wall("사격장 동벽", level, new Vector3(8, 0, -6), new Vector3(8, 0, 17), 2.6f, .3f, "Block", false, 3.85f);
            SceneArt.Wall("사격장 동벽 끝", level, new Vector3(8, 0, 22), new Vector3(8, 0, 32), 2.6f, .3f, "Block", false, 5);
            Solid("흙 둔덕", new Vector3(-2, 1.6f, 32), new Vector3(20, 3.2f, 3));
            Solid("흙 둔덕 위", new Vector3(-2, 3.4f, 32.4f), new Vector3(18, 1.2f, 2));

            var targets = new List<RangeTarget>();
            foreach (var p in new[] { new Vector3(-6, 0, 13), new Vector3(0, 0, 13), new Vector3(-9, 0, 20), new Vector3(-2, 0, 20), new Vector3(-5, 0, 28), new Vector3(3, 0, 28) })
            {
                var t = new GameObject("표적").transform;
                t.SetParent(level); t.position = p;
                var plate = new GameObject("판").transform;
                plate.SetParent(t, false);
                SceneArt.Place("Target", plate, Vector3.zero, 0, 1, false);
                SceneArt.Solid("몸", plate, new Vector3(0, .95f, 0), new Vector3(.5f, .8f, .05f));
                SceneArt.Solid("머리", plate, new Vector3(0, 1.48f, 0), new Vector3(.24f, .3f, .05f));
                var target = t.gameObject.AddComponent<RangeTarget>(); target.plate = plate; targets.Add(target);
            }
            mission.targets = targets.ToArray();
            mission.crate = Crate(new Vector3(7.2f, 0, 1.0f));       // 지붕 그늘 밖, 저녁 해가 드는 자리

            // 사대에 두고 간 무전기
            var radio = Solid("무전기", new Vector3(-1.1f, 1.14f, 2.95f), new Vector3(.34f, .34f, .28f), 14);
            SceneArt.Place("Radio", radio.transform, Vector3.down * .165f);
            Examine(radio, "무전기 듣기", "지지직거리기만 한다.");
            mission.radio = radio.transform;
        }

        static void BuildBarracks()
        {
            // 들어갈 수 있는 막사: x 14~26, z 26~46. 보이는 것은 모델, 부딪히는 것은 상자다.
            Vector3 c = Room;
            SceneArt.Place("Barracks", level, c);
            Solid("막사 남벽 좌", c + new Vector3(-3.6f, 1.5f, -10), new Vector3(4.8f, 3, .3f));
            Solid("막사 남벽 우", c + new Vector3(3.6f, 1.5f, -10), new Vector3(4.8f, 3, .3f));
            Solid("막사 북벽 좌", c + new Vector3(-3.6f, 1.5f, 10), new Vector3(4.8f, 3, .3f));
            Solid("막사 북벽 우", c + new Vector3(3.6f, 1.5f, 10), new Vector3(4.8f, 3, .3f));
            foreach (float z in new[] { -10f, 10f }) Solid("문 위", c + new Vector3(0, 2.65f, z), new Vector3(2.4f, .7f, .3f));
            foreach (int side in new[] { -1, 1 })
            {
                Solid("창 아래", c + new Vector3(6 * side, .55f, 0), new Vector3(.3f, 1.1f, 20));
                Solid("창 위", c + new Vector3(6 * side, 2.6f, 0), new Vector3(.3f, .8f, 20));
                for (int i = 0; i <= 5; i++) Solid("창 사이", c + new Vector3(6 * side, 1.65f, -9.2f + i * 3.68f), new Vector3(.3f, 1.1f, 1.6f));
            }
            Solid("막사 지붕", c + Vector3.up * 3.1f, new Vector3(13, .25f, 21));
            for (int i = 0; i < 4; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 p = c + new Vector3(4.6f * side, 0, -7f + i * 4.2f);
                    SceneArt.Place("Bed", level, p, side > 0 ? 0 : 180);
                    SceneArt.Place("Locker", level, p + new Vector3(.75f * side, 0, 1.2f), side > 0 ? 0 : 180);
                    Solid("철제 침대", p + Vector3.up * .3f, new Vector3(1.9f, .6f, .9f));
                    var locker = Solid("관물대", p + new Vector3(.75f * side, .95f, 1.2f), new Vector3(.5f, 1.9f, .9f));
                    if (i == 1 && side > 0) Examine(locker, "내 관물대", "문 안쪽에 사진이 있다. 엄마와 지은이. 작년 추석이다.");
                    if (i == 0 && side < 0) Examine(locker, "세진의 관물대", "오세진, 스물여섯. 오늘 처음 봤는데 벌써 형이라고 부른다.");
                    if (i == 2 && side < 0) Examine(locker, "관물대", "택배 상자가 그대로 있다. 모레 퇴소하면 뜯을 생각이었을 것이다.");
                }
            BuildBunks(c);

            var bandage = Solid("붕대", c + new Vector3(-4.2f, .72f, -7f), new Vector3(.28f, .16f, .2f));
            SceneArt.Place("Bandage", bandage.transform, Vector3.zero, 24, 1, false);
            once.Add(bandage.AddComponent<BandagePickup>());
            var charger = Solid("보조 배터리", c + new Vector3(4.2f, .50f, 1.4f), new Vector3(.2f, .10f, .32f));
            SceneArt.Place("PowerBank", charger.transform, Vector3.zero, -20, 1.25f, false);
            once.Add(charger.AddComponent<ChargePoint>());
            BuildPower(c);

            Sandbags(new Vector3(11, 0, 26), 2.6f, 0);
            Sandbags(new Vector3(28.5f, 0, 25), 3f, 0);
            Sandbags(new Vector3(11, 0, 46), 2.6f, 0);
            Drums(new Vector3(27.5f, 0, 17));
            CrateBox(new Vector3(24, 0, 20), 1.3f);
            CrateBox(new Vector3(14.5f, 0, 14), 1.2f);
            // 사격장 입구 옆에 쌓아 둔 상자. 막사 옆길의 적이 사격장 안을 들여다보지 못하게 가린다
            CrateBox(new Vector3(9.0f, 0, 23.2f), 1.5f); CrateBox(new Vector3(8.95f, 1.5f, 23.25f), 1.15f);

            Solid("둘째 막사", new Vector3(-17, 1.4f, 42), new Vector3(14, 2.8f, 12));      // 멀쩡할 때나 무너진 뒤나 지나갈 수 없다
        }

        static readonly Vector3 Room = new Vector3(20, 0, 36);      // 생활관 가운데

        /// 침대 위의 배낭, 두고 간 휴대폰, 내 총, 벽의 일정표
        static void BuildBunks(Vector3 c)
        {
            const float Top = .455f, Folded = .669f;      // 이불 윗면, 발치에 개어 둔 모포 윗면
            foreach (var (x, z, yaw) in new[] { (5.0f, -6.9f, 96f), (-4.9f, -2.7f, 268f), (-5.0f, 1.3f, 262f), (5.0f, 5.5f, 84f), (-4.95f, 5.7f, 281f) })
                SceneArt.Place("Backpack", level, c + new Vector3(x, Top, z), yaw);

            var phones = new List<RingingPhone>();
            // 갠 모포 위나 이불 위에 놓여 있다. 내 휴대폰과 세진의 휴대폰은 들고 나가서 없다
            foreach (var (x, z, yaw) in new[] { (4.1f, -7.15f, 20f), (-4.0f, -3.0f, 130f), (-4.75f, 1.62f, -20f), (4.0f, 1.2f, 160f), (4.75f, 5.35f, -40f), (-4.1f, 5.5f, 60f) })
            {
                var root = new GameObject("두고 간 휴대폰").transform;
                root.SetParent(level); root.position = c + new Vector3(x, Mathf.Abs(x) < 4.4f ? Folded + .013f : Top + .010f, z); root.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90, 0, 0);
                SceneArt.Place("Phone", root, new Vector3(0, 0, .005f), 0, 1, false);
                var glass = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(glass.GetComponent<Collider>());
                glass.name = "켜진 화면"; glass.transform.SetParent(root, false); glass.transform.localPosition = new Vector3(0, 0, -.0012f); glass.transform.localScale = new Vector3(.066f, .143f, 1);
                var screen = glass.GetComponent<MeshRenderer>(); screen.sharedMaterial = SceneArt.Get("PhoneGlow"); screen.shadowCastingMode = ShadowCastingMode.Off;
                var glow = new GameObject("화면 빛").AddComponent<Light>();
                glow.transform.SetParent(root, false); glow.transform.localPosition = new Vector3(0, 0, -.28f);
                glow.type = LightType.Point; glow.range = 2.4f; glow.intensity = .42f; glow.color = new Color(.78f, .88f, 1f);
                var ring = root.gameObject.AddComponent<RingingPhone>(); ring.glow = glow; ring.screen = screen; phones.Add(ring);
            }
            mission.phones = phones.ToArray();

            var gun = Solid("침대 위의 총", c + new Vector3(4.06f, Folded + .045f, -2.8f), new Vector3(1.05f, .16f, .30f), 82);      // 모포 위에 가로로 얹혀 있다
            var lay = new GameObject("눕힌 총").transform; lay.SetParent(gun.transform, false); lay.localPosition = new Vector3(-.04f, -.030f, 0); lay.localRotation = Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, 90);
            SceneArt.Place("Rifle", lay, Vector3.zero, 0, 1, false);
            gun.AddComponent<RiflePickup>();
            mission.rifle = gun;

            var notice = SceneArt.Solid("일정표", level, c + new Vector3(-2.2f, 1.55f, -9.80f), new Vector3(.62f, .86f, .04f));
            SceneArt.Loose(SceneArt.Block("게시판", notice.transform, Vector3.zero, new Vector3(.64f, .88f, .02f), "WoodDark", false, .004f));
            var paper = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.name = "종이"; paper.transform.SetParent(notice.transform, false); paper.transform.localPosition = new Vector3(0, 0, .0115f); paper.transform.localRotation = Quaternion.Euler(0, 180, 0); paper.transform.localScale = new Vector3(.56f, .79f, 1);
            paper.GetComponent<MeshRenderer>().sharedMaterial = SceneArt.Get("Notice");
            Examine(notice, "일정표 보기", "1일차. 19시 야간 사격. 모레 17시 퇴소.");
        }

        /// 형광등과 비상등
        static void BuildPower(Vector3 c)
        {
            // 형광등 기구는 전쟁 전의 막사 모델에 들어 있다
            var whole = Group("전쟁 전 막사", c); SceneArt.Place("BarracksWhole", whole.transform, Vector3.zero);
            var hurt = Group("전쟁 뒤 막사", c); SceneArt.Loose(SceneArt.Place("BarracksHurt", hurt.transform, Vector3.zero)); unbaked.Add(hurt);
            var line = new GameObject("전기").AddComponent<PowerLine>();
            line.transform.SetParent(level); line.transform.position = c;
            var lamps = new List<Light>();
            void Lamp(float z, float outer, float inner, float intensity, bool shadow)      // 수평까지만 비춘다. 벽은 끝까지 밝고, 바로 위 천장은 하얗게 타지 않는다
            {
                var lamp = new GameObject("형광등").AddComponent<Light>();
                lamp.transform.SetParent(line.transform, false); lamp.transform.localPosition = new Vector3(0, 2.90f, z); lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
                lamp.type = LightType.Spot; lamp.spotAngle = outer; lamp.innerSpotAngle = inner; lamp.color = new Color(.90f, .98f, 1f); lamp.range = 9f; lamp.intensity = intensity;
                lamp.shadows = shadow ? LightShadows.Soft : LightShadows.None; lamp.shadowStrength = .9f; lamp.shadowNearPlane = .2f;
                lamps.Add(lamp);
            }
            Lamp(-7f, 179, 178, 4.0f, false); Lamp(-7f, 142, 90, 4.2f, true);               // 세진이 선 문 앞. 그림자가 있어야 바닥에 붙어 보인다
            foreach (float z in new[] { -2f, 3f, 7f }) Lamp(z, 179, 178, 7.0f, false);
            line.lamps = lamps.ToArray(); line.fixtures = Tubes(whole);

            var backup = new GameObject("비상등").AddComponent<Light>();
            backup.transform.SetParent(line.transform, false); backup.transform.localPosition = new Vector3(0, 2.42f, 9.2f);
            backup.type = LightType.Point; backup.color = new Color(1f, .80f, .58f); backup.range = 15; backup.shadows = LightShadows.Soft; backup.intensity = 9;
            var f = backup.gameObject.AddComponent<Flicker>(); f.baseIntensity = 9; f.amount = .12f; f.speed = 3;
            line.emergency = backup.gameObject;
            mission.power = line; mission.windows = new[] { Marker("서쪽 창", c + new Vector3(-6, 1.6f, 0)), Marker("동쪽 창", c + new Vector3(6, 1.6f, 0)) };
        }

        static Renderer[] Tubes(GameObject building) => building.GetComponentsInChildren<Renderer>().Where(r => r.sharedMaterials.Any(m => m.name == "TubeLit")).ToArray();

        /// 포격이 바꾸는 것. 첫 포탄은 둘째 막사를, 둘째 포탄은 사격장 서쪽 벽을 무너뜨린다
        static void BuildChanges()
        {
            // ---- 첫 포탄
            var standing = Group("멀쩡한 둘째 막사", new Vector3(-17, 0, 42));
            var holder = new GameObject("모양").transform; holder.SetParent(standing.transform, false); holder.localRotation = Quaternion.Euler(0, 90, 0); holder.localScale = new Vector3(1, 1, .7f);
            SceneArt.Place("Barracks", holder, Vector3.zero); SceneArt.Place("BarracksWhole", holder, Vector3.zero);
            SceneArt.Loose(standing, Marker("둘째 막사의 빛", new Vector3(-17, 3f, 33.5f)));
            mission.power.fixtures = mission.power.fixtures.Concat(Tubes(standing)).ToArray();      // 전기는 부대 전체가 함께 끊긴다
            var burning = Group("불타는 둘째 막사", new Vector3(-17, 0, 42));
            SceneArt.Place("BarracksRuin", burning.transform, Vector3.zero);
            Fire(new Vector3(-14, 1.9f, 39.5f), burning.transform); Fire(new Vector3(-20, 1.9f, 44), burning.transform);
            mission.secondBarracks.before = new[] { standing }; mission.secondBarracks.after = new[] { burning };
            mission.firstShell = Marker("첫 포탄", new Vector3(-15.5f, 4.2f, 38.5f)); unbaked.Add(standing);

            // ---- 둘째 포탄
            var before = Group("포격 전", Vector3.zero).transform; var after = Group("포격 뒤", Vector3.zero).transform;
            SceneArt.Wall("사격장 서벽 가운데", before, new Vector3(-12, 0, 23.5f), new Vector3(-12, 0, 27), 2.6f, .3f, "Block", false, 0);
            // 막사 양옆의 길은 철조망으로 막혀 있다
            foreach (float x in new[] { 11f, 29f })
            {
                var fence = SceneArt.Solid("철조망", before, new Vector3(x, 1.2f, 28.4f), new Vector3(6, 2.4f, .9f));
                Examine(fence, "철조망", "연병장 쪽은 막아 놨다. 사격장은 서쪽이다.");
                foreach (var (y, z) in new[] { (.34f, -.34f), (.34f, .34f), (.92f, 0f) })
                {
                    var coil = SceneArt.Place("Coil", fence.transform, new Vector3(0, y - 1.2f, z));
                    var s = coil.transform.localScale; coil.transform.localScale = new Vector3(s.x * 1.5f, s.y, s.z);
                }
                foreach (float px in new[] { -2.9f, 0f, 2.9f }) SceneArt.Block("말뚝", fence.transform, new Vector3(px, -.45f, 0), new Vector3(.06f, 1.5f, .06f), "MetalRust", false, .004f);
                // 누군가 한쪽으로 치워 놓았다
                foreach (var (dx, dz, yaw) in new[] { (x < 20 ? -2.35f : 2.35f, .3f, 84f), (x < 20 ? -1.85f : 1.9f, 1.4f, 97f) })
                    SceneArt.Place("Coil", after, new Vector3(x + dx, .34f, 28.4f + dz), yaw);
            }
            // 북쪽 문
            var door = SceneArt.Solid("잠긴 북쪽 문", before, Room + new Vector3(0, 1.15f, 10), new Vector3(2.4f, 2.3f, .16f));
            Examine(door, "문 열기", "잠겨 있다. 연병장 쪽은 밤에 통제한다.");
            SceneArt.Loose(before.gameObject); unbaked.Add(before.gameObject);

            SceneArt.Place("RubbleA", after, new Vector3(-13.6f, -.02f, 24.6f), 24);
            SceneArt.Place("RubbleB", after, new Vector3(-11.6f, -.10f, 25.6f), 95);
            SceneArt.Solid("무너진 벽", after, new Vector3(-13.6f, .18f, 24.6f), new Vector3(2, .36f, 1.2f), 24);
            Fire(new Vector3(-9.4f, 1.55f, 62.6f), after, .6f);      // 연병장의 트럭
            mission.rangeWall.before = new[] { before.gameObject, GameObject.Find("전쟁 전 막사") }; mission.rangeWall.after = new[] { after.gameObject, GameObject.Find("전쟁 뒤 막사") };
            mission.secondShell = Marker("둘째 포탄", new Vector3(-12, 1.1f, 25.3f));

            // 탄약을 다시 채울 곳: 막사 뒤와 서쪽 배수로
            Crate(new Vector3(9.0f, 0, 46.6f)); Crate(new Vector3(-30.9f, 0, 58));
        }

        static GameObject Group(string name, Vector3 at) { var g = new GameObject(name); g.transform.SetParent(level); g.transform.position = at; return g; }
        static Transform Marker(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(mission.transform); t.position = at; return t; }
        static void Examine(GameObject go, string prompt, string line) { var e = go.AddComponent<Examine>(); e.prompt = prompt; e.line = line; }

        static void BuildYard()
        {
            // 정문까지 이어지는 낮은 담: 숙이면 가려진다
            SceneArt.Wall("낮은 담 남쪽", level, new Vector3(-25, 0, 34), new Vector3(-25, 0, 50), 1.36f, .3f, "Block", false, 4);
            SceneArt.Wall("낮은 담 가운데", level, new Vector3(-25, 0, 51), new Vector3(-25, 0, 69), 1.36f, .3f, "Block", false, 4.5f);
            SceneArt.Wall("낮은 담 북쪽", level, new Vector3(-25, 0, 71.5f), new Vector3(-25, 0, 90.1f), 1.36f, .3f, "Block", false, 4.65f);
            CrateBox(new Vector3(-23.6f, 0, 70.2f), 1.5f);

            Truck(new Vector3(-9, 0, 64), 18);
            Truck(new Vector3(17, 0, 80), -65);
            Sandbags(new Vector3(4, 0, 57), 3.4f, 0);
            Sandbags(new Vector3(-15, 0, 58), 3f, 12);
            Sandbags(new Vector3(15, 0, 64), 3f, -10);
            Sandbags(new Vector3(-2, 0, 72), 3.2f, 5);
            Sandbags(new Vector3(9, 0, 72), 2.8f, 0);
            Sandbags(new Vector3(-14, 0, 75), 3f, -8);
            Sandbags(new Vector3(24, 0, 70), 3f, 15);
            Sandbags(new Vector3(-7, 0, 84), 3f, 0);
            CrateBox(new Vector3(1, 0, 63), 1.35f);
            CrateBox(new Vector3(2.3f, 0, 63.4f), 1.1f);
            CrateBox(new Vector3(22, 0, 58), 1.35f);
            Drums(new Vector3(-6, 0, 77));
            Drums(new Vector3(12, 0, 60));
        }

        static void BuildGateAndHill()
        {
            SceneArt.Wall("정문 담 동쪽", level, new Vector3(4, 0, 90), new Vector3(32, 0, 90), 3, .4f, "Block", true);
            SceneArt.Wall("정문 담 서쪽", level, new Vector3(-26.5f, 0, 90), new Vector3(-4, 0, 90), 3, .4f, "Block", true);
            SceneArt.Wall("담 끝", level, new Vector3(-32, 0, 90), new Vector3(-30.4f, 0, 90), 3, .4f, "Block");
            foreach (int s in new[] { -1, 1 })
            {
                SceneArt.Block("정문 기둥", level, new Vector3(4.2f * s, 1.8f, 90), new Vector3(.8f, 3.6f, .8f), "Concrete", true, .03f);
                SceneArt.Block("기둥 머리", level, new Vector3(4.2f * s, 3.66f, 90), new Vector3(.96f, .14f, .96f), "Concrete", false, .02f);
                SceneArt.Place("Gate", level, new Vector3(3.78f * s, 0, 89.9f), 90 - 6 * s);
                Solid("철문 판정", new Vector3(3.78f * s, 1.1f, 88.1f), new Vector3(.1f, 2.2f, 3.6f), 0);
            }
            SceneArt.Place("Guardpost", level, new Vector3(7.5f, 0, 86.5f));
            Solid("초소", new Vector3(7.5f, 1.3f, 86.5f), new Vector3(2.4f, 2.6f, 2.4f));
            Sandbags(new Vector3(0, 0, 86.5f), 3f, 0);

            foreach (int s in new[] { -1, 1 }) Solid("산길 경계", new Vector3(33 * s, 2, 104), new Vector3(2, 4, 28));
            Solid("산비탈", new Vector3(0, 3, 119), new Vector3(68, 10, 10), 0, -28);
        }

        // ---------------------------------------------------------------- 소품
        internal static void Sandbags(Vector3 p, float width, float yaw)
        {
            var root = new GameObject("모래주머니").transform;
            root.SetParent(level); root.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            var hit = root.gameObject.AddComponent<BoxCollider>();
            hit.center = Vector3.up * .65f; hit.size = new Vector3(width, 1.3f, .7f);
            var model = SceneArt.Place((int)(Mathf.Abs(p.x) + p.z) % 2 == 0 ? "SandbagA" : "SandbagB", root, Vector3.zero, (int)p.z % 2 * 180);
            root.localScale = new Vector3(width / 3f, 1, 1); hit.size = new Vector3(3, 1.3f, .7f);
        }

        internal static void CrateBox(Vector3 p, float size)
        {
            float yaw = p.x * 13 % 30;
            Solid("나무 상자", p + Vector3.up * size * .5f, Vector3.one * size, yaw);
            SceneArt.Place("Crate", level, p, yaw, size);
        }

        internal static AmmoCrate Crate(Vector3 p)
        {
            var go = Solid("탄약 상자", p + Vector3.up * .25f, new Vector3(.8f, .5f, .5f));
            SceneArt.Place("AmmoCrate", go.transform, Vector3.down * .25f);
            return go.AddComponent<AmmoCrate>();
        }

        static void Drums(Vector3 p)
        {
            foreach (var o in new[] { Vector3.zero, new Vector3(.75f, 0, .1f), new Vector3(.35f, 0, .7f) })
            {
                SceneArt.Place("Drum", level, p + o, (p.x + o.x) * 97 % 360);
                Post("드럼통", p + o + Vector3.up * .62f, .33f, 1.24f);
            }
        }

        internal static void Truck(Vector3 p, float yaw)
        {
            var t = new GameObject("군용 트럭").transform;
            t.SetParent(level); t.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            SceneArt.Place("Truck", t, Vector3.zero);
            SceneArt.Solid("차체", t, new Vector3(0, .85f, 0), new Vector3(2.2f, .35f, 6.6f));
            SceneArt.Solid("운전석", t, new Vector3(0, 1.75f, 2.2f), new Vector3(2.2f, 1.5f, 1.7f));
            SceneArt.Solid("앞부분", t, new Vector3(0, 1.3f, 3.4f), new Vector3(1.8f, .8f, 1));
            SceneArt.Solid("적재함", t, new Vector3(0, 2f, -1.1f), new Vector3(2.3f, 1.9f, 4.4f));
            foreach (float z in new[] { 2.6f, -.9f, -2.3f })
                foreach (int s in new[] { -1, 1 }) SceneArt.Solid("바퀴", t, new Vector3(1.02f * s, .48f, z), new Vector3(.34f, .96f, .96f));
        }

        static GameObject Solid(string name, Vector3 position, Vector3 size, float yaw = 0, float pitch = 0) => SceneArt.Solid(name, level, position, size, yaw, pitch);

        static void Post(string name, Vector3 position, float radius, float height)
        {
            var c = new GameObject(name).AddComponent<CapsuleCollider>();
            c.transform.SetParent(level); c.transform.position = position; c.radius = radius; c.height = height;
        }

        internal static void Fire(Vector3 p, Transform parent, float size = 1f)
        {
            var root = new GameObject("불").transform;
            root.SetParent(parent); root.position = p; root.localScale = Vector3.one * size;
            var light = new GameObject("불빛").AddComponent<Light>();
            light.transform.SetParent(root, false); light.transform.localPosition = Vector3.up * 1.2f;
            light.type = LightType.Point; light.color = new Color(1f, .5f, .2f); light.range = 9;
            light.gameObject.AddComponent<Flicker>().baseIntensity = 22;

            // 불길: 서 있는 그림 몇 장이 엇갈려 타오른다
            var fire = Particles(root, "불길", SceneArt.Particle("입자 불길", "Fx_Fire", 5.5f, .55f, .35f), 8, true);
            var m = fire.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.4f); m.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.1f); m.startSpeed = 0; m.startColor = Color.white; m.flipRotation = 0;
            var e = fire.emission; e.rateOverTime = 3.2f;
            var sh = fire.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.2f, .1f, 1.4f);
            var r = fire.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0, .44f, 0); r.flip = new Vector3(.5f, 0, 0);
            Fade(fire, .18f, .72f, 1f);

            // 연기: 피어오르며 커지고 바람에 밀린다
            var smoke = Particles(root, "연기", SceneArt.Particle("입자 연기", "Fx_Smoke", 0, 0, 1.2f), 8, false);
            m = smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(11f, 15f); m.startSize = new ParticleSystem.MinMaxCurve(6f, 9f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.3f); m.startRotation = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(.040f, .037f, .035f, .80f), new Color(.075f, .070f, .066f, .70f)); m.maxParticles = 120;
            e = smoke.emission; e.rateOverTime = 4.2f;
            sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7; sh.radius = .8f; sh.rotation = new Vector3(-90, 0, 0); sh.position = Vector3.up * 1.3f;
            Grow(smoke, .26f, 1.35f); Fade(smoke, .06f, .45f, 1f);
            var wind = smoke.velocityOverLifetime; wind.enabled = true; wind.space = ParticleSystemSimulationSpace.World; wind.x = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .1f, 1, 1.9f)); wind.y = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .4f)); wind.z = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0, 1, .7f));
            var spin = smoke.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-.10f, .10f);

            // 불티
            var ember = Particles(root, "불티", SceneArt.Particle("입자 불티", "Fx_Flash", 9f, 1, 0), 0, false);
            m = ember.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 4f); m.startSize = new ParticleSystem.MinMaxCurve(.02f, .05f); m.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.6f); m.startColor = new Color(1f, .55f, .22f); m.gravityModifier = -.03f;
            e = ember.emission; e.rateOverTime = 9;
            sh = ember.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20; sh.radius = .9f; sh.rotation = new Vector3(-90, 0, 0);
            var noise = ember.noise; noise.enabled = true; noise.strength = .8f; noise.frequency = .7f;
            Fade(ember, .05f, .6f, 1f);
        }

        /// frames: 한 변의 그림 수(0이면 한 장만 쓴다). loop: 아무 그림에서나 시작한다
        static ParticleSystem Particles(Transform parent, string name, Material material, int frames, bool loop)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false);
            var m = ps.main; m.prewarm = true; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.duration = 5; m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 5; r.sortMode = ParticleSystemSortMode.OldestInFront;
            Fx.Animate(ps, frames == 0 ? 2 : frames, frames != 0, loop);
            return ps;
        }

        static void Fade(ParticleSystem ps, float rise, float fall, float top)
        {
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(top, rise), new GradientAlphaKey(top, fall), new GradientAlphaKey(0, 1) });
            c.color = g;
        }

        static void Grow(ParticleSystem ps, float from, float to)
        {
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, from, 0, 2.2f), new Keyframe(1, to, .5f, 0)));
        }

        static StoryTrigger Trigger(string name, Vector3 p, Vector3 size, string thought, PhoneMessage message)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = size;
            var t = go.AddComponent<StoryTrigger>(); t.thought = thought; t.message = message;
            return t;
        }

        // ---------------------------------------------------------------- 인물
        internal static PlayerRig BuildPlayer(GameBalance balance)
        {
            var go = new GameObject("플레이어") { layer = Layers.Player };
            go.transform.SetPositionAndRotation(Room + new Vector3(2.6f, .05f, -4.2f), Quaternion.Euler(0, 194, 0));     // 내 침대 발치. 문과 세진이 함께 보인다
            var body = go.AddComponent<CharacterController>();
            body.height = 1.8f; body.radius = .32f; body.center = Vector3.up * .9f; body.stepOffset = .38f; body.skinWidth = .04f;

            var rig = go.AddComponent<PlayerRig>();
            rig.inputs = go.AddComponent<PlayerInputs>();
            rig.health = go.AddComponent<Health>();
            rig.vitals = go.AddComponent<PlayerVitals>(); rig.vitals.rig = rig; rig.vitals.balance = balance;
            rig.controller = go.AddComponent<PlayerController>(); rig.controller.rig = rig;
            go.AddComponent<PlayerInteractor>().rig = rig;

            var cam = new GameObject("카메라") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.SetParent(go.transform, false); cam.transform.localPosition = Vector3.up * 1.66f;
            cam.nearClipPlane = .02f; cam.farClipPlane = 420; cam.fieldOfView = 62;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.gameObject.AddComponent<AudioListener>();
            var extra = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            rig.controller.cam = cam;

            var lamp = new GameObject("손전등").AddComponent<Light>();
            lamp.transform.SetParent(cam.transform, false); lamp.transform.localPosition = new Vector3(-.15f, -.12f, .1f);
            lamp.type = LightType.Spot; lamp.spotAngle = 58; lamp.innerSpotAngle = 22; lamp.range = 30; lamp.intensity = 90;
            lamp.color = new Color(.88f, .94f, 1f); lamp.shadows = LightShadows.Soft; lamp.enabled = false;
            rig.phone = go.AddComponent<Phone>(); rig.phone.rig = rig; rig.phone.balance = balance; rig.phone.flashlight = lamp;

            rig.weapon = go.AddComponent<Weapon>(); rig.weapon.rig = rig; rig.weapon.balance = balance;
            BuildRifleView(cam.transform, rig);
            BuildPhoneView(cam.transform, rig);
            return rig;
        }

        static void BuildRifleView(Transform cam, PlayerRig rig)
        {
            var root = new GameObject("소총").transform;
            root.SetParent(cam, false); root.localPosition = new Vector3(.17f, -.2f, .36f);
            // 모델의 원점은 총열 중심선과 몸통 앞면이 만나는 곳, 앞이 +z
            var gun = SceneArt.Place("Rifle", root, Vector3.zero, 0, 1, false);
            Transform mag = null;
            foreach (var r in gun.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.name == "Magazine") mag = r.transform;
            }
            var muzzle = new GameObject("총구").transform;
            muzzle.SetParent(root, false); muzzle.localPosition = new Vector3(0, 0, .55f);
            rig.weapon.muzzle = muzzle;
            var view = root.gameObject.AddComponent<WeaponView>();
            view.rig = rig; view.weapon = rig.weapon; view.magazine = mag; var arms = Arms(root, "ArmR", "ArmL"); view.leftArm = arms[1]; view.rightArm = arms[0];
        }

        /// 1인칭 팔 모델에서 필요한 팔만 남긴다. 그림자는 만들지 않는다
        static Transform[] Arms(Transform parent, params string[] keep)
        {
            var go = SceneArt.Place("Arms", parent, Vector3.zero, 0, 1, false);
            if (go.TryGetComponent<Animator>(out var idle)) Object.DestroyImmediate(idle);        // 뼈 없이 손가락 모양만 섞으므로 필요 없다
            var found = new Transform[keep.Length];
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;       // 왼손은 손가락 모양이 바뀌며 크게 움직인다
                int i = System.Array.IndexOf(keep, r.name);
                if (i >= 0) found[i] = r.transform; else r.gameObject.SetActive(false);
            }
            return found;
        }

        /// <summary>장면의 다른 것은 그대로 두고 1인칭 팔만 새 모델로 다시 단다. 빛은 다시 굽지 않는다.</summary>
        public static void RefreshArms()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var view in Object.FindObjectsByType<WeaponView>(FindObjectsInactive.Include)) { Object.DestroyImmediate(view.transform.Find("Arms").gameObject); view.leftArm = Arms(view.transform, "ArmR", "ArmL")[1]; EditorUtility.SetDirty(view); }
            foreach (var view in Object.FindObjectsByType<PhoneView>(FindObjectsInactive.Include)) { var old = view.transform.Find("Arms"); int at = old.GetSiblingIndex(); Object.DestroyImmediate(old.gameObject); Arms(view.transform, "ArmPhone")[0].parent.SetSiblingIndex(at); }
            EditorSceneManager.MarkSceneDirty(scene); Precise.Fix(); EditorSceneManager.SaveScene(scene); Debug.Log("[팔] 새 모델로 바꿈");
        }

        static void BuildPhoneView(Transform cam, PlayerRig rig)
        {
            var root = new GameObject("휴대폰").transform;
            root.SetParent(cam, false); root.localPosition = new Vector3(-.1f, -.42f, .28f);
            foreach (var r in SceneArt.Place("Phone", root, new Vector3(0, 0, .005f), 0, 1, false).GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            Arms(root, "ArmPhone");
            var screen = new GameObject("화면 위치").transform;
            screen.SetParent(root, false);
            var view = root.gameObject.AddComponent<PhoneView>();
            view.rig = rig; view.screenAnchor = screen;
        }

        static GameObject BuildEnemies(GameBalance balance)
        {
            var root = new GameObject("적").transform;
            // 막사 옆 3명
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(11, 0, 43), 0, new Vector3(11, 0, 44), new Vector3(11, 0, 31));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(20, 0, 43), 180, new Vector3(20, 0, 42), new Vector3(20, 0, 30));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(29, 0, 40), 180, new Vector3(29, 0, 44), new Vector3(29, 0, 29));
            // 정문 앞 5명
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(2, 0, 88), 180, new Vector3(3, 0, 88), new Vector3(-3, 0, 88));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(6, 0, 77), 200, new Vector3(6, 0, 78), new Vector3(13, 0, 70));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(-5, 0, 70), 170, new Vector3(-5, 0, 74), new Vector3(3, 0, 67));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(20, 0, 66), 190, new Vector3(20, 0, 66), new Vector3(20, 0, 74));
            Enemy(root, balance, EnemyKind.Rifleman, new Vector3(-11, 0, 80), 160, new Vector3(-11, 0, 81), new Vector3(-10, 0, 87));
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        /// 사람의 몸: 모델, 총, 뼈를 움직이는 코드. 판정과 행동은 부르는 쪽에서 단다.
        internal class Body
        {
            public Transform figure, gun; public FigureAnimator anim; public Dictionary<string, Transform> bones; public int layer;
            public Transform Bone(string n) => bones.TryGetValue(n, out var t) ? t : throw new System.Exception($"사람 모델에 뼈가 없다: {n}");
            /// 뼈의 축은 제각각이라, 몸과 같은 방향을 보는 칸을 따로 만들어 판정과 눈을 단다
            public Transform Node(Transform bone, string n, Vector3 at) { var t = new GameObject(n) { layer = layer }.transform; t.SetParent(bone, false); t.SetPositionAndRotation(figure.TransformPoint(at), figure.rotation); return t; }
        }

        internal static Body Figure(Transform root, string model, string rifle, int layer)
        {
            var body = new Body { figure = SceneArt.Place(model, root, Vector3.zero, 0, 1, false).transform, bones = new Dictionary<string, Transform>(), layer = layer };
            var figure = body.figure; figure.name = "몸";
            foreach (var t in figure.GetComponentsInChildren<Transform>()) { t.gameObject.layer = layer; body.bones[t.name] = t; }
            body.gun = SceneArt.Place(rifle, figure, new Vector3(.105f, 1.485f, .470f), 0, 1, false).transform; body.gun.name = "총";
            foreach (var t in body.gun.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;

            var anim = body.anim = figure.gameObject.AddComponent<FigureAnimator>(); var doll = figure.gameObject.AddComponent<Ragdoll>();
            Transform Bone(string n) => body.Bone(n);
            anim.hips = doll.hips = Bone("Hips"); anim.spine = Bone("Spine"); anim.torso = doll.torso = Bone("Chest"); anim.neck = Bone("Neck"); anim.head = doll.head = Bone("Head"); anim.gun = doll.gun = body.gun; anim.ragdoll = doll;
            FigureAnimator.Limb Limb(string a, string b, string c) => new FigureAnimator.Limb { upper = Bone(a), lower = Bone(b), end = Bone(c) };
            anim.armR = Limb("UpperArmR", "ForearmR", "HandR"); anim.armL = Limb("UpperArmL", "ForearmL", "HandL"); anim.legR = Limb("ThighR", "ShinR", "FootR"); anim.legL = Limb("ThighL", "ShinL", "FootL");
            (doll.upperArmR, doll.forearmR, doll.handR) = (anim.armR.upper, anim.armR.lower, anim.armR.end); (doll.upperArmL, doll.forearmL, doll.handL) = (anim.armL.upper, anim.armL.lower, anim.armL.end);
            (doll.thighR, doll.shinR, doll.footR) = (anim.legR.upper, anim.legR.lower, anim.legR.end); (doll.thighL, doll.shinL, doll.footL) = (anim.legL.upper, anim.legL.lower, anim.legL.end);
            // 쓰러진 뒤에도 땅속이 아니라 허리 높이에서 주변 빛을 읽는다
            var lightAt = body.Node(root, "빛 기준", new Vector3(0, 1.1f, 0));
            doll.skins = figure.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var s in doll.skins) { var b = s.localBounds; b.Expand(1.2f); s.localBounds = b; s.skinnedMotionVectors = false; s.probeAnchor = lightAt; }
            return body;
        }

        /// 이야기 장면의 배우 한 사람. 꺼 둔 채로 둔다
        internal static Performer Player(Transform parent, string name, string model, string gun)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false); var body = Figure(root, model, gun, 0); var p = root.gameObject.AddComponent<Performer>(); p.figure = body.anim; p.face = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name.EndsWith("_LOD0"));
            foreach (var r in body.gun.GetComponentsInChildren<Renderer>(true)) if (r.name.EndsWith("_Far") || r.name == "Fins") r.gameObject.SetActive(false); root.gameObject.SetActive(false); return p;
        }

        /// 이야기 장면을 트는 물건: 카메라를 빌리고, 띠와 대사를 그리고, 배경을 흐린다
        internal static Cinema Film(PlayerRig rig)
        {
            const string path = Root + "/Balance/이야기 화면.asset"; var look = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (look == null) { look = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(look, path); var d = look.Add<DepthOfField>(true); d.name = "DepthOfField"; d.mode.Override(DepthOfFieldMode.Bokeh); d.focusDistance.Override(3f); d.focalLength.Override(50f); d.aperture.Override(3.2f); AssetDatabase.AddObjectToAsset(d, look); EditorUtility.SetDirty(look); AssetDatabase.SaveAssets(); }
            var c = new GameObject("이야기 화면").AddComponent<Cinema>(); c.rig = rig; c.look = look; return c;
        }

        /// 같은 생활관의 예비군 오세진. 문 앞에서 두 마디 하고 먼저 사격장으로 내려간다
        [MenuItem("The Way Home/이야기 장면 다시 넣기", priority = 41)]
        static void AddStoryFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) AddStory(); }

        /// 다 만든 장면에 배우와 이야기 화면을 넣는다. 구워 둔 빛은 그대로 둔다. 이미 있으면 새것으로 바꾼다
        public static void AddStory()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); materials.Clear(); SceneArt.Again(); foreach (var g in scene.GetRootGameObjects()) if (g.name is "이야기" or "이야기 화면" or "오세진") Object.DestroyImmediate(g);
            mission = Object.FindAnyObjectByType<Mission1>(FindObjectsInactive.Include); level = scene.GetRootGameObjects().First(g => g.name == "맵").transform; BuildSejin(); BuildStory(mission.rig); EditorSceneManager.MarkSceneDirty(scene); Precise.Fix(); EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets(); Debug.Log("이야기 장면의 배우를 넣었습니다.");
        }

        /// 배우의 왼손에 켜진 휴대폰을 쥐여 준다. 배우가 원점에서 기본 자세로 서 있을 때 부른다
        internal static GameObject HandPhone(Performer hero)
        {
            var hand = new GameObject("손에 든 휴대폰"); var palm = hero.figure.armL.end; Debug.Log($"[이야기] 왼손 뼈 {palm.position:F3} 오른손 뼈 {hero.figure.armR.end.position:F3}"); hand.transform.SetPositionAndRotation(new Vector3(.100f, 1.452f, palm.position.z + .055f), Quaternion.LookRotation(Vector3.down, Vector3.forward)); hand.transform.SetParent(palm, true); SceneArt.Place("Phone", hand.transform, Vector3.zero, 0, 1, false); var glass = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(glass.GetComponent<Collider>()); glass.name = "켜진 화면"; glass.transform.SetParent(hand.transform, false); glass.transform.localPosition = new Vector3(0, 0, -.0062f); glass.transform.localScale = new Vector3(.066f, .143f, 1); var r = glass.GetComponent<MeshRenderer>(); r.sharedMaterial = SceneArt.Get("PhoneGlow"); r.shadowCastingMode = ShadowCastingMode.Off; hand.SetActive(false); return hand;
        }

        static void BuildStory(PlayerRig rig)
        {
            var calm = Asset("전쟁 전의 하늘", "Skybox/Panoramic"); calm.CopyPropertiesFromMaterial(RenderSettings.skybox); calm.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Art/Textures/CalmSky.exr")); EditorUtility.SetDirty(calm); mission.war.dusk = RenderSettings.skybox; EditorUtility.SetDirty(mission.war);
            Film(rig); var root = new GameObject("이야기").transform; var s = root.gameObject.AddComponent<Story1>(); s.mission = mission; s.calm = calm; mission.scenes = s; s.hero = Player(root, "정현우", "Sejin", "Rifle"); s.sejin = Player(root, "오세진", "ManOh", "Rifle"); s.first = Player(root, "예비군 하나", "ManAlly", "Rifle"); s.second = Player(root, "예비군 둘", "ManAlly", "Rifle");
            s.phone = HandPhone(s.hero);
        }

        static void BuildSejin()
        {
            var root = new GameObject("오세진").transform;
            root.SetPositionAndRotation(new Vector3(21.75f, 0, 27.55f), Quaternion.Euler(0, 14, 0));       // 문 옆 벽 앞. 형광등이 얼굴 앞쪽에서 비친다
            var body = Figure(root, "ManOh", "Rifle", 0);
            var stand = root.gameObject.AddComponent<CapsuleCollider>(); stand.radius = .26f; stand.height = 1.75f; stand.center = Vector3.up * .9f;
            var actor = root.gameObject.AddComponent<Actor>(); actor.figure = body.anim; actor.solid = stand;
            actor.path = new[] { new Vector3(20.3f, 0, 27.0f), new Vector3(20, 0, 25.2f), new Vector3(19.6f, 0, 22.2f), new Vector3(10, 0, 20), new Vector3(5, 0, 19) };
            mission.sejin = actor;
        }

        static void Enemy(Transform parent, GameBalance balance, EnemyKind kind, Vector3 position, float yaw, params Vector3[] patrol) => Foe(parent, balance, kind, "Soldier", "EnemyRifle", position, yaw, patrol);
        /// 판정이 달린 적 한 사람. patrol이 없으면 생각하는 코드는 부르는 쪽에서 단다
        internal static (Body body, Transform eyes, Transform muzzle) Foe(Transform parent, GameBalance balance, EnemyKind kind, string model, string rifle, Vector3 position, float yaw, Vector3[] patrol)
        {
            var root = new GameObject(balance.Get(kind).displayName) { layer = Layers.Enemy }.transform;
            root.SetParent(parent); root.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var health = root.gameObject.AddComponent<Health>();

            var body = Figure(root, model, rifle, Layers.Enemy);
            Transform figure = body.figure, gun = body.gun; var anim = body.anim;
            Transform Bone(string n) => body.Bone(n);
            Transform Node(Transform bone, string n, Vector3 at) => body.Node(bone, n, at);
            var muzzle = Node(gun, "총구", new Vector3(.105f, 1.485f, .470f + .43f));
            var eyes = Node(Bone("Head"), "눈", new Vector3(.02f, 1.635f, .15f));

            var headHit = Node(Bone("Head"), "머리 판정", new Vector3(.018f, 1.64f, .045f)).gameObject;
            headHit.AddComponent<SphereCollider>().radius = .155f;
            var zone = headHit.AddComponent<HitZone>(); zone.owner = health; zone.isHead = true;
            var chestHit = Node(Bone("Chest"), "몸통 판정", new Vector3(0, 1.18f, .01f)).gameObject;
            var box = chestHit.AddComponent<BoxCollider>(); box.size = new Vector3(.52f, .6f, .36f);
            chestHit.AddComponent<HitZone>().owner = health;
            foreach (var leg in new[] { anim.legR, anim.legL })
                foreach (var (from, to, radius) in new[] { (leg.upper, leg.lower, .10f), (leg.lower, leg.end, .085f) })
                {
                    var hit = Node(from, "다리 판정", figure.InverseTransformPoint((from.position + to.position) * .5f)); hit.rotation = Quaternion.FromToRotation(Vector3.up, to.position - from.position);
                    var c = hit.gameObject.AddComponent<CapsuleCollider>(); c.radius = radius; c.height = Vector3.Distance(from.position, to.position) + radius;
                    hit.gameObject.AddComponent<HitZone>().owner = health;
                }

            if (patrol == null) return (body, eyes, muzzle); var ai = root.gameObject.AddComponent<EnemyAI>();
            ai.balance = balance; ai.kind = kind; ai.figure = anim; ai.eyes = eyes; ai.muzzle = muzzle; ai.patrolPoints = patrol; return (body, eyes, muzzle);
        }

        // ---------------------------------------------------------------- 도구
        static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool collider, Vector3 euler = default, bool shadow = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = parent.gameObject.layer;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(euler); go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        internal static Material Mat(string name, Color color, float metallic = 0, float smoothness = .12f, Color emission = default)
        {
            if (materials.TryGetValue(name, out var m)) return m;
            m = Asset(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            SceneArt.Emit(m, emission);
            EditorUtility.SetDirty(m);
            return materials[name] = m;
        }

        internal static Material Sprite(string name) => materials.TryGetValue(name, out var m) ? m : materials[name] = Asset(name, "Sprites/Default");

        static Material Asset(string name, string shader)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
