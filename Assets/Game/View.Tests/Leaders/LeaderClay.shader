// The campaign's leaders in the portrait studio: painted clay (LeaderClay.Cast says what the corners carry) in the
// studio's own lights and shadows, with a film's soft shoulder. Only the picture taker (CampaignLeadersTest) uses it;
// the game shows the pictures.
Shader "Hidden/AgeOfVillages/LeaderClay"
{
    Properties
    {
        _Fill ("Light from everywhere", Float) = 0.35
        _Exposure ("Exposure", Float) = 0.78
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fill, _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : TEXCOORD2; float4 uv : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uv = input.uv;
                return o;
            }

            // One lamp: skin lets the light run on past the edge of the shade, red the furthest; metal shines in its colour.
            float3 Lamp(Varyings i, float3 n, float3 v, float3 l)
            {
                float skin = i.uv.y, nl = dot(n, l), lit = saturate(nl), soft = saturate((nl + 0.35) / 1.35);
                float rough = max(0.02, (1 - i.color.a) * (1 - i.color.a)), r2 = rough * rough;
                float3 h = normalize(v + l);
                float nh = saturate(dot(n, h)), lh = max(0.1, saturate(dot(l, h))), q = nh * nh * (r2 - 1) + 1.00001;
                float shine = min(40, r2 / (q * q * lh * lh * (rough * 4 + 2))) * 0.04;
                float3 under = lerp(lit.xxx, (soft * soft).xxx, float3(0.75, 0.3, 0.18) * skin);
                float3 sheen = i.color.a > 0.7 && skin == 0 ? i.color.rgb * 14 : float3(1, 1, 1);
                return i.color.rgb * under + sheen * (shine * lit * i.uv.x);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS), v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shade = float4(inputData.normalizedScreenSpaceUV, 0, 1);
                #else
                    float4 shade = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light key = GetMainLight(shade, input.positionWS, half4(1, 1, 1, 1), true, false);
                float3 c = input.color.rgb * SampleSH(n) * (_Fill * input.uv.x);
                c += Lamp(input, n, v, key.direction) * key.color * (key.distanceAttenuation * key.shadowAttenuation);

                // The lamps behind, one on either side, only edge the outline.
                float edge = saturate((1 - dot(n, v)) * 1.7 - 0.35) * input.uv.x;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS);
                        c += Lamp(input, n, v, light.direction) * light.color * (light.distanceAttenuation * edge * (light.direction.x > 0 ? input.uv.z : input.uv.w));
                    LIGHT_LOOP_END
                #endif

                c *= _Exposure;
                return float4(saturate(c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14)), 1);
            }
            ENDHLSL
        }

        UsePass "AgeOfVillages/Weathered/SHADOWCASTER"
        UsePass "AgeOfVillages/Weathered/DEPTHONLY"
    }
}
