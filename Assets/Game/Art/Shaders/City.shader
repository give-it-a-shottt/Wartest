// 시가지의 벽, 길, 칠. 꼭짓점 색으로 칠을 바꾸고(RGB), 그을음과 때를 더한다(1 - A)
Shader "WayHome/City"
{
    Properties
    {
        [MainTexture] _BaseMap ("색 (A 칠한 곳)", 2D) = "white" {}
        [Normal] _NormalMap ("법선", 2D) = "bump" {}
        _MaskMap ("금속 가림 높이 매끄러움", 2D) = "white" {}
        [MainColor] _Tint ("칠 색", Color) = (1,1,1,1)
        _TintAll ("칠하지 않은 곳에도 색 적용", Range(0,1)) = 0
        _Meters ("텍스처 한 장의 크기 (m)", Float) = 2
        _NormalScale ("요철", Range(0,2)) = 1
        _Smooth ("매끄러움 배율", Range(0,2)) = 1
        _Metal ("금속 배율", Range(0,1)) = 1
        _Variation ("큰 얼룩", Range(0,1)) = .25
        _BandHeight ("아래쪽 띠 높이 (m)", Float) = 0
        _BandColor ("아래쪽 띠 색", Color) = (.3,.35,.28,1)
        _Splash ("바닥에서 튄 흙 높이 (m)", Float) = .5
        _SplashColor ("흙 색", Color) = (.19,.155,.11,1)
        _Dust ("윗면 먼지", Range(0,1)) = .2
        _Soot ("그을음", Range(0,1)) = 0
        [HDR] _Glow ("발광", Color) = (0,0,0,1)
        _Cutoff ("투명도로 오려 내기", Range(0,1)) = 0
        _Streak ("빗물 자국", Range(0,1)) = .5
        _Bias ("앞으로 당기기", Float) = 0
        _Rooms ("창 안의 방 그림", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("그리는 면", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] Offset [_Bias], [_Bias]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _EXPOSURE
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #include "CityInput.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "CityInput.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull] Offset [_Bias], [_Bias]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "CityInput.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull] Offset [_Bias], [_Bias]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragNormals
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "CityInput.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertMeta
            #pragma fragment FragMeta
            #include "CityInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaV { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; float4 c : COLOR; };
            Varyings VertMeta(MetaV v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = UnityMetaVertexPosition(v.p.xyz, v.uv1, v.uv2);
                o.uv = v.uv; o.positionWS = TransformObjectToWorld(v.p.xyz); o.normalWS = TransformObjectToWorldNormal(v.n); o.tangentWS = float4(1, 0, 0, 1); o.extra = v.c;
                return o;
            }
            half4 FragMeta(Varyings i) : SV_Target
            {
                Skin s; Surface(i, true, s);
                UnityMetaInput m = (UnityMetaInput)0; m.Albedo = s.albedo; m.Emission = s.emission;
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
