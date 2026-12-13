// shared by the lit shaders of the Tron arena Circuit Board (CircuitMap) (Tron Circuit Board, Trace, Part): the forward pass's vertex stage and its
// URP lighting (main light with shadows, the cars' lamps, fog). Depth, normals and shadow passes and the noise are MapShared.hlsl's.
// Include after Core.hlsl and Lighting.hlsl.
#ifndef CARPARTY_TRON_CIRCUIT_SHARED_INCLUDED
#define CARPARTY_TRON_CIRCUIT_SHARED_INCLUDED

#ifndef CARPARTY_MAP_DEPTH_PASSES
#define CARPARTY_MAP_DEPTH_PASSES
#endif
#include "Assets/_Game/Shaders/MapShared.hlsl"

struct CircuitAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 flow : TEXCOORD1;
};

struct CircuitVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 uvFog : TEXCOORD2;       // xy: palette UV, z: fog
    float2 flow : TEXCOORD3;        // the mesh's second UVs (the traces: metres along the bus, which trace)
};

CircuitVaryings CircuitVert(CircuitAttributes input)
{
    CircuitVaryings o;
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
    o.flow = input.flow;
    return o;
}

// URP's own lighting on the surface, its own light added, fog over all
half3 CircuitLit(CircuitVaryings input, float3 n, float3 v, half3 albedo, half metallic, half smoothness, half3 emission)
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
    surface.occlusion = 1;
    surface.alpha = 1;
    surface.emission = emission;
    half4 colour = UniversalFragmentPBR(inputData, surface);
    colour.rgb = MixFog(colour.rgb, input.uvFog.z);
    return colour.rgb;
}

#endif
