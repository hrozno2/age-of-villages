// The air between the camera and the far ground: a veil of the map's own haze that thickens towards the far part of
// the picture, with slow wisps of dust and paler patches of light drifting over it. One quad, its corners on the ground
// under the picture's corners, drawn before every other transparent thing, so rings, bars and effects stay crisp.
// _Drift 0 (Low graphics) leaves out the wisps. DustVeil.cs sets it for the camera about to draw.
Shader "AgeOfVillages/DustVeil"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Tint ("Haze", Color) = (0.85, 0.76, 0.64, 1)
        _Veil ("Haze at the far edge", Float) = 0.3
        _Drift ("Wisps", Float) = 1
        _Wind ("Wind offset (xz)", Vector) = (0, 0, 0, 0)
        _Span ("Depth it starts at, depth it is full at", Vector) = (30, 45, 0, 0)
        _Corner0 ("Low left", Vector) = (0, 0, 0, 0)
        _Corner1 ("Low right", Vector) = (1, 0, 0, 0)
        _Corner2 ("High left", Vector) = (0, 0, 1, 0)
        _Corner3 ("High right", Vector) = (1, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-90" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DustVeil"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Veil, _Drift;
                float4 _Wind, _Span, _Corner0, _Corner1, _Corner2, _Corner3;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float2 p = input.positionOS.xy;
                float3 ground = lerp(lerp(_Corner0.xyz, _Corner1.xyz, p.x), lerp(_Corner2.xyz, _Corner3.xyz, p.x), p.y);
                o.positionCS = TransformWorldToHClip(ground);
                o.at = float3(ground.xz, o.positionCS.w);
                o.positionCS.z = UNITY_NEAR_CLIP_VALUE * o.positionCS.w;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half up = saturate((input.at.z - _Span.x) / max(0.01, _Span.y - _Span.x));
                half a = (up * up * 0.65h + up * 0.35h) * _Veil;
                half3 col = _Tint.rgb;
                if (_Drift > 0.01)
                {
                    half big = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (input.at.xy - _Wind.xy) * 0.009).a;
                    half wisp = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, (input.at.xy - _Wind.xy * 1.6) * float2(0.017, 0.031) + 0.3).r;
                    half dust = smoothstep(0.5h, 0.7h, big * 0.6h + wisp * 0.4h) * saturate(up * 4.0h);
                    a = a * (0.75h + 0.5h * wisp) + dust * (0.02h + 0.15h * up) * _Drift;
                    col *= 1.0h + dust * 0.1h;
                }
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
