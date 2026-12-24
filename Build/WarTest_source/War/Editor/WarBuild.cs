using System;
using UnityEditor;
using UnityEngine;

namespace WayHome.War.EditorTools
{
    /// <summary>시험 전투만 담은 실행 파일을 만든다.</summary>
    static class WarBuild
    {
        public static void Build()
        {
            PlayerSettings.enableFrameTimingStats = true; PlayerSettings.productName = "귀가 - 1000 대 1000 시험"; string to = Environment.GetEnvironmentVariable("WAR_OUT") ?? "Build/WarTest.exe";
            var r = BuildPipeline.BuildPlayer(new[] { BattleSceneBuilder.Path }, to, BuildTarget.StandaloneWindows64, BuildOptions.None); Debug.Log($"[전장] 실행 파일 {r.summary.result} {r.summary.totalSize / 1048576} MB, 오류 {r.summary.totalErrors}, {r.summary.totalTime}"); EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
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
            if (want.Contains("crowd")) { CrowdBaker.Bake(); UnityEngine.Debug.Log($"[전장] 병사 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("forest")) { ForestBaker.Bake(); UnityEngine.Debug.Log($"[전장] 숲 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("scene")) { BattleSceneBuilder.Build(); UnityEngine.Debug.Log($"[전장] 장면 {clock.Elapsed.TotalSeconds:0} s"); } if (want.Contains("player")) WarBuild.Build();
        }
    }
}
