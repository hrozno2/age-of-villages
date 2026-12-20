// The desert ground: the map's baked ground texture (tiles, lane trails, towns, camps) dressed by two small masks into
// blended zones (packed sand, rippled dunes, cracked salt flats, red rock, scrub), with soft relief lighting, wind
// ripples, wet sand by water, worn tracks and drifting cloud shadows. Five materials (earth, sand, grass, gravel, mud)
// lie over it all, found by the painted colour and blended by height: the paint gives the colour, they give the detail.
// _GROUND_LITE (Low graphics) keeps the paint, the two strongest materials' colour and the light. Played-on ground (the mask's wildness 0) keeps
// its own drawn look, so lanes and building ground stay calm and readable. Lit by the main light with its shadows,
// the ambient probe, SSAO and fog. _MaskMode 1 draws the hills beyond the border from world noise alone.
Shader "AgeOfVillages/DesertGround"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base", 2D) = "white" {}
        _ZoneMap ("Zones (dune, salt, rock, scrub)", 2D) = "black" {}
        _UseMap ("Use (wild, wet, wear, relief)", 2D) = "black" {}
        _NoiseMap ("Noise", 2D) = "gray" {}
        _PathMap ("Town paths (trodden, by a wall)", 2D) = "black" {}
        _PathColor ("Trodden earth", Color) = (0.86, 0.78, 0.65, 1)
        _SandColor ("Packed sand", Color) = (0.79, 0.65, 0.48, 1)
        _DuneColor ("Dune sand", Color) = (0.85, 0.71, 0.53, 1)
        _SaltColor ("Salt flat", Color) = (0.86, 0.82, 0.74, 1)
        _RockColor ("Red rock", Color) = (0.65, 0.38, 0.26, 1)
        _ScrubColor ("Scrub sand", Color) = (0.74, 0.63, 0.45, 1)
        _ScrubDark ("Scrub tufts", Color) = (0.45, 0.43, 0.27, 1)
        _WetColor ("Wet sand", Color) = (0.42, 0.33, 0.24, 1)
        _WindDir ("Wind (xz)", Vector) = (0.93, 0.37, 0, 0)
        _Relief ("Relief strength", Float) = 2.2
        _Detail ("Detail strength", Float) = 1
        _MaskMode ("0 masks, 1 hills", Float) = 0
        _HillWild ("Hills wildness", Float) = 0.85
        _MaskTexel ("Mask texel (uv)", Float) = 0.0028
        // The five materials (GroundMaterials.cs): each key is the square root of the paint colour it goes with, w its slice.
        _MatColour ("Materials: colour over mean, height", 2DArray) = "gray" {}
        _MatBumps ("Materials: slope, roughness, hollows", 2DArray) = "gray" {}
        _MatScale ("Materials per metre", Float) = 0.1667
        _KeyEarth ("Key: earth", Vector) = (0.74, 0.5, 0.35, 0)
        _KeySand ("Key: sand", Vector) = (0.86, 0.68, 0.52, 1)
        _KeyGrass ("Key: grass", Vector) = (0.54, 0.5, 0.35, 2)
        _KeyGravel ("Key: gravel", Vector) = (0.6, 0.5, 0.42, 3)
        _KeyMud ("Key: mud", Vector) = (0.43, 0.27, 0.19, 4)
        _BareColor ("Earth between the grass", Color) = (0.75, 0.55, 0.4, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ZoneMap); SAMPLER(sampler_ZoneMap);
        TEXTURE2D(_UseMap); SAMPLER(sampler_UseMap);
        TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
        TEXTURE2D_ARRAY(_MatColour); SAMPLER(sampler_MatColour);
        TEXTURE2D(_PathMap); SAMPLER(sampler_PathMap);
        TEXTURE2D_ARRAY(_MatBumps); SAMPLER(sampler_MatBumps);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _SandColor, _DuneColor, _SaltColor, _RockColor, _ScrubColor, _ScrubDark, _WetColor, _BareColor, _PathColor;
            float4 _KeyEarth, _KeySand, _KeyGrass, _KeyGravel, _KeyMud;
            float4 _WindDir;
            float _Relief, _Detail, _MaskMode, _HillWild, _MaskTexel, _MatScale;
        CBUFFER_END

        // Set every frame by DesertLife: xy cloud offset (world units), z darkness, w 1 / cloud size.
        float4 _AovClouds;
        ENDHLSL

        Pass
        {
            Name "DesertForward"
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
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _GROUND_LITE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // How well a painted colour fits a material: its hue first, its lightness a little.
            half Fits(half3 hue, half light, float4 key)
            {
                half sum = key.x + key.y + key.z;
                half3 d = hue - (half3)key.rgb / sum;
                half l = light - sum * 0.3333h;
                half f = 1.0h / (dot(d, d) * 60.0h + l * l * 2.0h + 0.012h);
                return f * f * 0.0002h;
            }

            void Rank(half weight, half slice, inout half2 first, inout half2 second)
            {
                if (weight > first.x) { second = first; first = half2(weight, slice); }
                else if (weight > second.x) second = half2(weight, slice);
            }

            half3 Overlay(half3 c, half k) { return c * (1.0h + k); }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 w = input.positionWS.xz;
                float2 wind = normalize(_WindDir.xy + 1e-4);
                float2 across = float2(-wind.y, wind.x);

                #if defined(_GROUND_LITE)
                    half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                    half trod = smoothstep(0.24h, 0.6h, SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, input.uv).r);
                    col = lerp(col, _PathColor.rgb * 0.92h, trod * 0.4h);
                    half3 seen = sqrt(col);
                    half whole = seen.r + seen.g + seen.b;
                    half2 one = 0, two = 0;
                    half3 hue = seen / max(whole, 0.01h);
                    whole *= 0.3333h;
                    Rank(Fits(hue, whole, _KeyEarth), _KeyEarth.w, one, two);
                    Rank(Fits(hue, whole, _KeySand), _KeySand.w, one, two);
                    Rank(Fits(hue, whole, _KeyGrass), _KeyGrass.w, one, two);
                    Rank(0.35h * Fits(hue, whole, _KeyGravel), _KeyGravel.w, one, two);
                    Rank(Fits(hue, whole, _KeyMud), _KeyMud.w, one, two);
                    half4 m1 = SAMPLE_TEXTURE2D_ARRAY(_MatColour, sampler_MatColour, w * _MatScale, one.y);
                    half4 m2 = SAMPLE_TEXTURE2D_ARRAY(_MatColour, sampler_MatColour, w * _MatScale, two.y);
                    half own = saturate(0.5h + ((m1.a - m2.a) * 0.6h + (one.x - two.x) / (one.x + two.x + 0.0001h)) * 3.0h);
                    col *= lerp(m2.rgb, m1.rgb, own) * 2.5h;
                    Light sunlight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                    half3 up = normalize(input.normalWS);
                    half3 shone = col * 0.96h * (sunlight.color * (saturate(dot(up, sunlight.direction)) * sunlight.shadowAttenuation * sunlight.distanceAttenuation) + SampleSH(up));
                    return half4(MixFog(shone, input.fog), 1);
                #else
                half3 base;
                half4 zone;
                half wild, wet, wear, relief;
                half2 town = 0;
                float2 slope = 0;
                half4 nMacro = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.021);
                half4 nMid = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.097 + 0.37);
                half4 nFine = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.53 + 0.11);
                if (_MaskMode < 0.5)
                {
                    // The painted ground is read through fine noise, so its patches end in grit and broken edges, not in a
                    // blur, however close the camera comes. (_MaskTexel is half a tile.)
                    float2 jag = ((nFine.ra - 0.5) * 0.42 + (nFine.ga - 0.5) * 0.14 + (nMid.ra - 0.5) * 0.2) * _MaskTexel * 2.0;
                    base = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, input.uv + jag, ddx(input.uv), ddy(input.uv)).rgb;
                    zone = SAMPLE_TEXTURE2D(_ZoneMap, sampler_ZoneMap, input.uv);
                    float2 at = input.uv + jag * 1.6; // slopes break up in the same grit
                    half4 use = SAMPLE_TEXTURE2D(_UseMap, sampler_UseMap, at);
                    wild = use.r; wet = use.g; wear = use.b; relief = use.a;
                    town = SAMPLE_TEXTURE2D(_PathMap, sampler_PathMap, input.uv).rg;
                    half hx = SAMPLE_TEXTURE2D(_UseMap, sampler_UseMap, at + float2(_MaskTexel, 0)).a;
                    half hz = SAMPLE_TEXTURE2D(_UseMap, sampler_UseMap, at + float2(0, _MaskTexel)).a;
                    slope = float2(hx - relief, hz - relief);
                }
                else
                {
                    // The hills: the tiling desert texture, dunes and rock from world noise.
                    base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).rgb;
                    half dune = smoothstep(0.42, 0.62, nMacro.r);
                    half rock = smoothstep(0.58, 0.7, nMacro.a) * (1 - dune);
                    zone = half4(dune, 0, rock, (1 - dune - rock) * 0.4);
                    wild = _HillWild; wet = 0; wear = 0; relief = 0;
                }

                // Zone colours, each with its own grain.
                half3 sand = _SandColor.rgb * (0.9h + 0.2h * nMid.r) * (0.96h + 0.08h * nFine.g);
                half3 dune = _DuneColor.rgb * (0.93h + 0.14h * nMacro.a);
                half3 salt = _SaltColor.rgb * (0.95h + 0.1h * nMid.g);
                // Cracked salt: polygons with dark seams, a little uneven from cell to cell.
                half crack = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, w * 0.19 + nMid.a * 0.05).b;
                salt *= lerp(0.72h, 1.0h, smoothstep(0.04h, 0.16h, crack));
                // Red rock: strata bands bent by the noise.
                half strata = sin((w.x * 0.21 + w.y * 0.13) * 6.0 + nMacro.r * 14.0) * 0.5 + 0.5;
                half3 rock = _RockColor.rgb * (0.82h + 0.22h * strata) * (0.9h + 0.2h * nMid.g);
                // Scrub: sand flecked with dark tufts.
                half tufts = smoothstep(0.52h, 0.64h, nFine.r * 0.6h + nFine.a * 0.4h) * (0.5h + 0.5h * nMid.r); // clumps, not dots
                half3 scrub = lerp(_ScrubColor.rgb * (0.92h + 0.14h * nMid.r), _ScrubDark.rgb, tufts * 0.85h);
                // The growth comes in ragged islands, greener and denser inside, bare earth between them.
                half growth = smoothstep(0.44h, 0.56h, nMacro.a * 0.45h + nMid.a * 0.4h + nFine.r * 0.15h);
                scrub = lerp(sand * 1.03h, lerp(scrub, _ScrubDark.rgb, 0.3h * nMid.r + 0.12h), growth);

                half rest = saturate(1.0h - zone.r - zone.g - zone.b - zone.a);
                half3 desert = sand * rest + dune * zone.r + salt * zone.g + rock * zone.b + scrub * zone.a;
                // Gravel in drifts, paler than the sand it lies on (its stones come with the material).
                half drift = smoothstep(0.56h, 0.66h, nMid.r * 0.6h + nFine.a * 0.4h) * (1.0h - zone.r) * _Detail;
                desert = lerp(desert, lerp(_RockColor.rgb, _SaltColor.rgb, 0.35h), drift * 0.45h);
                // Broad country-wide variation: lighter and darker, warmer and cooler, as in the baked ground.
                half warm = (nMacro.a - 0.5h) * 0.16h;
                desert *= (0.86h + 0.28h * nMacro.r) * half3(1.0h + warm, 1.0h, 1.0h - warm);
                half3 col = lerp(base, desert, wild);

                // The town's trodden ground (TownPaths): worn paths from every door to the street, grime and grass where the
                // walls stand.
                half fray = (nMid.r - 0.5h) * 0.5h + (nFine.r - 0.5h) * 0.45h;
                half path = smoothstep(0.24h, 0.5h, town.r + fray) * step(0.01h, town.r);
                half foot = town.g * (1.0h - path) * smoothstep(0.4h, 0.56h, town.g * 0.4h + nMid.r * 0.35h + nFine.a * 0.35h);
                half grime = town.g * smoothstep(0.36h, 0.6h, town.g * 0.45h + nMid.a * 0.5h + (nFine.a - 0.5h) * 0.4h);
                col *= 1.0h - half3(0.22h, 0.24h, 0.26h) * grime * (1.0h - foot);
                col = lerp(col, lerp(_ScrubColor.rgb, _ScrubDark.rgb, 0.35h + 0.4h * nMid.a), foot * 0.75h);
                col = lerp(col, lerp(col * 1.12h, _PathColor.rgb * 0.94h, 0.55h), path * 0.6h);
                // Two wheel tracks along a path, cut and crumbled by the same grit; a kicked-up rim beside it.
                half wheel = (1.0h - smoothstep(0.03h, 0.09h, abs(town.r + (nFine.r - 0.5h) * 0.16h - 0.5h))) * smoothstep(0.3h, 0.45h, nMid.a * 0.6h + nFine.g * 0.4h);
                col *= 1.0h - half3(0.3h, 0.34h, 0.36h) * wheel;
                col *= 1.0h - 0.13h * smoothstep(0.1h, 0.3h, town.r + fray) * (1.0h - path) * step(0.01h, town.r);

                // The materials. On played ground the paint says which, in the wild the zones; the two strongest meet along
                // their heights: stones stand out of the sand, the earth shows between the blades.
                half3 seen = sqrt(base);
                half whole = seen.r + seen.g + seen.b;
                half3 hue = seen / max(whole, 0.01h);
                whole *= 0.3333h;
                half f0 = Fits(hue, whole, _KeyEarth), f1 = Fits(hue, whole, _KeySand), f2 = Fits(hue, whole, _KeyGrass),
                    f3 = 0.35h * Fits(hue, whole, _KeyGravel), f4 = Fits(hue, whole, _KeyMud);
                half all = 1.0h / (f0 + f1 + f2 + f3 + f4 + 0.0001h);
                half green = zone.a * growth;
                half2 one = 0, two = 0;
                Rank(lerp(f0 * all, saturate(rest * 0.75h + zone.a * (1.0h - growth) + zone.b * 0.35h), wild) * (1.0h - foot), _KeyEarth.w, one, two);
                Rank(lerp(f1 * all, saturate(zone.r + rest * 0.25h + zone.g * 0.4h), wild) + path * 0.3h, _KeySand.w, one, two);
                Rank(lerp(f2 * all, green, wild) * (1.0h - wet) * (1.0h - path) + foot * 1.2h, _KeyGrass.w, one, two);
                Rank(lerp(f3 * all, saturate(zone.b * 0.65h + drift * 1.2h), wild), _KeyGravel.w, one, two);
                Rank(lerp(f4 * all, 0.0h, wild) + wet + wheel * 0.6h, _KeyMud.w, one, two);
                float2 tile = w * _MatScale;
                half4 m1 = SAMPLE_TEXTURE2D_ARRAY(_MatColour, sampler_MatColour, tile, one.y), m2 = SAMPLE_TEXTURE2D_ARRAY(_MatColour, sampler_MatColour, tile, two.y);
                half4 b1 = SAMPLE_TEXTURE2D_ARRAY(_MatBumps, sampler_MatBumps, tile, one.y), b2 = SAMPLE_TEXTURE2D_ARRAY(_MatBumps, sampler_MatBumps, tile, two.y);
                half own = saturate(0.5h + ((m1.a - m2.a) * 0.6h + one.x - two.x) * 3.2h);
                half4 mat = lerp(m2, m1, own), bump = lerp(b2, b1, own);
                // Between the blades the earth shows.
                half blade = (one.y == 2.0h ? own : 0.0h) + (two.y == 2.0h ? 1.0h - own : 0.0h);
                col = lerp(col, _BareColor.rgb * (0.55h + 0.5h * nMid.r), blade * smoothstep(0.24h, 0.12h, mat.a) * 0.7h);
                col *= lerp(1.0h, mat.rgb * 2.5h, _Detail);
                // Broad light and dark over the played ground too, so no square of it repeats to the eye.
                col *= 1.0h + (nMacro.r - 0.5h) * 0.16h * (1.0h - wild);

                // Wind ripples on loose sand (not on salt or rock), faded out where they would shimmer.
                float phase = dot(w, across) * 6.9 + (nMid.a - 0.5) * 9.0 + nMacro.r * 4.0;
                half loose = wild * (zone.r + rest * 0.45h + zone.a * 0.25h) * _Detail;
                half fade = saturate(1.6 - fwidth(phase) * 0.55);
                half ripple = sin(phase) * loose * fade * 0.6h;
                col = Overlay(col, ripple * 0.05h);
                // Worn tracks: compacted, a shade darker and less grainy.
                col *= 1.0h - wear * 0.1h;
                // Wet sand by water: dark and glossy.
                col = lerp(col, _WetColor.rgb * (0.9h + 0.2h * nMid.r), saturate(wet) * 0.85h);

                // Normal: the mesh's, tilted by the relief and the ripples.
                float3 n = normalize(input.normalWS);
                float2 tilt = -slope * _Relief * 2.6 + across * cos(phase) * ripple * 0.18;
                // Lumps and hollows: the low sun rakes over uneven ground, softer on the worn roads and yards.
                tilt += (nMid.ra - 0.5h) * (0.17h + 0.25h * wild) * _Detail;
                tilt += (bump.rg - 0.5h) * 2.0h * _Detail;
                n = normalize(n + float3(tilt.x, 0, tilt.y));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1));
                half ndl = saturate(dot(n, light.direction));
                half shadow = light.shadowAttenuation * light.distanceAttenuation;
                // Cloud shadows drifting over the ground.
                half cloud = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (w + _AovClouds.xy) * _AovClouds.w).a;
                half cloudShade = 1.0h - _AovClouds.z * smoothstep(0.4h, 0.72h, cloud);
                half3 direct = light.color * (ndl * shadow * cloudShade);
                // The sky hardly reaches into the cracks and between the stones.
                half hollow = lerp(1.0h, bump.a, _Detail);
                direct *= 0.5h + 0.5h * hollow;
                half3 ambient = SampleSH(n) * hollow;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    direct *= ao.directAmbientOcclusion;
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                half3 lit = col * 0.96h * (direct + ambient);
                // A wet sheen catching the sun.
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 halfway = normalize(light.direction + v);
                half spec = pow(saturate(dot(n, halfway)), 48.0) * wet * 0.35h;
                // Dry ground catches the low sun too, duller the rougher it is.
                half smooth1 = 1.0h - bump.b;
                spec += pow(saturate(dot(n, halfway)), 6.0h + 60.0h * smooth1 * smooth1) * smooth1 * smooth1 * 0.5h;
                lit += light.color * spec * shadow * cloudShade;
                lit = MixFog(lit, input.fog);
                return half4(lit, 1);
                #endif
            }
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
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V DepthVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(V input) : SV_Target { return input.positionCS.z; }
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
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            V NormVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormFrag(V input) : SV_Target
            {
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
