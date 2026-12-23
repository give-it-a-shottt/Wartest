#define WAYHOME_TRANSLUCENT
#include "Common.hlsl"
TEXTURE2D(_BaseMap); TEXTURE2D(_NormalMap);
SAMPLER(sampler_BaseMap);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _Tint;
    float _Wind;
    half _Cutoff, _Rooted, _Cull;
CBUFFER_END

float3 Displace(float3 p, float2 uv)
{
    float t = _Time.y;
    float gust = .55 + .45 * sin(t * .55 + p.x * .06 + p.z * .045);
    float bend = lerp(1, saturate(frac(uv.y * 2 - .001)), _Rooted);
    float2 sway = float2(sin(t * 1.7 + p.x * .9 + p.z * .5), cos(t * 1.35 + p.z * .8)) * .6 + float2(sin(t * 5.3 + p.x * 3.1 + p.y * 2.3), cos(t * 4.7 + p.z * 3.7)) * .22;
    p.xz += (sway + float2(.5, -.3)) * gust * _Wind * bend;
    return p;
}
void Cut(Varyings i) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); }

void Surface(Varyings i, bool front, out Skin s)
{
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    clip(c.a - _Cutoff);
    half3 n = ReadNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, i.uv), .7);
    s.normalWS = FromTangent(n, i);
    half tone = .82 + .36 * frac(sin(dot(floor(i.positionWS.xz * .35), float2(12.9, 78.2))) * 43758.5);
    s.albedo = c.rgb * _Tint.rgb * tone;
    s.metallic = 0; s.smoothness = .22; s.occlusion = 1; s.alpha = 1; s.emission = 0;
}
