#include "Common.hlsl"
TEXTURE2D(_BaseMap); TEXTURE2D(_NormalMap); TEXTURE2D(_MaskMap);
SAMPLER(sampler_BaseMap);
half4 _RoomGlow;      // 형광등이 켜진 방의 천장에 되비친 빛. PowerLine이 정한다. 재질의 _Glow.a가 0인 천장만 받는다
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _Tint, _BandColor, _SplashColor, _Glow;
    float _Meters, _BandHeight, _Splash;
    half _TintAll, _NormalScale, _Smooth, _Metal, _Variation, _Dust, _Soot, _Cull;
CBUFFER_END

float3 Displace(float3 p, float2 uv) { return p; }
void Cut(Varyings i) { }

void Surface(Varyings i, bool front, out Skin s)
{
    float2 uv = i.uv / _Meters;
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
    half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uv);
    half3 n = ReadNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, uv), _NormalScale);
    if (!front) n.z = -n.z;
    s.normalWS = FromTangent(n, i);
    // 텍스처가 반복되어 보이지 않게 훨씬 큰 얼룩을 겹친다
    float3 p = i.positionWS;
    float2 wide = float2(p.x + p.z, p.y * 1.3 + (p.x - p.z) * .35);
    half blotch = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, wide * .061).b;
    half patches = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, wide * .23 + .37).b;
    half paint = lerp(c.a, 1, _TintAll);
    half3 albedo = c.rgb * lerp(1, _Tint.rgb, paint);
    if (_BandHeight > 0)
    {
        half band = step(p.y, _BandHeight + (patches - .5) * .012) * paint;
        albedo = lerp(albedo, dot(c.rgb, .333) * 2.1 * _BandColor.rgb, band);
    }
    albedo *= 1 + _Variation * (blotch + patches - 1) * 1.3;
    half smoothness = m.a * _Smooth;
    half metallic = m.r * _Metal;

    half splash = saturate(1 - p.y / max(_Splash, .001) * (.55 + .9 * patches)) * step(.01, _Splash);
    splash *= splash;
    half dust = saturate(s.normalWS.y * 1.4 - .3) * _Dust * saturate(.4 + blotch);
    half cover = saturate(splash * .85 + dust);
    albedo = lerp(albedo, _SplashColor.rgb * (.75 + .5 * m.b), cover);
    smoothness = lerp(smoothness, .12, cover); metallic *= 1 - cover;

    half soot = saturate(_Soot * (1.25 * blotch + .8 * patches + p.y * .22 - .15));
    albedo = lerp(albedo, half3(.017, .016, .016) * (.6 + m.b), soot); smoothness = lerp(smoothness, .16, soot);

    s.albedo = albedo; s.metallic = metallic; s.smoothness = smoothness;
    s.occlusion = m.g; s.alpha = 1; s.emission = _Glow.rgb + s.albedo * _RoomGlow.rgb * (1 - _Glow.a);
}
