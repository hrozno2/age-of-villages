// Unlit, vertex-coloured, HDR-tintable surface for everything that is not lit scenery: overlay lines and rings,
// health bars, tracers, muzzle flashes, smoke puffs, contact shadows and the electric-blue glow of powered parts.
// Blend, depth write, depth test and culling are material properties so one shader covers opaque glows,
// alpha-blended overlays and additive flashes.
Shader "AgeOfVillages/ViewUnlit"
{
    Properties
    {
        [MainTexture] _MainTex ("Texture", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _UseVertexColor ("Use Vertex Color", Float) = 1
        // 1: part of the land (lava), so the fog of war takes its colour out too.
        _Fogged ("Fog of war", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ViewUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _UseVertexColor;
                half _Fogged;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fog : TEXCOORD1;
                float2 ground : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.ground = world.xz;
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                // Vertex colours are authored as sRGB (palette hex values); the project renders in linear space.
                half4 vertexColor = input.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                vertexColor.rgb = SRGBToLinear(vertexColor.rgb);
                #endif
                o.color = lerp(half4(1, 1, 1, 1), vertexColor, _UseVertexColor);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color * _Color;
                UNITY_BRANCH if (_Fogged > 0.5h) c.rgb *= FogFactor(c.rgb, FogSightAt(input.ground));
                c.rgb = MixFog(c.rgb, input.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
