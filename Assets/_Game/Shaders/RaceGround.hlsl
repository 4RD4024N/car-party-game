// the race tracks' land, shared by the terrain (RaceTerrain) and the verges and gravel (RaceGround):
// grass, dirt, rock and snow from the world position alone, so a verge and the land beside it agree. Reads the
// material's _GrassLush, _GrassDry, _GrassDark, _DirtColor, _RockColor, _RockDark, _FlowerColor, _DryAmount, _Flowers,
// _Strata, _Lichen, _Snow, _SnowLine: declare them in the CBUFFER, then include this after RaceShared.hlsl.
#ifndef CARPARTY_RACE_GROUND_INCLUDED
#define CARPARTY_RACE_GROUND_INCLUDED

// grass: dry and lush drifts, darker patches, clumps, blades near; meadow flowers as dots near and a tint
// far. `fine` and `mid` are how much of the 10 cm and 1 m detail the pixel can hold
float3 RaceGrassColour(float2 w, float fine, float mid, out float height)
{
    float drift = MapFbm(w * (1.0 / 60.0) + 3.7);
    float patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
    float clump = lerp(0.5, MapNoise(w * (1.0 / 1.1) + 5.1), mid);
    float blade = lerp(0.5, MapNoise(w * 9.0 + 0.7), fine);
    float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * _DryAmount;
    float3 c = lerp(_GrassLush.rgb, _GrassDry.rgb, dry);
    c = lerp(c, _GrassDark.rgb, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
    c *= (0.84 + 0.32 * clump) * (0.88 + 0.24 * blade);
    height = clump * 0.6 + blade * 0.4;

    // flower heads in 25 cm cells, a third of them lit, only inside the meadow's flower fields
    float field = smoothstep(0.52, 0.72, MapFbm(w * (1.0 / 26.0) + 41.0)) * _Flowers;
    float2 cell = floor(w * 4.0);
    float2 f = frac(w * 4.0) - 0.5 - (MapHash22(cell) - 0.5) * 0.6;
    float pick = MapHash21(cell + 7.3);
    float head = (1.0 - smoothstep(0.07, 0.13, length(f))) * step(pick, 0.33);
    float bloom = lerp(0.12, head, fine) * field;
    float3 petal = lerp(_FlowerColor.rgb, float3(0.92, 0.9, 0.82), step(0.5, MapHash21(cell + 2.9)));
    c = lerp(c, petal, saturate(bloom));
    return c;
}

// bare earth: brown, mottled, small stones near
float3 RaceDirtColour(float2 w, float fine, float mid, out float height)
{
    float t = MapFbm(w * 0.35 + 7.0);
    float pebble = smoothstep(0.64, 0.74, MapNoise(w * 11.0 + 3.3)) * fine;
    float3 c = _DirtColor.rgb * (0.78 + 0.44 * t);
    c *= 0.9 + 0.2 * lerp(0.5, MapNoise(w * 2.7 + 2.0), mid);
    c = lerp(c, _RockColor.rgb, pebble * 0.55);
    height = t * 0.5 + pebble * 0.5;
    return c;
}

// rock faces: projected from three sides, layered in wavering beds, gritty near, lichen on it
float3 RaceRockColour(float3 p, float3 n, float fine, float mid, out float height)
{
    float3 bw = n * n;
    bw *= bw;
    bw /= max(bw.x + bw.y + bw.z, 1e-4);
    float warp = MapNoise(p.xz * 0.04) * 7.0 + MapNoise(float2(p.x + p.z, p.y) * 0.25) * 1.2;
    float bed = frac((p.y + warp) * 0.42);
    float strata = smoothstep(0.0, 0.12, bed) * (1.0 - smoothstep(0.7, 1.0, bed));
    float tone = MapFbm(p.zy * 0.3) * bw.x + MapFbm(p.xz * 0.3 + 5.0) * bw.y + MapFbm(p.xy * 0.3 + 9.0) * bw.z;
    float grit = MapNoise(p.zy * 3.7) * bw.x + MapNoise(p.xz * 3.7) * bw.y + MapNoise(p.xy * 3.7) * bw.z;
    grit = lerp(0.5, grit, mid);
    float speck = MapNoise(p.zy * 19.0) * bw.x + MapNoise(p.xz * 19.0) * bw.y + MapNoise(p.xy * 19.0) * bw.z;
    speck = lerp(0.5, speck, fine);
    float3 c = lerp(_RockDark.rgb, _RockColor.rgb, saturate(tone * 1.1 - 0.1 + (strata - 0.5) * _Strata * 0.5));
    c *= (0.84 + 0.32 * grit) * (0.9 + 0.2 * speck);
    float lichen = MapNoise(p.zy * 1.7 + 3.0) * bw.x + MapNoise(p.xz * 1.7 + 3.0) * bw.y + MapNoise(p.xy * 1.7 + 3.0) * bw.z;
    lichen = smoothstep(0.66, 0.74, lichen) * _Lichen * lerp(0.4, 1.0, mid);
    c = lerp(c, float3(0.58, 0.57, 0.42), lichen * 0.7);
    height = tone * 0.45 + strata * _Strata * 0.3 + grit * 0.25;
    return c;
}

// snow lying above the snow line on the flatter ground, in drifts; `wob` a 0..1 noise to break its edge
float RaceSnow(float3 p, float3 n, float wob)
{
    float above = smoothstep(_SnowLine - 8.0, _SnowLine + 8.0, p.y + (MapFbm(p.xz * 0.02) - 0.5) * 26.0);
    float level = smoothstep(0.6, 0.86, n.y + (wob - 0.5) * 0.3 + MapVoronoiStep(p.xz * 0.7 + 4.1) * 0.08);
    float drift = smoothstep(0.35, 0.6, MapFbm(p.xz * 0.07 + 9.0) * 0.8 + above * 0.45);
    return saturate(above * level * drift) * _Snow;
}

// ---- the same grounds on texture sets (Art/Ground, ArtSource/RoadTextures/make_ground_textures.py): the colours, drifts and
// patches above stay, the grain, clumps and stones come from the sets, so they hold their detail far off where noise had to
// fade to one tone. Define CARPARTY_GROUND_TEXTURES, declare the textures (one sampler: sampler_GrassTex) and the sets
// (x tile m, y mean albedo, z mean smoothness, w 1 = laid straight, for slabs) before including
#ifdef CARPARTY_GROUND_TEXTURES
#include "Assets/_Game/Shaders/RoadTexture.hlsl"

struct GroundLayer
{
    float3 colour;
    float height;   // 0..1, for blending one ground into the next
    float gloss;    // smoothness over the set's own mean
    float3 lean;    // slope to add to the normal, world axes
};

RoadStones GroundRead(TEXTURE2D_PARAM(map, mapSampler), TEXTURE2D_PARAM(bump, bumpSampler), float2 w, float2 dx, float2 dy, float camDist, float4 set)
{
    RoadStones o;
    [branch] if (set.w > 0.5)
    {
        float4 tex = SAMPLE_TEXTURE2D_GRAD(map, mapSampler, w / set.x, dx / set.x, dy / set.x);
        float3 n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(bump, bumpSampler, w / set.x, dx / set.x, dy / set.x));
        o.ratio = tex.rgb / max(set.y, 1e-3);
        o.gloss = tex.a;
        o.lean = n.xy / max(n.z, 0.2);
    }
    else o = RoadStonesGrad(TEXTURE2D_ARGS(map, mapSampler), TEXTURE2D_ARGS(bump, bumpSampler), w, dx, dy, camDist, set.x, 34.0, 0.7, set.y);
    o.ratio = lerp(1.0, o.ratio, _GroundMix);
    o.gloss = lerp(1.0, o.gloss / max(set.z, 1e-3), 0.8);
    o.lean *= _GroundMix;
    return o;
}

