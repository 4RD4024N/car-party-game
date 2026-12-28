// triplanar surface functions of "CarParty/Surface Triplanar", shared with "CarParty/Map Ground"
// The including shader declares UnityPerMaterial first, with: _BaseMap_ST, _BaseColor, _Metallic, _Smoothness, _SurfaceIndex, _SurfaceUse, _SurfaceStrength,
// _NormalStrength, _SurfaceObjectSpace, _DetailContrast, _BaseContrast, _TileBreak, _MacroShade, _Finish, _Weathering.
#ifndef CARPARTY_SURFACE_TRIPLANAR_INCLUDED
#define CARPARTY_SURFACE_TRIPLANAR_INCLUDED

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_SurfaceIds);
TEXTURE2D(_SurfaceParams);
TEXTURE2D_ARRAY(_SurfaceAlbedo); SAMPLER(sampler_SurfaceAlbedo);
TEXTURE2D_ARRAY(_SurfaceDetail);
TEXTURE2D_ARRAY(_SurfaceNormal);
TEXTURE2D_ARRAY(_SurfaceMask);

#ifndef CARPARTY_MAP_DEPTH_PASSES
#define CARPARTY_MAP_DEPTH_PASSES
#endif
#include "Assets/_Game/Shaders/MapShared.hlsl"
#include "Assets/_Game/Shaders/MapSets.hlsl"

struct SurfaceResult { half3 albedo; half metallic; half smoothness; float3 normalWS; };

float SurfaceHash(float2 p)
{
    float3 q = frac(p.xyx * .1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float SurfaceNoise(float2 p)
{
    float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
    return lerp(lerp(SurfaceHash(i), SurfaceHash(i + float2(1, 0)), u.x),
                lerp(SurfaceHash(i + float2(0, 1)), SurfaceHash(i + float2(1, 1)), u.x), u.y);
}

// gradients are the unshifted uv's so a variant's offset never jumps the mip level (no seam)
void TapAt(float2 uv, float2 dx, float2 dy, float index, bool asDetail, half3 flat, out half3 color, out half4 m, out half2 n)
{
    // maps are calm (detail of ±6%): boosted around their average so the base colour holds
    if (asDetail)
    {
        half d = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceDetail, sampler_SurfaceAlbedo, uv, index, dx, dy).r;
        color = flat * max(0, 1 + (d - .5) * 2 * _DetailContrast);
    }
    else
    {
        half3 own = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uv, index, dx, dy).rgb;
        half3 average = SAMPLE_TEXTURE2D_ARRAY_LOD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uv, index, 10).rgb;
        color = max(0, average + (own - average) * _BaseContrast);
    }
    m = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceMask, sampler_SurfaceAlbedo, uv, index, dx, dy);
    n = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceNormal, sampler_SurfaceAlbedo, uv, index, dx, dy).rg * 2 - 1;
}

// the two nearest voronoi cells of p (their ids) and how far p is from the wall between them (F2 - F1)
void SurfaceCells(float2 p, out float2 near, out float2 next, out float wall)
{
    float2 i = floor(p), f = frac(p);
    float best = 8, second = 8;
    near = i; next = i;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = i + float2(x, y);
        float2 to = float2(x, y) + .1 + .8 * float2(SurfaceHash(cell), SurfaceHash(cell + 41.3)) - f;
        float d = dot(to, to);
        if (d < best) { second = best; next = near; best = d; near = cell; }
        else if (d < second) { second = d; next = cell; }
    }
    wall = sqrt(second) - sqrt(best);
}

// breaks up tiling: each voronoi cell (about 1.7 tiles) shows its own shifted copy, mixed with the neighbour's near the wall
// so no straight seam or repeat grid shows; off for bricks, planks
void Tap(float2 uv, float2 dx, float2 dy, float index, bool asDetail, bool vary, half3 flat, out half3 color, out half2 ms, out half3 tn)
{
    float wall = 1;
    float2 offA = 0, offB = 0;
    if (vary)
    {
        float2 near, next;
        SurfaceCells(uv * .6, near, next, wall);
        offA = float2(SurfaceHash(near + 7.7), SurfaceHash(near + 19.1)) * 8;
        offB = float2(SurfaceHash(next + 7.7), SurfaceHash(next + 19.1)) * 8;
    }
    half4 m; half2 n;
    TapAt(uv + offA, dx, dy, index, asDetail, flat, color, m, n);
    if (vary)
    {
        half3 colorB; half4 mB; half2 nB;
        TapAt(uv + offB, dx, dy, index, asDetail, flat, colorB, mB, nB);
        // half and half on the wall, the darker copy leaning in, so the cell edge wanders rather than wipes
        float t = saturate(.5 - wall * 1.6 - .15 * dot(color - colorB, half3(1, 1, 1)));
        color = lerp(color, colorB, t);
        m = lerp(m, mB, t);
        n = lerp(n, nB, t);
    }
    ms = half2(m.r, m.a);
    n *= _NormalStrength * _SurfaceStrength;
    tn = half3(n, sqrt(saturate(1 - dot(n, n))));
}

