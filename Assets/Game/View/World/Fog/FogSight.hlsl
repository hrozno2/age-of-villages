#ifndef AOV_FOG_SIGHT
#define AOV_FOG_SIGHT
// The fog of war for any shader of the land: where the viewer's side sees now and where it ever did, and how a spot
// looks by it: in sight as it is; seen before a shade darker; never seen darker again and a little muted. The land keeps
// its colour everywhere, and past the map's edge it is left alone. The globals are set by FogOfWar.cs; off (a menu, a
// finished match) everything is in sight.
TEXTURE2D(_FogSight); SAMPLER(sampler_FogSight);
float4 _FogSightMap; // 1 / map width, 1 / map height, the glide from the last look to this one, 1 while there is fog

// x: in sight now, y: ever seen, both 0..1 with soft edges. One texture read.
half2 FogSightAt(float2 ground)
{
    // The line wanders by up to half a tile, so a lone rider's sight is not a spotlight's circle.
    ground += 0.35 * sin(ground.yx * 0.83 + 1.7) + 0.2 * sin(ground.xy * 1.9 + ground.yx * 0.6);
    float2 uv = ground * _FogSightMap.xy;
    half4 s = SAMPLE_TEXTURE2D_LOD(_FogSight, sampler_FogSight, uv, 0);
    half2 k = lerp(s.rb, s.ga, _FogSightMap.z);
    // Past the map's edge there is nothing to see: over a few tiles the land comes back to its full light.
    float2 past = max(max(-uv, uv - 1.0), 0.0) / _FogSightMap.xy;
    half inside = saturate(1.0 - max(past.x, past.y) * 0.125) * _FogSightMap.w;
    return lerp(half2(1, 1), smoothstep(0.06h, 0.94h, k), inside);
}

static const half2 FogNever = half2(0.64h, 0.75h);  // the light and the colour that land never seen keeps
static const half2 FogBefore = half2(0.82h, 0.9h);  // and land seen before

// What the land's colour is multiplied by.
half3 FogFactor(half3 c, half2 sight)
{
    c = max(c, 0.004h);
    half2 keep = lerp(lerp(FogNever, FogBefore, sight.y), half2(1, 1), sight.x);
    // Never much more of a colour than was there: autumn leaves hold hardly any blue, and what they got back was violet.
    return min(lerp(dot(c, half3(0.2126h, 0.7152h, 0.0722h)).xxx, c, keep.y) / c, 1.3h) * keep.x;
}

// For water, which is drawn over the land before the fog: the fog only knows the bed under it and will multiply by the
// bed's factor, so the water's own is put in its place here.
half3 FogUnderneath(half3 col, half3 bed, float2 ground)
{
    half2 sight = FogSightAt(ground);
    return col * FogFactor(col, sight) / FogFactor(bed, sight);
}
#endif
