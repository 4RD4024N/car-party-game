// shared by the Marina Gecesi race track's own shaders (RaceMarina*): the forward pass's vertex stage, URP lighting (main light
// with shadows, the floodlights and the cars' lamps, fog), the filters that keep fine detail from shimmering down a 300 m
// straight, the standing water left on flat ground, and night asphalt. Depth, normals and shadow passes and the noise are
// MapShared.hlsl's. Include after Core.hlsl and Lighting.hlsl, and after the material's CBUFFER (it reads nothing of it).
#ifndef CARPARTY_RACE_MARINA_SHARED_INCLUDED
#define CARPARTY_RACE_MARINA_SHARED_INCLUDED

#ifndef CARPARTY_MAP_DEPTH_PASSES
#define CARPARTY_MAP_DEPTH_PASSES
#endif
#include "Assets/_Game/Shaders/MapShared.hlsl"

struct MarinaAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
};

struct MarinaVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv : TEXCOORD2;      // xy: UV0 (on the track's bands: metres across from the centre, metres along), zw: UV1
    float fog : TEXCOORD3;
};

MarinaVaryings MarinaVert(MarinaAttributes input)
{
    MarinaVaryings o;
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = float4(input.uv, input.uv2);
    o.fog = ComputeFogFactor(o.positionCS.z);
    return o;
}

// metres one pixel covers on the surface, the larger of the two screen directions: at a glancing look down a straight a
// detail goes as soon as it would shimmer along the road, not only across it
float MarinaFootprint(float3 p)
{
    return max(max(length(ddx(p)), length(ddy(p))), 1e-5);
}

// how much of a detail `size` metres across a pixel can still hold: all of it from about six pixels, none under one and a half
float MarinaKeep(float footprint, float size)
{
    return saturate((size / footprint - 1.5) / 4.5);
}

// 1 inside the first `duty` of each period, box-filtered over `width` periods: stripes settle to their average far off
// instead of beating against the pixels
float MarinaPulse(float x, float duty, float width)
{
    width = max(width, 1e-4);
    float a = x - width * 0.5, b = x + width * 0.5;
    float fa = floor(a) * duty + min(frac(a), duty);
    float fb = floor(b) * duty + min(frac(b), duty);
    return saturate((fb - fa) / width);
}

// a line `halfWidth` metres either side of distance 0, anti-aliased; where it is thinner than a pixel it fades to its
// coverage (so a seam far off is a faint darker line, not a dotted one)
float MarinaLine(float distance, float halfWidth, float footprint)
{
    float soft = max(footprint, 1e-4);
    float sharp = 1.0 - smoothstep(halfWidth - soft * 0.5, halfWidth + soft * 0.5, abs(distance));
    return sharp * saturate(halfWidth * 2.0 / soft);
}

// standing water on flat ground after the evening's rain: 1 in a pool, `damp` the darker ring round it; `amount` 0..1
float MarinaPuddle(float2 xz, float amount, float size, float footprint, out float damp)
{
    float n = MapFbm(xz / max(size, 0.5) + 11.3) + (MapNoise(xz / max(size * 0.21, 0.1) + 4.7) - 0.5) * 0.16;
    float t = 0.84 - amount * 0.32;
    damp = smoothstep(t - 0.08, t - 0.01, n);
    float edge = 0.015 + footprint / max(size, 0.5) * 0.6; // the noise moves about 1 a pool's size: an edge a pixel wide at least
    return smoothstep(t - edge, t + edge, n);
}

// wet ground: darker, glossy, and where it stands as a pool, a mirror flat over the grain
void MarinaWetten(inout float3 albedo, inout float smoothness, inout float3 n, float3 flat, float pool, float damp, float porous)
{
    float wet = saturate(max(pool, damp * 0.65));
    albedo *= 1.0 - wet * porous * 0.5;
    smoothness = lerp(smoothness, max(smoothness, 0.6), damp * 0.8);
    smoothness = lerp(smoothness, 0.9, pool);
    n = normalize(lerp(n, flat, pool));
}

// night asphalt's aggregate: a dark binder with pale stones; fine grain and its relief fade to their average with distance.
// `m` is in metres on the surface; `slope` comes back as the grain's tilt along m's two axes
float3 MarinaAsphalt(float2 m, float3 tone, float footprint, float stones, out float2 slope)
{
    float keepStone = MarinaKeep(footprint, 0.03);
    float keepGrain = MarinaKeep(footprint, 0.12);
    float keepBlotch = MarinaKeep(footprint, 0.6);
    float stone = MapHash21(floor(m * 36.0));
    // a pale stone in one cell of ten, the rest binder; far off the average of the two
    float pale = lerp(0.1, step(0.9, stone), keepStone) * stones;
    float grain = lerp(0.5, MapNoise(m * 9.0), keepGrain);
    float blotch = lerp(0.5, MapNoise(m * 1.7 + 3.1), keepBlotch);
    float3 albedo = tone * (1.0 + pale * 0.9) * (0.88 + grain * 0.24) * (0.9 + blotch * 0.2);
    float g0 = MapNoise(m * 22.0), gx = MapNoise(m * 22.0 + float2(0.05, 0.0)), gy = MapNoise(m * 22.0 + float2(0.0, 0.05));
    slope = float2(gx - g0, gy - g0) * (MarinaKeep(footprint, 0.05) * 3.0);
    return albedo;
}

// URP's own lighting on the surface (no fog)
half3 MarinaLitNoFog(MarinaVaryings input, float3 n, float3 v, half3 albedo, half metallic, half smoothness, half occlusion, half3 emission)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = v;
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    inputData.bakedGI = SampleSH(n);
    inputData.vertexLighting = VertexLighting(input.positionWS, n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.metallic = metallic;
    surface.specular = 0;
    surface.smoothness = smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = occlusion;
    surface.alpha = 1;
    surface.emission = emission;
    return UniversalFragmentPBR(inputData, surface).rgb;
}

// the same, fog over all
half3 MarinaLit(MarinaVaryings input, float3 n, float3 v, half3 albedo, half metallic, half smoothness, half occlusion, half3 emission)
{
    return MixFog(MarinaLitNoFog(input, n, v, albedo, metallic, smoothness, occlusion, emission), input.fog);
}

// the normal tilted by a slope given along two surface directions
float3 MarinaTilt(float3 n, float3 tu, float3 tv, float2 slope)
{
    return normalize(n - tu * slope.x - tv * slope.y);
}

// two directions in a surface, the first level (along a wall or across the ground)
void MarinaTangents(float3 n, out float3 tu, out float3 tv)
{
    float3 up = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(0, 0, 1);
    tu = normalize(cross(up, n));
    tv = cross(n, tu);
}

#endif
