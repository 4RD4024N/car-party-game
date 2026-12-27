#ifndef CARPARTY_SAFE_REFLECTION_INCLUDED
#define CARPARTY_SAFE_REFLECTION_INCLUDED

// include before URP's Lighting.hlsl. Screen space reflection reads the last frame's picture: one broken pixel (NaN, infinity) comes back
// as its own reflection every frame and its blur spreads it, until the whole car is black. Such a reflection is dropped here (the map's
// probe shows instead) and Finite() keeps new ones out of the picture

#define GetScreenSpaceReflection CarPartyRawScreenSpaceReflection
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SampleScreenSpaceReflection.hlsl"
#undef GetScreenSpaceReflection

// by its bits: the compiler may drop isnan and isinf
bool4 Broken(float4 v)
{
    return (asuint(v) & 0x7F800000u) == 0x7F800000u;
}

half4 GetScreenSpaceReflection(float2 normalizedScreenSpaceUV, float3 positionWS, float perceptualRoughness)
{
    float4 found = CarPartyRawScreenSpaceReflection(normalizedScreenSpaceUV, positionWS, perceptualRoughness);
    if (any(Broken(found))) return 0;
    return found;
}

float3 Finite(float3 colour)
{
    const float Brightest = 200.0;      // past what bloom and the tone curve tell apart
    bool3 broken = Broken(float4(colour, 0.0)).xyz;
    bool3 endless = (asuint(colour) & 0x7FFFFFFFu) == 0x7F800000u;
    return broken ? (endless ? Brightest : 0.0) : clamp(colour, 0.0, Brightest);
}

#endif
