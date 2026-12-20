#ifndef AOV_FOG_SIGHT
#define AOV_FOG_SIGHT
// The fog of war for any shader of the land: where the viewer's side sees now and where it ever did, and how a spot
// looks by it. Three looks, told apart at a glance also on snow, salt and ash, which have hardly a colour of their own:
// in sight as it is; seen before muted and warm, like an old photograph; never seen black and white and a good deal
// darker. The globals are set by FogOfWar.cs; off (a menu, a finished match) everything is in sight.
TEXTURE2D(_FogSight); SAMPLER(sampler_FogSight);
float4 _FogSightMap; // 1 / map width, 1 / map height, the glide from the last look to this one, 1 while there is fog

// x: in sight now, y: ever seen, both 0..1 with soft edges. One texture read.
half2 FogSightAt(float2 ground)
{
    float2 uv = ground * _FogSightMap.xy;
    half4 s = SAMPLE_TEXTURE2D_LOD(_FogSight, sampler_FogSight, uv, 0);
    half2 k = lerp(s.rb, s.ga, _FogSightMap.z);
    // The land past the map's edge was never seen: the clamped edge texels run out over a few tiles.
    float2 past = max(max(-uv, uv - 1.0), 0.0) / _FogSightMap.xy;
    half inside = saturate(1.0 - max(past.x, past.y) * 0.125);
    k = smoothstep(0.3h, 0.8h, k) * inside;
    return lerp(half2(1, 1), k, _FogSightMap.w);
}

half FogGrey(half3 c) { return dot(c, half3(0.2126h, 0.7152h, 0.0722h)); }

static const half FogBeforeColour = 0.4h;                    // of its colour a spot seen before keeps
static const half3 FogBeforeTint = half3(0.74h, 0.64h, 0.52h);
static const half3 FogNeverTint = half3(0.43h, 0.43h, 0.43h);

// What the land's colour is multiplied by.
half3 FogFactor(half3 c, half2 sight)
{
    c = max(c, 0.015h);
    half g = FogGrey(c);
    half3 never = FogNeverTint * g / c;
    half3 before = FogBeforeTint * lerp(g.xxx, c, FogBeforeColour) / c;
    return lerp(lerp(never, before, sight.y), half3(1, 1, 1), sight.x);
}

// For water, which is drawn over the land before the fog: its colour, taken out as far as the fog will take out the
// colour of the bed under it (the fog only knows the bed's).
half3 FogUnderneath(half3 col, half3 bed, float2 ground)
{
    half2 sight = FogSightAt(ground);
    half keep = lerp(FogBeforeColour * sight.y, 1.0h, sight.x);
    bed = max(bed, 0.015h);
    return lerp(FogGrey(col).xxx, col, keep) * bed / lerp(FogGrey(bed).xxx, bed, keep);
}
#endif
