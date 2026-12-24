Shader "WayHome/Shade"
{
    // 먼 병사의 그림자: 낮은 해를 따라 땅에 길게 눕는 띠. 진짜 그림자가 끝나는 거리에서 이어받는다.
    Properties { _Dark ("진하기", Range(0,1)) = .62 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-200" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend Zero OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Man { float4 place, pose, last, look; };
            StructuredBuffer<Man> _Men; uint _First; float4 _Sun, _HeightArea; TEXTURE2D(_Height); SAMPLER(sampler_Height); half _Dark; float _FogSpan;
            struct Varyings { float4 positionCS : SV_POSITION; float3 k : TEXCOORD0; };
            float Ground(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_Height, sampler_Height, (xz - _HeightArea.xy + .5) * _HeightArea.z, 0).r; }
            Varyings Vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                static const float2 corner[6] = { float2(0, 0), float2(0, 1), float2(1, 0), float2(1, 0), float2(0, 1), float2(1, 1) };
                Man m = _Men[_First + id]; float2 c = corner[v % 6]; c.y = (c.y + v / 6) / 5;
                float2 along = normalize(_Sun.xz), side = float2(along.y, -along.x); float reach = 1.65 * length(_Sun.xz) / max(-_Sun.y, .05), l = c.y * (reach + .3) - .3;
                float away = distance(m.place.xyz, _WorldSpaceCameraPos), wide = max(lerp(.24, .17, c.y), away * .0011);
                float2 xz = m.place.xz + along * l + side * (c.x * 2 - 1) * wide; float3 p = float3(xz.x, 0, xz.y); p.y = Ground(xz) + .03 + away * .0009;
                Varyings o; o.positionCS = TransformWorldToHClip(p); float fog = away * _FogSpan; o.k = float3(c.x * 2 - 1, c.y, m.look.w * exp(-fog * fog)); return o;
            }
            half4 Frag(Varyings i) : SV_Target { half a = saturate((1 - abs(i.k.x)) * 2.2) * smoothstep(1, .45, i.k.y) * _Dark * i.k.z; return half4(0, 0, 0, a); }
            ENDHLSL
        }
    }
}
