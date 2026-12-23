// the normal maps that go with Art/MapPaint's detail maps (MapPaint_<kind>_N, made from the same heights by make_textures.py)
#ifndef CARPARTY_MAP_DETAIL_INCLUDED
#define CARPARTY_MAP_DETAIL_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

// the joint depth over tile the maps were made with (make_textures.py's DEPTH)
#define MAP_DETAIL_DEPTH 0.006

// how much a joint this deep (m) on a tile this wide (m) stretches the map's slope
float MapDetailRelief(float depth, float tile) { return depth / max(tile, 1e-3) / MAP_DETAIL_DEPTH; }

// what the map adds to the normal along its own u and v
float2 MapDetailLean(half4 packed, float relief)
{
    float3 n = UnpackNormal(packed);
    return n.xy / max(n.z, 0.2) * relief;
}

#endif
