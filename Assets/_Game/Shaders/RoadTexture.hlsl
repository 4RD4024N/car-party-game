// the road texture sets of Art/Roads (ArtSource/RoadTextures/make_road_textures.py) read the same way by every road shader:
// Race Asphalt, Worn Road, Combat Dirt, Map Track Palette. Stones from a set's albedo + smoothness + normal, and the wear map
// (lanes, seams, streaks, cracks) that still reads far down the road, where noise drawn in the shader has to fade to one tone.
// Include after Core.hlsl and MapShared.hlsl
#ifndef CARPARTY_ROAD_TEXTURE_INCLUDED
#define CARPARTY_ROAD_TEXTURE_INCLUDED

struct RoadStones
{
    float3 ratio;   // the texture's albedo over its own mean: a road keeps its material's colour
    float gloss;    // its smoothness, as sampled
    float2 lean;    // the normal's slope along the two axes of the plane it was read in
};

// w: metres in the plane of the road; tile: metres a tile. A second sample turned and scaled, laid in by big patches, hides the
// repeat. From `far` on the same stones are read five times larger (turned once more): the tile's own have sunk into its mips
RoadStones RoadStonesGrad(TEXTURE2D_PARAM(map, mapSampler), TEXTURE2D_PARAM(bump, bumpSampler), float2 w, float2 dx, float2 dy,
    float camDist, float tile, float far, float keepBack, float mean)
{
    float2 uvA = w / tile, dxA = dx / tile, dyA = dy / tile;
    float sizeB = tile * 1.37, sizeF = tile * 5.0;
    #define ROAD_TURN_B(v) (float2((v).x * 0.8 - (v).y * 0.6, (v).x * 0.6 + (v).y * 0.8) / sizeB)
    #define ROAD_TURN_F(v) (float2((v).x * 0.6 + (v).y * 0.8, -(v).x * 0.8 + (v).y * 0.6) / sizeF)
    float farW = smoothstep(far * 0.35, far, camDist);
    // most of the road is one read or the other: only the seams between their patches pay for both
    float ab = smoothstep(0.42, 0.58, MapNoise(w * 0.21 + 1.7));
    float4 tex = 0;
    float3 n = 0;
    [branch] if (farW < 1.0)
    {
        [branch] if (ab < 1.0)
        {
            tex = SAMPLE_TEXTURE2D_GRAD(map, mapSampler, uvA, dxA, dyA);
            n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(bump, bumpSampler, uvA, dxA, dyA));
        }
        [branch] if (ab > 0.0)
        {
            float2 uvB = ROAD_TURN_B(w) + 0.31, dxB = ROAD_TURN_B(dx), dyB = ROAD_TURN_B(dy);
            float3 nb = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(bump, bumpSampler, uvB, dxB, dyB));
            nb.xy = float2(nb.x * 0.8 + nb.y * 0.6, -nb.x * 0.6 + nb.y * 0.8); // back from the turned sample's frame
            tex = lerp(tex, SAMPLE_TEXTURE2D_GRAD(map, mapSampler, uvB, dxB, dyB), ab);
            n = lerp(n, nb, ab);
        }
    }
    [branch] if (farW > 0.0)
    {
        float2 uvF = ROAD_TURN_F(w) + 0.57, dxF = ROAD_TURN_F(dx), dyF = ROAD_TURN_F(dy);
        float4 texF = SAMPLE_TEXTURE2D_GRAD(map, mapSampler, uvF, dxF, dyF);
        float3 nF = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(bump, bumpSampler, uvF, dxF, dyF));
        nF.xy = float2(nF.x * 0.6 - nF.y * 0.8, nF.x * 0.8 + nF.y * 0.6);
        tex = lerp(tex, texF, farW);
        n = lerp(n, nF, farW);
    }
    // the mips average stone and binder together and the far road loses its contrast: given back with distance (the tone stays,
    // only the difference from it grows), and the bumps the mips flattened stand up again
    float keep = 1.0 + keepBack * smoothstep(6.0, 60.0, camDist);
    RoadStones o;
    o.ratio = max(1.0 + (tex.rgb / max(mean, 1e-3) - 1.0) * keep, 0.0);
    n.xy *= 1.0 + (keep - 1.0) * 0.6;
    n = normalize(n + float3(0, 0, 1e-4));
    o.gloss = tex.a;
    o.lean = n.xy / max(n.z, 0.2);
    return o;
}

RoadStones RoadStonesAt(TEXTURE2D_PARAM(map, mapSampler), TEXTURE2D_PARAM(bump, bumpSampler), float2 w, float camDist,
    float tile, float far, float keepBack, float mean)
{
    return RoadStonesGrad(TEXTURE2D_ARGS(map, mapSampler), TEXTURE2D_ARGS(bump, bumpSampler), w, ddx(w), ddy(w), camDist, tile, far, keepBack, mean);
}

// the wear map at road metres (x across from the middle, y along); vary lays a mirrored, longer read in by stretches, so one
// crack does not come back every tile. x tone (0.5 none), y height, z gloss (0.5 none), w crack
float4 RoadWearAt(TEXTURE2D_PARAM(map, mapSampler), float2 m, float2 dx, float2 dy, float size, float vary)
{
    float other = vary > 0.0 ? smoothstep(0.42, 0.58, MapNoise(float2(m.y * 0.045, 3.3))) * vary : 0.0;
    float4 a = 0;
    [branch] if (other < 1.0) a = SAMPLE_TEXTURE2D_GRAD(map, mapSampler, m / size, dx / size, dy / size);
    [branch] if (other > 0.0)
    {
        const float2 turn = float2(-1.0, 0.83);
        a = lerp(a, SAMPLE_TEXTURE2D_GRAD(map, mapSampler, m * turn / size + float2(0.0, 0.37), dx * turn / size, dy * turn / size), other);
    }
    return a;
}

// the wear's height as a slope (x across, y along), for cracks and patches close by; 0 from 22 m. h: the height already read here
float2 RoadWearLean(TEXTURE2D_PARAM(map, mapSampler), float h, float2 m, float2 dx, float2 dy, float size, float vary, float depth, float camDist)
{
    float near = 1.0 - smoothstep(14.0, 22.0, camDist);
    float2 lean = 0;
    [branch] if (near > 0.0)
    {
        float s = size / 1024.0;
        float hu = RoadWearAt(TEXTURE2D_ARGS(map, mapSampler), m + float2(s, 0), dx, dy, size, vary).g;
        float hv = RoadWearAt(TEXTURE2D_ARGS(map, mapSampler), m + float2(0, s), dx, dy, size, vary).g;
        lean = -float2(hu - h, hv - h) / s * depth * near;
    }
    return lean;
}

#endif
