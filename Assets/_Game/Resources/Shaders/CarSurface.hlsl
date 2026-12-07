// shared by the car's shaders (paint, glass, tyres): noise, car space, road grime, cracks, bump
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

// car space in metres (x right, y up from the tyre bottoms, z forward) from frame (CarDirt's _DirtFrame), so marks sit alike on every part
// a material nobody gave the frame falls back to object space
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

// cracked glass: cell edges in object space, 1 on a crack. centre: where they start (w: radius in object units)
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

// one drop per cell at most, kept clear of the cell walls so no neighbour is needed. chance 0..1 of a cell holding one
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
    float cover;  // how much of the surface is hidden, 0..1
    float wet;    // caked mud still dark and shiny
    float fine;   // grain, for the colour
    float height; // m, for the bump
};

// road grime in car space from dirt 0..1: a dust film first (thicker on up and back facing panels, combed backwards by the wind),
// then spray thrown up from the wheels as drops, then mud caked on from the sills up, wet in the middle and dry at its edge
GrimeLayers Grimed(float3 p, float3 n, float dirt)
{
    float broad = Noise3(p * 1.6 + 11.7);
    float mid = Noise3(p * 7.0 + 2.3);
    float fine = Noise3(p * 38.0 + 6.1);
    float wind = Noise3(float3(p.x * 9.0, p.y * 14.0, p.z * 0.9) + 5.1);
    float rear = smoothstep(0.6, -1.8, p.z);

    float film = pow(abs(dirt), 0.7) * (0.20 + 0.30 * saturate(n.y) + 0.22 * saturate(-n.z) + 0.12 * rear)
        * (0.4 + 0.6 * wind) * (0.6 + 0.4 * broad);

    float top = lerp(0.04, 0.55, dirt) + (broad - 0.5) * 0.25 + rear * 0.15 * dirt;
    float cake = smoothstep(0.0, 0.12, top - p.y + (mid - 0.5) * 0.14) * smoothstep(0.02, 0.2, dirt);

    // thins out with height above the mud; drops are stretched back and down
    float over = saturate(1.0 - (p.y - top) / 0.65);
    float chance = dirt * over * over * (0.55 + 0.45 * rear);
    float3 q = p * float3(1.0, 0.7, 0.55);
    float spray = max(Drops(q * 34.0, chance), Drops(q * 80.0 + 3.7, chance * 1.3)) * (1.0 - cake);

    GrimeLayers g;
    g.cover = saturate(max(cake, max(film, spray * 0.9)));
    g.wet = cake * smoothstep(0.35, 0.7, mid) * smoothstep(0.03, 0.15, top - p.y);
    g.fine = fine;
    g.height = cake * (0.0015 + 0.004 * mid + 0.001 * fine) + spray * 0.0012;
    return g;
}

// dry dirt is paler and greyer than the wet mud it came from
half3 DryDirt(half3 dirtColour)
{
    return lerp(dirtColour, dot(dirtColour, half3(0.299, 0.587, 0.114)).xxx, 0.25) * 1.25 + 0.04;
}

half3 GrimeColour(GrimeLayers g, half3 dirtColour)
{
    return lerp(DryDirt(dirtColour), dirtColour * 0.55, g.wet) * (0.85 + 0.3 * g.fine);
}

// normal bent by a height field (m) from its screen derivatives: no tangents needed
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
