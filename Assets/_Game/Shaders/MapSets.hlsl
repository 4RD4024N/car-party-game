// the ground texture sets (Art/Ground and Art/Roads) as one array for every map shader that paints flat colours: Map Track
// Palette, Map Painted, Surface Triplanar, Map Ground, Football Terrain, Mine Sand, Map Street. The colour stays the material's,
// the set gives stones, blades and cracks over its own mean (RoadTexture.hlsl does the same for a road with textures of its own).
// Bound for all of them at once by GroundSets.cs; _MapSetsOn is 0 where it is not there. Include after Core.hlsl and MapShared.hlsl
#ifndef CARPARTY_MAP_SETS_INCLUDED
#define CARPARTY_MAP_SETS_INCLUDED

// GroundSets.Kind, in this order
#define MAPSET_NONE -1.0
#define MAPSET_KEEP -2.0      // the map says so: drawn as before the sets
#define MAPSET_TURF 0.0
#define MAPSET_EARTH 1.0
#define MAPSET_SAND 2.0
#define MAPSET_DUNE 3.0
#define MAPSET_GRAVEL 4.0
#define MAPSET_CLIFF 5.0
#define MAPSET_BEDS 6.0
#define MAPSET_PAVING 7.0
#define MAPSET_ASPHALT 8.0
#define MAPSET_CONCRETE 9.0
#define MAPSET_SCREED 10.0
#define MAPSET_DECK 11.0
#define MAPSET_PLATE 12.0
#define MAPSET_BASALT 13.0

TEXTURE2D_ARRAY(_MapSetAlbedo); SAMPLER(sampler_MapSetAlbedo);
TEXTURE2D_ARRAY(_MapSetNormal);
float _MapSetsOn;
float4 _MapSetTable[14];    // tile (m), mean albedo, mean smoothness, 1 = laid straight

// colours that are another ground on the map that is up than their palette cell says (GroundTones.cs): linear colour, the set
// in alpha (100 more: on standing faces too); and what the colour is multiplied by, for ground its light burns white
float4 _MapGroundTones[12];
float4 _MapGroundTints[12];
float _MapGroundToneCount;

float MapGroundOf(half3 colour, float up, out half3 tint)
{
    tint = 1;
    if (_MapSetsOn < 0.5) return MAPSET_NONE;
    [loop] for (int i = 0; i < (int)_MapGroundToneCount; i++)
    {
        float4 tone = _MapGroundTones[i];
        float3 off = abs(colour - tone.rgb);
        if (max(off.r, max(off.g, off.b)) < 0.0015 + 0.02 * max(tone.r, max(tone.g, tone.b)))
        {
            bool standing = tone.a > 50.0;
            if (!standing && up < 0.5) continue;
            tint = _MapGroundTints[i].rgb;
            return standing ? tone.a - 100.0 : tone.a;
        }
    }
    return MAPSET_NONE;
}

struct MapSet
{
    half3 ratio;    // times the material's colour
    float gloss;    // times its smoothness
    float3 lean;    // to add to the normal, in the axes p was given in
};

struct MapSetTap { float3 ratio; float gloss; float2 lean; };

void MapSetRead(float2 uv, float2 dx, float2 dy, float kind, float weight, float relief, float2x2 back, inout float4 tex, inout float2 lean)
{
    tex += SAMPLE_TEXTURE2D_ARRAY_GRAD(_MapSetAlbedo, sampler_MapSetAlbedo, uv, kind, dx, dy) * weight;
    [branch] if (relief > 0.0)
    {
        float2 n = SAMPLE_TEXTURE2D_ARRAY_GRAD(_MapSetNormal, sampler_MapSetAlbedo, uv, kind, dx, dy).rg * 2.0 - 1.0;
        lean += mul(back, n / max(sqrt(saturate(1.0 - dot(n, n))), 0.2)) * weight * relief;
    }
}

