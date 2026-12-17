// The desert sky on an inside-out dome that follows the camera: hazy at the horizon (the fog colour, so the far hills
// melt into it), a dusty blue overhead, a hot sun disc with a wide glow in the main light's direction, and thin
// streaks of high cloud drifting with the wind. Drawn after the opaque world with depth test, so only the sky's own
// pixels are shaded.
Shader "AgeOfVillages/DesertSky"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Zenith ("Zenith", Color) = (0.45, 0.6, 0.76, 1)
        _Horizon ("Horizon", Color) = (0.84, 0.75, 0.6, 1)
        _SunColor ("Sun", Color) = (4, 3.3, 2.4, 1)
        _CloudColor ("Clouds", Color) = (1, 0.96, 0.9, 1)
        _Clouds ("Cloud amount", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+480" "IgnoreProjector" = "True" }
        Pass
        {
            Name "DesertSky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _SunColor, _CloudColor;
                float _Clouds;
            CBUFFER_END
            float4 _AovClouds;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.dir = ws - _WorldSpaceCameraPos;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                half up = saturate(d.y);
                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, 0.55h));
                // Below the horizon the haze holds.
                col = lerp(col, unity_FogColor.rgb, saturate(-d.y * 6.0 + 0.15));
                col = lerp(col, unity_FogColor.rgb, (1.0h - smoothstep(0.0h, 0.14h, up)) * 0.6h);

                Light sun = GetMainLight();
                half s = saturate(dot(d, sun.direction));
                col += _SunColor.rgb * (pow(s, 1800.0) * 1.2 + pow(s, 60.0) * 0.12 + pow(s, 6.0) * 0.06);

                // Thin cirrus: stretched noise projected on a high plane.
                float2 plane = d.xz / max(0.08, d.y) * 0.18 + _AovClouds.xy * 0.0015;
                half c1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, plane * float2(0.6, 2.4)).r;
                half c2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, plane * float2(1.3, 4.1) + 0.3).a;
                half cloud = smoothstep(0.55h, 0.8h, c1 * 0.7h + c2 * 0.45h) * _Clouds * smoothstep(0.02h, 0.2h, up);
                col = lerp(col, _CloudColor.rgb * (0.85h + 0.3h * s), cloud * 0.6h);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
