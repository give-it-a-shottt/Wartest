#include "../../Art/Shaders/Common.hlsl"
TEXTURE2D(_BaseMap); TEXTURE2D(_DirtNormal); TEXTURE2D(_DirtMask);
TEXTURE2D(_GrassMap); TEXTURE2D(_GrassNormal); TEXTURE2D(_GrassMask);
TEXTURE2D(_RoadMap); TEXTURE2D(_RoadNormal); TEXTURE2D(_RoadMask);
TEXTURE2D(_Control); TEXTURE2D(_Crop);
SAMPLER(sampler_BaseMap); SAMPLER(sampler_Control);
float _Rain;      // 비가 내린다 (0~1)
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _Area, _Meters;
    half _Cull;
CBUFFER_END

float _Stony;      // 산비탈: 가파른 곳의 흙이 드러난 화강암처럼 잿빛이 된다
float3 Displace(float3 p, float2 uv) { return p; }
float4 _Span;       // 다리가 놓인 띠 (반 너비, 처음 z, 끝 z, 켜짐): 땅 대신 다리 모형이 보인다
void Cut(Varyings i) { if (_Span.w > .5) clip(max(abs(i.positionWS.x) - _Span.x, max(_Span.y - i.positionWS.z, i.positionWS.z - _Span.z))); }

