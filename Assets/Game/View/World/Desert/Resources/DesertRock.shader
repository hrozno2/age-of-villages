// The map's rock (cliffs, buttresses, boulders, rubble): beds of stone laid level through the whole country, bent a
// little by noise, so one bed runs on from rock to rock. One shared sheet of beds gives lightness, seams and the slope
// of each lip, which tilts the normal so the low sun picks the ledges out; creases (vertex colour r) go deep and red,
// tops bleach (or take snow, moss or ash), and the foot takes the ground's colour. Where the corner's blue is full, gold
// runs through it. Five texture reads, no extra lights.
Shader "AgeOfVillages/DesertRock"
{
    Properties
    {
        _Strata ("Beds (light, hue, slope, seam)", 2D) = "gray" {}
        _NoiseMap ("Noise", 2D) = "gray" {}
        _SideDiff ("Photo rock face", 2D) = "gray" {}
        _SideNor ("Photo rock face normals (GL)", 2D) = "gray" {}
        _TopDiff ("Photo top", 2D) = "gray" {}
        _TopNor ("Photo top normals (GL)", 2D) = "gray" {}
        _Grain ("Grain (slope across, slope up, crack, height)", 2D) = "gray" {}
        _Deep ("In the creases", Color) = (0.3, 0.12, 0.08, 1)
        _Dark ("Dark bed", Color) = (0.5, 0.23, 0.15, 1)
        _Mid ("Stone", Color) = (0.68, 0.34, 0.22, 1)
        _Light ("Pale bed", Color) = (0.84, 0.55, 0.38, 1)
        _Cap ("Worn top", Color) = (0.88, 0.7, 0.54, 1)
        _Foot ("The ground at its foot", Color) = (0.7, 0.55, 0.42, 1)
        _CapRange ("Top: from, to, share, unevenness", Vector) = (0.5, 0.95, 0.5, 0.5)
        _Beds ("Beds: per unit up, along, bend, relief", Vector) = (0.2, 0.1, 0.5, 1.2)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Strata); SAMPLER(sampler_Strata);
        TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

        TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
        TEXTURE2D(_SideDiff); SAMPLER(sampler_SideDiff); TEXTURE2D(_SideNor);
        TEXTURE2D(_TopDiff); TEXTURE2D(_TopNor);

        CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Dark, _Mid, _Light, _Cap, _Foot;
            float4 _CapRange, _Beds;
        CBUFFER_END

        float4 _AovClouds;
        ENDHLSL

        Pass
        {
            Name "RockForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _ROCK_PHOTO
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 w = input.positionWS;
                float3 n = normalize(input.normalWS);
                half4 broad = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w.xz * 0.043 + w.y * 0.021);
                half4 fine = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w.xz * 0.31 + float2(w.y, -w.y) * 0.23);

                // The beds, read along whichever way the face runs; they dip a little across the country.
                float up = (w.y + (broad.r - 0.5) * _Beds.z * 2.0 + (fine.r - 0.5) * 0.16 + dot(w.xz, float2(0.055, -0.035))) * _Beds.x;
                float2 facing = n.xz * n.xz; facing *= facing;
                float side = facing.x / max(1e-4, facing.x + facing.y);
                half4 bed = lerp(SAMPLE_TEXTURE2D(_Strata, sampler_Strata, float2(w.x * _Beds.y, up)),
                                 SAMPLE_TEXTURE2D(_Strata, sampler_Strata, float2(w.z * _Beds.y, up)), side);
                // The broken surface, from three sides: lumps and plates tilt the light, cracks go dark.
                float3 tri = n * n; tri *= tri; tri /= tri.x + tri.y + tri.z + 1e-4;
                half4 gx = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, w.zy * 0.19);
                half4 gy = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, w.xz * 0.19 + 0.37);
                half4 gz = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, w.xy * 0.19 + 0.71);
                #if defined(_ROCK_PHOTO)
                    // Photographed stone: its light and dark and its relief, from the sides and from above; the colour stays the map's.
                    float2 ux = w.zy * 0.34, uy = w.xz * 0.32 + 0.5, uz = w.xy * 0.34 + 0.31;
                    half3 dx = SAMPLE_TEXTURE2D(_SideDiff, sampler_SideDiff, ux).rgb, dz = SAMPLE_TEXTURE2D(_SideDiff, sampler_SideDiff, uz).rgb;
                    half3 dy = SAMPLE_TEXTURE2D(_TopDiff, sampler_SideDiff, uy).rgb;
                    half2 nx = SAMPLE_TEXTURE2D(_SideNor, sampler_SideDiff, ux).rg - 0.5h, nz = SAMPLE_TEXTURE2D(_SideNor, sampler_SideDiff, uz).rg - 0.5h;
                    half2 ny = SAMPLE_TEXTURE2D(_TopNor, sampler_SideDiff, uy).rg - 0.5h;
                    half photo = dot(dx, 2.2h) * tri.x + dot(dy, 0.86h) * tri.y + dot(dz, 2.2h) * tri.z; // by each photo's own mean: 1 on average
                    float3 relief = float3(0, -nx.y, -nx.x) * tri.x + float3(-ny.x, 0, -ny.y) * tri.y + float3(-nz.x, -nz.y, 0) * tri.z;
                #else
                    half photo = 1.0h;
                    float3 relief = 0;
                #endif
                half crack = gx.b * tri.x + gy.b * tri.y * 0.3h + gz.b * tri.z;
                half lump = gx.a * tri.x + gy.a * tri.y + gz.a * tri.z;
                float3 bump = float3(0, gx.g - 0.5, gx.r - 0.5) * tri.x + float3(gy.r - 0.5, 0, gy.g - 0.5) * tri.y * 0.6 + float3(gz.r - 0.5, gz.g - 0.5, 0) * tri.z;
                half flatness = n.y * n.y;
                half steep = 1.0h - flatness * 0.8h;

                // A worn top shows one bed, not the rings of them all.
                bed.r = lerp(bed.r, 0.5h + (fine.r - 0.5h) * 0.5h + (broad.r - 0.5h) * 0.4h, flatness * 0.8h);
                half3 col = lerp(_Dark.rgb, _Mid.rgb, saturate(bed.r * 2.0h));
                col = lerp(col, _Light.rgb, saturate(bed.r * 2.0h - 1.0h));
                col *= 1.0h - bed.a * 0.45h * steep;
                col *= (0.82h + 0.36h * broad.a) * (0.9h + 0.2h * fine.g) * (0.86h + 0.28h * input.color.g);

                // The stone itself: cracks, lumps and the photographed face. The worn top gets it too: without it the tops,
                // which the play camera sees most of, looked like smooth clay.
                half stone = (1.0h - crack * 0.6h) * (0.72h + 0.62h * lump) * 1.12h * photo * sqrt(photo);
                // Rock that carries gold (a little blue all over it) is darker, and no snow lies on it.
                half rich = saturate(input.color.b * 8.0h);
                col *= stone * (1.0h - 0.4h * rich);

                // Worn tops and lips: bleached stone, snow, moss or ash.
                half lip = (bed.b - 0.5h) * 0.7h * steep;
                half cap = smoothstep(_CapRange.x, _CapRange.y, n.y + lip + (broad.r * 0.6h + fine.r * 0.4h - 0.5h) * _CapRange.w) * _CapRange.z * smoothstep(0.35h, 0.8h, input.color.r) * (1.0h - rich);
                col = lerp(col, _Cap.rgb * (0.88h + 0.24h * fine.r) * lerp(1.0h, stone, 0.8h), cap);

                // Down in the creases.
                half open = saturate(input.color.r * 1.12h - 0.06h);
                col = lerp(_Deep.rgb, col, smoothstep(0.1h, 0.85h, open));

                // Dust and earth banked against the foot, its edge ragged.
                half clear = smoothstep(0.05h, 0.75h, input.color.a + (fine.r - 0.5h) * 0.5h + (fine.g - 0.5h) * 0.25h);
                col = lerp(_Foot.rgb * (0.84h + 0.3h * fine.r), col, clear);

                // The gold: ragged seams, dark at the edge, bright in the middle.
                half vein = input.color.b + (fine.g - 0.5h) * 0.5h + (lump - 0.5h) * 0.4h;
                half gold = smoothstep(0.5h, 0.58h, vein);
                col = lerp(col, lerp(half3(0.34h, 0.12h, 0.012h), half3(0.86h, 0.46h, 0.055h), smoothstep(0.6h, 0.95h, vein)) * lerp(1.0h, stone, 0.8h), gold);

                // The lips tilt the light; lumps and pits besides.
                float3 uphill = normalize(float3(0, 1, 0) - n * n.y + 1e-4);
                n = normalize(n + uphill * (bed.b - 0.5h) * _Beds.w * steep - bump * 1.7 + relief * 4.0 + float3(fine.r - 0.5, 0, broad.a - 0.5) * 0.3);

                Light light = GetMainLight(TransformWorldToShadowCoord(w), w, half4(1, 1, 1, 1));
                half ndl = saturate(dot(n, light.direction));
                half shadow = light.shadowAttenuation * light.distanceAttenuation;
                half cloud = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (w.xz + _AovClouds.xy) * _AovClouds.w).a;
                half3 direct = light.color * (ndl * shadow * (1.0h - _AovClouds.z * smoothstep(0.5h, 0.68h, cloud)));
                half3 ambient = SampleSH(n) * (0.45h + 0.55h * open);
                half glint = gold * shadow * pow(saturate(dot(n, normalize(light.direction + GetWorldSpaceNormalizeViewDir(w)))), 24.0h);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    direct *= ao.directAmbientOcclusion;
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                half3 lit = MixFog(FogUnseenGrey(col * 0.96h * (direct + ambient) + light.color * half3(1.0h, 0.76h, 0.3h) * glint, input.positionWS), input.fog);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };

            V ShadowVert(A input)
            {
                V o;
                float3 w = TransformObjectToWorld(input.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 toLight = normalize(_LightPosition - w);
                #else
                    float3 toLight = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, n, toLight)));
                return o;
            }

            half4 ShadowFrag(V input) : SV_Target { return 0; }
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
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
            #pragma vertex NormVert
            #pragma fragment NormFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            V NormVert(A input)
            {
                V o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormFrag(V input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
