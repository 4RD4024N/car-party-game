// cars stirring the water, for every water shader: rings running out from where a car went in or went through,
// a churned foam patch where it was, a bow wave at the car itself. Fed by Fx.WaterWakes (globals, the same every frame)
#ifndef CARPARTY_WATER_WAKE
#define CARPARTY_WATER_WAKE

#define WATER_WAKE_COUNT 48
#define WATER_WAKE_LIFE 3.2
#define WATER_WAKE_CARS 8

// xy: point on the water (world xz), z: time made (_WaterWakeNow's clock), w: strength (0: empty)
float4 _WaterWakes[WATER_WAKE_COUNT];
// cars in the water now: xy position, zw velocity (m/s)
float4 _WaterWakeCars[WATER_WAKE_CARS];
float _WaterWakeNow;

// foam: 0..~1.5 before breaking up with the shader's own noise; slope: added to the surface's xz slope
void WaterWake(float2 xz, out float foam, out float2 slope)
{
    foam = 0;
    slope = 0;
    [loop] for (int i = 0; i < WATER_WAKE_COUNT; i++)
    {
        float4 w = _WaterWakes[i];
        if (w.w <= 0) continue;
        float age = _WaterWakeNow - w.z;
        if (age < 0 || age > WATER_WAKE_LIFE) continue;
        float2 d = xz - w.xy;
        float r2 = dot(d, d);
        float radius = 0.8 + age * 2.1;
        float reach = radius + 1.2;
        if (r2 > reach * reach) continue;
        float r = sqrt(r2);
        float life = 1 - age / WATER_WAKE_LIFE;
        life *= life;
        float band = r - radius;
        // a small swell going out: a slope that lifts then drops across the ring
        float swell = sin(band * 5.5) * exp(-band * band * 2.2) * life * w.w;
        slope += d / max(r, 1e-3) * swell * 0.45;
        // a thin crest of foam on the ring, thinning as it spreads
        foam += exp(-band * band * 9) * life * w.w * 0.5 * smoothstep(0, 0.25, age);
        // churned water where it was made, gone in a second and a half
        float young = saturate(1 - age / 1.5);
        float lump = 1 + 0.3 * sin(atan2(d.y, d.x) * 3 + w.z * 7) + 0.2 * sin(atan2(d.y, d.x) * 5 - w.z * 3);
        foam += (1 - smoothstep(0.3, (1.5 + w.w * 0.4) * lump, r)) * young * young * w.w * 0.7;
    }
    // the bow wave and the white water right round each car still in the water
    [unroll] for (int c = 0; c < WATER_WAKE_CARS; c++)
    {
        float4 car = _WaterWakeCars[c];
        float speed = length(car.zw);
        if (speed < 0.5) continue;
        float2 dir = car.zw / speed;
        float2 d = xz - car.xy;
        float along = dot(d, dir);
        float side = dot(d, float2(-dir.y, dir.x));
        float push = saturate(speed / 14);
        // a ring of white water round the body, stretched ahead, open behind
        float2 e = float2(side / 1.5, along / lerp(2.3, 3.2, push));
        float rim = length(e);
        float bow = exp(-(rim - 1) * (rim - 1) * 20) * smoothstep(-2.5, 0.5, along) * push;
        foam += bow * 1.2;
        slope += normalize(d + 1e-4) * bow * 0.4;
        // the two arms of the wake trailing out in a V
        float back = -along;
        float arm = abs(side) - back * 0.36 - 1.2;
        float vee = exp(-arm * arm * 3) * smoothstep(0, 1.5, back) * (1 - smoothstep(6, 14 + speed * 0.5, back)) * push;
        foam += vee * 0.7;
        slope += float2(-dir.y, dir.x) * sign(side) * vee * 0.3;
    }
}

float2 WakeHash(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

// bubbles: distance to the nearest cell wall (second nearest point minus nearest), the cells drifting slowly
float WakeCells(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float f1 = 8, f2 = 8;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = WakeHash(i + g);
        o = 0.5 + 0.4 * sin(_WaterWakeNow * 0.7 + 6.2831853 * o);
        float d = length(g + o - f);
        if (d < f1) { f2 = f1; f1 = d; }
        else if (d < f2) f2 = d;
    }
    return f2 - f1;
}

// the wake's foam as real foam does it: a web of bubble walls and loose specks, thickening where it is churned
// hardest, never a solid disc. noise: the shader's own foam noise (0..1), xz: world position
float WakeLace(float wake, float noise, float2 xz)
{
    if (wake < 0.02) return 0;
    float amount = saturate(wake);
    float cover = smoothstep(0.1, 0.85, amount * (0.55 + 0.65 * noise));
    float web = 1 - smoothstep(0, 0.08 + 0.22 * amount, WakeCells(xz * 2.4));
    float specks = 1 - smoothstep(0, 0.06 + 0.05 * amount, WakeCells(xz * 6.1 + 7.3));
    return saturate(max(web, specks * 0.75) * cover * 0.95);
}

#endif
