#ifndef AOV_FOG_SIGHT
#define AOV_FOG_SIGHT
// The fog of war for any shader of the land: where the viewer's side sees now and where it ever did, and how a spot
// looks by it. Three looks, told apart at a glance also on snow, salt and ash, which have hardly a colour of their own:
// in sight as it is; seen before muted and warm, like an old photograph; never seen black and white and a good deal
// darker. The globals are set by FogOfWar.cs; off (a menu, a finished match) everything is in sight.
TEXTURE2D(_FogSight); SAMPLER(sampler_FogSight);
// What keeps grey land grey after the grade, which warms the lights and cools the shadows (FogOfWar.cs works it out):
// for a dark, a middling and a light grey; the first one's w is the exposure.
float4 _FogNeutralLow, _FogNeutralMid, _FogNeutralHigh;
float4 _FogSightMap; // 1 / map width, 1 / map height, the glide from the last look to this one, 1 while there is fog

// x: in sight now, y: ever seen, both 0..1 with soft edges. One texture read.
half2 FogSightAt(float2 ground)
{
    // The line wanders by up to half a tile, so a lone rider's sight is not a spotlight's circle.
    ground += 0.35 * sin(ground.yx * 0.83 + 1.7) + 0.2 * sin(ground.xy * 1.9 + ground.yx * 0.6);
    float2 uv = ground * _FogSightMap.xy;
    half4 s = SAMPLE_TEXTURE2D_LOD(_FogSight, sampler_FogSight, uv, 0);
    half2 k = lerp(s.rb, s.ga, _FogSightMap.z);
    // The land past the map's edge was never seen: the clamped edge texels run out over a few tiles.
    float2 past = max(max(-uv, uv - 1.0), 0.0) / _FogSightMap.xy;
    half inside = saturate(1.0 - max(past.x, past.y) * 0.125);
    k = smoothstep(0.06h, 0.94h, k) * inside;
    return lerp(half2(1, 1), k, _FogSightMap.w);
}

half FogGrey(half3 c) { return dot(c, half3(0.2126h, 0.7152h, 0.0722h)); }

static const half FogBeforeColour = 0.45h;                   // of its colour a spot seen before keeps
static const half3 FogBeforeTint = half3(0.66h, 0.57h, 0.46h);
static const half FogNeverLight = 0.33h;

// What the land's colour is multiplied by.
half3 FogFactor(half3 c, half2 sight)
{
    c = max(c, 0.004h);
    half g = FogGrey(c);
    // Pale land (salt, snow) darkens more than dark land (ash), so both stay readable and neither passes for lit.
    half lift = pow(g, -0.12h);
    half v = FogNeverLight * g * lift;
    half e = v * _FogNeutralLow.w;
    half3 grey = lerp(lerp(_FogNeutralLow.rgb, _FogNeutralMid.rgb, smoothstep(0.015h, 0.12h, e)), _FogNeutralHigh.rgb, smoothstep(0.12h, 0.5h, e));
    half3 never = grey * v / c;
    half3 before = FogBeforeTint * lift * lerp(g.xxx, c, FogBeforeColour) / c;
    // Never much more of a colour than was there: autumn leaves hold hardly any blue, and what they got back was violet.
    return lerp(min(lerp(never, before, sight.y), 1.2h), half3(1, 1, 1), sight.x);
}

// For the land's own shaders (ground, rock, flora, weathered wood): land never seen gives up its colour as it is lit,
// pixel by pixel. The fog over the ground works from a half-size copy of the picture, which cannot follow the grain of
// a photographed surface or the warm sun and cool shade on every lump; after this it has only grey left to darken.
// Seen before and in sight are left as they are. A treetop or a cliff asks about the ground behind it on the screen, as
// the fog's sheet does: by its own spot the two disagreed at the edge of the known land, and it turned violet or green.
half3 FogUnseenGrey(half3 lit, float3 positionWS)
{
    UNITY_BRANCH if (_FogSightMap.w < 0.5) return lit;
    float3 ray = positionWS - GetCameraPositionWS();
    half2 sight = FogSightAt(positionWS.xz - ray.xz * (positionWS.y / min(ray.y, -0.01)));
    return lerp(lit, FogGrey(lit).xxx, (1.0h - sight.y) * (1.0h - sight.x));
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
