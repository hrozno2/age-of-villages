// Works out, once per change of hands, what colour every point of the map wears: the holder's tint and the blight (pass
// 0), and the borders (pass 1: the line, its glow, the faint line between lands of one holder, unknown land). Each
// point is worked out from the four map points round it, so lines stay smooth at twice the map's size.
Shader "AgeOfVillages/WarCompose"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "WarCommon.hlsl"
        #pragma vertex Vert
        #pragma target 4.5
        Texture2D<float> _WtId, _WtFlow;
        Texture2D<float4> _WtBorder;
        float4 _WtNow[40];   // rgb the holder's colour, w kind: 0 nobody, 1 a rival, 2 the player, 3 unknown land, 4 the ice
        float4 _WtWas[40];   // the same before the region changed hands
        float4 _WtTurn[40];  // x holder now, y holder before, z how far the new colour has run (1 all), w blight

        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        V Vert(uint id : SV_VertexID)
        {
            V o; float2 uv = float2((id << 1) & 2, id & 2);
            o.pos = float4(uv * 2 - 1, 0, 1);
            #if UNITY_UV_STARTS_AT_TOP
            uv.y = 1 - uv.y;
            #endif
            o.uv = uv; return o;
        }
        struct Spot { float3 tint; float blight, kind, edge, glow, inner, unknown, land, free; };
        int Id(int2 p) { return (int)round(_WtId.Load(int3(clamp(p, 0, (int2)_WtSize.zw - 1), 0)) * 255); }
        float Holder(int r) { return r > 250 ? -9 : _WtTurn[min(r, 39)].x; }
        Spot At(int2 p)
        {
            Spot s = (Spot)0;
            int r = Id(p);
            if (r > 254) return s;
            s.land = 1;
            if (r > 250) { s.tint = float3(0.52, 0.64, 0.76); s.kind = 4; return s; }
            p = clamp(p, 0, (int2)_WtSize.zw - 1);
            float4 now = _WtNow[r], was = _WtWas[r], turn = _WtTurn[r];
            float flow = _WtFlow.Load(int3(p, 0)), holder = turn.x, front = 0;
            if (turn.z < 1)
            {
                float d = flow - turn.z * 1.04;
                if (d > 0) { now = was; holder = turn.y; }
                front = saturate(1 - abs(d) * 14);
            }
            s.tint = now.rgb; s.kind = now.w; s.blight = turn.w; s.unknown = now.w > 2.5 ? 1 : 0; s.free = now.w < 0.5 ? 1 : 0;
            float4 b = _WtBorder.Load(int3(p, 0));
            float d1 = b.x * 25, d2 = b.z * 25; int n1 = (int)round(b.y * 255), n2 = (int)round(b.w * 255);
            float outer = 99, shore = 99, inner = 99;
            if (n1 > 250) shore = d1; else if (Holder(n1) != holder) outer = d1; else inner = d1;
            if (n2 > 250) shore = min(shore, d2); else if (Holder(n2) != holder) outer = min(outer, d2); else inner = min(inner, d2);
            bool held = now.w > 0.5 && now.w < 2.5; bool mine = now.w > 1.5 && now.w < 2.5;
            float w = mine ? 3.6 : 3.2;
            if (held)
            {
                s.edge = max(saturate(w + 0.5 - outer), saturate(w * 0.62 + 0.5 - shore));
                s.glow = max(exp(-outer / (mine ? 8.5 : 6.5)), 0.85 * exp(-shore / (mine ? 7.0 : 5.5)));
                s.inner = saturate(1.1 - inner);
            }
            else s.inner = max(saturate(1.2 - outer) * 0.8, saturate(1.1 - inner));
            s.glow = max(s.glow, front); s.edge = max(s.edge, front * 0.8);
            return s;
        }
        // Four points mixed by how near they lie; the sea counts for nothing.
        void Around(float2 uv, out Spot o)
        {
            float2 q = uv * _WtSize.zw - 0.5; int2 i = (int2)floor(q); float2 f = q - i;
            o = (Spot)0; float sum = 0;
            for (int k = 0; k < 4; k++)
            {
                int2 c = int2(k & 1, k >> 1); float w = (c.x ? f.x : 1 - f.x) * (c.y ? f.y : 1 - f.y);
                Spot s = At(i + c); w = max(w, 0.0001) * s.land; sum += w;
                o.tint += s.tint * w; o.blight += s.blight * w; o.free += s.free * w; o.edge += s.edge * w; o.glow += s.glow * w; o.inner += s.inner * w; o.unknown += s.unknown * w;
            }
            sum = max(sum, 0.00001);
            o.tint /= sum; o.blight /= sum; o.free /= sum; o.edge /= sum; o.glow /= sum; o.inner /= sum; o.unknown /= sum;
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { Spot s; Around(i.uv, s); return float4(s.tint, s.blight * 0.49 + step(0.5, s.free) * 0.5); } // alpha: blight, and over a half for nobody's land
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { Spot s; Around(i.uv, s); return float4(s.edge, s.glow, s.inner, s.unknown); }
            ENDHLSL
        }
    }
}
