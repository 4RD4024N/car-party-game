// shared by the countryside race tracks' shaders (RaceAsphalt, RaceKerb, RaceGround, RaceBarrier, RaceRock; RaceTerrain has its
// own vertex stage): the forward vertex stage (GPU instancing ready, for rocks drawn as terrain trees), URP lighting with fog,
// the depth, normals and shadow passes (instanced too, so MapShared's are not used), and the helpers that keep fine detail
// from shimmering far off. Noise is MapShared.hlsl's. Include after Core.hlsl, Lighting.hlsl and the material's CBUFFER.
#ifndef CARPARTY_RACE_SHARED_INCLUDED
#define CARPARTY_RACE_SHARED_INCLUDED

#include "Assets/_Game/Shaders/MapShared.hlsl"

struct RaceAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RaceVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv : TEXCOORD2;          // xy: UV0 (the track's metres: across, along), zw: UV1 (across the road 0..1, lap 0..1)
    float4 tangentWS : TEXCOORD3;
    float4 pivotFog : TEXCOORD4;    // xyz: the object's origin in the world (a rock's own tint), w: fog
};

RaceVaryings RaceVert(RaceAttributes input)
{
    RaceVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = float4(input.uv, input.uv2);
    o.pivotFog = float4(TransformObjectToWorld(float3(0.0, 0.0, 0.0)), ComputeFogFactor(o.positionCS.z));
    return o;
}

// metres a pixel covers at this point
float RaceFootprint(float3 p)
{
    return max(length(ddx(p)), length(ddy(p)));
}

// how much of a feature `size` metres across a pixel can hold: 1 from six pixels a feature, 0 by two; and nothing fine past `far`
float RaceKeep(float footprint, float size)
{
    return saturate((size / max(footprint, 1e-5) - 2.0) * 0.25);
}

float RaceNear(float3 p, float far)
{
    return saturate(1.6 - distance(_WorldSpaceCameraPos, p) / max(far, 1.0));
}

// a square wave (1 on the second half of each period) box-filtered over `w` periods: stripes go grey, not moiré, far off
float RaceStripe(float x, float w)
{
    w = max(w, 1e-4);
    float2 a = float2(x - 0.5 * w, x + 0.5 * w);
    float2 f = floor(a) * 0.5 + max(frac(a) - 0.5, 0.0);
    return saturate((f.y - f.x) / w);
}

// a box from 0 to 1 on x, edges softened over the pixel's footprint `w` (same units)
float RaceBox(float x, float lo, float hi, float w)
{
    w = max(w, 1e-4);
    return saturate((x - lo) / w + 0.5) * saturate((hi - x) / w + 0.5);
}

// two tangents across a normal (any pair: the height fields are world-aligned noise)
void RaceTangents(float3 n, out float3 tu, out float3 tv)
{
    float3 up = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
    tu = normalize(cross(up, n));
    tv = cross(n, tu);
}

// a normal bent by the slope of a height field (h0 at the point, hu and hv `step` along the two tangents)
float3 RaceBend(float3 n, float3 tu, float3 tv, float h0, float hu, float hv, float step, float strength)
{
    float2 slope = float2(hu - h0, hv - h0) / max(step, 1e-4) * strength;
    return normalize(n - tu * slope.x - tv * slope.y);
}

// the road's width in metres, from how fast the two UV sets run across it (UV1.x is UV0.x over the width); `fallback` where flat
float RaceRoadWidth(float4 uv, float fallback)
{
    float d0 = abs(ddx(uv.x)) + abs(ddy(uv.x));
    float d1 = abs(ddx(uv.z)) + abs(ddy(uv.z));
    return d1 > 1e-7 && d0 > 1e-5 ? clamp(d0 / d1, 4.0, 40.0) : fallback;
}

// metres beyond the road's edge (UV1.x outside 0..1), 0 on it
float RaceBeyondEdge(float4 uv, float width)
{
    return max(max(-uv.z, uv.z - 1.0), 0.0) * width;
}

// URP's own lighting on the surface, fog over all
half3 RaceLit(float3 positionWS, float4 positionCS, float fog, float3 n, half3 albedo, half metallic, half smoothness, half occlusion)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
    inputData.fogCoord = fog;
    inputData.bakedGI = SampleSH(n);
    inputData.vertexLighting = VertexLighting(positionWS, n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.metallic = metallic;
    surface.specular = 0;
    surface.smoothness = smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = occlusion;
    surface.alpha = 1;
    surface.emission = 0;
    half4 colour = UniversalFragmentPBR(inputData, surface);
    colour.rgb = MixFog(colour.rgb, fog);
    return colour.rgb;
}

#ifdef CARPARTY_RACE_DEPTH_PASSES
struct RaceDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RaceDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

RaceDepthVaryings RaceDepthVert(RaceDepthAttributes input)
{
    RaceDepthVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half RaceDepthFrag(RaceDepthVaryings input) : SV_Target
{
    return input.positionCS.z;
}

half4 RaceNormalsFrag(RaceDepthVaryings input) : SV_Target
{
    float3 n = normalize(input.normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), 0);
    #else
        return half4(n, 0);
    #endif
}

float3 _LightDirection;
float3 _LightPosition;

float4 RaceShadowVert(RaceDepthAttributes input) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(input);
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

half4 RaceShadowFrag() : SV_Target
{
    return 0;
}
#endif

#endif
