#define WAYHOME_EXTRA
#define WAYHOME_COLOR
#include "Common.hlsl"
TEXTURE2D(_BaseMap); TEXTURE2D(_NormalMap); TEXTURE2D(_MaskMap);
SAMPLER(sampler_BaseMap);
float4 _TownWave;      // 시가지 땅의 완만한 기복 (남북 높이, 동서 높이). 벽 아래의 흙이 튄 자국을 땅에서부터 잰다
float _TownPower;      // 도시에 전기가 들어온 정도 (0~1). 방마다 다른 때에 켜진다
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _Tint, _BandColor, _SplashColor, _Glow;
    float _Meters, _BandHeight, _Splash;
    half _TintAll, _NormalScale, _Smooth, _Metal, _Variation, _Dust, _Soot, _Cull, _Cutoff, _Streak, _Bias, _Rooms;
CBUFFER_END

float3 Displace(float3 p, float2 uv) { return p; }
void Cut(Varyings i) { if (_Cutoff > 0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv / _Meters).a - _Cutoff); }

void Surface(Varyings i, bool front, out Skin s)
{
    float2 uv = i.uv / _Meters;
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
    if (_Cutoff > 0) clip(c.a - _Cutoff);
    half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uv);
    half3 n = ReadNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, uv), _NormalScale);
    if (!front) n.z = -n.z;
    s.normalWS = FromTangent(n, i);
    // 텍스처가 반복되어 보이지 않게 훨씬 큰 얼룩을 겹친다
    float3 p = i.positionWS; p.y -= _TownWave.x * sin(p.z * .0105 + .4) + _TownWave.y * sin(p.x * .009 + 1.2);
    float2 wide = float2(p.x + p.z, p.y * 1.3 + (p.x - p.z) * .35);
    half blotch = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, wide * .061).b;
    half patches = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, wide * .23 + .37).b;
    half paint = _Rooms > 0 ? 0 : lerp(c.a, 1, _TintAll);
    half3 albedo = c.rgb * lerp(1, _Tint.rgb * i.extra.rgb, paint);
    if (_BandHeight > 0)
    {
        half band = step(p.y, _BandHeight + (patches - .5) * .012) * paint;
        albedo = lerp(albedo, dot(c.rgb, .333) * 2.1 * _BandColor.rgb, band);
    }
    albedo *= 1 + _Variation * (blotch + patches - 1) * 1.3;
    // 세로 벽에는 창턱과 지붕에서 흘러내린 물때
    half wall = saturate(1 - abs(i.normalWS.y) * 2); half run = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, float2(uv.x * 2.3, p.y * .021)).b * .6 + SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, float2(uv.x * .7 + .3, p.y * .013)).b * .4;
    albedo *= 1 - _Streak * wall * saturate((run - .47) * 3.2) * .5;
    half smoothness = m.a * _Smooth;
    half metallic = m.r * _Metal;

    half splash = saturate(1 - p.y / max(_Splash, .001) * (.55 + .9 * patches)) * step(.01, _Splash);
    splash *= splash;
    half dust = saturate(s.normalWS.y * 1.4 - .3) * _Dust * saturate(.4 + blotch);
    half cover = saturate(splash * .85 + dust);
    albedo = lerp(albedo, _SplashColor.rgb * (.75 + .5 * m.b), cover);
    smoothness = lerp(smoothness, .12, cover); metallic *= 1 - cover;

    half soot = saturate((1 - i.extra.a) * (.55 + .9 * patches + .5 * (blotch - .5)) + _Soot * (blotch + .5 * patches));
    albedo = lerp(albedo, half3(.017, .016, .016) * (.6 + m.b), soot); smoothness = lerp(smoothness, .16, soot);

    s.albedo = albedo; s.metallic = metallic; s.smoothness = smoothness;
    s.occlusion = m.g; s.alpha = 1; s.emission = _Glow.rgb;
    if (_Rooms > 0) { float home = frac(i.extra.r + dot(UNITY_MATRIX_M._m03_m23, float2(.137, .291))); half on = step(home, _TownPower * .46); s.emission = on * (c.rgb * half3(3.4, 2.7, 1.8) + half3(.10, .075, .045)); s.occlusion = 1; }
}
