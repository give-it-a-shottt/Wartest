// 총의 겉그림 위에 무늬를 입혀 새 그림을 굽는다. 바탕의 흠집과 모서리의 밝고 어두움은 그대로 남긴다.
Shader "Hidden/WayHome/GunFinish"
{
    Properties { _MainTex ("바탕", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _A, _B, _C, _D; float _Kind, _Scale;
            float2 hash2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); float a = hash2(i).x, b = hash2(i + float2(1, 0)).x, c = hash2(i + float2(0, 1)).x, d = hash2(i + 1).x; return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y); }
            float cloud(float2 p) { return noise(p) * .55 + noise(p * 2.1 + 7.3) * .29 + noise(p * 4.3 + 2.9) * .16; }
            float3 pick(float2 p)
            {
                float3 c = _A.rgb; float edge = .012;
                c = lerp(c, _B.rgb, smoothstep(.52 - edge, .52 + edge, cloud(p + 3.1)));
                c = lerp(c, _C.rgb, smoothstep(.56 - edge, .56 + edge, cloud(p * 1.15 + 21.7)));
                c = lerp(c, _D.rgb, smoothstep(.63 - edge, .63 + edge, cloud(p * 1.4 + 47.9))); return c;
            }
            // 조각난 무늬: 가장 가까운 점이 색을 정한다
            float3 shard(float2 p)
            {
                float2 i = floor(p); float near = 9; float2 who = 0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 c = i + float2(x, y); float2 d = c + hash2(c) - p; float l = abs(d.x) + abs(d.y) * .8; if (l < near) { near = l; who = c; } }
                float r = hash2(who + 5.7).y; return r < .34 ? _A.rgb : r < .62 ? _B.rgb : r < .86 ? _C.rgb : _D.rgb;
            }
            float4 frag(v2f_img i) : SV_Target
            {
                float3 base = tex2Dlod(_MainTex, float4(i.uv, 0, 0)).rgb, wide = tex2Dlod(_MainTex, float4(i.uv, 0, 5)).rgb; float l = dot(base, .3333), around = max(dot(wide, .3333), .012), worn = clamp(l / around, .30, 2.4);
                float2 p = i.uv * _Scale; float3 paint;
                if (_Kind < .5) paint = pick(p * float2(1, .62));
                else if (_Kind < 1.5) paint = pick(floor(p * 5) / 5 * float2(1, .8));
                else if (_Kind < 2.5) paint = shard(p * float2(.8, 1.1));
                else { float old = cloud(p * 1.6); paint = lerp(_A.rgb, _B.rgb, smoothstep(.40, .66, old)); paint = lerp(paint, _C.rgb, smoothstep(.64, .74, cloud(p * 2.3 + 11)) * .7); }
                float3 done = paint * pow(worn, .72) * (_Kind < 2.5 ? .62 : 1) * (.86 + .28 * noise(i.uv * 900)) * (.86 + .28 * cloud(i.uv * 41));
                // 모서리와 깊은 흠집은 칠이 벗겨져 쇠가 드러난다
                float bare = smoothstep(1.55, 2.2, worn) * step(_Kind, 2.5); done = lerp(done, base * 1.15, bare * .8); return float4(done, 1);
            }
            ENDHLSL
        }
    }
}
