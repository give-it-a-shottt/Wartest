using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace WayHome.EditorTools
{
    /// <summary>
    /// 실행 파일을 만들 때 이 게임이 쓰지 않는 셰이더 조합을 뺀다.
    /// 화면은 그대로이고 빌드 시간과 용량만 준다. PC 품질(Forward+, 그림자 4단계, 방향성 라이트맵) 기준이다.
    /// </summary>
    class ShaderTrim : IPreprocessShaders
    {
        // 켜질 일이 없는 기능
        static readonly string[] Never =
        {
            "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_SCREEN", "EVALUATE_SH_MIXED", "EVALUATE_SH_VERTEX",
            "LIGHTMAP_SHADOW_MIXING", "FOG_LINEAR", "FOG_EXP", "_FOG_VOLUMETRIC", "_VOLUMETRIC_FOG",
            "PROBE_VOLUMES_L1", "PROBE_VOLUMES_L2", "_LIGHT_FALLOFF_QUADRATIC", "_EXPOSURE", "_LIGHT_COOKIES",
            "DYNAMICLIGHTMAP_ON", "_ADDITIONAL_LIGHTS_VERTEX"
        };

        // 언제나 켜져 있는 기능
        static readonly string[] Always =
        {
            "_CLUSTER_LIGHT_LOOP", "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS",
            "_LIGHT_LAYERS"
        };

        public int callbackOrder => 100;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            // 유니티 지형의 풀·나무 셰이더. 이 게임은 지형 기능을 쓰지 않는다.
            if (shader.name.StartsWith("Hidden/TerrainEngine/Details")) { data.Clear(); return; }
            if (!shader.name.StartsWith("WayHome/") && !shader.name.StartsWith("Universal Render Pipeline/")) return;

            var names = shader.keywordSpace.keywordNames;
            var never = Never.Where(names.Contains).Select(n => new ShaderKeyword(shader, n)).ToArray();
            var always = snippet.passName == "ForwardLit" && snippet.shaderType == ShaderType.Fragment
                ? Always.Where(names.Contains).Select(n => new ShaderKeyword(shader, n)).ToArray()
                : new ShaderKeyword[0];
            bool maps = names.Contains("LIGHTMAP_ON") && names.Contains("DIRLIGHTMAP_COMBINED");
            var map = maps ? new ShaderKeyword(shader, "LIGHTMAP_ON") : default;
            var directional = maps ? new ShaderKeyword(shader, "DIRLIGHTMAP_COMBINED") : default;

            int before = data.Count;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                var set = data[i].shaderKeywordSet;
                if (never.Any(set.IsEnabled) || always.Any(k => !set.IsEnabled(k)) || maps && set.IsEnabled(map) != set.IsEnabled(directional))
                    data.RemoveAt(i);
            }
            if (before > 64) Debug.Log($"[ShaderTrim] {shader.name} {snippet.passName} {snippet.shaderType}: {before} -> {data.Count}");
        }
    }
}
