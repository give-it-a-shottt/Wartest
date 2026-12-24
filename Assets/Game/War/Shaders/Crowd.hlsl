// 군중: 뼈의 자리를 표에서 읽어 꼭짓점을 움직인다. 한 번의 명령으로 같은 모양 수백 명을 그린다.
#define WAYHOME_EXTRA
#include "../../Art/Shaders/Common.hlsl"

TEXTURE2D(_BaseMap); TEXTURE2D(_NormalMap); TEXTURE2D(_MaskMap);
SAMPLER(sampler_BaseMap);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _Tint;
    half _Gloss;
CBUFFER_END

struct Man { float4 place; float4 pose; float4 last; float4 look; };     // 자리와 방향 / 장면 a, b, 섞기, 상세 / 앞 동작의 장면과 섞기 / 색 변화
StructuredBuffer<Man> _Men;
StructuredBuffer<float4> _Bones;
uint _First, _BoneCount;
half _Detail;                                                            // 0 가까움, 1 중간, 2 멂

struct CrowdIn
{
    float3 position : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0;
    float4 weights : TEXCOORD2; float4 bones : TEXCOORD3; uint id : SV_InstanceID;
};

float3x4 Bone(uint frame, uint b) { uint at = (frame * _BoneCount + b) * 3; return float3x4(_Bones[at], _Bones[at + 1], _Bones[at + 2]); }

float3x4 At(Man m, uint b)
{
    float3x4 k = Bone((uint)m.pose.x, b);
    if (_Detail < 1.5) k += (Bone((uint)m.pose.y, b) - k) * m.pose.z;
    if (m.last.y > .001) k += (Bone((uint)m.last.x, b) - k) * m.last.y;
    return k;
}

void Stand(CrowdIn v, out float3 p, out float3 n, out float3 t, out half4 look)
{
    Man m = _Men[_First + v.id];
    float3x4 k = At(m, (uint)v.bones.x) * v.weights.x;
    if (v.weights.y > .001) k += At(m, (uint)v.bones.y) * v.weights.y;
    if (_Detail < .5) { if (v.weights.z > .001) k += At(m, (uint)v.bones.z) * v.weights.z; if (v.weights.w > .001) k += At(m, (uint)v.bones.w) * v.weights.w; }
    float s, c; sincos(m.place.w, s, c);
    float3x3 turn = float3x3(c, 0, s, 0, 1, 0, -s, 0, c);
    p = mul(turn, mul(k, float4(v.position, 1))) * max(m.pose.w, .5); p.y += dot(m.look.yz, p.xz); p += m.place.xyz;      // 비탈에서는 땅의 기울기만큼 발을 올리고 내린다
    n = normalize(mul(turn, mul((float3x3)k, v.normal))); t = normalize(mul(turn, mul((float3x3)k, v.tangent.xyz)) + float3(0, 1e-5, 0));
    look = m.look;
}

float3 Displace(float3 p, float2 uv) { return p; }
void Cut(Varyings i) { }

void Surface(Varyings i, bool front, out Skin s)
{
    half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb * (1 + i.extra.x);
    s.albedo = c; s.metallic = 0; s.alpha = 1; s.emission = 0; s.smoothness = .18; s.occlusion = 1; s.normalWS = i.normalWS;
    if (_Detail < 1.5)
    {
        half4 k = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv);
        s.smoothness = k.a * _Gloss; s.occlusion = k.g; s.metallic = k.r;
        s.normalWS = FromTangent(ReadNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, i.uv), 1), i);
    }
}

Varyings VertCrowd(CrowdIn v)
{
    Varyings o = (Varyings)0; float3 p, n, t; half4 look; Stand(v, p, n, t, look);
    o.positionWS = p; o.normalWS = n; o.tangentWS = float4(t, v.tangent.w); o.uv = v.uv; o.extra = look;
#if USE_VERTEX_SH_INTERPOLATOR
    o.vertexSH = SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
#endif
    o.positionCS = TransformWorldToHClip(p); return o;
}

Varyings VertCrowdShadow(CrowdIn v)
{
    Varyings o = (Varyings)0; float3 p, n, t; half4 look; Stand(v, p, n, t, look);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - p);
#else
    float3 l = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l))); return o;
}
