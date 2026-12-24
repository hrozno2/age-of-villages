// A flash flood in a river's bed (MapEventView.Flood.cs): muddy water that climbs out of the bed behind a foaming front,
// fills it to the drawn bank, and behind its tail thins, draws back to the middle and is gone. The mesh lies still; how far
// the front has come is one number, so nothing is built while it runs. uv: x how deep in the bed (0 at the drawn bank, 1 in
// mid-stream), y tiles along the flood's line, z tiles across it, w 0 at a bridge's deck and 1 away from it; the normal
// holds the way the bed deepens. Drawn after the fog of war, which it takes on itself; it needs no depth or opaque
// texture, so Low has it too.
Shader "AgeOfVillages/FloodWater"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Mud ("Mid-stream", Color) = (0.452, 0.382, 0.288, 1)
        _Silt ("At the bank", Color) = (0.685, 0.604, 0.475, 1)
        _Foam ("Foam", Color) = (1, 0.988, 0.965, 1)
        _Sky ("Sky reflection", Color) = (0.62, 0.72, 0.8, 1)
        _Front ("Front (tiles along)", Float) = 0
        _Length ("Front to tail (tiles)", Float) = 60
        _Drain ("Tail to dry bed (tiles)", Float) = 16
        _Way ("The way it runs", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-30" "IgnoreProjector" = "True" }
        Pass
        {
            Name "FloodWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Mud, _Silt, _Foam, _Sky;
                float4 _Way;
                float _Front, _Length, _Drain;
            CBUFFER_END
            float _ViewTime; // the view clock (ViewClock.cs): stands still while the match is paused

            struct Attributes { float4 positionOS : POSITION; float3 deeper : NORMAL; float4 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 uv : TEXCOORD1;
                float3 slope : TEXCOORD2; // of the surface along x and z; z: the fog
            };

            // How high the water stands over the river: d deep in the bed, b tiles behind the front.
            float Rise(float d, float b, float open)
            {
                float dry = saturate((b - _Length) / _Drain);
                float crest = exp(-max(b - 0.7, 0) / 1.3);
                float body = 0.05 + 0.2 * smoothstep(0, 0.85, d - dry) + 0.36 * crest * smoothstep(0, 0.4, d);
                return smoothstep(0, 0.7, b) * (1 - dry) * lerp(0.02, body, open);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float d = input.uv.x, b = _Front - input.uv.y, open = input.uv.w;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz) + float3(0, Rise(d, b, open), 0);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv.xyz;
                float byDepth = (Rise(d + 0.05, b, open) - Rise(d - 0.05, b, open)) * 10;
                float byWay = (Rise(d, b - 0.1, open) - Rise(d, b + 0.1, open)) * 5;
                o.slope = float3(input.deeper.xz * byDepth + _Way.xz * byWay, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv); }

            half4 Frag(Varyings input) : SV_Target
            {
                float d = input.uv.x, b = _Front - input.uv.y, across = input.uv.z;
                float dry = saturate((b - _Length) / _Drain);
                half full = 1 - smoothstep(_Length - 0.5, _Length + 0.5, b); // the flood itself, front to tail
                half boil = exp(-max(b, 0) / 3.5);
                // Drawn out down the stream: long streaks, and the riffles between them.
                float run = input.uv.y - _ViewTime * 7;
                half4 streak = Noise(float2(run * 0.03, across * 0.17));
                float2 at = float2(run * 0.13 + 0.37, across * 0.3 + 0.11);
                half4 rough = Noise(at);
                half2 bump = half2(Noise(at + float2(0.012, 0)).r, Noise(at + float2(0, 0.012)).r) - rough.r;
                bump *= half2(10.8, 25) * (0.13 + 0.45 * boil) * (1 - dry); // tiles of height a tile
                float2 slope = input.slope.xy + _Way.xz * bump.x + float2(-_Way.z, _Way.x) * bump.y;
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                half3 col = lerp(_Silt.rgb, _Mud.rgb, smoothstep(0, 0.7, d - dry)) * (0.6 + 0.8 * streak.a);
                // Foam: heaped on the crest, in threads down the stream, and along the bank.
                half fizz = (rough.r + rough.a) * 0.375 + rough.g * 0.25;
                half heaped = smoothstep(0.46, 0.66, fizz * 1.15 + 0.52 * exp(-max(b - 0.6, 0) / 1.9) - 0.3);
                half2 thread = 1 - smoothstep(0, 0.035, abs(streak.ra - half2(0.5, 0.56) + (rough.ar - 0.5) * 0.1));
                thread *= smoothstep(0.38, 0.52, streak.ar); // broken up, so that none closes to a ring
                half threads = max(thread.x, thread.y * 0.8) * smoothstep(0.38, 0.62, fizz) * 0.75;
                half shore = (1 - smoothstep(0.03, 0.17, d - dry - (rough.r - 0.5) * 0.14)) * smoothstep(0.36, 0.52, fizz);
                half foam = max(heaped, max(threads, shore)) * (0.25 + 0.75 * full);
                col = lerp(col, _Foam.rgb * (0.45 + 0.95 * smoothstep(0.25, 0.75, fizz)), foam);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                col *= sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation) + SampleSH(n);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half away = 1 - saturate(dot(n, v));
                col = lerp(col, _Sky.rgb, away * away * 0.35 * (1 - foam));
                half3 h = normalize(sun.direction + v);
                col += sun.color * pow(saturate(dot(n, h)), 90) * (0.5 * sun.shadowAttenuation) * (1 - 0.7 * foam);

                // Its edge is the river's own bank; the front is ragged, and never ahead of where the rules have it.
                half front = smoothstep(0, 0.22, b - (1 - fizz) * 1.3 + 0.2);
                half alpha = smoothstep(-0.03, 0.07, d - dry - (rough.r - 0.5) * 0.05) * front * lerp(0.5 * (1 - dry), 0.97, full);
                // The shadow the crest throws on the clear water before it.
                half shade = 0.45 * smoothstep(-1, 0.1, b) * (1 - front) * smoothstep(0, 0.3, d);
                col *= alpha / max(alpha + shade, 0.001);
                col *= FogFactor(col, FogSightAt(input.positionWS.xz)); // fog of war
                return half4(MixFog(col, input.slope.z), alpha + shade);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
