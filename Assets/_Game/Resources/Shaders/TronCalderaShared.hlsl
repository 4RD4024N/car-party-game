// shared by the Volcano Caldera shaders (TronCaldera*.shader): textureless noise, the lava, and the depth/normals/shadow passes of the opaque ones
// the noise tiles every CALDERA_TILE cells; drifts go through CalderaLoop to keep float precision, so every scale between a drift
// and a noise must be a multiple of 1/8 for the loop to show no jump
#ifndef CARPARTY_TRON_CALDERA_SHARED_INCLUDED
#define CARPARTY_TRON_CALDERA_SHARED_INCLUDED

#define CALDERA_TILE 256.0
#define CALDERA_LOOP 2048.0

float CalderaLoop(float cells)
{
    return fmod(cells, CALDERA_LOOP);
}

float CalderaWrap(float cell, float period)
{
    return cell - period * floor(cell / period);
}

float2 CalderaCell(float2 cell)
{
    return cell - CALDERA_TILE * floor(cell / CALDERA_TILE);
}

float CalderaHash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float2 CalderaHash2(float2 p)
{
    float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

float CalderaNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 a = CalderaCell(i), b = CalderaCell(i + 1.0);
    return lerp(lerp(CalderaHash(a), CalderaHash(float2(b.x, a.y)), u.x),
                lerp(CalderaHash(float2(a.x, b.y)), CalderaHash(b), u.x), u.y);
}

// seamless noise round a circle: around 0..1 cut into whole cells; up as in CalderaNoise
float CalderaNoiseRound(float around, float cells, float up)
{
    float2 p = float2(frac(around) * cells, up);
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float x0 = CalderaWrap(i.x, cells), x1 = CalderaWrap(i.x + 1.0, cells);
    float y0 = CalderaWrap(i.y, CALDERA_TILE), y1 = CalderaWrap(i.y + 1.0, CALDERA_TILE);
    return lerp(lerp(CalderaHash(float2(x0, y0)), CalderaHash(float2(x1, y0)), u.x),
                lerp(CalderaHash(float2(x0, y1)), CalderaHash(float2(x1, y1)), u.x), u.y);
}

// lava: crust plates on the melt, white-hot in the joints. p: place (plate about 1 unit, already moved with the flow)
// still: same place unmoved (broken-crust patches stay while plates drift); t: seconds; open: bare melt 0..1
// returns heat (0.1-0.4 plate, 0.55-0.9 melt, 1 in joints); grain is the crust shade 0..1
half CalderaLava(float2 p, float2 still, float t, half open, out half grain)
{
    float2 bend = float2(CalderaNoise(p * 0.375 + 11.3), CalderaNoise(p * 0.375 + 47.9)) - 0.5;
    float2 q = p + bend * 1.1;
    float2 i = floor(q), f = frac(q);
    float nearest = 8.0, second = 8.0;
    float2 own = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = float2(x, y);
        float2 h = CalderaHash2(CalderaCell(i + cell));
        float2 to = cell + 0.5 + 0.36 * sin(t * 0.3 + h * 6.2831853) - f;
        float d = dot(to, to);
        if (d < nearest) { second = nearest; nearest = d; own = h; }
        else if (d < second) { second = d; }
    }
    float joint = sqrt(second) - sqrt(nearest);
    // widen far joints so they fade into the plates instead of glittering
    float2 pixel = fwidth(p);
    half inside = smoothstep(0.03, 0.17 + saturate(max(pixel.x, pixel.y) * 2.0), joint);

    half field = CalderaNoise(still * 0.25 + 5.3);
    half bar = open * 1.15;
    half crusted = smoothstep(bar - 0.12, bar + 0.12, own.x * 0.55 + field * 0.45);

    grain = CalderaNoise(p * 3.0 + 7.7);
    half melt = 0.55 + 0.35 * CalderaNoise(p * 1.25 + bend * 2.0 + 21.0) + 0.06 * (1.0 - inside);
    half plate = lerp(0.97, 0.08 + 0.22 * own.y * own.y + 0.1 * grain, inside);
    half heat = lerp(melt, plate, crusted);
    heat *= 0.88 + 0.12 * sin(t * 1.3 + field * 12.0);
    return saturate(heat);
}

half3 CalderaLavaColor(half heat, half grain, half3 hot, half3 crust, half glow)
{
    half3 core = hot * 0.5 + half3(0.5, 0.42, 0.2);
    half3 melt = hot * half3(1.0, 0.45 + 0.55 * heat, 0.45 + 0.55 * heat);
    half h2 = heat * heat;
    return crust * ((0.6 + 0.8 * grain) * (1.0 - h2)) + melt * (glow * h2) + core * (glow * 0.8 * h2 * h2 * h2);
}

#ifdef CALDERA_DEPTH_PASSES
struct CalderaDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct CalderaDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

CalderaDepthVaryings CalderaDepthVert(CalderaDepthAttributes input)
{
    CalderaDepthVaryings o;
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half CalderaDepthFrag(CalderaDepthVaryings input) : SV_Target
{
    return input.positionCS.z;
}

// how smooth the surface gets, for screen space reflections (a shader that takes them defines MAP_SMOOTHNESS)
#if defined(_WRITE_SMOOTHNESS) && defined(MAP_SMOOTHNESS)
    #define MAP_NORMALS_ALPHA MAP_SMOOTHNESS
#else
    #define MAP_NORMALS_ALPHA 0
#endif
half4 CalderaNormalsFrag(CalderaDepthVaryings input) : SV_Target
{
    float3 n = normalize(input.normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), MAP_NORMALS_ALPHA);
    #else
        return half4(n, MAP_NORMALS_ALPHA);
    #endif
}

float3 _LightDirection;
float3 _LightPosition;

float4 CalderaShadowVert(CalderaDepthAttributes input) : SV_POSITION
{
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

half4 CalderaShadowFrag() : SV_Target
{
    return 0;
}
#endif

#endif
