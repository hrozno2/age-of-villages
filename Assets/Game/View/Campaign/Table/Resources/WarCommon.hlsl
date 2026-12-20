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
float4 _WtUp;       // the picture's upward direction
float4 _WtSize;     // xy the map in table units, zw its points

float3 ToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float2 MapUv(float3 w) { return w.xz / _WtSize.xy + 0.5; }
float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
}
// Noise with its slope: xyz the two slopes and the value.
float3 NoiseD(float2 p)
{
    float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f), du = 6 * f * (1 - f);
    float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + 1);
    float k1 = b - a, k2 = c - a, k4 = a - b - c + d;
    return float3(du * (float2(k1, k2) + k4 * u.yx), a + k1 * u.x + k2 * u.y + k4 * u.x * u.y);
}
float Fbm3(float2 p) { return Noise2(p) * 0.55 + Noise2(p * 2.13 + 7.3) * 0.29 + Noise2(p * 4.41 + 3.1) * 0.16; }
// How much of a pattern this fine can still be seen here (it fades before it would shimmer).
float Seen(float2 w, float freq) { return saturate(1.35 - length(fwidth(w)) * freq * 1.5); }
// Warm light from the north-west, cool light from above; at dusk the light goes low and blue.
float3 SunColour() { return lerp(float3(2.05, 1.62, 1.12), float3(0.62, 0.45, 0.46), _WtSun.w); }
float3 SkyColour() { return lerp(float3(0.36, 0.43, 0.56), float3(0.18, 0.22, 0.38), _WtSun.w); }
float3 Lit(float3 albedo, float3 n, float shade, float open)
{
    float s = saturate(dot(n, _WtSun.xyz)) * shade;
    float up = n.y * 0.5 + 0.5;
    return albedo * (SunColour() * s + (SkyColour() * (0.45 + 0.7 * up) + float3(0.13, 0.09, 0.055)) * open);
}
float3 Lit(float3 albedo, float3 n, float shade) { return Lit(albedo, n, shade, 1); }
// A lamp hangs over the table, a little to the north-west: its light is warm, and the corners fall away into the
// dark. Then the film: bright things roll off softly instead of burning out.
float3 Finish(float3 c, float3 w)
{
    float l = length((w.xz - float2(-9, 5)) / float2(74, 54));
    c *= lerp(1.06, 0.26, smoothstep(0.40, 1.45, l)) * lerp(float3(1.03, 1.0, 0.95), float3(1.12, 0.86, 0.62), smoothstep(0.5, 1.4, l));
    c *= 0.86;
    c = saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14));
    float g = dot(c, float3(0.3, 0.59, 0.11));
    return lerp(g.xxx, c, 0.99);
}
#endif
