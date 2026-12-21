// The title's sunset sky on a dome round the camera: dusty blue overhead through lilac and rose to peach and pale gold
// at the sun, long broken cloud banks lit from below, thin high streaks. Painted in azimuth and elevation (the title
// looks at the lowest fifteen degrees). Three to five reads of the shared noise a pixel, drawn after the rock and town.
Shader "AgeOfVillages/MenuSky"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
        _Zenith ("Overhead", Color) = (0.27, 0.38, 0.55, 1)
        _Upper ("Lilac", Color) = (0.5, 0.48, 0.62, 1)
        _Rose ("Rose", Color) = (0.8, 0.56, 0.56, 1)
        _Gold ("Gold by the sun", Color) = (1, 0.8, 0.5, 1)
        _CloudLit ("Cloud underside", Color) = (1, 0.7, 0.52, 1)
        _CloudDark ("Cloud top", Color) = (0.42, 0.42, 0.54, 1)
        _SunDir ("To the sun", Vector) = (0.4, 0.07, 0.9, 0)
        _Clouds ("Cloud amount", Float) = 1
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+480" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MenuSky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Upper, _Rose, _Gold, _CloudLit, _CloudDark;
                float4 _SunDir;
                float _Clouds, _Bright;
            CBUFFER_END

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

            float Bank(float2 p, float wind)
            {
                float warp = SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, p * float2(0.5, 1.1) + 0.21, 0).a - 0.5;
                float2 q = p + float2(wind, warp * 0.05);
                return SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, q * float2(0.42, 2.3), 0).r * 0.62
                     + SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, q * float2(1.5, 6.5) + 0.4, 0).a * 0.38;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float3 sun = normalize(_SunDir.xyz);
                float el = asin(clamp(d.y, -1, 1));
                float az = atan2(d.x, d.z);
                float off = abs(az - atan2(sun.x, sun.z));
                half near = exp(-off * off * 3.2);              // round the sun's side of the sky
                float up = max(0, el);

                half3 low = lerp(_Rose.rgb, _Gold.rgb, near);
                half3 mid = lerp(lerp(_Upper.rgb, _Rose.rgb, 0.35h), _Rose.rgb, near);
                half3 col = lerp(low, mid, smoothstep(0.0, 0.085, up));
                col = lerp(col, _Upper.rgb, smoothstep(0.05, 0.15, up) * (1.0 - 0.35 * near));
                col = lerp(col, _Zenith.rgb, smoothstep(0.12, 0.34, up));

                // Long broken banks, denser higher up, their undersides lit by the low sun.
                float2 p = float2(az, el);
                float wind = _Time.y * 0.0006;
                float here = Bank(p, wind), under = Bank(p - float2(0, 0.016), wind);
                half cover = smoothstep(0.46, 0.58, here + 0.05 * smoothstep(0.04, 0.16, up)) * smoothstep(0.012, 0.05, up);
                half lit = saturate((here - under) * 5.0 + 0.42);
                half thin = 1.0h - smoothstep(0.55, 0.72, here);
                half3 bank = lerp(_CloudDark.rgb, _CloudLit.rgb * (0.95h + 0.85h * near), saturate(lit * (0.45h + 0.75h * near) + thin * 0.25h));
                col = lerp(col, bank, saturate(cover * _Clouds * 0.9h));
                // Thin high streaks.
                half streak = smoothstep(0.52, 0.72, SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, p * float2(0.55, 13.0) + float2(0.13 + az * 0.3, az * 0.9), 0).a);
                col = lerp(col, _CloudLit.rgb * (0.9h + 0.3h * near), streak * 0.3h * _Clouds * smoothstep(0.05, 0.12, up) * (1.0h - cover));

                float s = saturate(dot(d, sun));
                col += _Gold.rgb * (pow(s, 6000.0) * 4.0 + pow(s, 500.0) * 0.4 + pow(s, 40.0) * 0.06);
                return half4(col * _Bright, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