// metallic (x), smoothness (y): 1 gloss, 2 metal, 3 chrome, 4 glass, 5 rubber, 6 satin
float2 FinishOf(float finish)
{
    if (finish < 1.5) return float2(0, .68);
    if (finish < 2.5) return float2(.62, .5);
    if (finish < 3.5) return float2(.85, .76);
    if (finish < 4.5) return float2(.05, .92);
    if (finish < 5.5) return float2(0, .1);
    return float2(0, .45);
}

// world space (object axes for moving things) so neighbouring pieces carry on without a seam
void FinishAndWeather(inout SurfaceResult r, float finish, float3 positionWS, float3 normalWS)
{
    if (finish > .5)
    {
        float2 f = FinishOf(finish);
        r.smoothness = saturate(f.y + (r.smoothness - _Smoothness) * .35);
        r.metallic = lerp(r.metallic, f.x, .9);
    }
    if (_Weathering <= 0) return;
    float3 p = positionWS, n = normalWS;
    if (_SurfaceObjectSpace > .5)
    {
        float3 d = positionWS - UNITY_MATRIX_M._m03_m13_m23;
        float3 ax = normalize(UNITY_MATRIX_M._m00_m10_m20), ay = normalize(UNITY_MATRIX_M._m01_m11_m21), az = normalize(UNITY_MATRIX_M._m02_m12_m22);
        p = float3(dot(d, ax), dot(d, ay), dot(d, az));
        n = float3(dot(normalWS, ax), dot(normalWS, ay), dot(normalWS, az));
    }
    float k = _Weathering * (finish > 2.5 && finish < 4.5 ? .25 : (finish > 1.5 && finish < 5.5 ? .6 : 1));
    float2 slant = float2(p.x + p.y * .31, p.z - p.y * .47);
    float tone = SurfaceNoise(slant * .29) * .62 + SurfaceNoise(slant * 1.37 + 9.1) * .38;
    half shade = 1 + (tone - .5) * .16 * k;
    float up = saturate(n.y * 1.4 - .3);
    float dust = smoothstep(.5, .86, SurfaceNoise(p.xz * .17 + 31.7) * .7 + SurfaceNoise(p.xz * .93) * .3);
    shade *= 1 - dust * up * .13 * k;
    float side = saturate(1 - abs(n.y) * 1.6);
    float along = p.x * n.z - p.z * n.x;
    float streak = smoothstep(.58, .92, SurfaceNoise(float2(along * 1.9, p.y * .09 + along * .05)));
    float foot = saturate(1 - frac(p.y * .21 + SurfaceNoise(float2(along * .3, 3.3))) * 1.2);
    shade *= 1 - streak * side * (.05 + .07 * foot) * k;
    r.albedo *= shade;
    r.smoothness = saturate(r.smoothness * (1 - dust * up * .45 * k) * (1 - streak * side * .2 * k));
}

// the ground texture set that stands in for a surface (surfaces.json's order), and how much of it; the rest keep their own maps
float2 SurfaceSet(float index)
{
    if (index < 1.5) return float2(MAPSET_ASPHALT, .8);
    if (index > 2.5 && index < 3.5) return float2(MAPSET_CONCRETE, 1);
    if (index > 4.5 && index < 5.5) return float2(MAPSET_EARTH, 1);
    if (index > 5.5 && index < 6.5) return float2(MAPSET_TURF, 1);
    if (index > 6.5 && index < 7.5) return float2(MAPSET_TURF, .8);
    if (index > 7.5 && index < 8.5) return float2(MAPSET_GRAVEL, 1);
    if (index > 16.5 && index < 17.5) return float2(MAPSET_CLIFF, 1);
    if (index > 18.5 && index < 19.5) return float2(MAPSET_SAND, 1);
    return float2(MAPSET_NONE, 0);
}

