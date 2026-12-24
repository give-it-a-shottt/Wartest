Shader "WayHome/Shots"
{
    // 총알 한 발마다: 예광탄 줄기, 총구 화염, 땅에 박힐 때의 먼지. 멀어도 한 점보다 작아지지 않게 그린다.
    Properties { _Flash ("화염 그림 (2 x 2)", 2D) = "white" {} _Puff ("먼지 그림 (8 x 8)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _EXPOSURE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Shot { float3 from; float time; float3 to; float kind; };
            StructuredBuffer<Shot> _Shots; float _Now, _FogSpan, _Pixel; TEXTURE2D(_Flash); SAMPLER(sampler_Flash); TEXTURE2D(_Puff); SAMPLER(sampler_Puff);
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; half4 color : TEXCOORD1; nointerpolation float part : TEXCOORD2; };
            float Rand(float n) { return frac(sin(n) * 43758.5453); }
            Varyings Vert(uint v : SV_VertexID, uint id : SV_InstanceID)
            {
                static const float2 corner[6] = { float2(-1, -1), float2(-1, 1), float2(1, -1), float2(1, -1), float2(-1, 1), float2(1, 1) };
                Varyings o = (Varyings)0; o.positionCS = float4(0, 0, -1, 1); Shot s = _Shots[id]; uint part = v / 6; float2 c = corner[v % 6]; o.part = part; float age = _Now - s.time; if (s.time <= 0 || age < 0) return o;
                float3 way = s.to - s.from; float span = length(way), seed = s.from.x * 7.1 + s.time * 3.7 + s.from.z; way /= max(span, .01); float3 p; bool ally = fmod(s.kind, 2) < .5, traced = s.kind > 1.5; const float speed = 520;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (part == 0)
                {
                    float head = age * speed + 2, tail = max(head - 7.5, 0); if (!traced || tail > span) return o; head = min(head, span); float3 at = s.from + way * lerp(tail, head, c.y * .5 + .5); float away = distance(at, _WorldSpaceCameraPos); float wide = max(.016, away * _Pixel * .62);
                    p = at + normalize(cross(way, at - _WorldSpaceCameraPos)) * c.x * wide; o.uv.xy = c; o.color.rgb = ally ? half3(4.2, 1.15, .26) : half3(.55, 3.4, .62); o.color.a = exp(-pow(away * _FogSpan * .8, 2)) * lerp(1, .55, saturate(away / 260)) * saturate((away - 2.5) / 9); if (away < 2.5) return o;
                }
                else if (part == 1)
                {
                    if (age > .055) return o; float away = distance(s.from, _WorldSpaceCameraPos), size = max(lerp(.20, .34, Rand(seed)), away * _Pixel * 2.4), a = Rand(seed + 1) * 6.28; float2 r = float2(c.x * cos(a) - c.y * sin(a), c.x * sin(a) + c.y * cos(a));
                    p = s.from + way * .10 + (right * r.x + up * r.y) * size; uint pick = (uint)(Rand(seed + 2) * 3.99); o.uv.xy = (c * .5 + .5 + float2(pick % 2, pick / 2)) * .5; o.color.rgb = half3(1, .74, .42) * 11; o.color.a = exp(-pow(away * _FogSpan * .8, 2));
                }
                else
                {
                    float t = (age - span / speed) / (.55 + .5 * Rand(seed)); if (t < 0 || t > 1 || span > 255) return o; float away = distance(s.to, _WorldSpaceCameraPos); if (away > 330) return o; float size = lerp(.16, .75, sqrt(t)) * lerp(.8, 1.5, Rand(seed + 3));
                    p = s.to + float3(0, size * .55 + t * .35, 0) + (right * c.x + up * c.y) * size; float f = t * 40 + 6; float2 cell = float2(fmod(floor(f), 8), 7 - floor(floor(f) / 8)); o.uv.xy = (c * .5 + .5 + cell) / 8; float fog = exp(-pow(away * _FogSpan, 2)); o.color = half4(SampleSH(half3(0, 1, 0)) * .5 + _MainLightColor.rgb * .30, (1 - t) * .62 * fog);
                }
                o.positionCS = TransformWorldToHClip(p); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half4 c;
                if (i.part < .5) { half k = saturate(1 - abs(i.uv.x)); half run = saturate(i.uv.y * .5 + .5); c = half4(i.color.rgb * k * run * run * i.color.a, 0); }
                else if (i.part < 1.5) { half4 t = SAMPLE_TEXTURE2D(_Flash, sampler_Flash, i.uv.xy); c = half4(t.rgb * t.a * i.color.rgb * i.color.a, 0); }
                else { half4 t = SAMPLE_TEXTURE2D(_Puff, sampler_Puff, i.uv.xy); half a = t.a * i.color.a; c = half4(half3(.40, .33, .25) * i.color.rgb * (.5 + .6 * t.r) * a, a); }
                c.rgb = ClampExposed(GetPreExposureMultiplier() * c.rgb); return c;
            }
            ENDHLSL
        }
    }
}
