// A thin line of light round a hero: the figure's pieces drawn again inside out, pushed out a fixed number of pixels
// along the smoothed normals kept in the tangents (MeshKit.ToMesh outlined), and set back in depth so that only the
// outline of the whole figure shows and not the edges inside it. Unlit, so it reads at night as well.
Shader "AgeOfVillages/HeroRim"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Pixels ("Width in pixels at 1080 lines", Float) = 1.9
        _Back ("Set back (world units)", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "HeroRim"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Pixels;
                float _Back;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 outward : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float4 clip = TransformWorldToHClip(world);
                float3 n = TransformObjectToWorldDir(input.outward.xyz);
                // The normal across the screen, in pixels, so the line is as wide everywhere.
                float2 across = mul((float3x3)UNITY_MATRIX_VP, n).xy * _ScreenParams.xy;
                across /= max(length(across), 1e-4);
                float pixels = max(1.3, _Pixels * _ScreenParams.y / 1080.0);
                clip.xy += across * pixels * 2.0 / _ScreenParams.xy * clip.w;
                float4 behind = TransformWorldToHClip(world + normalize(world - _WorldSpaceCameraPos) * _Back);
                clip.z = behind.z / behind.w * clip.w;
                return clip;
            }

            half4 Frag() : SV_Target { return half4(_Color.rgb, 1); }
            ENDHLSL
        }
    }
}
