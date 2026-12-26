using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WayHome.EditorTools
{
    /// <summary>Blender 스크립트가 만든 모델과 텍스처를 장면에 놓는 도구. 재질은 전부 여기 표에서 만든다.</summary>
    static class SceneArt
    {
        const string Root = "Assets/Game/Art";
        const StaticEditorFlags Baked = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
        const StaticEditorFlags Unbaked = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        [NoAutoStaticsCleanup] static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        [NoAutoStaticsCleanup] static readonly Dictionary<string, Mesh> boxes = new Dictionary<string, Mesh>();
        const string BoxLibrary = Root + "/Generated/Boxes.asset";

        /// 이미 만든 장면에 물건을 더 넣을 때: 상자 모음을 지우지 않는다
        public static void Again() { materials.Clear(); }
        public static void Begin()
        {
            Directory.CreateDirectory(Root + "/Materials"); Directory.CreateDirectory(Root + "/Generated");
            AssetDatabase.Refresh();
            materials.Clear(); boxes.Clear();
            AssetDatabase.DeleteAsset(BoxLibrary);
        }

        // ------------------------------------------------------------ 재질
        static Color C(float r, float g, float b, float a = 1) => new Color(r, g, b, a);
        static Texture2D Tex(string name) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{name}.png"); return t != null ? t : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{name}.jpg"); }

        /// 모델 안의 재질 이름 → 실제 재질
        public static Material Get(string slot)
        {
            if (materials.TryGetValue(slot, out var m)) return m;
            switch (slot)
            {
                case "Plaster": m = World(slot, "Plaster", 3.2f, C(.96f, .94f, .86f), band: 1.12f, bandColor: C(.41f, .44f, .36f)); break;
                case "PlasterBurnt": m = World(slot, "Plaster", 3.2f, C(.72f, .68f, .60f), soot: .42f, splash: .8f); break;
                case "WoodPaint": m = World(slot, "Plaster", 3.2f, C(.62f, .60f, .50f), smooth: 1.3f); break;
                case "Ceiling": m = World(slot, "Plaster", 3.2f, C(1.05f, 1.08f, 1.15f), splash: 0, variation: .35f); m.SetColor("_Glow", Color.clear); break;
                case "Concrete": m = World(slot, "Concrete", 3f, Color.white, tintAll: 1); break;
                case "RoofGeo": m = World(slot, "Concrete", 3f, C(.62f, .62f, .60f), tintAll: 1, variation: .55f, dust: .35f); break;
                case "RoofCap": m = World(slot, "Concrete", 3f, C(.50f, .50f, .49f), tintAll: 1, variation: .5f); break;
                case "Rock": m = World(slot, "Concrete", 3f, C(.86f, .76f, .62f), tintAll: 1, variation: .6f, dust: .35f, splash: .1f); break;
                case "Granite": m = World(slot, "Concrete", 3f, C(.66f, .64f, .60f), tintAll: 1, variation: .75f, dust: .45f, splash: .25f); break;
                case "Block": m = World(slot, "Block", 1.6f, C(.90f, .90f, .86f), splash: .9f, variation: .45f); break;
                case "Rubble": m = World(slot, "Dirt", 4f, C(1.25f, 1.2f, 1.12f), tintAll: 1, splash: 0); break;
                case "RubbleBurnt": m = World(slot, "Dirt", 4f, C(.55f, .52f, .50f), tintAll: 1, splash: 0, soot: .5f); break;
                case "Wood": m = World(slot, "Wood", 1.2f, C(.92f, .90f, .86f), tintAll: 1, dust: .3f); break;
                case "WoodGreen": m = World(slot, "Wood", 1.2f, C(.50f, .66f, .42f), tintAll: 1, variation: .3f, splash: .25f); break;
                case "WoodDark": m = World(slot, "Wood", 1.2f, C(.42f, .34f, .28f), tintAll: 1); break;
                case "WoodBurnt": m = World(slot, "Wood", 1.2f, C(.12f, .11f, .10f), tintAll: 1, soot: .5f, splash: 0); break;
                case "MetalGreen": m = World(slot, "Metal", 2f, C(.47f, .48f, .34f), splash: 1.1f, variation: .3f); break;
                case "MetalGray": m = World(slot, "Metal", 2f, C(.62f, .66f, .64f), variation: .25f); break;
                case "MetalAlu": m = World(slot, "Metal", 2f, C(.95f, .96f, .98f), smooth: 1.2f, variation: .3f); break;
                case "MetalWhite": m = World(slot, "Metal", 2f, C(1.25f, 1.24f, 1.18f), variation: .2f); break;
                case "LampHousing": m = World(slot, "Metal", 2f, C(1.25f, 1.24f, 1.18f), variation: .2f); m.SetColor("_Glow", Color.clear); break;      // 켜진 형광등이 제 몸체를 비춘다
                case "MetalSheet": m = World(slot, "Metal", 2f, C(.55f, .62f, .60f), variation: .5f); m.SetFloat("_Cull", 0); break;
                case "MetalDrum": m = World(slot, "Metal", 2f, C(.22f, .32f, .36f), variation: .6f, splash: .7f); break;
                case "MetalRust": m = World(slot, "Metal", 2f, C(.50f, .33f, .23f), tintAll: 1, smooth: .6f, splash: 0); break;
                case "RoofBurnt": m = World(slot, "Metal", 2f, C(.34f, .29f, .27f), tintAll: 1, soot: .5f, smooth: .6f, splash: 0); break;
                case "Canvas": m = World(slot, "Canvas", .8f, C(.68f, .64f, .46f), tintAll: .6f, variation: .5f, dust: .35f, splash: 0); m.SetFloat("_Cull", 0); break;
                case "Mattress": m = World(slot, "Canvas", .8f, C(1.05f, 1f, .86f), variation: .5f, splash: 0, normal: .5f); break;
                case "Blanket": m = World(slot, "Canvas", .8f, C(.36f, .40f, .26f), tintAll: 1, variation: .3f, splash: 0, normal: .5f); break;
                case "OliveCloth": m = World(slot, "Canvas", .8f, C(.38f, .42f, .27f), tintAll: 1, splash: 0); break;
                case "Burlap": m = World(slot, "Burlap", .5f, C(1.02f, .98f, .90f), tintAll: 1, variation: .5f, splash: .45f, dust: .3f); break;
                case "Terrazzo": m = World(slot, "Terrazzo", 2f, C(.80f, .80f, .76f), tintAll: 1, variation: .55f, splash: 0, dust: .25f); break;
                case "Bark": m = World(slot, "Bark", 1f, C(1.2f, 1.1f, 1f), tintAll: 1, variation: .35f); break;
                case "Ground": m = GroundMaterial(); break;
                case "Leaf": m = Leaves(slot, C(.98f, .92f, .78f), .055f, 0); break;
                case "LeafFar": m = Leaves("Leaf", C(.74f, .70f, .60f), .055f, 0, slot); break;
                case "GrassCard": m = Leaves(slot, C(1.0f, .93f, .80f), .05f, 1); break;
                case "Glass": m = Glass(); break;
                case "GlassDark": m = Flat(slot, C(.012f, .016f, .018f), 0, .93f); break;
                case "GlassLamp": m = Flat(slot, C(.45f, .45f, .42f), .2f, .92f); break;
                case "GlassRed": m = Flat(slot, C(.22f, .015f, .010f), 0, .85f); break;
                case "Rubber": m = Flat(slot, C(.020f, .019f, .018f), 0, .24f); break;
                case "Dark": m = Flat(slot, C(.028f, .028f, .029f), .2f, .34f); break;
                case "SignWhite": m = Flat(slot, C(.60f, .59f, .54f), 0, .42f); break;
                case "SignBlack": m = Flat(slot, C(.020f, .020f, .020f), 0, .4f); break;
                case "SignRed": m = Flat(slot, C(.42f, .030f, .022f), 0, .42f); break;
                case "SignGreen": m = Flat(slot, C(.035f, .12f, .060f), 0, .42f); break;
                case "SignYellow": m = Flat(slot, C(.56f, .39f, .06f), 0, .35f); break;
                case "Paper": m = Flat(slot, C(.58f, .56f, .48f), 0, .12f); break;
                case "TargetPaper": m = Flat(slot, C(.50f, .45f, .34f), 0, .12f); break;
                case "Tube": m = Flat(slot, C(.68f, .68f, .65f), 0, .6f); break;
                case "TubeLit": m = Flat(slot, C(.80f, .82f, .82f), 0, .6f, C(3.2f, 3.6f, 3.8f)); break;
                case "PhoneGlow": m = Flat(slot, C(.02f, .02f, .02f), 0, .9f, C(1.5f, 1.75f, 2.0f)); break;
                case "Notice": m = Flat(slot, Color.white, 0, .12f); m.SetTexture("_BaseMap", Tex("Notice_Color")); break;
                case "CityWall": m = City(slot, "Plaster", 3.2f, C(1.06f, 1.06f, 1.05f), tintAll: .72f, streak: .34f, variation: .20f); break;
                case "CityStone": m = City(slot, "Terrazzo", 2f, C(1f, 1f, 1f), tintAll: 1, streak: .4f, smooth: .8f); break;
                case "CityConcrete": m = City(slot, "Concrete", 3f, C(1f, 1f, 1f), tintAll: 1, streak: .5f); break;
                case "CityMetal": m = City(slot, "Metal", 2f, C(1.1f, 1.1f, 1.1f), tintAll: 1, streak: .25f, metal: .35f, variation: .2f); break;
                case "CityPaver": m = City(slot, "Paver", 1.6f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: .12f, variation: .45f); break;
                case "CityBrick": m = City(slot, "Brick", 1.2f, C(1f, 1f, 1f), tintAll: 1, streak: .45f, dust: .15f, variation: .28f, splash: .5f); break;
                case "HomeRoad": m = City(slot, "Asphalt", 4f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: .10f, variation: .45f, splash: 0); break;
                case "HomeLane": m = City(slot, "Concrete", 3f, C(.92f, .90f, .86f), tintAll: 1, streak: 0, dust: .25f, variation: .55f, splash: 0); break;
                case "HomeGrass": m = City(slot, "Grass", 3f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: 0, variation: .55f, splash: 0); break;
                case "HomeWood": m = City(slot, "Wood", 1.2f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: .06f, variation: .25f, splash: 0); break;
                case "HomeFloor": m = City(slot, "Wood", 1.5f, C(1.5f, 1.25f, .82f), tintAll: 1, streak: 0, dust: 0, variation: .12f, smooth: 2.4f, splash: 0, normal: .25f); break;
                case "HomePaper": m = City(slot, "Paper", 1.1f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: 0, variation: .05f, splash: 0, normal: .5f); break;
                case "HomeSoft": m = City(slot, "Plain", .5f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: 0, variation: .10f, smooth: .5f, splash: 0, normal: 1f); m.SetFloat("_Cull", 0); break;
                case "HomePaint": m = City(slot, "Plain", 1f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: .03f, variation: .08f, smooth: 2.2f, splash: 0, normal: .5f); break;
                case "HomeCloth": m = City(slot, "Canvas", .8f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: 0, variation: .2f, splash: 0, normal: .6f); m.SetFloat("_Cull", 0); break;
                case "HomeSigns": m = Flat(slot, Color.white, 0, .22f); m.SetTexture("_BaseMap", Tex("HomeSigns_Color")); break;
                case "Nothing": m = New(slot, "Universal Render Pipeline/Unlit"); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetColor("_BaseColor", Color.clear); m.renderQueue = 2450; break;      // 그리지 않는 재질: 벗어 둔 장구
                case "HomePhoto": m = Flat(slot, Color.white, 0, .55f); m.SetTexture("_BaseMap", Tex("FamilyPhoto_Color")); break;
                case "ArcadeRoof": m = Flat(slot, C(.46f, .50f, .48f), 0, .5f, C(.30f, .33f, .31f)); m.SetFloat("_Cull", 0); break;
                case "WindowDay": m = Flat(slot, C(.1f, .1f, .1f), 0, .9f, C(5.2f, 5.0f, 4.6f)); break;
                case "River": m = Flat(slot, C(.035f, .050f, .055f), 0, .93f); break;
                case "Hair": m = Flat(slot, Color.white, 0, .30f); m.SetTexture("_BaseMap", Tex("Hair_Color")); m.SetTexture("_BumpMap", Tex("Hair_Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BaseMap", Vector2.one / .16f); break;
                case "Apron": m = Flat(slot, C(.42f, .40f, .33f), 0, .12f); m.SetTexture("_BumpMap", Tex("Canvas_Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BaseMap", Vector2.one / .5f); break;
                case "Marks": m = City(slot, "Marks", 1f, C(1f, 1f, 1f), tintAll: 1, streak: 0, dust: .1f, variation: .25f, smooth: .3f, metal: 0); m.SetTexture("_NormalMap", null); m.SetTexture("_MaskMap", Tex("Plaster_Mask")); m.SetFloat("_Cutoff", .42f); m.SetFloat("_Bias", -1); m.SetFloat("_Splash", 0); break;
                case "Rooms": m = City(slot, "Rooms", 1f, Color.white, 0, 0, 0, 0, 1, 0, 0, 0); m.SetTexture("_NormalMap", null); m.SetFloat("_Rooms", 1f); break;
                case "RoomsLit": m = Flat(slot, C(.02f, .02f, .02f), 0, .9f, C(2.6f, 2.0f, 1.25f)); m.SetTexture("_EmissionMap", Tex("Rooms_Color")); break;
                case "LampLit": m = Flat(slot, C(.8f, .8f, .8f), 0, .5f, C(9f, 7.4f, 5.2f)); break;
                case "Signs": m = Flat(slot, Color.white, 0, .30f); m.SetTexture("_BaseMap", Tex("Signs_Color")); break;
                case "CarPaint": case "CarPaint0": m = City(slot, "Metal", 2f, C(1.35f, 1.35f, 1.34f), tintAll: 1, streak: 0, dust: .55f, variation: .12f, smooth: 1.5f, metal: 0, splash: .55f, normal: .25f); break;
                case "CarPaint1": m = City(slot, "Metal", 2f, C(.045f, .047f, .052f), tintAll: 1, streak: 0, dust: .5f, variation: .1f, smooth: 1.6f, metal: 0, splash: .55f, normal: .2f); break;
                case "CarPaint2": m = City(slot, "Metal", 2f, C(.62f, .64f, .66f), tintAll: 1, streak: 0, dust: .5f, variation: .12f, smooth: 1.5f, metal: .5f, splash: .55f, normal: .25f); break;
                case "CarPaint3": m = City(slot, "Metal", 2f, C(.07f, .12f, .26f), tintAll: 1, streak: 0, dust: .5f, variation: .12f, smooth: 1.5f, metal: .1f, splash: .55f, normal: .25f); break;
                case "CarPaint4": m = City(slot, "Metal", 2f, C(.42f, .05f, .04f), tintAll: 1, streak: 0, dust: .5f, variation: .12f, smooth: 1.5f, metal: .1f, splash: .55f, normal: .25f); break;
                case "BusBlue": m = City(slot, "Metal", 2f, C(.06f, .20f, .46f), tintAll: 1, streak: .2f, dust: .5f, variation: .12f, smooth: 1.3f, metal: 0, splash: .7f, normal: .3f); break;
                case "BusGreen": m = City(slot, "Metal", 2f, C(.10f, .34f, .16f), tintAll: 1, streak: .2f, dust: .5f, variation: .12f, smooth: 1.3f, metal: 0, splash: .7f, normal: .3f); break;
                case "CarBurnt": m = City(slot, "Metal", 2f, C(.40f, .25f, .17f), tintAll: 1, streak: .5f, dust: .3f, variation: .8f, smooth: .5f, metal: .2f, splash: .3f, soot: .55f); break;
                case "LeafGinkgo": m = Leaves("Leaf", C(2.6f, 1.75f, .42f), .06f, 0, slot); break;
                case "LeafGinkgoFar": m = Leaves("Leaf", C(2.2f, 1.45f, .34f), .06f, 0, slot); break;
                case "Rope": m = Flat(slot, C(.30f, .25f, .16f), 0, .1f); break;
                case "PhoneBody": m = Flat(slot, C(.022f, .023f, .026f), .4f, .62f); break;
                case "PhoneGlass": m = Flat(slot, C(.004f, .004f, .005f), 0, .95f); break;
                case "LedGreen": m = Flat(slot, C(.05f, .4f, .12f), 0, .5f, C(.1f, 1.6f, .35f)); break;
                case "Skin": case "Rifle": case "Arms": case "Soldier": case "Sejin": case "EnemyRifle": case "Sniper": case "MachineGun": case "Launcher": case "TankA": case "TankB": case "Apc": case "Howitzer": case "Track": m = Baked1(slot); break;
                case "Gear": m = Baked1(slot); break;
                case var man when ArtImporter.Person(man): m = Baked1(slot, slot.StartsWith("ManFoe") ? "Soldier" : slot == "ManMom" || slot.EndsWith("Home") ? "Home" : "Sejin"); break;
                default: Debug.LogWarning($"표에 없는 재질: {slot}"); m = Flat(slot, C(.5f, 0, .5f), 0, .2f); break;
            }
            EditorUtility.SetDirty(m);
            return materials[slot] = m;
        }

        static Material New(string slot, string shader)
        {
            string path = $"{Root}/Materials/{slot}.mat";
            var s = Shader.Find(shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
            m.shader = s; m.enableInstancing = true;
            return m;
        }

        static Material World(string slot, string set, float meters, Color tint, float tintAll = 0, float band = 0, Color bandColor = default, float splash = .45f, float dust = .2f,
            float soot = 0, float variation = .3f, float smooth = 1, float normal = 1)
        {
            var m = New(slot, "WayHome/World");
            m.SetTexture("_BaseMap", Tex(set + "_Color")); m.SetTexture("_NormalMap", Tex(set + "_Normal")); m.SetTexture("_MaskMap", Tex(set + "_Mask"));
            m.SetFloat("_Meters", meters); m.SetColor("_Tint", tint); m.SetFloat("_TintAll", tintAll); m.SetFloat("_BandHeight", band); m.SetColor("_BandColor", bandColor);
            m.SetFloat("_Splash", splash); m.SetFloat("_Dust", dust); m.SetFloat("_Soot", soot); m.SetFloat("_Variation", variation); m.SetFloat("_Smooth", smooth); m.SetFloat("_NormalScale", normal);
            return m;
        }

        /// 시가지 재질: 꼭짓점 색으로 칠을 바꾼다
        static Material City(string slot, string set, float meters, Color tint, float tintAll = 0, float streak = .5f, float dust = .2f, float variation = .3f, float smooth = 1, float metal = 1, float splash = .5f, float normal = 1, float soot = 0)
        {
            var m = World(slot, set, meters, tint, tintAll, 0, default, splash, dust, soot, variation, smooth, normal); m.shader = Shader.Find("WayHome/City"); m.SetFloat("_Streak", streak); m.SetFloat("_Metal", metal); m.SetFloat("_Cutoff", 0); m.SetFloat("_Bias", 0); return m;
        }

        static Material GroundMaterial()
        {
            var m = New("Ground", "WayHome/Ground");
            m.SetTexture("_BaseMap", Tex("Dirt_Color")); m.SetTexture("_DirtNormal", Tex("Dirt_Normal")); m.SetTexture("_DirtMask", Tex("Dirt_Mask"));
            m.SetTexture("_GrassMap", Tex("Grass_Color")); m.SetTexture("_GrassNormal", Tex("Grass_Normal")); m.SetTexture("_GrassMask", Tex("Grass_Mask"));
            m.SetTexture("_RoadMap", Tex("Asphalt_Color")); m.SetTexture("_RoadNormal", Tex("Asphalt_Normal")); m.SetTexture("_RoadMask", Tex("Asphalt_Mask"));
            m.SetTexture("_Control", Tex("Ground_Control"));
            return m;
        }

        static Material Leaves(string set, Color tint, float wind, float rooted, string slot = null)
        {
            var m = New(slot ?? set, "WayHome/Foliage");
            m.SetTexture("_BaseMap", Tex(set + "_Color")); m.SetTexture("_NormalMap", Tex(set + "_Normal"));
            m.SetColor("_Tint", tint); m.SetFloat("_Wind", wind); m.SetFloat("_Rooted", rooted);
            return m;
        }

        /// 표의 색은 실제 반사율(선형 값)이라 감마로 바꿔 넣는다
        static Material Flat(string slot, Color color, float metallic, float smoothness, Color glow = default)
        {
            var m = New(slot, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color.gamma); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothness);
            Emit(m, glow);
            return m;
        }

        /// 스스로 내는 빛. 이 버전의 URP는 RealtimeDirectEmission 표시가 있어야 켠다. 색만 정하면 까맣게 나온다
        public static void Emit(Material m, Color glow)
        {
            bool on = glow.maxColorComponent > 0f;
            m.SetColor("_EmissionColor", glow); m.globalIlluminationFlags = on ? MaterialGlobalIlluminationFlags.RealtimeDirectEmission : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (on) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
        }

        /// 전용 텍스처를 구운 모델 (총, 팔, 병사)
        static Material Baked1(string slot, string detail = null)
        {
            string fine = detail ?? slot;
            var m = New(slot, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", Tex(slot + "_Color")); m.SetTexture("_BumpMap", Tex(slot == "ManMom" ? "ManMom_Normal" : fine + "_Normal"));
            m.SetTexture("_MetallicGlossMap", Tex(fine + "_Mask")); m.SetTexture("_OcclusionMap", Tex(fine + "_Mask"));
            m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_OCCLUSIONMAP");
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 1); m.SetFloat("_OcclusionStrength", 1);
            // 아주 약하게 밝힌다. 손에 든 것은 어두운 실내에서도 윤곽이 보이고, 세진은 방에서 되비친 빛을 받은 듯 그늘이 풀린다
            Color faint = slot switch { "Rifle" or "Arms" or "Sniper" or "MachineGun" or "Launcher" => C(.085f, .085f, .095f), "Sejin" => C(.13f, .135f, .13f), "Gear" => C(.06f, .06f, .06f), _ => detail is "Sejin" or "Home" ? C(.10f, .105f, .10f) : Color.black };
            m.SetTexture("_EmissionMap", faint.maxColorComponent > 0f ? Tex(slot + "_Color") : null); Emit(m, faint);
            if (slot is "Soldier" or "Sejin" or "Gear" || detail != null)                       // 거친 천이 젖은 듯 번들거리지 않게 햇빛 반사점을 끈다
            {
                m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetColor("_BaseColor", new Color(1.12f, 1.12f, 1.12f));
            }
            return m;
        }

        /// 움직이는 그림을 쓰는 입자 재질
        public static Material Particle(string name, string texture, float glow, float add, float soft)
        {
            if (materials.TryGetValue(name, out var m)) return m;
            m = New(name, "WayHome/Particle"); m.SetTexture("_BaseMap", Tex(texture)); m.SetFloat("_Glow", glow); m.SetFloat("_Add", add); m.SetFloat("_Soft", soft);
            EditorUtility.SetDirty(m);
            return materials[name] = m;
        }

        static Material Glass()
        {
            var m = New("Glass", "Universal Render Pipeline/Lit");
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent"); m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            m.SetColor("_BaseColor", C(.42f, .46f, .45f, .22f)); m.SetFloat("_Smoothness", .94f);
            return m;
        }

        // ------------------------------------------------------------ 배치
        /// 모델을 놓는다. 충돌체는 만들지 않는다.
        /// <summary>쏘면 터지는 드럼통의 붉은 칠</summary>
        public static Material Oil() => World("OilRed", "Metal", 2f, C(.46f, .055f, .035f), variation: .55f, splash: .6f);
        public static GameObject Place(string model, Transform parent, Vector3 position, float yaw = 0, float scale = 1, bool fixedInPlace = true)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Models/{model}.fbx");
            if (asset == null) { Debug.LogError($"모델이 없습니다: {model}"); return new GameObject(model); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0, yaw, 0) * go.transform.localRotation; go.transform.localScale *= scale;
            Dress(go, model, fixedInPlace);
            return go;
        }

        static void Dress(GameObject go, string model, bool fixedInPlace)
        {
            bool probes = ArtImporter.NoLightmap(model) && !model.StartsWith("Ground");
            foreach (var any in go.GetComponentsInChildren<Renderer>()) any.sharedMaterials = any.sharedMaterials.Select(m => Get(model == "BarracksWhole" && m.name == "MetalWhite" ? "LampHousing" : m.name)).ToArray();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (!fixedInPlace) continue;
                bool far = r.name.EndsWith("_LOD1");
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, probes || far ? Unbaked : Baked);
                r.receiveGI = probes || far ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            }
            var lod = go.GetComponent<LODGroup>();
            if (lod == null) return;
            var l = lod.GetLODs(); l[0].screenRelativeTransitionHeight = .16f; if (l.Length > 1) l[1].screenRelativeTransitionHeight = .008f;
            lod.SetLODs(l);
        }

        public static Transform Tree(string model, Transform parent, Vector3 position, float yaw, float scale, bool solid)
        {
            var go = Place(model, parent, position, yaw, scale);
            var part = go.GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name.Substring(r.name.LastIndexOf('_') + 1));
            var lod = go.AddComponent<LODGroup>();
            lod.fadeMode = LODFadeMode.CrossFade; lod.animateCrossFading = true;
            lod.SetLODs(new[] { new LOD(.22f, new Renderer[] { part["wood"], part["leaf"] }), new LOD(.012f, new Renderer[] { part["wood"], part["far"] }) });
            part["far"].sharedMaterial = Get("LeafFar");             // 멀리서는 잎이 허옇게 뜨지 않게 더 어두운 재질
            lod.RecalculateBounds();
            if (solid)
            {
                var c = new GameObject("줄기 판정").AddComponent<CapsuleCollider>();
                c.transform.SetParent(parent, false); c.transform.localPosition = position + Vector3.up * 1.5f * scale; c.radius = .19f * scale; c.height = 3.4f * scale;
            }
            return go.transform;
        }

        /// 이야기에 따라 켜고 끄는 물건: 굽지 않고 주변 탐침의 빛을 받는다. anchor를 주면 그 자리의 빛을 쓴다.
        public static GameObject Loose(GameObject root, Transform anchor = null)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                r.receiveGI = ReceiveGI.LightProbes; if (anchor != null) r.probeAnchor = anchor;
            }
            return root;
        }

        /// 보이지 않는 충돌 상자
        public static GameObject Solid(string name, Transform parent, Vector3 position, Vector3 size, float yaw = 0, float pitch = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// 모서리를 깎고 실제 크기(m) UV를 가진 상자
        public static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size, string material, bool solid = true, float bevel = .012f, float yaw = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, bevel);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Get(material);
            GameObjectUtility.SetStaticEditorFlags(go, Baked);
            if (solid) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// 담: 몸통, 기둥, 덮개, 철조망
        public static void Wall(string name, Transform parent, Vector3 a, Vector3 b, float height, float thick, string material, bool coil = false, float pillarEvery = 4f)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false);
            Vector3 d = b - a; float length = d.magnitude; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - 90;
            root.localPosition = (a + b) / 2; root.localRotation = Quaternion.Euler(0, yaw, 0);
            // 길면 나눠서 빛을 고르게 굽는다
            int parts = Mathf.CeilToInt(length / 24f);
            for (int i = 0; i < parts; i++)
                Block("담 몸통", root, new Vector3(-length / 2 + length / parts * (i + .5f), height / 2, 0), new Vector3(length / parts, height, thick), material, false, .004f);
            root.gameObject.AddComponent<BoxCollider>().size = new Vector3(length, height, thick);
            root.GetComponent<BoxCollider>().center = Vector3.up * height / 2;
            for (int i = 0; i < parts; i++)
                Block("담 덮개", root, new Vector3(-length / 2 + length / parts * (i + .5f), height + .04f, 0), new Vector3(length / parts - .01f, .09f, thick + .12f), "Concrete", false, .015f);
            if (pillarEvery > 0)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(length / pillarEvery));
                for (int i = 0; i <= n; i++) Block("담 기둥", root, new Vector3(-length / 2 + length * i / n, height / 2 + .01f, 0), new Vector3(.34f, height + .02f, thick + .10f), "Concrete", false, .014f);
            }
            if (!coil) return;
            int coils = Mathf.RoundToInt(length / 4f);
            for (int i = 0; i < coils; i++)
            {
                var c = Place("Coil", root, new Vector3(-length / 2 + length * (i + .5f) / coils, height + .08f, 0));
                var s = c.transform.localScale; c.transform.localScale = new Vector3(s.x * length / coils / 4f, s.y, s.z);
                FadeAway(c, .035f);
                foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// 화면에서 차지하는 높이가 cull보다 작아지면 그리지 않는다
        public static void FadeAway(GameObject go, float cull)
        {
            var lod = go.AddComponent<LODGroup>(); lod.fadeMode = LODFadeMode.CrossFade; lod.animateCrossFading = true;
            lod.SetLODs(new[] { new LOD(cull, go.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds();
        }

        static Mesh BoxMesh(Vector3 size, float bevel)
        {
            string key = $"{size.x:0.###}x{size.y:0.###}x{size.z:0.###}b{bevel:0.###}";
            if (boxes.TryGetValue(key, out var m)) return m;
            Vector3 h = size / 2; float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .5f);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 Axis(int d) => d == 0 ? Vector3.right : d == 1 ? Vector3.up : Vector3.forward;
            // 면 d의 안쪽 꼭짓점: 다른 두 축은 모서리만큼 들여놓는다
            Vector3 P(int d, Vector3 s) { var p = Vector3.Scale(s, h - Vector3.one * b); p[d] = s[d] * h[d]; return p; }
            Vector2 UV(int d, Vector3 p) => d == 0 ? new Vector2(p.z, p.y) : d == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            void Face(int uvAxis, params (int d, Vector3 s)[] c)
            {
                int i0 = v.Count; Vector3 mean = Vector3.zero;
                foreach (var (d, s) in c) { var p = P(d, s); v.Add(p); n.Add(Axis(d) * s[d]); uv.Add(UV(uvAxis, p) + new Vector2(h.x + h.z, h.y)); mean += n[n.Count - 1]; }
                bool flip = Vector3.Dot(Vector3.Cross(v[i0 + 1] - v[i0], v[i0 + 2] - v[i0]), mean) < 0;
                for (int k = 2; k < c.Length; k++) { t.Add(i0); t.Add(i0 + (flip ? k : k - 1)); t.Add(i0 + (flip ? k - 1 : k)); }
            }
            Vector3 S(int a, float x, int bb, float y, int cc, float z) { var s = Vector3.zero; s[a] = x; s[bb] = y; s[cc] = z; return s; }
            for (int d = 0; d < 3; d++)
            {
                int a = (d + 1) % 3, c = (d + 2) % 3;
                foreach (float s in new[] { -1f, 1f }) Face(d, (d, S(d, s, a, -1, c, -1)), (d, S(d, s, a, 1, c, -1)), (d, S(d, s, a, 1, c, 1)), (d, S(d, s, a, -1, c, 1)));
                foreach (float s in new[] { -1f, 1f })
                    foreach (float q in new[] { -1f, 1f })          // 축 c를 따라가는 모서리: 면 d와 면 a 사이
                        Face(d, (d, S(d, s, a, q, c, -1)), (d, S(d, s, a, q, c, 1)), (a, S(d, s, a, q, c, 1)), (a, S(d, s, a, q, c, -1)));
            }
            foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) { var s = new Vector3(x, y, z); Face(0, (0, s), (1, s), (2, s)); }
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(m);
            if (!File.Exists(BoxLibrary)) AssetDatabase.CreateAsset(m, BoxLibrary); else AssetDatabase.AddObjectToAsset(m, BoxLibrary);
            return boxes[key] = m;
        }

        // ------------------------------------------------------------ 지형과 숲
        [System.Serializable] class Scatter { public Spot[] trees; }
        [System.Serializable] class Spot { public string model; public float x, y, z, yaw, scale; }

        public static void Nature(Transform parent)
        {
            var ground = new GameObject("땅 모양").transform; ground.SetParent(parent, false);
            Place("GroundInner", ground, Vector3.zero);
            var outer = Place("GroundOuter", ground, Vector3.zero);
            foreach (var r in outer.GetComponentsInChildren<MeshRenderer>()) { r.receiveGI = ReceiveGI.LightProbes; GameObjectUtility.SetStaticEditorFlags(r.gameObject, Unbaked | StaticEditorFlags.ContributeGI); }
            Place("Stones", ground, Vector3.zero);
            Place("Wires", ground, Vector3.zero);

            var grass = Place("GrassField", ground, Vector3.zero);
            foreach (Transform c in grass.transform)
            {
                c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                FadeAway(c.gameObject, .16f);
            }
            var forest = new GameObject("숲").transform; forest.SetParent(parent, false);
            var data = JsonUtility.FromJson<Scatter>(File.ReadAllText($"{Root}/Models/scatter.json"));
            foreach (var t in data.trees) Tree(t.model, forest, new Vector3(t.x, t.y, t.z), t.yaw, t.scale, Mathf.Abs(t.x) < 33 && t.z > 90);
        }

        // ------------------------------------------------------------ 빛
        public static void Probes(Transform parent)
        {
            var p = new List<Vector3>();
            for (float z = -8; z <= 118; z += 5)
                for (float x = -31; x <= 31; x += 5.2f)
                    foreach (float y in new[] { .35f, 1.7f, 4.5f }) p.Add(new Vector3(x, y + Mathf.Max(0, z - 111) * .55f, z));
            // 막사 안은 촘촘하게
            for (float z = 27; z <= 45; z += 2.25f)
                for (float x = 14.8f; x <= 25.2f; x += 2.08f)
                    foreach (float y in new[] { .3f, 1.5f, 2.6f }) p.Add(new Vector3(x, y, z));
            var g = new GameObject("빛 탐침").AddComponent<LightProbeGroup>();
            g.transform.SetParent(parent, false); g.probePositions = p.ToArray();

            var room = new GameObject("막사 반사").AddComponent<ReflectionProbe>();
            room.transform.SetParent(parent, false); room.transform.position = new Vector3(20, 1.5f, 36);
            room.size = new Vector3(11.7f, 3f, 19.7f); room.boxProjection = true; room.resolution = 128; room.mode = ReflectionProbeMode.Baked; room.importance = 2; room.blendDistance = .4f;
        }

        public static bool Bake(string scenePath)
        {
            string path = Path.ChangeExtension(scenePath, null) + "Lighting.lighting";
            AssetDatabase.DeleteAsset(path);
            var s = new LightingSettings
            {
                bakedGI = true, mixedBakeMode = MixedLightingMode.Shadowmask,
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU, lightmapResolution = 9, lightmapPadding = 2, lightmapMaxSize = 2048,
                directionalityMode = LightmapsMode.CombinedDirectional, directSampleCount = 16, indirectSampleCount = 192, environmentSampleCount = 192, maxBounces = 3,
                filteringMode = LightingSettings.FilterMode.Auto, lightProbeSampleCountMultiplier = 2, ao = false
            };
            AssetDatabase.CreateAsset(s, path);
            Lightmapping.lightingSettings = s;
            return Lightmapping.Bake();
        }
    }
}
