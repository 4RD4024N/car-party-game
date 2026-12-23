// shared by the modelled maps' shaders: textureless noise, and the depth, normals and shadow passes of the opaque ones
// (they read nothing of the material, so they batch)
#ifndef CARPARTY_MAP_SHARED_INCLUDED
#define CARPARTY_MAP_SHARED_INCLUDED

float MapHash21(float2 p)
{
    // maps stand thousands of metres from the origin: past this the products outgrow a float's fraction and noise
    // turns to stripes, so far points take a hash of small factors
    if (max(abs(p.x), abs(p.y)) > 1024.0)
    {
        float3 q = frac(p.xyx * 0.1031);
        q += dot(q, q.yzx + 33.33);
        return frac((q.x + q.y) * q.z);
    }
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float2 MapHash22(float2 p)
{
    float n = MapHash21(p);
    return float2(n, MapHash21(p + n * 31.7 + 3.1));
}

float MapNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(MapHash21(i), MapHash21(i + float2(1, 0)), u.x), lerp(MapHash21(i + float2(0, 1)), MapHash21(i + float2(1, 1)), u.x), u.y);
}

float MapFbm(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int i = 0; i < 3; i++)
    {
        v += a * MapNoise(p);
        p = float2(0.8 * p.x + 0.6 * p.y, -0.6 * p.x + 0.8 * p.y) * 2.03 + 17.1;
        a *= 0.5;
    }
    return v / 0.875;
}

// distance to the nearest cell wall of a jittered grid, 0 on a crack
float MapCrack(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 nearest = 0, toNearest = 0;
    float best = 8.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = float2(x, y);
        float2 to = cell + 0.15 + 0.7 * MapHash22(i + cell) - f;
        float d = dot(to, to);
        if (d < best) { best = d; nearest = cell; toNearest = to; }
    }
    float wall = 8.0;
    [unroll] for (int y2 = -1; y2 <= 1; y2++)
    [unroll] for (int x2 = -1; x2 <= 1; x2++)
    {
        float2 cell = nearest + float2(x2, y2);
        float2 to = cell + 0.15 + 0.7 * MapHash22(i + cell) - f;
        float2 between = to - toNearest;
        if (dot(between, between) > 1e-5) wall = min(wall, dot(0.5 * (toNearest + to), normalize(between)));
    }
    return wall;
}

// voronoi cells for ragged, chunky edges: x 0..1 random per cell, y how far in from the cell's wall (F2 - F1, 0 on the wall)
float2 MapVoronoi(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float best = 8.0, second = 8.0;
    float2 home = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = float2(x, y);
        float2 to = cell + 0.1 + 0.8 * MapHash22(i + cell) - f;
        float d = dot(to, to);
        if (d < best) { second = best; best = d; home = cell; }
        else if (d < second) second = d;
    }
    return float2(MapHash21(i + home + 19.7), sqrt(second) - sqrt(best));
}

// a threshold pushed in or out cell by cell (±1), eased at the walls so neighbouring chunks don't step
float MapVoronoiStep(float2 p)
{
    float2 v = MapVoronoi(p);
    return (v.x * 2.0 - 1.0) * smoothstep(0.0, 0.25, v.y);
}

#ifdef CARPARTY_MAP_DEPTH_PASSES
// a mesh whose vertices are moved (SpleefShared.hlsl's floor) brings what it needs for that and does it here
#ifndef MAP_VERTEX_MORE
#define MAP_VERTEX_MORE
#define MAP_VERTEX_MOVE(input)
#endif
struct MapDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    MAP_VERTEX_MORE
};

struct MapDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

MapDepthVaryings MapDepthVert(MapDepthAttributes input)
{
    MAP_VERTEX_MOVE(input)
    MapDepthVaryings o;
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half MapDepthFrag(MapDepthVaryings input) : SV_Target
{
    return input.positionCS.z;
}

// how smooth the surface gets, for screen space reflections (a shader that takes them defines MAP_SMOOTHNESS)
#if defined(_WRITE_SMOOTHNESS) && defined(MAP_SMOOTHNESS)
    #define MAP_NORMALS_ALPHA MAP_SMOOTHNESS
#else
    #define MAP_NORMALS_ALPHA 0
#endif
half4 MapNormalsFrag(MapDepthVaryings input) : SV_Target
{
    float3 n = normalize(input.normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), MAP_NORMALS_ALPHA);
    #else
        return half4(n, MAP_NORMALS_ALPHA);
    #endif
}

float3 _LightDirection;
float3 _LightPosition;

float4 MapShadowVert(MapDepthAttributes input) : SV_POSITION
{
    MAP_VERTEX_MOVE(input)
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 toLight = normalize(_LightPosition - positionWS);
    #else
        float3 toLight = _LightDirection;
    #endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight));
    #if UNITY_REVERSED_Z
        positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
    #else
        positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return positionCS;
}

half4 MapShadowFrag() : SV_Target
{
    return 0;
}
#endif

#endif
