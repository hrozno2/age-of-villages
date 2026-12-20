// The sea in the tray: deep away from the coast, pale over the shallows, three lines of surf that breathe in and out,
// and a slow swell catching the light.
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
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V Vert(float3 pos : POSITION) { V o; o.w = pos; o.pos = mul(_WtVP, float4(pos, 1)); return o; }
            float4 Frag(V i) : SV_Target
            {
                float2 uv = MapUv(i.w), p = i.w.xz; float t = _WtTime;
                float far = (SAMPLE_TEXTURE2D_LOD(_WtSea, sampler_linear_clamp, uv, 0).r * 255 - 128) * 0.5; // points off the coast
                float2 inside = saturate(min(uv, 1 - uv) * 40); if (inside.x * inside.y <= 0) far = 60;
                float a = Noise2(p * 0.9 + t * float2(0.10, 0.06)), b = Noise2(p * 2.1 - t * float2(0.09, 0.13)), c = Noise2(p * 4.7 + t * float2(0.2, -0.16));
                float swell = a * 0.5 + b * 0.32 + c * 0.18;
                float3 deep = float3(0.030, 0.105, 0.145), mid = float3(0.052, 0.185, 0.215), shoal = float3(0.16, 0.40, 0.39);
                float3 col = lerp(shoal, mid, smoothstep(0, 9, far)); col = lerp(col, deep, smoothstep(8, 42, far));
                col *= 0.78 + 0.5 * swell;
                // Glints along the crests, strongest towards the light.
                float crest = smoothstep(0.60, 0.78, swell) * smoothstep(0.45, 0.75, c);
                col += SunColour() * crest * 0.045;
                float wob = (Noise2(p * 1.6 + t * 0.12) - 0.5) * 3.2, breath = sin(t * 0.7 + Noise2(p * 0.25) * 6) * 0.7;
                float surf = saturate(1 - abs(far - 1.4 - breath + wob * 0.4) * 0.9) * 0.85 + saturate(1 - abs(far - 5.0 - breath * 1.4 + wob) * 1.1) * 0.35 + saturate(1 - abs(far - 10 + wob * 1.4) * 1.2) * 0.14;
                col = lerp(col, float3(0.74, 0.82, 0.80), surf * (0.55 + 0.45 * b));
                col *= lerp(float3(1, 1, 1), float3(0.52, 0.55, 0.75), _WtSun.w);
                col *= 0.6 + 0.4 * SAMPLE_TEXTURE2D_LOD(_WtShade, sampler_linear_clamp, uv, 0).r;
                return float4(col * Vignette(i.w), 1);
            }
            ENDHLSL
        }
    }
}
