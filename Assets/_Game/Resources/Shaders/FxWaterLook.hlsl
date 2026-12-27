#ifndef CARPARTY_FX_WATER_LOOK_INCLUDED
#define CARPARTY_FX_WATER_LOOK_INCLUDED

// thrown water, shared by Fx Water Spray, Fx Water Plume and Fx Water Crown: clear in the round, white where air is beaten into it.
// Everything returned is premultiplied, so a glint is as bright on clear water as on foam

float WaterHash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float WaterNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(WaterHash(i), WaterHash(i + float2(1.0, 0.0)), f.x),
        lerp(WaterHash(i + float2(0.0, 1.0)), WaterHash(i + float2(1.0, 1.0)), f.x), f.y);
}

float WaterFbm(float2 p)
{
    return WaterNoise(p) * 0.55 + WaterNoise(p * 2.13 + 7.1) * 0.29 + WaterNoise(p * 4.41 + 3.7) * 0.16;
}

// n, view, sun and up in one space; sky and ground: the light from above and below; thick 0..1 how much clear water, foam 0..1
float4 WaterLit(float3 n, float3 view, float3 sun, float3 up, float3 sunColour, float3 sky, float3 ground, float3 tint, float3 foamColour,
    float thick, float foam, float cover)
{
    float facing = saturate(dot(n, view));
    float rim = pow(1.0 - facing, 3.0);
    float3 r = reflect(-view, n);
    float3 mirrored = lerp(ground * 0.8, sky * 1.35, smoothstep(-0.35, 0.55, dot(r, up)));
    float wrap = saturate(dot(n, sun) * 0.5 + 0.5);
    // a drop gathers the sun on its far side
    float through = pow(saturate(dot(-view, sun) * 0.5 + 0.5), 2.0) * 0.5 + pow(saturate(-dot(n, sun)), 2.0) * 0.35;
    float glint = pow(saturate(dot(r, sun)), 48.0) * 1.1 + pow(saturate(dot(r, sun)), 9.0) * 0.12;
    float3 clear = tint * (sky * 0.75 + sunColour * (0.2 + through));
    float3 white = foamColour * (lerp(lerp(ground, sky, 0.35), sky, saturate(dot(n, up) * 0.5 + 0.5)) * 0.72 + sunColour * (0.16 + 0.42 * wrap + 0.15 * through));
    float alpha = cover * lerp(saturate(0.16 + 0.34 * thick + 0.5 * rim), 0.93, foam);
    float3 colour = lerp(clear, white, foam) * alpha;
    colour += cover * (mirrored * (0.05 + 0.65 * rim) * (1.0 - 0.85 * foam) + sunColour * glint * (1.0 - 0.6 * foam));
    return float4(colour, alpha);
}

