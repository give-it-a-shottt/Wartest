Shader "WayHome/Particle"
{
    // 움직이는 그림(8 x 8)을 부드럽게 이어 붙이는 입자. 연기는 햇빛과 하늘빛을 받고, 불은 스스로 빛난다.
    Properties
    {
        [MainTexture] _BaseMap ("그림", 2D) = "white" {}
        _Glow ("스스로 내는 빛", Float) = 0
        _Add ("더하기 (불꽃)", Range(0,1)) = 0
        _Soft ("벽과 닿는 곳을 흐리게 (m)", Float) = .6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _EXPOSURE
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Glow, _Add;
                float _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; float blend : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; float3 blendDepth : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o; float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p); o.color = v.color; o.uv = v.uv;
                o.blendDepth = float3(v.blend, -TransformWorldToView(p).z, 0); return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy), SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw), i.blendDepth.x);
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                half fade = saturate((behind - i.blendDepth.y) / max(_Soft, .001)) * saturate((i.blendDepth.y - .12) * 3);
                half alpha = c.a * i.color.a * fade;
                half3 rgb;
                if (_Glow > 0) rgb = c.rgb * i.color.rgb * _Glow;
                else rgb = i.color.rgb * (SampleSH(half3(0, 1, 0)) * (.45 + .55 * c.r) + _MainLightColor.rgb * c.r * .34);
                rgb = lerp(BlendDistanceFog(rgb, i.positionCS), rgb, _Add) * alpha;
                return half4(ClampExposed(GetPreExposureMultiplier() * rgb), alpha * (1 - _Add));
            }
            ENDHLSL
        }
    }
}
