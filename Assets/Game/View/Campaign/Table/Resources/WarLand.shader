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
            TEXTURE2D(_WtTint); TEXTURE2D(_WtEdge); TEXTURE2D(_WtShade); TEXTURE2D(_WtSkin); TEXTURE2D(_WtSlope); TEXTURE2D(_WtSea); SAMPLER(sampler_linear_clamp); SAMPLER(sampler_trilinear_clamp);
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
                float4 skin = SAMPLE_TEXTURE2D(_WtSkin, sampler_trilinear_clamp, uv), slope = SAMPLE_TEXTURE2D(_WtSlope, sampler_trilinear_clamp, uv);
                float3 n0; n0.xz = slope.rg * 2 - 1.00392; n0.y = sqrt(max(0.06, 1 - dot(n0.xz, n0.xz)));
                // Detail finer than the map's own points: turf and pebbles on the flat, cracks in the rock; it fades with distance.
                float2 p = i.w.xz; float rough = slope.b;
                float s1 = Seen(p, 6), s2 = Seen(p, 15), s3 = Seen(p, 37);
                float3 d1 = NoiseD(p * 6 + 3.1), d2 = NoiseD(p * 15 + 11.7), d3 = NoiseD(p * 37);
                float2 bump = d1.xy * s1 * 0.30 + d2.xy * s2 * 0.26 + d3.xy * s3 * 0.16;
                n0 = normalize(n0 - float3(bump.x, 0, bump.y) * lerp(0.55, 1.5, rough));
                float grain = (d1.z - 0.5) * 0.30 * s1 + (d2.z - 0.5) * 0.34 * s2 + (d3.z - 0.5) * 0.30 * s3;
                float3 base = skin.rgb * (1 + grain * lerp(0.9, 1.3, rough));
                float lum = dot(base, float3(0.3, 0.59, 0.11));
                // The land keeps its own look; the holder's colour lies over it as a thin glaze that deepens to the border.
                // Whose land it is, at a glance: a flat fill in the holder's colour (parchment tan for nobody's, pale
                // blue-grey for the ice) over the land's own look, which still shows through.
                float3 fill = tint.rgb * (0.70 + 0.55 * saturate(lum * 1.6));
                base = lerp(base, fill, lerp(0.66, 0.34, step(0.5, tint.a)) * (1 - edge.a)); // nobody's land keeps its hills, rivers and plains
                // Unknown land lies under a faint parchment fog: the shape of the coast shows, nothing on it.
                float fog = max(edge.a, region.z) * (0.80 + 0.12 * Noise2(i.w.xz * 0.9 + _WtTime * 0.02));
                base = lerp(base, float3(0.30, 0.27, 0.23) * (0.92 + 0.16 * Noise2(i.w.xz * 3.1)), fog);
                // and hatched, as charts mark land nobody has walked
                float hl = frac((i.w.x + i.w.z) * 1.3), hw = fwidth((i.w.x + i.w.z) * 1.3) + 0.02;
                base = lerp(base, float3(0.62, 0.55, 0.43), (smoothstep(0.0, hw, hl) - smoothstep(0.16, 0.16 + hw, hl)) * fog * 0.55);
                n0 = normalize(lerp(n0, float3(0, 1, 0), fog * 0.7));
                base = lerp(base, float3(0.92, 0.88, 0.78), edge.b * 0.75 * (1 - edge.a)); // a thin pale line round every region
                // The hags' rot: dark veins first, then the whole skin of the land.
                float free = step(0.5, tint.a), b = (tint.a - free * 0.5) / 0.49;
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
                float3 n = normalize(n0 - float3(gx, 0, gy) * 1.3);
                float3 cord = tint.rgb * 0.42; // the border: a darker line of the same colour
                float3 albedo = lerp(base, cord, edge.r * 0.9);
                float3 c = Lit(albedo, n, lerp(shade, 1, edge.r * 0.6), saturate(skin.a / 0.85));
                c += tint.rgb * (edge.g * edge.g * 0.75 + edge.r * 0.30) * (1 - edge.a); // a soft glow along the nation's border
                c += (tint.rgb * 0.6 + 0.16) * region.w * (0.55 + 2.6 * edge.g * edge.g + 2.2 * edge.r); // the picked region's edge burns brighter
                // Wet sand at the water's edge, snow that sparkles, fire in the mountain.
                c *= lerp(0.62, 1, smoothstep(0.0, 0.16, i.w.y - region.x));
                float3 h = normalize(_WtSun.xyz + normalize(_WtEye.xyz - i.w));
                c += SunColour() * pow(saturate(dot(n, h)), 34) * 0.22 * smoothstep(0.45, 0.85, lum) * shade;
                float crust = Noise2(p * 9 + float2(0, _WtTime * 0.12)) * 0.6 + d2.z * 0.4, hot = slope.a * smoothstep(0.15, 0.62, slope.a * 0.65 + crust * 0.5);
                c = lerp(c, lerp(float3(1.5, 0.16, 0.02), float3(4.2, 1.7, 0.35), saturate(hot * 1.5 - 0.5)) * (0.85 + 0.15 * sin(_WtTime * 1.3 + p.x)), saturate(hot * 1.4));
                c *= smoothstep(-0.5, 0.05, i.w.y - region.x) * 0.75 + 0.25;
                // Every coast in ink.
                float coast = (128 - SAMPLE_TEXTURE2D_LOD(_WtSea, sampler_linear_clamp, uv, 0).r * 255) * 0.5;
                c = lerp(c, float3(0.035, 0.025, 0.02), (1 - smoothstep(0.7, 1.9, coast)) * 0.92);
                return float4(Finish(c, i.w), 1);
            }
            ENDHLSL
        }
    }
}
