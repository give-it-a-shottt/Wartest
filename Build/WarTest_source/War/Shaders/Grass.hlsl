// 풀 한 포기씩. 자리는 표에서 읽고, 모양과 그림은 게임의 풀을 그대로 쓴다.
#define WAYHOME_EXTRA
#define WAYHOME_TRANSLUCENT
#include "../../Art/Shaders/Common.hlsl"
TEXTURE2D(_BaseMap); TEXTURE2D(_NormalMap);
SAMPLER(sampler_BaseMap);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _Tint, _Rice;
    float _Wind;
    half _Cutoff;
CBUFFER_END
struct Tuft { float4 place; float4 look; };
StructuredBuffer<Tuft> _Tufts;
uint _First;
struct GrassIn { float3 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };

float3 Displace(float3 p, float2 uv) { return p; }
void Cut(Varyings i) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); }

void Surface(Varyings i, bool front, out Skin s)
{
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); clip(c.a - _Cutoff);
    half3 n = FromTangent(ReadNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, i.uv), .7), i); half high = saturate(frac(i.uv.y * 2 - .001));
    s.normalWS = normalize(lerp(n, half3(0, 1, 0), .5)); s.albedo = c.rgb * _Tint.rgb * (1 + i.extra.x) * lerp(half3(1, 1, 1), _Rice.rgb, i.extra.y) * lerp(.55, 1, high);
    s.metallic = 0; s.smoothness = .2; s.occlusion = lerp(.5, 1, high); s.alpha = 1; s.emission = 0;
}

Varyings VertGrass(GrassIn v)
{
    Varyings o = (Varyings)0; Tuft t = _Tufts[_First + v.id]; float s, c; sincos(t.place.w, s, c); float3x3 turn = float3x3(c, 0, s, 0, 1, 0, -s, 0, c);
    float3 p = mul(turn, v.position) * t.look.x; p.y *= 1 + .25 * t.look.z; p += t.place.xyz; float high = saturate(frac(v.uv.y * 2 - .001)), time = _Time.y;
    float gust = .55 + .45 * sin(time * .55 + p.x * .06 + p.z * .045); p.xz += (float2(sin(time * 1.7 + p.x * .9 + p.z * .5), cos(time * 1.35 + p.z * .8)) * .6 + float2(.5, -.3)) * gust * _Wind * high * t.look.x;
    o.positionWS = p; o.normalWS = mul(turn, v.normal); o.tangentWS = float4(mul(turn, v.tangent.xyz), v.tangent.w); o.uv = v.uv; o.extra = half4(t.look.yz, 0, 0);
#if USE_VERTEX_SH_INTERPOLATOR
    o.vertexSH = SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
#endif
    o.positionCS = TransformWorldToHClip(p); return o;
}
