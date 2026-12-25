using System;
using UnityEditor;
using UnityEngine;

namespace WayHome.War.EditorTools
{
    /// <summary>게임 전체(제목, 미션 1, 미션 2)를 담은 실행 파일을 만든다.</summary>
    static class WarBuild
    {
        const string BootPath = "Assets/Game/Scenes/Title.unity"; static readonly string[] Order = { BootPath, "Assets/Game/Scenes/Prototype.unity", BattleSceneBuilder.Path, PassSceneBuilder.Path, CitySceneBuilder.Path, BridgeSceneBuilder.Path, HomeSceneBuilder.Path };
        /// 편집기에서도 장면 사이를 오갈 수 있게, 빠진 장면이 있으면 목록을 채운다
        [InitializeOnLoadMethod] static void KeepList() { EditorApplication.delayCall += () => { if (EditorApplication.isPlayingOrWillChangePlaymode || !Array.TrueForAll(Order, System.IO.File.Exists)) return; var now = EditorBuildSettings.scenes; if (!Array.TrueForAll(Order, p => Array.Exists(now, s => s.path == p && s.enabled))) EditorBuildSettings.scenes = Array.ConvertAll(Order, s => new EditorBuildSettingsScene(s, true)); }; }
        /// 실행 파일이 맨 먼저 여는 빈 장면
        internal static void Boot()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BootPath) != null) return; var s = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single); var cam = new GameObject("카메라") { tag = "MainCamera" }.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.02f, .02f, .025f); cam.gameObject.AddComponent<AudioListener>(); new GameObject("시작").AddComponent<WayHome.Boot>(); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(s, BootPath);
        }
        public static void Build()
        {
            PlayerSettings.enableFrameTimingStats = true; PlayerSettings.productName = "귀가 The Way Home"; string to = Environment.GetEnvironmentVariable("WAR_OUT") ?? "Build/WayHome.exe"; Boot();
            var scenes = Order; EditorBuildSettings.scenes = Array.ConvertAll(scenes, s => new EditorBuildSettingsScene(s, true));
            var r = BuildPipeline.BuildPlayer(scenes, to, BuildTarget.StandaloneWindows64, BuildOptions.None); Debug.Log($"[전장] 실행 파일 {r.summary.result} {r.summary.totalSize / 1048576} MB, 오류 {r.summary.totalErrors}, {r.summary.totalTime}"); EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}

namespace WayHome.War.EditorTools
{
    /// 한 번 켠 편집기에서 필요한 것을 차례로 만든다: 환경 변수 WAR_DO = "crowd,forest,scene"
    static class WarAll
    {
        public static void Run()
        {
            string want = System.Environment.GetEnvironmentVariable("WAR_DO") ?? "crowd,forest,scene"; var clock = System.Diagnostics.Stopwatch.StartNew();
            if (want.Contains("yard")) WayHome.EditorTools.YardFix.Run(); if (want.Contains("letter")) { WayHome.EditorTools.LetterProps.Build(); UnityEngine.Debug.Log($"[전장] 편지 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("crowd")) { CrowdBaker.Bake(); UnityEngine.Debug.Log($"[전장] 병사 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("forest")) { ForestBaker.Bake(); UnityEngine.Debug.Log($"[전장] 숲 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("scene")) { BattleSceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 장면 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("pass")) { PassSceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 고갯마루 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("city")) { CitySceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 신도시 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("bridge")) { BridgeSceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 한강 다리 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("home")) { HomeSceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 우리 동네 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("van")) { CitySceneBuilder.AddVan(); UnityEngine.Debug.Log($"[전장] 피란 차 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("precise")) { WayHome.EditorTools.Precise.All("Assets/Game/Scenes/Prototype.unity", BattleSceneBuilder.Path, PassSceneBuilder.Path, CitySceneBuilder.Path, BridgeSceneBuilder.Path, HomeSceneBuilder.Path); UnityEngine.Debug.Log($"[전장] 총알의 모양 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("player")) WarBuild.Build();
        }
    }
}