// the surface index (as a detail over flat, or in its own colour) on a face of the colour flat; index < 0: flat as it is
SurfaceResult SampleSurfaceAs(half3 flat, float index, bool asDetail, float3 positionWS, float3 normalWS)
{
    SurfaceResult r;
    r.albedo = flat; r.metallic = _Metallic; r.smoothness = _Smoothness; r.normalWS = normalWS;
    if (index < 0 || _SurfaceStrength <= 0) return r;
    float4 set = LOAD_TEXTURE2D(_SurfaceParams, int2((int)index, 0));
    float scale = set.r;
    bool vary = set.g > .5 && _TileBreak > .5;

    float3 ax = float3(1,0,0), ay = float3(0,1,0), az = float3(0,0,1);
    float3 p = positionWS, n = normalWS;
    if (_SurfaceObjectSpace > .5)
    {
        ax = normalize(UNITY_MATRIX_M._m00_m10_m20);
        ay = normalize(UNITY_MATRIX_M._m01_m11_m21);
        az = normalize(UNITY_MATRIX_M._m02_m12_m22);
        float3 d = positionWS - UNITY_MATRIX_M._m03_m13_m23;
        p = float3(dot(d, ax), dot(d, ay), dot(d, az));
        n = float3(dot(normalWS, ax), dot(normalWS, ay), dot(normalWS, az));
    }
    half3 tint;
    float named = MapGroundOf(flat, step(.75, normalWS.y), tint);
    float2 pick = named > -.5 ? float2(named, 1) : named < -1.5 ? float2(MAPSET_NONE, 0) : SurfaceSet(index);
    float3 pdx = ddx(p), pdy = ddy(p);
    [branch] if (_MapSetsOn > .5 && pick.x > -.5)
    {
        MapSet s = MapSetFade(MapSetAt(pick.x, p, pdx, pdy, n, distance(_WorldSpaceCameraPos, positionWS)), pick.y * _SurfaceStrength);
        half3 own = asDetail ? flat : SAMPLE_TEXTURE2D_ARRAY_LOD(_SurfaceAlbedo, sampler_SurfaceAlbedo, p.xz, index, 10).rgb;
        r.albedo = MapSetDrift(pick.x, p.xz + p.y * .6, own * tint) * s.ratio;
        r.smoothness = min(_Smoothness, .24) * s.gloss;
        float3 lit = MapSetNormal(n, s.lean);
        r.normalWS = normalize(lit.x * ax + lit.y * ay + lit.z * az);
        return r;
    }
    p *= scale;
    float3 w = pow(abs(n), 4);
    w /= max(w.x + w.y + w.z, 1e-5);
    float3 s = float3(n.x < 0 ? -1 : 1, n.y < 0 ? -1 : 1, n.z < 0 ? -1 : 1);

    // walls upright, mirrored on the far side; gradients computed outside any branch
    float2 uvX = float2(p.z * s.x, p.y), uvY = float2(p.x * s.y, p.z), uvZ = float2(-p.x * s.z, p.y);
    float2 dxX = ddx(uvX), dyX = ddy(uvX), dxY = ddx(uvY), dyY = ddy(uvY), dxZ = ddx(uvZ), dyZ = ddy(uvZ);
    half3 color = 0, tnSum = 0; half2 ms = 0;
    half3 c; half2 m; half3 t;
    if (w.x > .01)
    {
        Tap(uvX, dxX, dyX, index, asDetail, vary, flat, c, m, t);
        color += c * w.x; ms += m * w.x;
        tnSum += half3(t.z * s.x, t.y, t.x * s.x) * w.x;
    }
    if (w.y > .01)
    {
        Tap(uvY, dxY, dyY, index, asDetail, vary, flat, c, m, t);
        color += c * w.y; ms += m * w.y;
        tnSum += half3(t.x * s.y, t.z * s.y, t.y) * w.y;
    }
    if (w.z > .01)
    {
        Tap(uvZ, dxZ, dyZ, index, asDetail, vary, flat, c, m, t);
        color += c * w.z; ms += m * w.z;
        tnSum += half3(-t.x * s.z, t.y, t.z * s.z) * w.z;
    }
    float macro = SurfaceNoise(float2(p.x + p.y * .37, p.z - p.y * .53) * .11);
    color *= 1 + (macro - .5) * 2 * _MacroShade;
    float3 frameNormal = normalize((float3)tnSum + n * 1e-4);
    float3 bumped = frameNormal.x * ax + frameNormal.y * ay + frameNormal.z * az;

    r.albedo = lerp(flat, color, _SurfaceStrength);
    r.metallic = lerp(_Metallic, ms.x, _SurfaceStrength);
    r.smoothness = lerp(_Smoothness, ms.y, _SurfaceStrength);
    r.normalWS = normalize(bumped);
    return r;
}

SurfaceResult SampleSurfaceOnly(float2 uv, float3 positionWS, float3 normalWS)
{
    half3 flat = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _BaseColor).rgb;
    float index; bool asDetail;
    if (_SurfaceIndex >= 0) { index = _SurfaceIndex; asDetail = _SurfaceUse > .5; }
    else
    {
        int2 cell = clamp((int2)floor(frac(uv) * 16), 0, 15);
        float4 id = LOAD_TEXTURE2D(_SurfaceIds, cell);
        index = round(id.r * 255) - 1;
        asDetail = id.g > .5;
    }
    return SampleSurfaceAs(flat, index, asDetail, positionWS, normalWS);
}

SurfaceResult SampleSurface(float2 uv, float3 positionWS, float3 normalWS)
{
    SurfaceResult r = SampleSurfaceOnly(uv, positionWS, normalWS);
    float finish = _Finish;
    if (finish < 0 && _SurfaceIndex < 0)
    {
        int2 cell = clamp((int2)floor(frac(uv) * 16), 0, 15);
        finish = round(LOAD_TEXTURE2D(_SurfaceIds, cell).b * 255);
    }
    FinishAndWeather(r, max(finish, 0), positionWS, r.normalWS);
    return r;
}

#endif
