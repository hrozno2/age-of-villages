// The lava's light on the ground round it: it multiplies what is there, so stones and ash stay to be seen in it. uv.x is
// how strong it falls. Only where the viewer sees now.
Shader "AgeOfVillages/LavaLight"
{
    Properties
    {
        _Color ("Light", Color) = (1, 0.42, 0.16, 1)
        _Strength ("Strength", Float) = 3.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LavaLight"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor One
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 ground : TEXCOORD0;
                half falls : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.ground = world.xz;
                o.falls = uv.x;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb * (_Strength * input.falls * input.falls * FogSightAt(input.ground).x), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