// in one plane, w in metres. A second read turned and larger hides the repeat, one five times larger takes over far off,
// where the tile's own marks have sunk into its mips; the contrast the mips lost is given back
MapSetTap MapSetPlane(float kind, float2 w, float2 dx, float2 dy, float camDist)
{
    float4 set = _MapSetTable[(int)kind];
    float4 tex = 0;
    float2 lean = 0;
    float relief = 1.0 - smoothstep(70.0, 110.0, camDist); // the lean of far stones has sunk into the mips
    const float2x2 same = float2x2(1, 0, 0, 1);
    if (set.w > 0.5) MapSetRead(w / set.x, dx / set.x, dy / set.x, kind, 1.0, relief, same, tex, lean);
    else
    {
        const float2x2 turnB = float2x2(0.8, -0.6, 0.6, 0.8), turnF = float2x2(0.6, 0.8, -0.8, 0.6);
        float farW = smoothstep(12.0, 34.0, camDist);
        float ab = smoothstep(0.42, 0.58, MapNoise(w * 0.21 + 1.7));
        [branch] if (farW < 1.0 && ab < 1.0) MapSetRead(w / set.x, dx / set.x, dy / set.x, kind, (1.0 - farW) * (1.0 - ab), relief, same, tex, lean);
        [branch] if (farW < 1.0 && ab > 0.0)
        {
            float s = set.x * 1.37;
            MapSetRead(mul(turnB, w) / s + 0.31, mul(turnB, dx) / s, mul(turnB, dy) / s, kind, (1.0 - farW) * ab, relief, transpose(turnB), tex, lean);
        }
        [branch] if (farW > 0.0)
        {
            float s = set.x * 5.0;
            MapSetRead(mul(turnF, w) / s + 0.57, mul(turnF, dx) / s, mul(turnF, dy) / s, kind, farW, relief, transpose(turnF), tex, lean);
        }
    }
    float keep = 1.0 + 0.7 * smoothstep(6.0, 60.0, camDist);
    MapSetTap o;
    o.ratio = max(1.0 + (tex.rgb / max(set.y, 1e-3) - 1.0) * keep, 0.0);
    o.gloss = lerp(1.0, tex.a / max(set.z, 1e-3), 0.8);
    o.lean = lean * (1.0 + (keep - 1.0) * 0.6);
    return o;
}

// from three sides: p metres, n the normal in the same axes, pdx and pdy the derivatives of p (taken outside any branch)
MapSet MapSetAt(float kind, float3 p, float3 pdx, float3 pdy, float3 n, float camDist)
{
    float3 w = n * n;
    w *= w;
    // a side that would give next to nothing is not read
    w = max(w / max(w.x + w.y + w.z, 1e-4) - 0.12, 0.0);
    w /= max(w.x + w.y + w.z, 1e-4);
    MapSet o;
    o.ratio = 0; o.gloss = 0; o.lean = 0;
    [branch] if (w.x > 0.0)
    {
        MapSetTap t = MapSetPlane(kind, p.zy, pdx.zy, pdy.zy, camDist);
        o.ratio += t.ratio * w.x; o.gloss += t.gloss * w.x; o.lean += float3(0, t.lean.y, t.lean.x) * w.x;
    }
    [branch] if (w.y > 0.0)
    {
        MapSetTap t = MapSetPlane(kind, p.xz, pdx.xz, pdy.xz, camDist);
        o.ratio += t.ratio * w.y; o.gloss += t.gloss * w.y; o.lean += float3(t.lean.x, 0, t.lean.y) * w.y;
    }
    [branch] if (w.z > 0.0)
    {
        MapSetTap t = MapSetPlane(kind, p.xy, pdx.xy, pdy.xy, camDist);
        o.ratio += t.ratio * w.z; o.gloss += t.gloss * w.z; o.lean += float3(t.lean.x, t.lean.y, 0) * w.z;
    }
    return o;
}

// weaker or stronger than the set is
MapSet MapSetFade(MapSet s, float amount)
{
    s.ratio = max(1.0 + (s.ratio - 1.0) * amount, 0.0);
    s.gloss = lerp(1.0, s.gloss, saturate(amount));
    s.lean *= amount;
    return s;
}

// the drifts the race tracks' land has, round one colour: dry and lush turf, damp and dusty earth; 60 m and 11 m across
half3 MapSetDrift(float kind, float2 w, half3 colour)
{
    float slow = MapFbm(w * (1.0 / 60.0) + 3.7), patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
    if (kind < 0.5)
    {
        float dry = smoothstep(0.42, 0.8, slow * 0.75 + patchy * 0.35) * 0.25;
        half3 c = lerp(colour, lerp(colour, half3(0.66, 0.64, 0.36), 0.7), dry);
        return lerp(c, colour * 0.6, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
    }
    float each = kind > 3.5 ? 0.18 : 0.3;
    return colour * (1.0 + (patchy - 0.5) * each + (slow - 0.5) * each);
}

float3 MapSetNormal(float3 n, float3 lean)
{
    return normalize(n + lean - n * dot(lean, n));
}

// a set over a ground a shader has already drawn
void MapSetOver(float kind, float amount, float3 p, inout half3 albedo, inout float smoothness, inout float3 n)
{
    float3 dx = ddx(p), dy = ddy(p);
    [branch] if (_MapSetsOn > 0.5 && kind > -0.5)
    {
        MapSet set = MapSetFade(MapSetAt(kind, p, dx, dy, n, distance(_WorldSpaceCameraPos, p)), amount);
        albedo *= set.ratio;
        smoothness *= set.gloss;
        n = MapSetNormal(n, set.lean);
    }
}

#endif