void Surface(Varyings i, bool front, out Skin s)
{
    float2 xz = i.positionWS.xz;
    float2 at = (xz - _Area.xy) / _Area.zw;
    float2 slope = i.normalWS.xz; float steep = length(slope);
    float2 a = xz / _Meters.x, b = xz / _Meters.y, r = xz / _Meters.z;
    // 땅의 종류는 위에서 내려다본 지도라서 가파른 벽에서는 아래로 흘러내린 듯 늘어진다. 벽을 따라 경계를 흩뜨린다
    float cliff = smoothstep(.45, .75, steep);
    float2 face = float2(dot(i.positionWS.xz, float2(-slope.y, slope.x) / max(steep, .001)), i.positionWS.y);
    at += (float2(SAMPLE_TEXTURE2D(_DirtMask, sampler_BaseMap, face * .19).b, SAMPLE_TEXTURE2D(_DirtMask, sampler_BaseMap, face * .43 + .3).b) - .5) * 4.5 * cliff / _Area.zw;
    half4 k = SAMPLE_TEXTURE2D(_Control, sampler_Control, at);
    k.a *= 1 - cliff;
    // 가파른 흙벽에서 무늬가 늘어지지 않게 옆에서 본 무늬를 섞는다
    half wall = smoothstep(.38, .66, steep), east = smoothstep(.3, .7, abs(slope.x) / max(abs(slope.x) + abs(slope.y), .001)); float2 sx = i.positionWS.zy / _Meters.x, sz = i.positionWS.xy / _Meters.x;
    float4 gx = float4(ddx(sx), ddy(sx)), gz = float4(ddx(sz), ddy(sz)); half3 dirt = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, a).rgb, nx = half3(0, 0, 1), nz = half3(0, 0, 1);
    half4 dm = SAMPLE_TEXTURE2D(_DirtMask, sampler_BaseMap, a);
    #define SIDE(T) lerp(SAMPLE_TEXTURE2D_GRAD(T, sampler_BaseMap, sz, gz.xy, gz.zw), SAMPLE_TEXTURE2D_GRAD(T, sampler_BaseMap, sx, gx.xy, gx.zw), east)
    [branch] if (wall > .004)
    {
        dm = lerp(dm, SIDE(_DirtMask), wall); dirt = lerp(dirt, SIDE(_BaseMap).rgb, wall);
        nx = ReadNormal(SAMPLE_TEXTURE2D_GRAD(_DirtNormal, sampler_BaseMap, sx, gx.xy, gx.zw), 1); nz = ReadNormal(SAMPLE_TEXTURE2D_GRAD(_DirtNormal, sampler_BaseMap, sz, gz.xy, gz.zw), 1);
    }
    { half stone = smoothstep(.36, .62, steep), patch = saturate(SAMPLE_TEXTURE2D(_DirtMask, sampler_BaseMap, xz * .031).b * 1.6 - .3); half3 needle = dirt * lerp(half3(.50, .40, .31), half3(.72, .62, .50), patch); dirt = lerp(dirt, lerp(needle, dot(dirt, half3(.3, .5, .2)) * half3(.86, 1.0, 1.22), stone), _Stony); }
    half4 gm = SAMPLE_TEXTURE2D(_GrassMask, sampler_BaseMap, b), rm = SAMPLE_TEXTURE2D(_RoadMask, sampler_BaseMap, r);
    half4 big = SAMPLE_TEXTURE2D(_DirtMask, sampler_BaseMap, xz * .021), mid = SAMPLE_TEXTURE2D(_GrassMask, sampler_BaseMap, xz * .083);

    // 높이가 높은 재질이 위로 드러나게 섞는다
    half3 w = half3((1 - k.r) * (1 - k.g), k.r * (1 - k.g), k.g) + 1e-3;
    half3 h = half3(dm.b, gm.b * .9 + .1, rm.b * .5 + .35) * .55 + w;
    half top = max(h.x, max(h.y, h.z)) - .22;
    w = max(h - top, 0) * step(.004, w); w /= dot(w, 1);

    half3 grass = SAMPLE_TEXTURE2D(_GrassMap, sampler_BaseMap, b).rgb;
    half3 road = SAMPLE_TEXTURE2D(_RoadMap, sampler_BaseMap, r).rgb;
    half away = saturate(distance(i.positionWS, _WorldSpaceCameraPos) / 45);
    // 같은 무늬가 줄지어 보이지 않게 돌려서 한 번 더 겹친다
    float2 a2 = float2(.788 * a.x - .616 * a.y, .616 * a.x + .788 * a.y) * .37 + .4, b2 = float2(.731 * b.x + .682 * b.y, -.682 * b.x + .731 * b.y) * .31 + .2;
    dirt = lerp(dirt, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, a2).rgb, (.38 + .3 * away) * (1 - .6 * wall));
    grass = lerp(grass, SAMPLE_TEXTURE2D(_GrassMap, sampler_BaseMap, b2).rgb, .3 + .4 * away) * lerp(half3(.82, .85, .8), half3(1.5, 1.32, 1.02), mid.b);
    half3 albedo = (dirt * w.x + grass * w.y + road * w.z) * (.72 + .56 * big.b);
    half smoothness = dm.a * w.x + gm.a * w.y + rm.a * w.z;
    // 논: 가까이서는 벼 사이의 흙, 멀리서는 벼의 금빛이 보인다. 벤 자리에는 그루터기가 줄지어 있다
    half2 crop = SAMPLE_TEXTURE2D(_Crop, sampler_Control, at).rg; half gap = distance(i.positionWS, _WorldSpaceCameraPos), grain = big.b * .5 + mid.b * .5;
    albedo *= lerp(half3(1, 1, 1), half3(1.24, .98, .68), w.x);
    albedo = lerp(albedo, half3(.30, .185, .058) * (.55 + .9 * grain), crop.r * lerp(.35, .94, smoothstep(20, 62, gap)));
    float2 row = float2(dot(i.positionWS.xz, float2(.978, .208)), dot(i.positionWS.xz, float2(-.208, .978))); half stub = smoothstep(.45, .95, sin(row.y * 20.9) * .5 + .5) * smoothstep(.2, .75, sin(row.x * 27 + floor(row.y * 3.327) * 2.1) * .5 + .5 + dm.b * .3);
    albedo = lerp(albedo, half3(.27, .20, .105) * (.6 + .8 * dm.b), crop.g * lerp(stub * .85, .34, smoothstep(9, 32, gap)));
    half height = dm.b * w.x + gm.b * w.y + (rm.b * .6 + .25) * w.z;
    half ao = dm.g * w.x + gm.g * w.y + rm.g * w.z;
    half side = wall * w.x;
    half3 n = ReadNormal(SAMPLE_TEXTURE2D(_DirtNormal, sampler_BaseMap, a), 1) * w.x + ReadNormal(SAMPLE_TEXTURE2D(_GrassNormal, sampler_BaseMap, b), .9) * w.y + ReadNormal(SAMPLE_TEXTURE2D(_RoadNormal, sampler_BaseMap, r), 1) * w.z;

    albedo *= 1 - .84 * k.b * saturate(.55 + big.b);
    // 젖으면 어두워지고, 많이 젖은 낮은 곳에는 물이 고인다
    half wet = max(k.a, _Rain * (.33 + .12 * big.b));
    half puddle = smoothstep(.02, .16, wet * 1.12 - height * .75 - .14);
    albedo *= lerp(1, .46, saturate(wet * 1.3)); albedo = lerp(albedo, half3(.030, .025, .018), puddle * .8);
    smoothness = lerp(lerp(smoothness, .55, saturate(wet)), .97, puddle);
    n = lerp(n, half3(0, 0, 1), puddle * .97);

    float3 up = i.normalWS;
    float3 t = normalize(float3(1, 0, 0) - up * up.x), bt = normalize(float3(0, 0, 1) - up * up.z);
    float3 high = normalize(float3(0, 1, 0) - up * up.y + float3(1e-4, 0, 0)); float3 face3 = lerp(nz.x * t + nz.y * high + nz.z * up, nx.x * bt + nx.y * high + nx.z * up, east);
    s.normalWS = normalize(lerp(n.x * t + n.y * bt + n.z * up, face3, side));
    s.albedo = albedo; s.metallic = 0; s.smoothness = smoothness; s.occlusion = lerp(ao, 1, puddle); s.alpha = 1; s.emission = 0;
}
