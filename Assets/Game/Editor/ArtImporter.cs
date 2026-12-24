using System.IO;
using UnityEditor;
using UnityEngine;

namespace WayHome.EditorTools
{
    /// <summary>Art 폴더에 들어온 텍스처와 모델의 불러오기 설정. Blender 스크립트가 만든 파일 이름 규칙을 따른다.</summary>
    class ArtImporter : AssetPostprocessor
    {
        const string Root = "Assets/Game/Art/";
        string Name => Path.GetFileNameWithoutExtension(assetPath);
        bool Mine => assetPath.StartsWith(Root);
        public override uint GetVersion() => 6;

        void OnPreprocessTexture()
        {
            if (!Mine) return;
            var t = (TextureImporter)assetImporter;
            bool close = Name.StartsWith("Rifle") || Name.StartsWith("Arms");       // 나머지 무기와 전차는 2048로 구웠다
            t.maxTextureSize = close || Name is "DuskSky" or "Soldier" or "Sejin_Color" || Name.StartsWith("Gear_") || Name.StartsWith("Man") && !Name.StartsWith("ManFoe") ? 4096 : 2048;
            t.anisoLevel = 8;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            if (Name.EndsWith("_Normal")) { t.textureType = TextureImporterType.NormalMap; return; }
            t.sRGBTexture = Name.EndsWith("_Color") || Name.StartsWith("Fx_");
            if (Name.StartsWith("Fx_")) t.wrapMode = TextureWrapMode.Clamp;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            if (Name == "Ground_Control" || Name == "DuskSky") t.wrapModeV = TextureWrapMode.Clamp;
            if (Name == "Ground_Control") t.wrapModeU = TextureWrapMode.Clamp;
            if (Name == "DuskSky") { t.mipmapEnabled = false; t.anisoLevel = 1; }
            if (Name == "Leaf_Color" || Name == "GrassCard_Color")
            {
                t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = .42f; t.wrapMode = TextureWrapMode.Clamp;
            }
        }

        void OnPreprocessModel()
        {
            if (!Mine) return;
            var m = (ModelImporter)assetImporter;
            bool rigged = Name is "Soldier" or "Sejin" || Person(Name), fingers = Name == "Arms";       // 팔에는 왼손이 탄창을 쥐는 손가락 모양이 들어 있다
            m.importAnimation = false; m.importCameras = false; m.importLights = false; m.importVisibility = false; m.importBlendShapes = fingers;
            m.animationType = ModelImporterAnimationType.None;
            if (fingers) m.importBlendShapeNormals = ModelImporterNormals.Calculate;
            if (rigged || fingers) { m.animationType = ModelImporterAnimationType.Generic; m.avatarSetup = ModelImporterAvatarSetup.NoAvatar; m.optimizeGameObjects = false; }
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk;
            m.isReadable = rigged;                                                       // 이야기 장면에서 입과 눈꺼풀의 모양을 실행 중에 만든다
            m.generateSecondaryUV = !rigged && !NoLightmap(Name);
            m.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
            m.secondaryUVMinLightmapResolution = 10; m.secondaryUVMinObjectScale = 1;
        }

        /// ManAlly, ManFoeA처럼 사람 모델인가
        internal static bool Person(string n) => n.Length > 3 && n.StartsWith("Man") && char.IsUpper(n[3]);
        /// 빛을 굽지 않고 탐침으로 받는 모델과, 이미 겹치지 않는 UV가 있는 땅
        internal static bool NoLightmap(string n) => n.StartsWith("Grass") || n.StartsWith("Pine") || n.StartsWith("Oak") || n.StartsWith("Ground") || n.StartsWith("Rifle") || n.StartsWith("Arms")
            || n is "RangeNumbers" or "Magazine" or "Phone" or "Bandage" or "PowerBank" or "Wires" or "Coil" or "Stones" or "EnemyRifle" or "Target" or "BarracksHurt" or "Radio" or "Backpack" or "Sniper" or "MachineGun" or "Launcher" or "TankA" or "TankB" or "Apc" or "Sedan" or "Suv" or "Van" or "Bus" or "Howitzer" or "Track";
    }
}
