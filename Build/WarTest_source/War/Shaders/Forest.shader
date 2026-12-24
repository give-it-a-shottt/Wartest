Shader "WayHome/Forest"
{
    // 먼 산의 나무: 진짜 나무를 옆에서 찍어 둔 그림을 카메라 쪽으로 세운다. 둥근 나무처럼 해를 받는다.
    Properties { _BaseMap ("나무 그림 (다섯 그루)", 2D) = "white" {} _Cutoff ("자르는 경계", Range(0,1)) = .42 _Size ("그림 한 칸의 크기 (m)", Float) = 9.2 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+10" }
        Cull Off ZWrite On
        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Tree { float4 place; float4 look; };
        StructuredBuffer<Tree> _Trees; TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half _Cutoff; float _Size; CBUFFER_END
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 normal : TEXCOORD1; };
        Varyings Vert(uint v : SV_VertexID, uint id : SV_InstanceID)
        {
            static const float2 corner[6] = { float2(-1, 0), float2(-1, 1), float2(1, 0), float2(1, 0), float2(-1, 1), float2(1, 1) };
            Tree t = _Trees[id]; float2 c = corner[v]; float3 to = _WorldSpaceCameraPos - t.place.xyz; to.y = 0; to = normalize(to); float3 right = float3(to.z, 0, -to.x); float size = _Size * t.place.w;
            float3 p = t.place.xyz + right * c.x * size * .5 + float3(0, c.y * size, 0); Varyings o; o.positionCS = TransformWorldToHClip(p);
            o.uv = float2((t.look.x + .5 + c.x * .5 * t.look.z) / 5, c.y); o.normal = half4(right * c.x * 1.6 + float3(0, c.y * 1.1 - .35, 0) + to * .5, 1 + t.look.y); return o;
        }
        half4 Read(Varyings i) { half4 c = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, -.4); clip(c.a - _Cutoff); return c; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma fragment Frag
            #pragma multi_compile _ _EXPOSURE
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = Read(i); half3 n = normalize(i.normal.xyz); half lit = saturate(dot(n, _MainLightPosition.xyz) * .75 + .25);
                half3 rgb = c.rgb * i.normal.w * (_MainLightColor.rgb * lit * .32 + SampleSH(n) * lerp(.35, .9, i.uv.y)); return half4(ClampExposed(GetPreExposureMultiplier() * BlendDistanceFog(rgb, i.positionCS)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 Frag(Varyings i) : SV_Target { Read(i); return half4(PackNormalWSToTexture(normalize(i.normal.xyz)), 0); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { Read(i); return 0; }
            ENDHLSL
        }
    }
}
