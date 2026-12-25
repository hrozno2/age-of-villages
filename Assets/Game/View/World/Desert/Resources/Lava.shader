// Lava: a broad orange-red melt, yellow only out in the middle, with rafts of black crust drifting slowly on it and a
// bright seam where crust meets melt. The crust keeps off the banks, so the edge of what burns is always a line of melt.
// uv.x is how far from the bank a point lies (0 at it, 1 well inside). Opaque, a part of the land: the fog of war takes
// its colour out. Four reads of the ground's own noise; it moves by the view clock, so it stands still in the pause.
Shader "AgeOfVillages/Lava"
{
    Properties
    {
        _NoiseMap ("Noise", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Game/View/World/Fog/FogSight.hlsl"

            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            float _ViewTime; // ViewClock.cs

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half inside : TEXCOORD1;
                half3 light : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.inside = uv.x;
                o.light = _MainLightColor.rgb * saturate(_MainLightPosition.y) + SampleSH(half3(0, 1, 0));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Noise(float2 at) { return SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, at); }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _ViewTime;
                float2 w = input.positionWS.xz;
                half bank = 1.0h - input.inside;
                half4 broad = Noise(w * 0.05 + t * float2(0.0022, -0.0014));
                half4 swirl = Noise(w * 0.16 + t * float2(-0.003, 0.004) + broad.ar * 0.35);
                float2 at = w * 0.1 + t * float2(0.004, 0.0025) + (broad.ar - 0.5) * 0.12;
                half4 crust = Noise(at);
                half4 fine = Noise(at * 4.3);

                // Above 0 there is crust. Its parts are the noise's cracked cells, so it breaks into plates.
                half raft = (crust.r - 0.47h) + (fine.r - 0.47h) * 0.2h + (crust.b - 0.6h) * 0.11h - 0.13h * bank * bank;
                half solid = smoothstep(0.012h, 0.032h, raft);
                half seam = smoothstep(-0.03h, 0.012h, raft);

                half heat = 0.36h + (swirl.r - 0.47h) * 2.4h + (fine.a - 0.44h) * 0.7h + (swirl.a - 0.44h) * 0.6h;
                heat = saturate(heat) * (1.0h - 0.3h * bank);
                half3 melt = lerp(half3(0.62h, 0.07h, 0.006h), half3(1.35h, 0.23h, 0.015h), smoothstep(0.0h, 0.6h, heat));
                melt = lerp(melt, half3(2.4h, 0.95h, 0.13h), max(smoothstep(0.6h, 1.05h, heat) * 0.75h, seam * 0.8h));

                half3 rock = half3(0.046h, 0.04h, 0.04h) * input.light * (0.4h + 2.0h * fine.g * crust.a) * (0.5h + saturate((fine.r - 0.47h) * 2.5h + 0.5h));
                // The melt still shows red in the cracks, less the further in from the raft's edge.
                rock += half3(1.0h, 0.13h, 0.01h) * ((1.0h - smoothstep(0.02h, 0.14h, crust.b)) * (1.0h - smoothstep(0.04h, 0.14h, raft)));

                half3 col = FogUnseenGrey(lerp(melt, rock, solid), input.positionWS);
                col *= 0.3h + 0.7h * FogSightAt(w).x; // out of sight it does not shine
                return half4(MixFog(col, input.fog), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
