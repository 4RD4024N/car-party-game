// shared by the Spleef arenas' own shaders (SpleefKitchen*, SpleefShip*, SpleefStation*, SpleefTemple*): the forward pass's vertex
// stage and URP lighting (main light with shadows, the cars' lamps, fog), the palette, and a normal bent by a height field.
// Depth, normals and shadow passes and the noise are MapShared.hlsl's. Include after Core.hlsl and Lighting.hlsl, and after the
// material's CBUFFER (it reads nothing of it).
#ifndef CARPARTY_SPLEEF_SHARED_INCLUDED
#define CARPARTY_SPLEEF_SHARED_INCLUDED

#ifndef CARPARTY_MAP_DEPTH_PASSES
#define CARPARTY_MAP_DEPTH_PASSES
#endif
#include "Assets/_Game/Shaders/MapShared.hlsl"

struct SpleefAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
};

struct SpleefVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 uvFog : TEXCOORD2;       // xy: palette UV, z: fog
    float2 uv2 : TEXCOORD3;         // the mesh's second UVs, where a model has them
    float3 pivotWS : TEXCOORD4;     // the object's origin in the world: a falling cell keeps its own pattern
};

SpleefVaryings SpleefVert(SpleefAttributes input)
{
    SpleefVaryings o;
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
    o.uv2 = input.uv2;
    o.pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
    return o;
}

// the point in the object's own frame, in metres (what a pattern sticks to so it moves and falls with the model)
float3 SpleefLocal(SpleefVaryings input)
{
    return mul(GetWorldToObjectMatrix(), float4(input.positionWS, 1.0)).xyz
        * float3(length(GetObjectToWorldMatrix()._m00_m10_m20), length(GetObjectToWorldMatrix()._m01_m11_m21), length(GetObjectToWorldMatrix()._m02_m12_m22));
}

// a normal bent by the slope of a height field sampled along the surface (h0 at the point, hu and hv a step along the two tangents)
float3 SpleefBend(float3 n, float3 tu, float3 tv, float h0, float hu, float hv, float step, float strength)
{
    float2 slope = float2(hu - h0, hv - h0) / max(step, 1e-4) * strength;
    return normalize(n - tu * slope.x - tv * slope.y);
}

// two tangents across a normal (any pair: the height fields are world-aligned noise)
void SpleefTangents(float3 n, out float3 tu, out float3 tv)
{
    float3 up = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
    tu = normalize(cross(up, n));
    tv = cross(n, tu);
}

// URP's own lighting on the surface, its own light added, fog over all
half3 SpleefLit(SpleefVaryings input, float3 n, float3 v, half3 albedo, half metallic, half smoothness, half occlusion, half3 emission)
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
    half4 colour = UniversalFragmentPBR(inputData, surface);
    colour.rgb = MixFog(colour.rgb, input.uvFog.z);
    return colour.rgb;
}

#endif
