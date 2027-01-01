// the dyno halls' shaders (Hall Floor, Hall Gloss): lit with the room's own box of reflections and, where the setting has them, screen
// space ones, and the normals pass that gives those their gloss. Include after the material's CBUFFER
#ifndef CARPARTY_HALL_SHARED_INCLUDED
#define CARPARTY_HALL_SHARED_INCLUDED

#define CARPARTY_RACE_DEPTH_PASSES
#define RACE_HARD
#include "RaceShared.hlsl"

// set by DynoHall: x the first bay's middle, y a bay's width, z the row's z, w how many bays
float4 _HallRow;

struct HallVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float fog : TEXCOORD2;
};

HallVaryings HallVert(RaceDepthAttributes input)
{
    HallVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.fog = ComputeFogFactor(o.positionCS.z);
    return o;
}

// metres from the middle of the nearest bay (x across, y along the car) and which one it is
float3 HallBay(float3 p)
{
    float wide = max(_HallRow.y, 0.1);
    float bay = clamp(round((p.x - _HallRow.x) / wide), 0.0, max(_HallRow.w - 1.0, 0.0));
    return float3(p.x - _HallRow.x - bay * wide, p.z - _HallRow.z, bay);
}

half3 HallLit(HallVaryings input, float3 n, half3 albedo, half metallic, half smoothness, half occlusion, half3 emission)
{
    InputData d = (InputData)0;
    d.positionWS = input.positionWS;
    d.positionCS = input.positionCS;
    d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    d.fogCoord = input.fog;
    d.bakedGI = SampleSH(n);
    d.vertexLighting = VertexLighting(input.positionWS, n);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    d.shadowMask = half4(1, 1, 1, 1);
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metallic;
    s.smoothness = smoothness;
    s.normalTS = half3(0, 0, 1);
    s.occlusion = occlusion;
    s.alpha = 1;
    s.emission = emission;
    return MixFog(UniversalFragmentPBR(d, s).rgb, input.fog);
}

half4 HallNormals(float3 n, half gloss)
{
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), gloss);
    #else
        return half4(n, gloss);
    #endif
}
#endif
