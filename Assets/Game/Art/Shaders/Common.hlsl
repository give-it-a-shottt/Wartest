// 게임 전용 셰이더가 함께 쓰는 틀. 표면(Surface)만 각 셰이더가 정하고 빛 계산은 URP를 그대로 쓴다.
#ifndef WAYHOME_COMMON
#define WAYHOME_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
#ifdef WAYHOME_COLOR
    half4 color : COLOR;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    float4 tangentWS : TEXCOORD3;
#if USE_LIGHTMAP_UV_INTERPOLATOR
    float2 staticLightmapUV : LIGHTMAPUV;
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    half3 vertexSH : VERTEXSH;
#endif
#ifdef WAYHOME_EXTRA
    half4 extra : TEXCOORD8;
#endif
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct Skin
{
    half3 albedo;
    half metallic, smoothness, occlusion, alpha;
    half3 emission;
    half3 normalWS;
};

half3 FromTangent(half3 n, Varyings i)
{
    float3 b = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
    return normalize(n.x * i.tangentWS.xyz + n.y * b + n.z * i.normalWS);
}

half3 ReadNormal(half4 packed, half scale) { return UnpackNormalScale(packed, scale); }

void Surface(Varyings i, bool front, out Skin s);
float3 Displace(float3 positionWS, float2 uv);

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
    o.positionWS = Displace(TransformObjectToWorld(v.positionOS.xyz), v.uv);
    o.normalWS = n.normalWS;
    o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
    o.uv = v.uv;
#ifdef WAYHOME_COLOR
    o.extra = v.color;
#endif
#if USE_LIGHTMAP_UV_INTERPOLATOR
    o.staticLightmapUV = LightmapAvailable() ? TransformLightmapUV(v.lightmapUV, unity_LightmapST) : float2(0, 0);
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    o.vertexSH = LightmapAvailable() ? half3(0, 0, 0) : SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
#endif
    o.positionCS = TransformWorldToHClip(o.positionWS);
    return o;
}

half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    LODFadeCrossFade(i.positionCS);
    i.normalWS = normalize(i.normalWS);
    Skin k;
    Surface(i, front, k);

    SurfaceData s = (SurfaceData)0;
    s.albedo = k.albedo; s.metallic = k.metallic; s.smoothness = k.smoothness; s.occlusion = k.occlusion;
    s.emission = k.emission; s.alpha = 1; s.normalTS = half3(0, 0, 1);

    InputData d = (InputData)0;
    d.positionWS = i.positionWS;
    d.positionCS = i.positionCS;
    d.normalWS = k.normalWS;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS, false);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.preExposureMultiplier = GetPreExposureMultiplier();

    GIParams g = (GIParams)0;
#if USE_LIGHTMAP_UV_INTERPOLATOR
    g.staticLightmapUV = i.staticLightmapUV;
#endif
#if USE_VERTEX_SH_INTERPOLATOR
    g.vertexSH = i.vertexSH;
#endif
    g.positionWS = d.positionWS; g.normalWS = d.normalWS; g.viewDirWS = d.viewDirectionWS; g.positionSS = i.positionCS.xy;
    InitializeBakedGI(g, d.bakedGI, d.shadowMask);

#ifdef WAYHOME_TRANSLUCENT
    // 잎 뒤에서 비치는 햇빛
    Light sun = GetMainLight(d.shadowCoord, d.positionWS, d.shadowMask);
    half through = pow(saturate(dot(d.viewDirectionWS, -normalize(sun.direction + d.normalWS * .35))), 3);
    s.emission += k.albedo * sun.color * sun.shadowAttenuation * (through * .65 + .05);
#endif
    half4 c = UniversalFragmentPBR(d, s, false, true, false, false, true, false, true);
    c.rgb = ClampExposed(d.preExposureMultiplier * BlendDistanceFog(c.rgb, i.positionCS));
    return half4(c.rgb, 1);
}

// ---- 그림자
float3 _LightDirection;
float3 _LightPosition;

Varyings VertShadow(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    float3 p = Displace(TransformObjectToWorld(v.positionOS.xyz), v.uv);
    float3 n = TransformObjectToWorldNormal(v.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - p);
#else
    float3 l = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
    o.uv = v.uv;
    return o;
}

void Cut(Varyings i);

half4 FragDepth(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    LODFadeCrossFade(i.positionCS);
    Cut(i);
    return 0;
}

half4 FragNormals(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    LODFadeCrossFade(i.positionCS);
    Cut(i);
    return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0);
}
#endif