// strands drawn out along x that neck and part into drops with age. p -1..1 over the card, aspect: its length over its width.
// n: x along, y across, z to the camera
float WaterStrands(float2 p, float age, float seed, float aspect, out float3 n, out float thick, out float foam)
{
    float cover = 0.0;
    n = float3(0.0, 0.0, 1.0);
    thick = 0.0;
    foam = 0.0;
    float ends = saturate(1.0 - p.x * p.x);
    float pixel = max(fwidth(p.y), 0.002);
    for (int i = 0; i < 5; i++)
    {
        float k = float(i);
        float2 h = float2(WaterHash(float2(seed + k, 1.7)), WaterHash(float2(seed - k, 4.3)));
        float middle = (h.x - 0.5) * 1.3 * (0.45 + 0.55 * age) * (1.0 + 0.35 * p.x) + (WaterNoise(float2(p.x * 1.9 + h.y * 19.0, seed + k)) - 0.5) * 0.36;
        float bead = WaterNoise(float2(p.x * (2.2 + 1.6 * h.y) * aspect * 0.5 + h.x * 31.0 - age * 1.5, seed * 1.3 + k));
        float wide = lerp(0.17, 0.045, h.y) * sqrt(ends) * saturate(0.55 + bead * 1.15 - age * (0.8 + 0.6 * h.x));
        if (wide < 0.004) continue;
        float d = (p.y - middle) / wide;
        float soft = max(pixel / wide, 0.1);
        float here = 1.0 - smoothstep(1.0 - soft, 1.0 + soft * 0.5, abs(d));
        if (here <= cover) continue;
        cover = here;
        float across = clamp(d, -1.0, 1.0);
        n = float3((bead - 0.5) * 0.7, across, sqrt(1.0 - 0.94 * across * across));
        thick = n.z * saturate(wide * 9.0);
        // thin ones and the torn ends are beaten white
        foam = saturate(smoothstep(0.075, 0.02, wide) * 0.75 + (1.0 - ends) * 0.4 + (0.5 - bead) * 0.6);
    }
    // loose drops, more of them the older it is: round on the screen however far the card is drawn out
    for (int j = 0; j < 2; j++)
    {
        float s = j == 0 ? 2.6 : 4.7;
        float2 q = float2(p.x * aspect, p.y) * s + seed * (3.1 + float(j));
        float2 cell = floor(q);
        float2 h = float2(WaterHash(cell + seed), WaterHash(cell + seed + 17.0));
        float r = (0.1 + 0.24 * h.x * h.x) * step(0.62 - 0.4 * age, h.y) * (1.0 - 0.45 * age) * sqrt(ends) * smoothstep(1.0, 0.7, abs(p.y));
        if (r < 0.02) continue;
        float2 o = (q - cell - 0.5 - (h.yx - 0.5) * 0.5) / r;
        float l = length(o), soft = max(pixel * s / r, 0.08);
        float here = 1.0 - smoothstep(1.0 - soft, 1.0 + soft * 0.5, l);
        if (here <= cover) continue;
        cover = here;
        n = float3(o, 0.0) * min(1.0, 0.97 / max(l, 1e-3));
        n.z = sqrt(saturate(1.0 - dot(n.xy, n.xy)));
        thick = n.z * 0.7;
        foam = 0.12 + 0.3 * h.x;
    }
    n = normalize(n);
    return cover;
}

// a burst of whitewater: lumps that wear away into mist and specks. p -1..1 over the card
float WaterBurst(float2 p, float age, float seed, out float3 n, out float specks)
{
    float2 at = p + (float2(WaterNoise(p * 1.6 + seed), WaterNoise(p * 1.6 + seed + 31.0)) - 0.5) * 0.7;
    const float e = 0.09;
    float2 q = at * 2.7 + seed * 5.0 + float2(0.0, age * 0.6);
    float h0 = WaterFbm(q), hx = WaterFbm(q + float2(e, 0.0)), hy = WaterFbm(q + float2(0.0, e));
    float r2 = dot(p, p);
    float body = saturate(1.0 - r2) * 1.3 + h0 * 1.1 - 0.78 - age * 0.62;
    // eaten away in fine grains, more the older it is: it thins into mist, it does not crack
    float grain = WaterFbm(q * 3.3 + 9.0) - 0.5;
    body += grain * (0.5 + 1.1 * age);
    float cover = smoothstep(0.0, 0.5, body);
    n = normalize(float3(p * 0.6 - float2(hx - h0, hy - h0) / e * 0.3 - grain * 0.5, 0.85));

    specks = 0.0;
    float inside = smoothstep(1.0, 0.72, r2);
    for (int j = 0; j < 2; j++)
    {
        float s = j == 0 ? 6.0 : 10.5;
        float2 g = p * s + seed * (7.0 + float(j));
        float2 cell = floor(g);
        float2 h = float2(WaterHash(cell + seed), WaterHash(cell + seed + 13.0));
        float r = (0.09 + 0.2 * h.x * h.x) * step(0.45, h.y) * inside * saturate(1.25 - age * 0.8);
        float l = length(g - cell - 0.5 - (h.yx - 0.5) * 0.45);
        float soft = max(fwidth(g.x), 0.03);
        specks = max(specks, step(0.02, r) * (1.0 - smoothstep(r - soft, r + soft, l)));
    }
    return cover;
}

#endif
