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
    float clump = 0.5, blade = 0.5;
    [branch] if (mid > 0.0) clump = lerp(0.5, MapNoise(w * (1.0 / 1.1) + 5.1), mid);
    [branch] if (fine > 0.0) blade = lerp(0.5, MapNoise(w * 9.0 + 0.7), fine);
    float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * _DryAmount;
    float3 c = lerp(_GrassLush.rgb, _GrassDry.rgb, dry);
    c = lerp(c, _GrassDark.rgb, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
    c *= (0.84 + 0.32 * clump) * (0.88 + 0.24 * blade);
    height = clump * 0.6 + blade * 0.4;

    // flower heads in 25 cm cells, a third of them lit, only inside the meadow's flower fields
    [branch] if (_Flowers > 0.0)
    {
        float field = smoothstep(0.52, 0.72, MapFbm(w * (1.0 / 26.0) + 41.0)) * _Flowers;
        float2 cell = floor(w * 4.0);
        float2 f = frac(w * 4.0) - 0.5 - (MapHash22(cell) - 0.5) * 0.6;
        float pick = MapHash21(cell + 7.3);
        float head = (1.0 - smoothstep(0.07, 0.13, length(f))) * step(pick, 0.33);
        float bloom = lerp(0.12, head, fine) * field;
        float3 petal = lerp(_FlowerColor.rgb, float3(0.92, 0.9, 0.82), step(0.5, MapHash21(cell + 2.9)));
        c = lerp(c, petal, saturate(bloom));
    }
    return c;
}

// bare earth: brown, mottled, small stones near
float3 RaceDirtColour(float2 w, float fine, float mid, out float height)
{
    float t = MapFbm(w * 0.35 + 7.0);
    float pebble = 0.0;
    [branch] if (fine > 0.0) pebble = smoothstep(0.64, 0.74, MapNoise(w * 11.0 + 3.3)) * fine;
    float3 c = _DirtColor.rgb * (0.78 + 0.44 * t);
    c *= 0.9 + 0.2 * lerp(0.5, MapNoise(w * 2.7 + 2.0), mid);
    c = lerp(c, _RockColor.rgb, pebble * 0.55);
    height = t * 0.5 + pebble * 0.5;
    return c;
}

// one side of a rock face: x broad tone, y grit, z specks, w lichen
float4 RaceRockSide(float2 q, float shift, float fine)
{
    return float4(MapFbm(q * 0.3 + shift), MapNoise(q * 3.7), fine > 0.0 ? MapNoise(q * 19.0) : 0.5, MapNoise(q * 1.7 + 3.0));
}

// rock faces: projected from three sides, layered in wavering beds, gritty near, lichen on it
float3 RaceRockColour(float3 p, float3 n, float fine, float mid, out float height)
{
    float3 bw = n * n;
    bw *= bw;
    bw /= max(bw.x + bw.y + bw.z, 1e-4);
    // a side that would give under two hundredths gives nothing and is not worked out
    bw = max(bw - 0.02, 0.0);
    bw /= bw.x + bw.y + bw.z;
    float4 side = 0.0;
    [branch] if (bw.x > 0.0) side += RaceRockSide(p.zy, 0.0, fine) * bw.x;
    [branch] if (bw.y > 0.0) side += RaceRockSide(p.xz, 5.0, fine) * bw.y;
    [branch] if (bw.z > 0.0) side += RaceRockSide(p.xy, 9.0, fine) * bw.z;
    float warp = MapNoise(p.xz * 0.04) * 7.0 + MapNoise(float2(p.x + p.z, p.y) * 0.25) * 1.2;
    float bed = frac((p.y + warp) * 0.42);
    float strata = smoothstep(0.0, 0.12, bed) * (1.0 - smoothstep(0.7, 1.0, bed));
    float tone = side.x;
    float grit = lerp(0.5, side.y, mid);
    float speck = lerp(0.5, side.z, fine);
    float3 c = lerp(_RockDark.rgb, _RockColor.rgb, saturate(tone * 1.1 - 0.1 + (strata - 0.5) * _Strata * 0.5));
    c *= (0.84 + 0.32 * grit) * (0.9 + 0.2 * speck);
    float lichen = smoothstep(0.66, 0.74, side.w) * _Lichen * lerp(0.4, 1.0, mid);
    c = lerp(c, float3(0.58, 0.57, 0.42), lichen * 0.7);
    height = tone * 0.45 + strata * _Strata * 0.3 + grit * 0.25;
    return c;
}

// snow lying above the snow line on the flatter ground, in drifts; `wob` a 0..1 noise to break its edge
float RaceSnow(float3 p, float3 n, float wob)
{
    // the drifts move the line 13 m at most
    [branch] if (_Snow <= 0.0 || p.y < _SnowLine - 21.0) return 0.0;
    float above = smoothstep(_SnowLine - 8.0, _SnowLine + 8.0, p.y + (MapFbm(p.xz * 0.02) - 0.5) * 26.0);
    float level = smoothstep(0.6, 0.86, n.y + (wob - 0.5) * 0.3 + MapVoronoiStep(p.xz * 0.7 + 4.1) * 0.08);
    float drift = smoothstep(0.35, 0.6, MapFbm(p.xz * 0.07 + 9.0) * 0.8 + above * 0.45);
    return saturate(above * level * drift) * _Snow;
}

#endif
