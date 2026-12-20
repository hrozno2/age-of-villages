// The shared model material: the swatch atlas lit like URP Lit, worn by sun, dust and rain. With _WEATHERED on (towns,
// rocks, props): reds, oranges and yellows fade towards terracotta, barn red and cedar; two sizes of stain break up every
// face; upward faces are bleached; grime climbs from the ground with a ragged edge; planks and patches differ in sheen
// and catch the light a little differently. Swatches named in _Keep (the sides' colours, gold, electric) stay clear
// everywhere. With _WEATHERED off (people, beasts of a side, bars) it is the plain atlas. Both get warm light thrown
// back from the sunlit ground, so a shaded wall is never black. Low graphics sets the global _WEATHER_CHEAP: one noise
// sample instead of two, no uneven normals, and the painted shade at the foot at full strength (it has no screen occlusion).
// The stains are laid in the model's own space, so nothing swims when a part turns; _Rooted adds the place it stands on,
// so two equal houses do not carry equal stains (0 for things that travel).
Shader "AgeOfVillages/Weathered"
{
    Properties
    {
        [MainTexture] _BaseMap ("Swatch atlas", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _WearMap ("Noise (stains, grain, cracks, clouds)", 2D) = "gray" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)

        [Header(Light from the ground)]
        _Bounce ("Bounce strength", Range(0, 1)) = 0.16
        _BounceColor ("Bounce tone", Color) = (1, 0.72, 0.46, 1)
        _BounceHeight ("Bounce fades by height (world)", Float) = 3

        [Header(Wear)]
        [Toggle(_WEATHERED)] _Weathered ("Weathered", Float) = 1
        _Fade ("Warm colours faded", Range(0, 1)) = 0.32
        _Whites ("Whites held back", Range(0, 1)) = 0.22
        _Stain ("Stains", Range(0, 1)) = 0.3
        _Grain ("Grain", Range(0, 1)) = 0.22
        _Uneven ("Uneven normals (not on Low)", Range(0, 1)) = 0.3
        _Bleach ("Sun bleach on upward faces", Range(0, 1)) = 0.4
        _BleachColor ("Bleached tone", Color) = (0.72, 0.65, 0.56, 1)
        _Grime ("Grime at the foot", Range(0, 1)) = 0.7
        _GrimeHeight ("Grime height (world)", Float) = 0.75
        _GrimeColor ("Grime tone", Color) = (0.27, 0.2, 0.14, 1)
        _FootShade ("Painted shade at the foot (Low)", Range(0, 1)) = 0.5
        _FootShadeHigh ("The same beside screen occlusion", Range(0, 1)) = 0.2
        _FootHeight ("Shade height (world)", Float) = 0.3
        _Rooted ("Stains differ by place", Float) = 1

        [HideInInspector] _Cells ("Atlas columns, rows", Vector) = (8, 8, 0, 0)
        [HideInInspector] _Keep ("Swatches kept clear (16 a number)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);

        // One layout for every pass, so the SRP batcher takes them all.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Cells, _Keep;
            half4 _BaseColor, _EmissionColor, _BounceColor, _BleachColor, _GrimeColor;
            half _Smoothness, _Weathered, _Bounce, _Fade, _Whites, _Stain, _Grain, _Uneven, _Bleach, _Grime, _FootShade, _FootShadeHigh;
            float _BounceHeight, _GrimeHeight, _FootHeight, _Rooted;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _WEATHERED
            #pragma multi_compile_fragment _ _WEATHER_CHEAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                float3 wear : TEXCOORD3; // xy: where the stains are read; z: 1 on a swatch that stays clear
            };

            // 1 when the swatch under this corner is in _Keep. Every corner of a face lies in the same cell.
            float Kept(float2 uv)
            {
                float2 cell = floor(uv * _Cells.xy);
                uint i = (uint)(cell.y * _Cells.x + cell.x + 0.5);
                uint bits = (uint)(i < 16u ? _Keep.x : i < 32u ? _Keep.y : i < 48u ? _Keep.z : _Keep.w);
                return i < 64u ? (float)((bits >> (i & 15u)) & 1u) : 0.0;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Read along a steep slant: whole on floors and roofs, drawn out into runs down the walls.
                float3 p = input.positionOS.xyz;
                float3 stand = TransformObjectToWorld(float3(0, 0, 0)) * _Rooted;
                o.wear.xy = p.xz - p.y * float2(0.45, 0.2) + stand.xz * 0.37;
                o.wear.z = Kept(input.uv);
                return o;
            }

            void Wear(Varyings input, inout half3 n, inout half3 c, inout half smoothness)
            {
                half open = 1.0h - (half)input.wear.z;
                half4 big = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, input.wear.xy * 0.11);
                half stain = saturate((big.r - 0.5h) * 2.4h + 0.5h);
                half cloud = saturate((big.a - 0.5h) * 2.4h + 0.5h);
                #if defined(_WEATHER_CHEAP)
                    half grain = cloud, speck = 0.5h;
                #else
                    half4 small = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, input.wear.yx * 0.43 + 0.31);
                    half grain = saturate((small.r - 0.5h) * 2.2h + 0.5h), speck = small.g;
                #endif

                // Reds, oranges and yellows lose colour; leaves and cool stone keep theirs.
                half grey = dot(c, half3(0.3h, 0.59h, 0.11h));
                half plank = grey; // the atlas draws each board in its own tone
                half leaf = saturate((c.g - c.r) / (c.g + 0.01h) * 4.0h);
                half warm = saturate((c.r - c.b) / (c.r + 0.02h) * 1.5h) * (1.0h - leaf);
                c = lerp(c, grey * half3(1.12h, 0.97h, 0.84h), _Fade * warm * open);
                // White boards and canvas step back from paper white, so the sun does not burn them flat.
                c *= 1.0h - _Whites * smoothstep(0.4h, 0.85h, grey) * open;

                // The sun on roofs, decks and ledges.
                half up = saturate(n.y * 1.5h - 0.3h);
                half sun = up * _Bleach * (0.35h + 0.9h * cloud) * (1.0h - 0.75h * leaf) * (0.2h + 0.8h * open);
                c = lerp(c, _BleachColor.rgb * (0.4h + 0.8h * sqrt(grey)), saturate(sun));

                // Stains and grain.
                half tone = (stain - 0.5h) * 2.0h * _Stain + ((grain - 0.5h) * 1.4h + (speck - 0.5h) * 0.8h) * _Grain;
                c *= 1.0h + tone * (0.35h + 0.65h * open);

                // Grime: splashed mud and dust, its edge torn by the same stains.
                half foot = saturate(1.0h - (half)(input.positionWS.y / _GrimeHeight) + (stain - 0.6h) * 0.7h + (grain - 0.5h) * 0.35h);
                foot = foot * (2.0h - foot) * _Grime * (0.45h + 0.55h * open) * (1.0h - 0.6h * leaf);
                c = lerp(c, _GrimeColor.rgb * (0.35h + 1.1h * sqrt(grey)), foot);

                // The dark line where a wall meets the ground. Screen occlusion does most of it where there is any.
                half seat = saturate(1.0h - (half)(input.positionWS.y / _FootHeight)) * (1.0h - up);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    c *= 1.0h - _FootShadeHigh * seat * seat;
                #else
                    c *= 1.0h - _FootShade * seat * seat;
                #endif

                // Worn boards shine a little, dust does not; no two patches alike.
                smoothness = saturate(smoothness * (0.4h + 1.6h * grain * stain + 1.2h * plank) * (1.0h - 0.8h * foot));
                #if !defined(_WEATHER_CHEAP)
                    half3 tilt = half3(small.r - 0.5h, big.a - 0.5h, small.a - 0.5h) * (_Uneven * 2.0h);
                    n = normalize(n + tilt - n * dot(n, tilt));
                #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 flatN = normalize(input.normalWS);
                half3 n = flatN;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half smoothness = _Smoothness;
                #if defined(_WEATHERED)
                    Wear(input, n, albedo, smoothness);
                #endif

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo);
                s.smoothness = smoothness;
                s.normalTS = half3(0, 0, 1);
                s.occlusion = 1;
                s.alpha = 1;
                // Sunlight thrown back by the ground: on faces that look sideways or down, most near the ground.
                half side = saturate(0.6h - 0.6h * flatN.y);
                half low = (half)rcp(1.0 + max(input.positionWS.y, 0.0) / _BounceHeight);
                half3 thrown = _MainLightColor.rgb * _BounceColor.rgb * (_Bounce * saturate(_MainLightPosition.y * 1.6h));
                s.emission = _EmissionColor.rgb + s.albedo * thrown * (side * low);

                InputData d = (InputData)0;
                d.positionWS = input.positionWS;
                d.positionCS = input.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    d.shadowCoord = float4(d.normalizedScreenSpaceUV, 0, 1);
                #else
                    d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                d.bakedGI = SampleSH(n);
                d.shadowMask = half4(1, 1, 1, 1);
                d.preExposureMultiplier = GetPreExposureMultiplier();

                half4 color = UniversalFragmentPBR(d, s, false, true, false, false, true, false, false);
                color.rgb = BlendDistanceFog(color.rgb, input.positionCS);
                return half4(color.rgb, 1);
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 ShadowVert(A input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 toLight = normalize(_LightPosition - positionWS);
                #else
                    float3 toLight = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight)));
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 DepthVert(A input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormVert
            #pragma fragment NormFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };

            V NormVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormFrag(V input) : SV_Target { return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
