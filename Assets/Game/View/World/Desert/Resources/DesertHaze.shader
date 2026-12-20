// Heat shimmer: a screen-covering triangle (its vertices are already in clip space) that bends the opaque picture a
// little where the ground is far away, wobbling upwards like air over hot sand. Near ground, units and the HUD are
// untouched. High graphics only.
Shader "AgeOfVillages/DesertHaze"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Strength ("Strength", Float) = 1
        _Near ("Starts at eye depth", Float) = 48
        _Far ("Full at eye depth", Float) = 95
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DesertHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Strength, _Near, _Far;
            CBUFFER_END
            // The view clock (ViewClock.cs): like _Time.y, but it stands still while the match is paused.
            float _ViewTime;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                float2 uv = input.positionOS.xy * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) uv.y = 1 - uv.y;
                #endif
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(input.positionCS);
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                half k = smoothstep(_Near, _Far, eye) * _Strength;
                if (k < 0.01) discard;
                float t = _ViewTime;
                half4 n = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(suv.x * 7.0, suv.y * 2.2 - t * 0.35));
                half4 m = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(suv.x * 13.0 + 0.4, suv.y * 4.0 - t * 0.6));
                float2 off = float2((n.r - 0.5) * 0.6, (m.a - 0.5)) * 0.0045 * k;
                half3 col = SampleSceneColor(suv + off);
                // A breath of pale haze with it.
                col = lerp(col, unity_FogColor.rgb, k * 0.08h);
                return half4(col, saturate(k * 1.6h) * 0.85h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
