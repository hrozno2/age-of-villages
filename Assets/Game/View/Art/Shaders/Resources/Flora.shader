// Trees and plants. One mesh holds two kinds of face: painted ones, which take their colour from the swatch atlas like
// every other model, and cards from the leaf sheet (their u starts at 2), cut out by the sheet's alpha and coloured by
// their corners. Leaves are lit softly all round the clump they belong to, glow a little when the sun is behind them and
// sway with the wind (the corner colour's alpha says how far). Lit by the main light with its shadows and the drifting
// clouds, the ambient probe, SSAO and fog.
Shader "AgeOfVillages/Flora"
{
    Properties
    {
        [MainTexture] _BaseMap ("Swatches", 2D) = "white" {}
        _LeafMap ("Leaf sheet", 2D) = "white" {}
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Cutoff ("Leaf edge", Range(0, 1)) = 0.4
        _Vary ("Each tree its own green", Range(0, 1)) = 0
        _Bump ("Bark relief", Float) = 0
        _Wind ("Wind (xz, strength, speed)", Vector) = (0.93, 0.37, 0.05, 1.5)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_LeafMap); SAMPLER(sampler_LeafMap);
        TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Wind;
            half _Cutoff;
            half _Vary;
            float _Bump;
        CBUFFER_END

        // Set every frame by DesertLife: xy cloud offset (world units), z darkness, w 1 / cloud size.
        float4 _AovClouds;
        // The view clock (ViewClock.cs): like _Time.y, but it stands still while the match is paused.
        float _ViewTime;

        // The wind: slow gusts that cross the map, and a quick flutter, both only as far as the corner lets go.
        float3 Sway(float3 p, half loose)
        {
            float t = _ViewTime * _Wind.w;
            float along = dot(p.xz, _Wind.xy);
            float gust = sin(along * 0.45 - t) * 0.6 + sin(along * 0.17 - t * 0.43 + p.z * 0.11) * 0.7 + 0.35;
            float flutter = sin(t * 3.7 + p.x * 5.1 + p.z * 4.3 + p.y * 3.0) * 0.28;
            p.xz += _Wind.xy * ((gust + flutter) * _Wind.z * loose);
            p.y += flutter * _Wind.z * 0.4 * loose;
            return p;
        }

        void ClipLeaf(float2 uv)
        {
            if (uv.x > 1.5) clip(SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, uv - float2(2, 0)).a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "FloraForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 tint : TEXCOORD3; // rgb linear colour, a fog
                half wood : TEXCOORD4; // 1 on bark
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.tint = half4(SRGBToLinear(input.color.rgb), ComputeFogFactor(o.positionCS.z));
                o.wood = input.color.a < 0.004 ? 1.0h : 0.0h;
                // Every tree drawn from one mesh gets a green of its own, from where it stands.
                float2 stand = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                half h = frac(sin(dot(stand, float2(12.9898, 78.233))) * 43758.5453);
                half g = frac(h * 57.31h);
                half3 own = lerp(0.8h, 1.14h, h) * half3(1.0h + (g - 0.5h) * 0.22h, 1.0h, 1.0h - (g - 0.5h) * 0.2h);
                o.tint.rgb *= lerp(half3(1, 1, 1), own, _Vary * (1.0h - 0.7h * o.wood));
                return o;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                bool leaf = input.uv.x > 1.5;
                half3 col;
                half4 card = SAMPLE_TEXTURE2D(_LeafMap, sampler_LeafMap, input.uv - float2(2, 0));
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                if (leaf)
                {
                    clip(card.a - _Cutoff);
                    col = input.tint.rgb * card.rgb * 2.1h; // the sheet is drawn at 0.8, to leave room for light edges
                }
                else
                {
                    clip(front ? 1 : -1);
                    col = paint;
                }

                float3 n = normalize(input.normalWS);
                half bark = leaf ? saturate(input.wood * 2.0h - 1.0h) : 0.0h;
                if (_Bump > 0.0 && leaf)
                {
                    // Relief from the bark's own light and dark.
                    float3 px = ddx(input.positionWS), py = ddy(input.positionWS);
                    float hx = ddx(card.r) * _Bump, hy = ddy(card.r) * _Bump;
                    float3 r1 = cross(py, n), r2 = cross(n, px);
                    float det = dot(px, r1);
                    float3 bent = abs(det) * n - sign(det) * (hx * r1 + hy * r2);
                    n = bark > 0.5h ? normalize(bent + n * 1e-9) : n;
                }
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half facing = dot(n, light.direction);
                half shadow = light.shadowAttenuation * light.distanceAttenuation;
                half cloud = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (input.positionWS.xz + _AovClouds.xy) * _AovClouds.w).a;
                half cloudShade = 1.0h - _AovClouds.z * smoothstep(0.5h, 0.68h, cloud);
                half sun;
                half3 through = 0;
                if (leaf && bark < 0.5h)
                {
                    sun = saturate(facing * 0.7h + 0.3h);
                    shadow = lerp(shadow, 1.0h, 0.16h); // light finds its way between the leaves
                    half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                    half behind = pow(saturate(dot(v, -normalize(light.direction + n * 0.4h))), 2.0h);
                    through = col * half3(1.15h, 1.1h, 0.6h) * ((behind * 0.6h + 0.1h) * shadow);
                }
                else sun = saturate(facing);
                half3 direct = light.color * (sun * shadow * cloudShade);
                half3 ambient = SampleSH(n) * (leaf ? 1.2h : 1.0h); // leaves pass the sky's light on to each other
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    // Between leaves the screen's own occlusion is mostly noise: half of it.
                    half keep = leaf ? 0.5h : 1.0h;
                    direct *= lerp(1.0h, ao.directAmbientOcclusion, keep);
                    ambient *= lerp(1.0h, ao.indirectAmbientOcclusion, keep);
                #endif
                half3 lit = col * 0.96h * (direct + ambient) + through * light.color * cloudShade;
                lit = MixFog(FogUnseenGrey(lit, input.positionWS), input.tint.a);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V ShadowVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = Sway(TransformObjectToWorld(input.positionOS.xyz), input.color.a);
                // A leaf's soft normal says nothing about its card: only the painted faces are pulled in along theirs.
                float3 n = input.uv.x > 1.5 ? _LightDirection : TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
                o.uv = input.uv;
                return o;
            }

            half4 ShadowFrag(V input) : SV_Target { ClipLeaf(input.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V DepthVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformWorldToHClip(Sway(TransformObjectToWorld(input.positionOS.xyz), input.color.a));
                o.uv = input.uv;
                return o;
            }

            half DepthFrag(V input) : SV_Target { ClipLeaf(input.uv); return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex NormVert
            #pragma fragment NormFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            V NormVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformWorldToHClip(Sway(TransformObjectToWorld(input.positionOS.xyz), input.color.a));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half4 NormFrag(V input) : SV_Target
            {
                ClipLeaf(input.uv);
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    half3 packed = PackFloat2To888(saturate(oct * 0.5 + 0.5));
                    return half4(packed, 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
