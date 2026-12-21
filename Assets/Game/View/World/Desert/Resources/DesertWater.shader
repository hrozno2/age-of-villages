// Water for rivers, the arroyo's trickle and wells: clear in the shallows (the bed shows through, bent by ripples),
// tea-brown to green-blue with depth, a sky reflection at grazing angles, sun glints, and pale foam where it meets
// the bank (by scene depth, and by uv.x near 0 or 1 across a ribbon). Ribbons: uv.x 0..1 across, uv.y along in world
// units. Alpha-blended, after the opaque world; needs the depth and opaque textures (on in Medium and High).
Shader "AgeOfVillages/DesertWater"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Shallow ("Shallow", Color) = (0.42, 0.6, 0.6, 1)
        _Deep ("Deep", Color) = (0.13, 0.29, 0.33, 1)
        _Sky ("Sky reflection", Color) = (0.62, 0.72, 0.8, 1)
        _Foam ("Foam", Color) = (0.93, 0.9, 0.82, 1)
        _DepthScale ("Depth to deep (units)", Float) = 1.2
        _Flow ("Flow speed", Float) = 0.35
        _EdgeFoam ("Ribbon edge foam", Float) = 1
        _Alpha ("Opacity", Float) = 0.92
        _Sheet ("Flat sheet: depth from uv.x", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DesertWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Sky, _Foam;
                float _DepthScale, _Flow, _EdgeFoam, _Alpha, _Sheet;
            CBUFFER_END
            // The view clock (ViewClock.cs): like _Time.y, but it stands still while the match is paused.
            float _ViewTime;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screen : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                o.screen = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _ViewTime;
                float2 w = input.positionWS.xz;
                // Two ripple layers drifting different ways make the surface normal.
                half4 a = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.31 + float2(t * _Flow * 0.21, t * _Flow * 0.13));
                half4 b = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.57 - float2(t * _Flow * 0.11, -t * _Flow * 0.19));
                float2 rip = (float2(a.r, b.a) + float2(b.r, a.a) - 1.0) * 0.5;
                float3 n = normalize(float3(rip.x * 0.55, 1, rip.y * 0.55));

                float2 suv = input.screen.xy / input.screen.w;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float surfZ = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float depth = max(0, sceneZ - surfZ);
                half deepness = saturate(depth / _DepthScale);
                // The bed through the water, bent by the ripples (less where it is very shallow, so edges do not tear).
                // A river's sheet lies flat on the ground: its depth is drawn, from the bank (0) to the stream (1), with
                // slow darker and lighter reaches in it.
                half drawn = saturate(input.uv.x + (a.a - 0.5h) * 0.18h);
                deepness = lerp(deepness, smoothstep(0.05h, 0.95h, drawn) * (0.82h + 0.36h * b.r), _Sheet);
                depth = lerp(depth, drawn * 0.9, _Sheet);
                float2 bent = suv + rip * 0.025 * saturate(depth * 2.0);
                half3 bed = SampleSceneColor(bent);
                half3 body = lerp(_Shallow.rgb, _Deep.rgb, deepness);
                half3 col = lerp(bed * _Shallow.rgb * 1.4h, body, saturate(deepness * 1.3h + 0.25h));

                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
                col = lerp(col, _Sky.rgb, fres * 0.7h + 0.08h);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);
                half3 h = normalize(light.direction + v);
                half glint = pow(saturate(dot(n, h)), 220.0) * 6.0;
                col += light.color * glint * light.shadowAttenuation;

                // Foam on the shore: by depth, and on a ribbon's edges.
                half edge = min(input.uv.x, 1.0 - input.uv.x);
                half foamLine = 1.0h - smoothstep(0.0h, 0.12h, depth + (a.g - 0.5h) * 0.08h);
                foamLine = max(foamLine, _EdgeFoam * (1.0h - smoothstep(0.03h, 0.16h, edge)) * 0.8h);
                half foamMask = smoothstep(0.62h, 0.86h, b.g + foamLine * 0.4h) * foamLine;
                col = lerp(col, _Foam.rgb * (light.color * 0.6h + SampleSH(float3(0, 1, 0))), foamMask * 0.6h);

                half alpha = _Alpha * saturate(depth * 18.0 + 0.35);
                col = MixFog(col, input.fog);
                col = FogUnderneath(col, SampleSceneColor(suv), w); // fog of war
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
