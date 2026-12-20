// The chart: the sea inside its border, deep and blue away from the coast, with moving light, foam along every shore, a
// compass rose and faint sailing lines drawn on it; then the chart's scale border and its worn paper edge.
Shader "AgeOfVillages/WarSea"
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
            TEXTURE2D(_WtSea); TEXTURE2D(_WtShade); SAMPLER(sampler_linear_clamp);
            float4 _WtRose; // xy where the compass rose lies, z how far it reaches
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V Vert(float3 pos : POSITION) { V o; o.w = pos; o.pos = mul(_WtVP, float4(pos, 1)); return o; }

            float Ray(float turns, float waist) { float a = abs(frac(turns + 0.5) - 0.5) * 1.5708 * 2; return 1 / (cos(a) + waist * sin(a)); }

            // How strongly the rose's ink shows: x light gold, y dark.
            float2 Rose(float2 p)
            {
                float2 d = p - _WtRose.xy; float r = length(d) / max(_WtRose.z, 0.01);
                if (r > 1.25) return 0;
                float a = atan2(d.x, d.y) / 6.28319, soft = fwidth(r) + 0.004;
                // North's point is the longest.
                float reach4 = Ray(a * 4, 5.5) * (abs(a) < 0.125 ? 1.18 : 1), reach8 = Ray(a * 4 + 0.5, 4.2) * 0.66;
                float star = 1 - smoothstep(-soft, soft, r - max(reach4, reach8));
                float side = reach4 > reach8 ? step(0, frac(a * 4 + 0.5) - 0.5) : step(0, frac(a * 4) - 0.5);
                float ring = 1 - smoothstep(0.0, soft * 1.5, abs(r - 0.52) - 0.008);
                ring = max(ring, 1 - smoothstep(0.0, soft * 1.5, abs(r - 0.60) - 0.016));
                ring = max(ring, (1 - smoothstep(0, soft, abs(r - 0.56) - 0.03)) * step(0.5, frac(a * 36)) * 0.8);
                float hub = 1 - smoothstep(-soft, soft, r - 0.075);
                return float2(max(star * side, max(ring, hub)), star * (1 - side));
            }

            float Tear(float2 p) { return 4.1 + (Noise2(p * 0.55) - 0.5) * 1.3 + (Noise2(p * 2.4) - 0.5) * 0.5; }

            float3 Paper(float3 w, float out1)
            {
                float2 p = w.xz;
                bool alongX = abs(p.y) / _WtSize.y > abs(p.x) / _WtSize.x; // a side of the border that runs east and west
                float along = alongX ? p.x : p.y;
                float worn = Fbm3(p * 0.35) * 0.55 + Fbm3(p * 2.1) * 0.45, spots = smoothstep(0.66, 0.85, Noise2(p * 0.8 + 4));
                float3 paper = lerp(float3(0.47, 0.34, 0.19), float3(0.78, 0.64, 0.42), worn) * (1 - 0.25 * spots);
                float tear = Tear(p);
                paper *= lerp(0.45, 1, smoothstep(0, 1.1, tear - out1));
                float soft = fwidth(out1) + 0.01;
                float dark = step(0.5, frac(along / 7.2));
                float3 band = lerp(float3(0.80, 0.70, 0.50), float3(0.16, 0.09, 0.045), dark) * (0.8 + 0.4 * worn);
                float inBand = smoothstep(0.16 - soft, 0.16 + soft, out1) * (1 - smoothstep(0.82 - soft, 0.82 + soft, out1));
                float inLine = 1 - smoothstep(1.0 - soft, 1.0 + soft, out1);
                float thin = 1 - smoothstep(0, soft, abs(out1 - 1.45) - 0.03);
                float3 col = lerp(paper, float3(0.12, 0.07, 0.035), max(inLine, thin * 0.6));
                col = lerp(col, band, inBand);
                return col * (SunColour() * 0.52 + SkyColour() * 0.9);
            }

            float4 Frag(V i) : SV_Target
            {
                float2 uv = MapUv(i.w), p = i.w.xz; float t = _WtTime;
                float2 q = abs(p) - _WtSize.xy * 0.5; float out1 = max(q.x, q.y);
                clip(Tear(p) - out1); // the chart's torn edge
                if (out1 > 0) return float4(Finish(Paper(i.w, out1), i.w), 1);
                float far = (SAMPLE_TEXTURE2D_LOD(_WtSea, sampler_linear_clamp, uv, 0).r * 255 - 128) * 0.5; // points off the coast
                // The swell: three layers of waves crossing each other.
                float3 a = NoiseD(p * 0.62 + t * float2(0.10, 0.05)), b = NoiseD(p * 1.7 + t * float2(-0.13, 0.11)), c = NoiseD(p * 4.3 + t * float2(0.21, -0.26));
                float fine = Seen(p, 4.3), finer = Seen(p, 11);
                float3 e = NoiseD(p * 11 - t * float2(0.4, 0.3));
                float2 lean = a.xy * 0.13 + b.xy * 0.11 + c.xy * 0.09 * fine + e.xy * 0.06 * finer;
                float3 n = normalize(float3(-lean.x, 1, -lean.y)), v = normalize(_WtEye.xyz - i.w);
                float swell = a.z * 0.5 + b.z * 0.32 + c.z * 0.18;
                float3 deep = float3(0.007, 0.034, 0.064), mid = float3(0.013, 0.068, 0.102), shoal = float3(0.055, 0.20, 0.21);
                float3 col = lerp(shoal, mid, smoothstep(0, 8, far + (b.z - 0.5) * 4)); col = lerp(col, deep, smoothstep(6, 38, far + (a.z - 0.5) * 16));
                col *= 0.80 + 0.42 * swell;
                float shade = SAMPLE_TEXTURE2D_LOD(_WtShade, sampler_linear_clamp, uv, 0).r;
                col *= 0.55 + 0.45 * shade;
                float day = saturate(dot(n, _WtSun.xyz));
                col *= SunColour() * day * 0.75 + SkyColour() * 1.1;
                // The sky lies on the slopes that face away, the lamp breaks into glints on the crests.
                float graze = pow(1 - saturate(dot(n, v)), 3);
                col += SkyColour() * graze * 0.20;
                float3 h = normalize(_WtSun.xyz + v); float nh = saturate(dot(n, h));
                col += SunColour() * (pow(nh, 26) * 0.05 + pow(nh, 320) * 0.5 * fine) * shade;
                // Foam: a ragged white line on the shore, a thinner one further out that breathes, a last faint one.
                float lace = Noise2(p * 3.1 + t * 0.10) * 0.6 + Noise2(p * 8.3 - t * 0.16) * 0.4, breath = sin(t * 0.7 + Noise2(p * 0.25) * 6) * 0.6;
                float foam = smoothstep(0.30, 0.62, lace + (1 - smoothstep(0.2, 2.6, far)) * 0.75) * (1 - smoothstep(1.0, 3.2, far)) * smoothstep(0.6, 1.4, far);
                foam = max(foam, saturate(1 - abs(far - 4.9 - breath * 1.5 + (lace - 0.5) * 3) * 0.9) * smoothstep(0.34, 0.60, lace) * 0.60);
                foam = max(foam, saturate(1 - abs(far - 9.5 - breath + (lace - 0.5) * 5) * 0.8) * smoothstep(0.45, 0.66, lace) * 0.22);
                col = lerp(col, float3(0.86, 0.92, 0.92) * (SunColour() * 0.42 + SkyColour() * 0.6), foam * 0.85);
                col = lerp(col, float3(0.035, 0.025, 0.02), (1 - smoothstep(0.35, 1.1, far)) * 0.9); // the coast's ink, on the water side
                // Sailing lines and the compass rose, in pale ink under the moving light.
                float2 d = p - _WtRose.xy; float len = length(d), ang = atan2(d.x, d.y);
                float wide = length(fwidth(p)) * 0.6 + 0.012;
                float lines = (1 - smoothstep(wide, wide * 2, abs(sin(ang * 8)) * len / 8)) * smoothstep(_WtRose.z * 0.9, _WtRose.z * 1.5, len) * 0.045;
                float2 grid = abs(frac(p / 25.6 + 0.5) - 0.5) * 25.6; lines = max(lines, (1 - smoothstep(wide, wide * 2, min(grid.x, grid.y))) * 0.03);
                lines *= smoothstep(3, 9, far);
                float2 ink = Rose(p) * smoothstep(1, 5, far);
                float3 gold = float3(0.78, 0.62, 0.36) * (SunColour() * 0.5 + SkyColour() * 0.5);
                col = lerp(col, gold, lines); col = lerp(col, gold, ink.x * 0.80); col = lerp(col, gold * 0.22, ink.y * 0.80);
                // The chart's inner shadow under its border.
                col *= lerp(0.62, 1, smoothstep(0, 1.6, -out1));
                return float4(Finish(col, i.w), 1);
            }
            ENDHLSL
        }
    }
}
