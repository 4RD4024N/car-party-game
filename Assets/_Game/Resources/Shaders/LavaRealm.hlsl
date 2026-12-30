// shared by the generated lava maps' shaders (Lava*.shader): the melt's colours, crust floating on it, and depth passes for what is cut out of its mesh
// include after TronCalderaShared.hlsl (its noise)
#ifndef CARPARTY_LAVA_REALM_INCLUDED
#define CARPARTY_LAVA_REALM_INCLUDED

// 0 cold crust, 0.4 dull red, 0.7 orange, 1 yellow-white: most of it stays orange, the yellow is kept for the hottest threads
half3 LavaHeat(half heat)
{
    half3 c = lerp(half3(0.02, 0.012, 0.013), half3(0.24, 0.016, 0.005), smoothstep(0.08, 0.38, heat));
    c = lerp(c, half3(0.78, 0.095, 0.006), smoothstep(0.34, 0.6, heat));
    c = lerp(c, half3(1.15, 0.27, 0.018), smoothstep(0.58, 0.8, heat));
    return lerp(c, half3(1.6, 0.76, 0.14), smoothstep(0.8, 1.0, heat));
}

// crust in plates on the melt. p: place, a plate about 1 across, moved with the flow; still: the same unmoved; open: how much of it is bare melt
// x: heat, y: how high the crust stands (0 in a joint)
half2 LavaCrust(float2 p, float2 still, half open, float t)
{
    float2 bend = float2(CalderaNoise(p * 0.75 + 11.3), CalderaNoise(p * 0.75 + 47.9)) - 0.5;
    float2 q = p + bend * 0.9;
    float2 i = floor(q), f = frac(q);
    float nearest = 8.0, second = 8.0;
    float2 own = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 cell = float2(x, y);
        float2 h = CalderaHash2(CalderaCell(i + cell));
        float2 to = cell + 0.5 + 0.34 * sin(t * 0.25 + h * 6.2831853) - f;
        float d = dot(to, to);
        if (d < nearest) { second = nearest; nearest = d; own = h; }
        else if (d < second) second = d;
    }
    float joint = sqrt(second) - sqrt(nearest);
    float2 pixel = fwidth(p);
    float wide = saturate(max(pixel.x, pixel.y));

    half field = CalderaNoise(still * 0.25 + 5.3) * 0.6 + CalderaNoise(still * 0.625 + 31.0) * 0.4;
    // bare where the field says so, whole plates at a time
    half bare = smoothstep(-0.1, 0.1, open * 1.1 - (own.x * 0.45 + field * 0.55));
    half grit = CalderaNoise(p * 5.0 + 7.7);
    // folds in the melt: darker skin drawn out in bands, hot between them
    half fold = CalderaNoise(float2(p.x * 2.5 + bend.x * 4.0, p.y * 1.25 + bend.y * 4.0) + 21.0);
    half crease = 1.0 - abs(CalderaNoise(float2(p.x * 3.75 + bend.y * 6.0, p.y * 1.875 + bend.x * 6.0) + 63.0) * 2.0 - 1.0);
    half melt = 0.4 + 0.42 * fold + 0.24 * crease * crease * crease;
    // the joint itself, its glowing banks, and the plate cooling to its middle
    half split = 1.0 - smoothstep(0.02, 0.07 + wide, joint);
    half plate = max(split * 0.86, 0.5 * exp(-joint * 9.0) + 0.14 * grit * own.y);
    half heat = lerp(plate, melt, bare);
    // under a pixel: what plates and joints come to together
    heat = lerp(heat, lerp(0.4, 0.62, bare), smoothstep(0.25, 0.9, wide));
    return half2(saturate(heat), (1.0 - bare) * smoothstep(0.03, 0.22, joint) * (0.75 + 0.5 * grit));
}
#endif
