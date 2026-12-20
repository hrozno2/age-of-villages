// The fog of war over the ground: one flat quad over the whole map, drawn after the land, the buildings and the water
// and before every overlay, dust puff and health bar. It multiplies what is there, so every line of the land stays
// sharp while its colour goes: how much of which colour to take out is read from the half-size copy of the opaque
// scene that the water and the heat haze already use. Two texture reads, no depth read, no second drawing of anything.
Shader "AgeOfVillages/FogOfWar"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" "IgnoreProjector" = "True" }
        Pass
        {
            Name "FogOfWar"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor SrcColor // twice source times destination: Low has no HDR, and blue sand needs more than one
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            // 1 where the pipeline makes the opaque copy; 0: the sand's own colour stands in for it.
            float _FogSceneCopy;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 ground : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.ground = world.xz;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 sight = FogSightAt(input.ground);
                clip(0.995h - sight.x); // in sight the land is left alone
                half3 land = lerp(half3(0.5h, 0.36h, 0.22h), SampleSceneColor(GetNormalizedScreenSpaceUV(input.positionCS)), _FogSceneCopy);
                return half4(FogFactor(land, sight) * 0.5h, 0.5h);
            }
            ENDHLSL
        }
    }
}
