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
        float3 Out(float3 c, float3 w) { return Finish(c, w); }
        // Long grain with knots, worn pale where hands pass, dark under the chart's edge and beside the frame.
        float3 Wood(float3 a, float3 n, float3 w)
        {
            bool turned = abs(w.x) > 57.2 && abs(w.z) < 42.4; // the frame's side rails run the other way
            float2 p = turned ? w.zx : w.xz; p.y += w.y * 1.7;
            float bend = Noise2(p * float2(0.07, 0.5)) * 2.2, rings = Noise2(float2(p.x * 0.10, p.y * 2.6 + bend) + 3);
            float grain = Noise2(float2(p.x * 0.7, p.y * 17 + bend * 5)) * Seen(w.xz, 12), pore = Noise2(float2(p.x * 2.6, p.y * 46)) * Seen(w.xz, 30);
            a *= 0.52 + 0.55 * rings + 0.32 * grain + 0.22 * pore - 0.1;
            float3 c = Lit(a, n, 1);
            float3 v = normalize(_WtEye.xyz - w), h = normalize(_WtSun.xyz + v);
            c += SunColour() * pow(saturate(dot(n, h)), 22) * 0.07 * (0.4 + grain);
            if (w.y < 0)
            {
                float2 q = abs(w.xz) - (_WtSize.xy * 0.5 + 3.9); float d = max(q.x, q.y);
                c *= 0.30 + 0.70 * smoothstep(-0.2, 1.7, d);
                float2 r = _WtSize.xy * 0.5 + 6.2 - abs(w.xz); float e = min(r.x, r.y);
                c *= e > 0 ? 0.55 + 0.45 * smoothstep(0, 1.0, e) : 0.5 + 0.5 * smoothstep(2.4, 5.5, -e);
            }
            return c;
        }
        float3 Brass(float3 a, float3 n, float3 w)
        {
            float3 g = NoiseD(w.xz * 9); float worn = Noise2(w.xz * 1.6);
            n = normalize(n - float3(g.x, 0, g.y) * 0.05 * Seen(w.xz, 9));
            float3 v = normalize(_WtEye.xyz - w), h = normalize(_WtSun.xyz + v), r = reflect(-v, n);
            float3 c = Lit(a * (0.45 + 0.35 * worn), n, 1);
            c += a * SunColour() * (pow(saturate(dot(n, h)), 40) * 1.5 + pow(saturate(dot(n, h)), 6) * 0.30);
            return c + a * SkyColour() * saturate(r.y) * 0.35;
        }
        // A soft puff facing the viewer: its edge and its lights come from drifting noise.
        float3 Spread(float3 foot, float2 at, float2 size) { return foot + float3(1, 0, 0) * at.x * size.x + _WtUp.xyz * at.y * size.y; }
        float2 PuffLook(float2 q, float seed)
        {
            float n = Fbm3(q * 1.5 + seed + _WtTime * float2(0.035, 0.012)), r = length(q);
            float a = smoothstep(0.02, 0.62, (1 - r) * 0.95 + (n - 0.5) * 1.15 * (1 - r * 0.35));
            return float2(a * smoothstep(1, 0.8, r), saturate(0.50 + (q.y * 0.65 - q.x * 0.40) * 0.45 + (n - 0.5) * 1.1));
        }
        ENDHLSL

        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x];
                float3 p = i.pos; float3 n = i.n;
                if (i.info.y > 1.5 && i.info.y < 2.5)
                {
                    // Leaves wither and shrink as the blight takes hold, and lean with the wind.
                    p = i.foot + (p - i.foot) * float3(1 - 0.55 * r.y, 1 - 0.25 * r.y, 1 - 0.55 * r.y);
                    p.x += sin(_WtTime * 1.4 + i.foot.x * 0.9 + i.foot.z * 0.7) * i.info.w * 0.05 * (1 - r.y);
                }
                else if (i.info.y > 0.5 && i.info.y < 1.5)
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
                float3 n = normalize(i.n);
                if (i.info.y > 3.5) return float4(Out(i.info.y > 4.5 ? Brass(a, n, i.w) : Wood(a, n, i.w), i.w), 1);
                // Leaves in clumps, stone and plank with a tooth to them: finer than the mesh, and gone before it would shimmer.
                bool leaf = i.info.y > 1.5;
                float f = leaf ? 26 : 34, see = Seen(i.w.xz, f * 0.8);
                float3 g = NoiseD(i.w.xz * f + i.w.y * 19), g2 = NoiseD(float2(i.w.x + i.w.z, i.w.y) * f * 1.3);
                n = normalize(n - float3(g.x, g2.y, g.y) * (leaf ? 0.34 : 0.12) * see);
                a *= 1 + ((g.z - 0.5) * 0.5 + (g2.z - 0.5) * 0.5) * (leaf ? 0.95 : 0.45) * see;
                float lum = dot(a, float3(0.3, 0.59, 0.11));
                if (leaf) a = lerp(a, float3(0.07, 0.06, 0.045) + lum * 0.2, saturate(i.more.z * 1.4));
                a = lerp(a, float3(0.48, 0.40, 0.29) * (0.8 + lum * 0.4), i.info.x * 0.9); // under the fog
                float3 c = Lit(a, n, 1, leaf ? lerp(0.62, 1, saturate(n.y * 0.5 + 0.6)) : 1);
                if (leaf) c += a * SunColour() * 0.16 * saturate(0.4 - dot(n, _WtSun.xyz)); // light through the leaves
                c += a * i.info.w * 0.45;
                float burn = i.info.z > 1.2 ? 0.8 + 0.2 * sin(_WtTime * 2 + i.w.x * 3) : _WtSun.w * _WtExtra.x;
                c = lerp(c, i.c.rgb * 2.4, saturate(i.info.z * burn));
                return float4(Out(c, i.w), 1);
            }
            ENDHLSL
        }

        Pass // clouds
        {
            ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x]; bool loose = i.info.z > 0.5; float k = loose ? 1 : 0; // never over land: unknown land wears its hatched fog
                float seed = i.n.z;
                float2 away = normalize(float2(sin(i.foot.x * 3.1 + i.foot.z), cos(i.foot.z * 2.7 - i.foot.x)) + 0.001);
                float3 foot = i.foot + float3(away.x, 0.5, away.y) * (1 - k) * 2.6;
                foot.x += loose ? sin(_WtTime * 0.021 + i.foot.z) * 2 : sin(_WtTime * 0.11 + i.foot.z * 0.6) * 0.35;
                float3 p = Spread(foot, i.uv, i.n.xy * (0.45 + 0.55 * k)); p.y += r.x;
                p += normalize(_WtEye.xyz - p) * 1.6; // clear of the land it lies on
                o.w = p; o.n = float3(0, 1, 0); o.pos = mul(_WtVP, float4(p, 1)); o.c = float4(ToLinear(i.c.rgb), k * (loose ? 0.62 : 0.74)); o.info = float4(i.info.xyz, seed); o.more = float3(i.uv, r.w);
                if (k < 0.004) o.pos = float4(2, 2, 2, 1);
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float2 look = PuffLook(i.more.xy, i.info.w);
                float3 c = i.c.rgb * lerp(SkyColour() * 1.55 + 0.12, SunColour() * 0.58 + SkyColour() * 0.7, look.y);
                if (i.info.z > 0.5) c = lerp(float3(0.70, 0.70, 0.74), float3(1.05, 1.0, 0.93), look.y) * (SunColour() * 0.32 + 0.45); // the rim's clouds: soft and light, as painted
                c *= 1 + i.more.z * 0.25;
                return float4(Out(c, i.w), i.c.a * look.x);
            }
            ENDHLSL
        }

        Pass // the hags' mist
        {
            ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            V Vert(A i)
            {
                V o; float4 r = _WtRegion[(int)i.info.x]; float k = smoothstep(0.08, 0.9, r.y) * (1 - r.z);
                float3 foot = i.foot; foot.x += sin(_WtTime * 0.23 + foot.z) * 0.5; foot.z += cos(_WtTime * 0.19 + foot.x * 1.7) * 0.4;
                float3 p = Spread(foot, i.uv, i.n.xy * (0.5 + 0.5 * k)); p.y += r.x; p += normalize(_WtEye.xyz - p) * 0.9;
                o.w = p; o.n = float3(0, 1, 0); o.pos = mul(_WtVP, float4(p, 1)); o.c = float4(ToLinear(i.c.rgb), k); o.info = float4(i.info.xyz, i.n.z); o.more = float3(i.uv, 0);
                if (k < 0.004) o.pos = float4(2, 2, 2, 1);
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float2 look = PuffLook(i.more.xy, i.info.w);
                float3 c = i.c.rgb * (0.45 + 0.75 * look.y + 0.2 * sin(_WtTime * 0.9 + i.w.x));
                return float4(Out(c, i.w), i.c.a * look.x * 0.42);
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
                else if (k < 1.5) { c.a *= smoothstep(0.02, 0.1, 0.5 - abs(frac(i.more.y * 0.9) - 0.5) - 0.24); }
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
                float torn = Fbm3(i.w.xz * 2.6 + i.w.y * 1.9 - _WtTime * 0.2);
                return float4(Out(c, i.w), i.c.a * smoothstep(0.1, 0.9, face) * smoothstep(0.22, 0.62, torn + face * 0.3 - 0.1));
            }
            ENDHLSL
        }
    }
}
