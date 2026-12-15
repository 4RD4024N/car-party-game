// shared by the Orbit arena shaders (TronMode.Map.Orbit.cs): textureless noise and the giant's ring profile (drawn by the rings, worn as a shadow)
#ifndef CARPARTY_TRON_ORBIT
#define CARPARTY_TRON_ORBIT

float OrbitHash21(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float3 OrbitHash23(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yxz + 33.33);
    return frac((q.xxy + q.yzz) * q.zyx);
}

float OrbitHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

// value noise 0..1 with a quintic fade: no creases at cell walls however far stretched
float OrbitNoise2(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return lerp(lerp(OrbitHash21(i), OrbitHash21(i + float2(1, 0)), f.x),
                lerp(OrbitHash21(i + float2(0, 1)), OrbitHash21(i + float2(1, 1)), f.x), f.y);
}

float OrbitNoise3(float3 p)
{
    float3 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = lerp(lerp(OrbitHash31(i), OrbitHash31(i + float3(1, 0, 0)), f.x),
                   lerp(OrbitHash31(i + float3(0, 1, 0)), OrbitHash31(i + float3(1, 1, 0)), f.x), f.y);
    float b = lerp(lerp(OrbitHash31(i + float3(0, 0, 1)), OrbitHash31(i + float3(1, 0, 1)), f.x),
                   lerp(OrbitHash31(i + float3(0, 1, 1)), OrbitHash31(i + float3(1, 1, 1)), f.x), f.y);
    return lerp(a, b, f.z);
}

float3 OrbitTurn(float3 d, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float3(d.x * c - d.z * s, d.y, d.x * s + d.z * c);
}

// ring density at u (0 inner edge, 1 outer): faint inner ring, bright main one, wide gap, outer ring with a thin gap, ringlets
// blur: how much of u a pixel (or a shadow's soft edge) covers; steps widen by it and the fine parts fade
float OrbitRingDensity(float u, float blur)
{
    float a = smoothstep(0.0, 0.05 + blur, u) * 0.28;
    a = lerp(a, 0.85, smoothstep(0.16 - blur, 0.2 + blur, u));
    a = lerp(a, 0.06, smoothstep(0.5 - blur, 0.52 + blur, u));
    a = lerp(a, 0.6, smoothstep(0.57 - blur, 0.59 + blur, u));
    a *= 1.0 - 0.8 * (1.0 - smoothstep(0.0, 0.012 + blur, abs(u - 0.8))) * (0.012 / (0.012 + blur));
    a *= 1.0 - smoothstep(0.9 - blur, 1.0, u);
    float ringlets = saturate(1.0 - blur * 40.0);
    a *= 0.86 + ringlets * (0.1 * sin(u * 210.0) * sin(u * 37.0 + 0.6) + 0.05 * sin(u * 97.0 + 1.9));
    return saturate(a);
}

#endif
