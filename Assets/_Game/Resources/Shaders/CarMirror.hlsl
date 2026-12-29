#ifndef CARPARTY_CAR_MIRROR_INCLUDED
#define CARPARTY_CAR_MIRROR_INCLUDED

// after Lighting.hlsl
float4 _CarHorizon;     // the air's colour at the horizon (Fx.MapLook); alpha: strength; 0 when it has not run

// what paint and glass mirror on a road: bright sky low down, a dark line of land at the horizon, the road under it.
// Drawn, not sampled: the map's one probe is too soft to give a panel an edge to bend. The horizon sits along the car's shoulder
half3 Surroundings(float3 r, float3 carP)
{
    r = normalize(r * 1.6 + (carP - float3(0.0, 0.57, 0.0)) * float3(0.35, 1.1, 0.12));
    half3 up = SampleSH(half3(0, 1, 0));
    half3 low = max((half3)_CarHorizon.rgb, up) * 1.25h;
    half3 high = lerp(low, up, 0.6h) * 0.6h;
    half y = (half)(r.y + 0.022 * sin(atan2(r.x, r.z) * 6.0));      // hills and trees: the line is not a ruler's
    half3 above = lerp(low, high, smoothstep(0.08h, 0.7h, y));
    half3 below = low * lerp(0.03h, 0.22h, smoothstep(0.03h, 0.7h, -y));
    return lerp(below, above, smoothstep(-0.01h, 0.045h, y)) * (_CarHorizon.a > 0.0 ? (half)_CarHorizon.a : 0.7h);
}

#endif
