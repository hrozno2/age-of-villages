// The land of the war table: its country's own colours under the holder's tint, with the border drawn as a raised,
// glowing cord; unclaimed land pale and plain; unknown land in greys; blighted land rotting from within.
Shader "AgeOfVillages/WarLand"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "WarCommon.hlsl"
            TEXTURE2D(_WtTint); TEXTURE2D(_WtEdge); TEXTURE2D(_WtShade); SAMPLER(sampler_linear_clamp); SAMPLER(sampler_trilinear_clamp);
            Texture2D<float> _WtId;
            struct A { float3 pos : POSITION; float3 n : NORMAL; float4 c : COLOR; float4 info : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 c : TEXCOORD2; };
            V Vert(A i)
            {
                V o; o.w = i.pos; o.w.y += _WtRegion[(int)i.info.x].x;
                o.pos = mul(_WtVP, float4(o.w, 1)); o.n = i.n; o.c = ToLinear(i.c.rgb); return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float2 uv = MapUv(i.w);
                float4 tint = SAMPLE_TEXTURE2D(_WtTint, sampler_trilinear_clamp, uv), edge = SAMPLE_TEXTURE2D(_WtEdge, sampler_trilinear_clamp, uv);
                float shade = SAMPLE_TEXTURE2D_LOD(_WtShade, sampler_linear_clamp, uv, 0).r;
                int id = (int)round(_WtId.Load(int3(uv * _WtSize.zw, 0)) * 255);
                float4 region = _WtRegion[min(id, 39)];
                float grain = Noise2(i.w.xz * 9) * 0.5 + Noise2(i.w.xz * 23) * 0.5;
                float3 base = i.c * (0.82 + 0.36 * grain);
                float lum = dot(base, float3(0.3, 0.59, 0.11));
                // The tint keeps the country's lights and darks, so a red desert under a blue flag is still a desert.
                float3 worn = tint.rgb * (0.38 + 1.25 * min(lum, 0.5)) + 0.10 * max(lum - 0.5, 0);
                // Land nobody holds keeps only a pale wash.
                float held = saturate(edge.r + edge.g * 4) ; base = lerp(base, worn, lerp(0.62, 0.74, held));
                base = lerp(base, (0.12 + lum * 0.75).xxx * float3(0.92, 0.97, 1.05), edge.a * 0.85);
                base *= 1 - 0.42 * edge.b;
                // The hags' rot: dark veins first, then the whole skin of the land.
                float b = tint.a;
                if (b > 0.01)
                {
                    float v = Noise2(i.w.xz * 2.3) * 0.6 + Noise2(i.w.xz * 6.1 + 7) * 0.4, vein = 1 - abs(v * 2 - 1);
                    float rot = smoothstep(1.02 - b * 1.05, 1.22 - b * 1.05, vein * 0.55 + v * 0.45);
                    base = lerp(base, float3(0.045, 0.05, 0.03) + lum * float3(0.10, 0.13, 0.05), rot * 0.9);
                    base += float3(0.06, 0.16, 0.02) * rot * smoothstep(0.82, 0.98, vein) * (0.7 + 0.3 * sin(_WtTime * 1.7 + v * 20));
                }
                // The cord stands proud of the land: its sunward side bright, the far side dark.
                float2 px = 0.6 / _WtSize.zw;
                float gx = SAMPLE_TEXTURE2D_LOD(_WtEdge, sampler_linear_clamp, uv + float2(px.x, 0), 0).r - SAMPLE_TEXTURE2D_LOD(_WtEdge, sampler_linear_clamp, uv - float2(px.x, 0), 0).r;
                float gy = SAMPLE_TEXTURE2D_LOD(_WtEdge, sampler_linear_clamp, uv + float2(0, px.y), 0).r - SAMPLE_TEXTURE2D_LOD(_WtEdge, sampler_linear_clamp, uv - float2(0, px.y), 0).r;
                float3 n = normalize(i.n - float3(gx, 0, gy) * 1.3);
                float3 cord = saturate(tint.rgb * 1.9 + 0.10);
                float3 albedo = lerp(base, cord, edge.r);
                float3 c = Lit(albedo, n, lerp(shade, 1, edge.r * 0.6));
                c += tint.rgb * (edge.g * 0.55 + edge.r * 0.75) * (1 - edge.a);
                c += (tint.rgb * 0.5 + 0.12) * region.w * (0.55 + edge.g);
                // Under water's edge the skirts of the land go dark.
                c *= smoothstep(-0.5, 0.05, i.w.y - region.x) * 0.75 + 0.25;
                return float4(c * Vignette(i.w), 1);
            }
            ENDHLSL
        }
    }
}
