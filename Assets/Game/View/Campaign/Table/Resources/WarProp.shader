// Things standing on the war table. Vertex info: x region, y kind (0 solid, 1 cloth, 2 leaf, 3 puff), z lamp glow,
// w height. Pass 0 solid things; pass 1 clouds over unknown land; pass 2 the hags' mist; pass 3 flat marks (trails);
// pass 4 smoke and other loose puffs placed by matrix.
Shader "AgeOfVillages/WarProp"
{
    Properties { _Emblem ("Emblem", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "WarCommon.hlsl"
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma target 4.5
        TEXTURE2D(_Emblem); SAMPLER(sampler_linear_clamp);
        float4 _WtColour;  // rgb a colour over the thing, a how strong it shows
        float4 _WtExtra;   // x how much the lamps burn, y lift, z wind, w free
        struct A { float3 pos : POSITION; float3 n : NORMAL; float4 c : COLOR; float4 info : TEXCOORD0; float3 foot : TEXCOORD1; float2 uv : TEXCOORD2; };
        struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; float4 info : TEXCOORD3; float3 more : TEXCOORD4; };
        float3 Out(float3 c, float3 w) { return c * Vignette(w); }
        ENDHLSL

        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x];
                float3 p = i.pos; float3 n = i.n;
                if (i.info.y > 1.5)
                {
                    // Leaves wither and shrink as the blight takes hold, and lean with the wind.
                    p = i.foot + (p - i.foot) * float3(1 - 0.55 * r.y, 1 - 0.25 * r.y, 1 - 0.55 * r.y);
                    p.x += sin(_WtTime * 1.4 + i.foot.x * 0.9 + i.foot.z * 0.7) * i.info.w * 0.05 * (1 - r.y);
                }
                else if (i.info.y > 0.5)
                {
                    float u = i.uv.x, at = TransformObjectToWorld(i.foot).x, wave = sin(_WtTime * 3.1 + at - u * 5.2);
                    p.z += wave * 0.16 * u; p.y -= u * u * 0.10 + cos(_WtTime * 2.3 - u * 4) * 0.03 * u;
                    n = normalize(float3(cos(_WtTime * 3.1 + at - u * 5.2) * 0.55 * u, 0.45, -0.75));
                }
                p.y += r.x;
                o.w = TransformObjectToWorld(p); o.w.y += _WtExtra.y;
                o.n = TransformObjectToWorldDir(n); o.pos = mul(_WtVP, float4(o.w, 1));
                o.c = float4(ToLinear(i.c.rgb), 1); o.info = i.info; o.more = float3(i.uv, r.y);
                o.info.x = r.z; o.info.w = r.w;
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float3 a = i.c.rgb; float shade = 1;
                if (i.info.y > 0.5 && i.info.y < 1.5)
                {
                    // The flag: its cloth in the holder's colour, the emblem on it, a swallow tail.
                    float2 uv = i.more.xy;
                    if (uv.x > 0.80 + abs(uv.y - 0.5) * 0.40) discard;
                    float4 e = SAMPLE_TEXTURE2D(_Emblem, sampler_linear_clamp, float2((uv.x - 0.07) * 1.56, (uv.y - 0.5) * 1.12 + 0.5));
                    a = lerp(_WtColour.rgb, e.rgb, e.a);
                    float hem = step(uv.y, 0.07) + step(0.93, uv.y); a = lerp(a, a * 0.55, saturate(hem));
                    shade = 0.78 + 0.22 * i.n.x + 0.2;
                    float3 c = a * (SunColour() * 0.55 * shade + SkyColour() * 0.7 + 0.12);
                    return float4(Out(c + a * 0.18, i.w), 1);
                }
                float lum = dot(a, float3(0.3, 0.59, 0.11));
                if (i.info.y > 1.5) a = lerp(a, float3(0.07, 0.06, 0.045) + lum * 0.2, saturate(i.more.z * 1.4));
                a = lerp(a, lum.xxx, i.info.x * 0.85);
                float3 c = Lit(a, normalize(i.n), 1);
                c += a * i.info.w * 0.45;
                float burn = i.info.z > 1.2 ? 0.8 + 0.2 * sin(_WtTime * 2 + i.w.x * 3) : _WtSun.w * _WtExtra.x;
                c = lerp(c, i.c.rgb * 2.4, saturate(i.info.z * burn));
                return float4(Out(c, i.w), 1);
            }
            ENDHLSL
        }

        Pass // clouds
        {
            ZWrite Off ZTest LEqual Cull Back Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x]; float k = smoothstep(0, 1, r.z);
                float bob = sin(_WtTime * 0.35 + i.foot.x * 0.8 + i.foot.z * 1.3);
                float2 away = normalize(float2(sin(i.foot.x * 3.1 + i.foot.z), cos(i.foot.z * 2.7 - i.foot.x)) + 0.001);
                float3 foot = i.foot + float3(away.x, 0.5, away.y) * (1 - k) * 2.6;
                foot.x += sin(_WtTime * 0.11 + i.foot.z * 0.6) * 0.25;
                float3 p = foot + (i.pos - i.foot) * (0.35 + 0.65 * k) * (1 + 0.04 * bob); p.y += bob * 0.05 + r.x;
                o.w = p; o.n = i.n; o.pos = mul(_WtVP, float4(p, 1)); o.c = float4(ToLinear(i.c.rgb), k); o.info = i.info; o.more = float3(i.uv, r.w);
                if (k < 0.004) o.pos = float4(2, 2, 2, 1);
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(_WtEye.xyz - i.w);
                float face = saturate(dot(n, v));
                float s = saturate(dot(n, _WtSun.xyz) * 0.6 + 0.4);
                float3 c = i.c.rgb * (SunColour() * 0.55 * s + SkyColour() * 0.95) ;
                c *= 1 + i.more.z * 0.25;
                return float4(Out(c, i.w), i.c.a * smoothstep(0.08, 0.75, face) * 0.62);
            }
            ENDHLSL
        }

        Pass // the hags' mist
        {
            ZWrite Off ZTest LEqual Cull Back Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x]; float k = smoothstep(0.08, 0.9, r.y) * (1 - r.z);
                float3 foot = i.foot; foot.x += sin(_WtTime * 0.23 + foot.z) * 0.5; foot.z += cos(_WtTime * 0.19 + foot.x * 1.7) * 0.4;
                float3 p = foot + (i.pos - i.foot) * (0.4 + 0.6 * k); p.y += r.x;
                o.w = p; o.n = i.n; o.pos = mul(_WtVP, float4(p, 1)); o.c = float4(ToLinear(i.c.rgb), k); o.info = i.info; o.more = float3(i.uv, 0);
                if (k < 0.004) o.pos = float4(2, 2, 2, 1);
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float face = saturate(dot(normalize(i.n), normalize(_WtEye.xyz - i.w)));
                float3 c = i.c.rgb * (0.75 + 0.35 * sin(_WtTime * 0.9 + i.w.x));
                return float4(Out(c, i.w), i.c.a * smoothstep(0.15, 0.95, face) * 0.36);
            }
            ENDHLSL
        }

        Pass // trails, lanes, rivers, arrows: flat on the land. Kind 0 ruts, 1 lanes (dashed), 2 rivers, 3 a running arrow
        {
            ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha Offset -1, -1
            HLSLPROGRAM
            Texture2D<float> _WtId;
            V Vert(A i)
            {
                V o; o.w = i.pos; o.n = i.n;
                // Marks on a region rise with it.
                int id = (int)round(_WtId.Load(int3(clamp(MapUv(i.pos) * _WtSize.zw, 0, _WtSize.zw - 1), 0)) * 255);
                if (id < 39) o.w.y += _WtRegion[id].x;
                o.pos = mul(_WtVP, float4(o.w, 1)); o.c = float4(ToLinear(i.c.rgb), i.c.a); o.info = i.info; o.more = float3(i.uv, 0); return o; }
            float4 Frag(V i) : SV_Target
            {
                float4 c = i.c; float across = abs(i.more.x * 2 - 1), k = i.info.y;
                float soft = fwidth(across) + 0.02;
                c.a *= 1 - smoothstep(1 - soft, 1, across);
                if (k < 0.5) { c.a *= smoothstep(0.25, 0.75, abs(across - 0.2) + 0.2) * (0.55 + 0.45 * step(frac(i.more.y * 1.35), 0.72)); c.rgb *= SkyColour() + SunColour() * 0.5; }
                else if (k < 1.5) { c.a *= smoothstep(0.02, 0.1, 0.5 - abs(frac(i.more.y * 1.1) - 0.5) - 0.22); }
                else if (k < 2.5) c.rgb *= 0.9 + 0.35 * Noise2(float2(i.more.x * 2, i.more.y * 4 - _WtTime * 0.9));
                else { float run = frac(i.more.y * 0.55 - _WtTime * 0.45 - across * 0.18); c.rgb *= 0.75 + 1.1 * smoothstep(0.35, 0.95, run); c.a *= 0.65 + 0.35 * run; }
                return float4(Out(c.rgb, i.w), c.a * (k > 2.5 ? max(_WtColour.a, 0) : 1));
            }
            ENDHLSL
        }

        Pass // loose puffs: smoke, dust, steam
        {
            ZWrite Off ZTest LEqual Cull Back Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            V Vert(A i) { V o; o.w = TransformObjectToWorld(i.pos); o.n = TransformObjectToWorldDir(i.n); o.pos = mul(_WtVP, float4(o.w, 1)); o.c = _WtColour; o.info = i.info; o.more = float3(i.uv, 0); return o; }
            float4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n); float face = saturate(dot(n, normalize(_WtEye.xyz - i.w)));
                float3 c = i.c.rgb * (0.55 + 0.6 * saturate(dot(n, _WtSun.xyz))) * lerp(1, 0.6, _WtSun.w);
                return float4(Out(c, i.w), i.c.a * smoothstep(0.1, 0.85, face));
            }
            ENDHLSL
        }
    }
}
