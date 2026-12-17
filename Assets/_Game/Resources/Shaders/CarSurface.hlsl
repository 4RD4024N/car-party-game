// shared by the car shaders: noise, car space, road grime, cracks, bump
#ifndef CARPARTY_CAR_SURFACE
#define CARPARTY_CAR_SURFACE

float Hash3(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float Noise3(float3 x)
{
    float3 i = floor(x);
    float3 f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(Hash3(i + float3(0,0,0)), Hash3(i + float3(1,0,0)), f.x),
                     lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x),
                     lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
}

float3 Hash33(float3 p)
{
    p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
    return frac(sin(p) * 43758.5453);
}

float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

// car space in metres (x right, y up from tyre bottoms, z forward) from CarDirt's _DirtFrame
// a material without the frame falls back to object space
void CarSpace(float4x4 frame, float3 positionWS, float3 positionOS, float3 normalWS, out float3 p, out float3 n)
{
    if (frame._m33 > 0.5)
    {
        p = mul(frame, float4(positionWS, 1.0)).xyz;
        n = normalize(mul((float3x3)frame, normalWS));
    }
    else
    {
        p = positionOS;
        n = normalize(mul((float3x3)unity_WorldToObject, normalWS));
    }
}

// cracked glass: cell edges in object space, 1 on a crack; centre.w is radius in object units
float Cracks(float3 positionOS, float scale, float4 centre)
{
    float3 p = positionOS * scale;
    float3 cell = floor(p);
    float f1 = 8.0, f2 = 8.0;
    for (int z = -1; z <= 1; z++)
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float3 c = cell + float3(x, y, z);
        float d = distance(p, c + Hash33(c));
        if (d < f1) { f2 = f1; f1 = d; }
        else if (d < f2) f2 = d;
    }
    float edge = 1.0 - smoothstep(0.008, 0.03, f2 - f1);
    float reach = max(centre.w, 0.05);
    float away = distance(positionOS, centre.xyz) / reach;
    float spread = 1.0 - smoothstep(0.55, 1.0, away + (Noise3(p * 1.7) - 0.5) * 0.35);
    float3 dir = positionOS - centre.xyz;
    float ray = 1.0 - smoothstep(0.0, 0.025, abs(frac(atan2(dir.y + dir.z * 0.5, dir.x) * 1.1459 + Noise3(p * 0.8) * 0.3) - 0.5) * (0.4 + away));
    return saturate(max(edge, ray * 0.7) * spread);
}

// at most one drop per cell, kept off the walls; chance 0..1
float Drops(float3 q, float chance)
{
    float3 cell = floor(q);
    float3 h = Hash33(cell);
    if (h.x > chance) return 0.0;
    float r = 0.10 + 0.16 * h.y;
    float d = distance(q, cell + 0.26 + 0.48 * Hash33(cell + 5.3));
    return 1.0 - smoothstep(r * 0.55, r, d);
}

struct GrimeLayers
{
    float cover;
    float wet;
    float fine;
    float height; // m, for the bump
};

// road grime in car space from dirt 0..1: dust film, wheel spray drops, mud caked from the sills up
// px (m per pixel): detail smaller than a pixel is swapped for its average and not computed; px 0 keeps all of it
GrimeLayers Grimed(float3 p, float3 n, float dirt, float px)
{
    float broad = Noise3(p * 1.6 + 11.7);
    float mid = Noise3(p * 7.0 + 2.3);
    float fineFade = saturate(3.0 - px * 80.0);
    float fine = 0.5;
    if (fineFade > 0.0) fine = lerp(0.5, Noise3(p * 38.0 + 6.1), fineFade);
    float wind = Noise3(float3(p.x * 9.0, p.y * 14.0, p.z * 0.9) + 5.1);
    float rear = smoothstep(0.6, -1.8, p.z);

    float film = pow(abs(dirt), 0.7) * (0.20 + 0.30 * saturate(n.y) + 0.22 * saturate(-n.z) + 0.12 * rear)
        * (0.4 + 0.6 * wind) * (0.6 + 0.4 * broad);

    float top = lerp(0.04, 0.55, dirt) + (broad - 0.5) * 0.25 + rear * 0.15 * dirt;
    float cake = smoothstep(0.0, 0.12, top - p.y + (mid - 0.5) * 0.14) * smoothstep(0.02, 0.2, dirt);

    float over = saturate(1.0 - (p.y - top) / 0.65);
    float chance = dirt * over * over * (0.55 + 0.45 * rear);
    float3 q = p * float3(1.0, 0.7, 0.55);
    // a drop covers about 2% of its cell
    float bigFade = saturate(3.0 - px * 100.0);
    float smallFade = saturate(2.0 - px * 100.0);
    float dropBig = 0.02 * saturate(chance);
    float dropSmall = 0.02 * saturate(chance * 1.3);
    if (bigFade > 0.0) dropBig = lerp(dropBig, Drops(q * 34.0, chance), bigFade);
    if (smallFade > 0.0) dropSmall = lerp(dropSmall, Drops(q * 80.0 + 3.7, chance * 1.3), smallFade);
    float spray = max(dropBig, dropSmall) * (1.0 - cake);

    GrimeLayers g;
    g.cover = saturate(max(cake, max(film, spray * 0.9)));
    g.wet = cake * smoothstep(0.35, 0.7, mid) * smoothstep(0.03, 0.15, top - p.y);
    g.fine = fine;
    g.height = cake * (0.0015 + 0.004 * mid + 0.001 * fine) + spray * 0.0012;
    return g;
}

GrimeLayers Grimed(float3 p, float3 n, float dirt)
{
    return Grimed(p, n, dirt, 0.0);
}

// ambient held back low on the body and under the arches so the car sits on the road; 1 without CarDirt's frame
// p, n in car space (y up from tyre bottoms, m)
half ContactShade(float4x4 frame, float3 p, float3 n)
{
    if (frame._m33 <= 0.5) return 1.0h;
    float low = lerp(0.62, 1.0, smoothstep(0.04, 0.5, p.y));
    float under = saturate(-n.y) * (1.0 - smoothstep(0.2, 0.8, p.y)) * 0.3;
    return (half)saturate(low - under);
}

half3 DryDirt(half3 dirtColour)
{
    return lerp(dirtColour, dot(dirtColour, half3(0.299, 0.587, 0.114)).xxx, 0.25) * 1.25 + 0.04;
}

half3 GrimeColour(GrimeLayers g, half3 dirtColour)
{
    return lerp(DryDirt(dirtColour), dirtColour * 0.55, g.wet) * (0.85 + 0.3 * g.fine);
}

// normal bent by a height field (m) from screen derivatives, no tangents needed
float3 Bump(float3 n, float3 positionWS, float height)
{
    float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
    float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
    float det = dot(dpx, r1);
    if (abs(det) < 1e-12) return n;
    float3 grad = sign(det) * (ddx(height) * r1 + ddy(height) * r2);
    return normalize(abs(det) * n - grad);
}

#endif