GroundLayer GroundGrass(float2 w, float2 dx, float2 dy, float camDist, float fine, float mid)
{
    RoadStones t = GroundRead(TEXTURE2D_ARGS(_GrassTex, sampler_GrassTex), TEXTURE2D_ARGS(_GrassNrm, sampler_GrassTex), w, dx, dy, camDist, _GrassSet);
    float drift = MapFbm(w * (1.0 / 60.0) + 3.7);
    float patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
    float clump = lerp(0.5, MapNoise(w * (1.0 / 1.1) + 5.1), mid);
    float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * _DryAmount;
    GroundLayer o;
    o.colour = lerp(_GrassLush.rgb, _GrassDry.rgb, dry);
    o.colour = lerp(o.colour, _GrassDark.rgb, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
    o.colour *= (0.92 + 0.16 * clump) * t.ratio;
    o.height = clump * 0.35 + saturate(t.ratio.g * 0.5) * 0.65;
    o.gloss = t.gloss;
    o.lean = float3(t.lean.x, 0.0, t.lean.y);
    [branch] if (_Flowers > 0.0)
    {
        float field = smoothstep(0.52, 0.72, MapFbm(w * (1.0 / 26.0) + 41.0)) * _Flowers;
        float2 cell = floor(w * 4.0);
        float2 f = frac(w * 4.0) - 0.5 - (MapHash22(cell) - 0.5) * 0.6;
        float head = (1.0 - smoothstep(0.05, 0.08, length(f))) * step(MapHash21(cell + 7.3), 0.33);
        float3 petal = lerp(_FlowerColor.rgb, float3(0.92, 0.9, 0.82), step(0.5, MapHash21(cell + 2.9)));
        o.colour = lerp(o.colour, petal, saturate(lerp(0.12, head, fine) * field));
    }
    return o;
}

#ifdef CARPARTY_GROUND_EARTH
GroundLayer GroundEarth(float2 w, float2 dx, float2 dy, float camDist)
{
    RoadStones t = GroundRead(TEXTURE2D_ARGS(_DirtTex, sampler_GrassTex), TEXTURE2D_ARGS(_DirtNrm, sampler_GrassTex), w, dx, dy, camDist, _DirtSet);
    float slow = MapFbm(w * 0.35 + 7.0);
    GroundLayer o;
    o.colour = _DirtColor.rgb * (0.82 + 0.36 * slow) * t.ratio;
    o.height = slow * 0.5 + saturate(t.ratio.g * 0.5) * 0.5;
    o.gloss = t.gloss;
    o.lean = float3(t.lean.x, 0.0, t.lean.y);
    return o;
}

// snow's own ripples and grain: x..z the tint, and its slope
float3 GroundSnow(float2 w, float2 dx, float2 dy, float camDist, out float3 lean)
{
    RoadStones t = GroundRead(TEXTURE2D_ARGS(_SnowTex, sampler_GrassTex), TEXTURE2D_ARGS(_SnowNrm, sampler_GrassTex), w, dx, dy, camDist, _SnowSet);
    lean = float3(t.lean.x, 0.0, t.lean.y) * 0.7;
    return float3(0.86, 0.89, 0.93) * lerp(1.0, dot(t.ratio, 1.0 / 3.0), 0.6);
}
#endif

#ifdef CARPARTY_GROUND_ROCK
GroundLayer GroundRock(float3 p, float3 dx, float3 dy, float3 n, float camDist, float mid)
{
    float3 bw = n * n;
    bw *= bw;
    bw = max(bw / max(bw.x + bw.y + bw.z, 1e-4) - 0.04, 0.0);
    bw /= max(bw.x + bw.y + bw.z, 1e-4);
    float warp = MapNoise(p.xz * 0.04) * 7.0 + MapNoise(float2(p.x + p.z, p.y) * 0.25) * 1.2;
    float bed = frac((p.y + warp) * 0.42);
    float strata = smoothstep(0.0, 0.12, bed) * (1.0 - smoothstep(0.7, 1.0, bed));
    GroundLayer o = (GroundLayer)0;
    float3 ratio = 0;
    float tone = 0, spot = 0;
    // a face is mostly one side
    [branch] if (bw.x > 0.0)
    {
        RoadStones t = GroundRead(TEXTURE2D_ARGS(_RockTex, sampler_GrassTex), TEXTURE2D_ARGS(_RockNrm, sampler_GrassTex), p.zy, dx.zy, dy.zy, camDist, _RockSet);
        ratio += t.ratio * bw.x; o.gloss += t.gloss * bw.x; o.lean += float3(0.0, t.lean.y, t.lean.x) * bw.x;
        tone += MapFbm(p.zy * 0.3) * bw.x; spot += MapNoise(p.zy * 1.7 + 3.0) * bw.x;
    }
    [branch] if (bw.y > 0.0)
    {
        RoadStones t = GroundRead(TEXTURE2D_ARGS(_RockTex, sampler_GrassTex), TEXTURE2D_ARGS(_RockNrm, sampler_GrassTex), p.xz, dx.xz, dy.xz, camDist, _RockSet);
        ratio += t.ratio * bw.y; o.gloss += t.gloss * bw.y; o.lean += float3(t.lean.x, 0.0, t.lean.y) * bw.y;
        tone += MapFbm(p.xz * 0.3 + 5.0) * bw.y; spot += MapNoise(p.xz * 1.7 + 3.0) * bw.y;
    }
    [branch] if (bw.z > 0.0)
    {
        RoadStones t = GroundRead(TEXTURE2D_ARGS(_RockTex, sampler_GrassTex), TEXTURE2D_ARGS(_RockNrm, sampler_GrassTex), p.xy, dx.xy, dy.xy, camDist, _RockSet);
        ratio += t.ratio * bw.z; o.gloss += t.gloss * bw.z; o.lean += float3(t.lean.x, t.lean.y, 0.0) * bw.z;
        tone += MapFbm(p.xy * 0.3 + 9.0) * bw.z; spot += MapNoise(p.xy * 1.7 + 3.0) * bw.z;
    }
    float light = dot(ratio, 1.0 / 3.0);
    o.colour = lerp(_RockDark.rgb, _RockColor.rgb, saturate(tone * 1.1 - 0.1 + (strata - 0.5) * _Strata * 0.5)) * ratio;
    // lichen in ragged crusts on the proud stone, not in smooth spots
    float lichen = smoothstep(0.62, 0.86, spot + (light - 1.0) * 0.6) * _Lichen * lerp(0.4, 1.0, mid);
    o.colour = lerp(o.colour, float3(0.58, 0.57, 0.42) * light, lichen * 0.45);
    o.height = tone * 0.45 + strata * _Strata * 0.3 + saturate(light * 0.5) * 0.25;
    return o;
}
#endif
#endif

#endif
