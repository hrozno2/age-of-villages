// Shared by the war table's shaders. The table lights itself (one low sun, a cool sky) and is drawn by its own camera,
// so nothing of the scene behind the menu reaches it and nothing of it reaches the scene.
#ifndef WAR_COMMON
#define WAR_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4x4 _WtVP;
float4 _WtEye;      // xyz the camera, w the zoom, 0 far to 1 near
float4 _WtSun;      // xyz towards the light, w dusk 0..1
float _WtTime;
float4 _WtRegion[40]; // x lifted, y blight, z clouded, w lit up (hover, selection)
float4 _WtSize;     // xy the map in table units, zw its points

float3 ToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float2 MapUv(float3 w) { return w.xz / _WtSize.xy + 0.5; }
float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
}
// Warm light from the north-west, cool light from above; at dusk the light goes low and blue.
float3 SunColour() { return lerp(float3(1.42, 1.18, 0.86), float3(0.55, 0.42, 0.46), _WtSun.w); }
float3 SkyColour() { return lerp(float3(0.40, 0.45, 0.55), float3(0.20, 0.23, 0.38), _WtSun.w); }
float3 Lit(float3 albedo, float3 n, float shade)
{
    float s = saturate(dot(n, _WtSun.xyz)) * shade;
    float up = n.y * 0.5 + 0.5;
    return albedo * (SunColour() * s + SkyColour() * (0.55 + 0.6 * up) + float3(0.12, 0.08, 0.05));
}
// A lamp-lit room: the corners of the table fall away into the dark.
float Vignette(float3 w) { float2 p = w.xz / (_WtSize.xy * 0.62); return 1 - 0.55 * smoothstep(0.75, 1.6, length(p)); }
#endif
