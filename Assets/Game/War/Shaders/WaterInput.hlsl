#include "../../Art/Shaders/Common.hlsl"
CBUFFER_START(UnityPerMaterial)
    float4 _Deep, _Mud, _Flow;
    half _Cull;
CBUFFER_END

float3 Displace(float3 p, float2 uv) { return p; }
void Cut(Varyings i) { }

float Hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
// 값 잡음과 그 기울기
float3 Bump(float2 p)
{
    float2 i = floor(p), f = frac(p), u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1);
    float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + 1);
    return float3(a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y, du * (float2(b - a, c - a) + (a - b - c + d) * u.yx));
}

/// 강물: 바닥은 보이지 않는 어두운 물. 크고 작은 물결이 서로 다른 쪽으로 흘러 달빛과 조명탄을 잘게 부순다
void Surface(Varyings i, bool front, out Skin s)
{
    float2 p = i.positionWS.xz, flow = _Flow.xy; float t = _Time.y, far = distance(i.positionWS, _WorldSpaceCameraPos);
    // 한 점이 덮는 물의 넓이보다 잔 물결은 지운다: 멀리서 반짝이는 점이 끓지 않는다
    float wide = max(length(fwidth(p)), .002); float2 slope = 0; float lost = 0;
    static const float4 waves[5] = { float4(.055, .21, .34, .9), float4(.16, .17, -.42, 1.1), float4(.43, .12, .75, .8), float4(1.15, .085, -1.35, .6), float4(2.9, .05, 2.2, .5) };       // 촘촘함, 기울기, 도는 각, 빠르기
    for (int k = 0; k < 5; k++)
    {
        float4 w = waves[k]; float c = cos(w.z), z = sin(w.z); float2x2 r = float2x2(c, -z, z, c); float2 q = mul(r, p - flow * t * (1 + .3 * k)) * w.x * float2(1, 1.9) + t * w.w * .22 + k * 17.3;
        float keep = saturate(1.4 - wide * w.x * 2.6); float3 b = Bump(q); slope += mul(b.yz, r) * float2(1, 1) * w.y * keep; lost += w.y * w.y * (1 - keep);
    }
    float calm = Bump(p * .011 + t * .01).x, shore = Bump(p * .035 - flow * t * .035).x;
    slope *= lerp(.35, 1.15, calm);
    half3 n = normalize(half3(-slope.x, 1, -slope.y));
    // 지워진 잔물결은 거칠기로 남긴다
    s.smoothness = lerp(.88, .66, saturate(lost * 14 + far / 700)); s.normalWS = n;
    s.albedo = lerp(_Deep.rgb, _Mud.rgb, saturate(shore * 1.3 - .35)); s.metallic = 0; s.occlusion = 1; s.alpha = 1;
    // 하늘이 비친다: 비스듬히 볼수록 밝다. 하늘빛은 안개의 빛으로 대신한다
    float3 v = normalize(_WorldSpaceCameraPos - i.positionWS); half graze = pow(1 - saturate(dot(v, n)), 4); s.emission = unity_FogColor.rgb * (graze * .85 + .03);
}
