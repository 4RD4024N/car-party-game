// Ruts tyres press into soft ground (Fx.GroundPress): a map of the ground round the camera that wraps as it moves. r: m pressed in, g: m pushed up
// beside it, b: the height it lies at (32 m round), a: torn open by a sliding tyre. The ground keeps its mesh: the rut is seen by parallax, slope and shade
#ifndef CARPARTY_GROUND_PRESS_INCLUDED
#define CARPARTY_GROUND_PRESS_INCLUDED

TEXTURE2D(_GroundPressMap);
SAMPLER(sampler_GroundPressMap);
float4 _GroundPressArea;    // middle x z, half its side, 1 / its side
float4 _GroundPressLook;    // how deep it is drawn (0: off), a texel in m, seen up to (m), steps of parallax

float4 GroundPressAt(float2 w) { return SAMPLE_TEXTURE2D_LOD(_GroundPressMap, sampler_GroundPressMap, w * _GroundPressArea.w, 0); }

// 1 where the map speaks for this point: inside it, near enough, and at the height it was driven on
float GroundPressHere(float3 p, float4 press)
{
    float2 off = abs(p.xz - _GroundPressArea.xy);
    float inside = saturate((_GroundPressArea.z - max(off.x, off.y)) * 0.25);
    float apart = abs(frac(p.y / 32.0) - press.b);
    apart = min(apart, 1.0 - apart) * 32.0;
    return inside * saturate((0.9 - apart) * 2.5);
}

// how far a tuft at this root is flattened, for vertex shaders
float GroundPressFlat(float3 root)
{
    if (_GroundPressLook.x <= 0.0) return 0.0;
    float4 press = GroundPressAt(root.xz);
    return saturate(press.r * 45.0) * GroundPressHere(root, press);
}

void GroundPress(float3 p, inout float3 n, inout half3 albedo, inout half smoothness, inout half occlusion)
{
    float away = distance(p, _WorldSpaceCameraPos);
    [branch] if (_GroundPressLook.x > 0.0 && n.y > 0.55 && away < _GroundPressLook.z)
    {
        float4 press = GroundPressAt(p.xz);
        [branch] if (press.r + press.g > 0.0015)
        {
            float here = GroundPressHere(p, press) * saturate((_GroundPressLook.z - away) / (_GroundPressLook.z * 0.4));
            float deep = _GroundPressLook.x;
            float2 q = p.xz;
            [branch] if (_GroundPressLook.w > 0.5 && press.r > 0.004 && away < 30.0)
            {
                // down the line of sight until the ground is met
                float3 v = (p - _WorldSpaceCameraPos) / max(away, 1e-3);
                float2 run = v.xz / max(-v.y, 0.3);
                float reach = press.r * deep * 1.4, at = 0.0;
                [loop] for (int i = 0; i < (int)_GroundPressLook.w; i++)
                {
                    at += reach / _GroundPressLook.w;
                    if (GroundPressAt(p.xz + run * at).r * deep <= at) break;
                }
                q += run * at;
                press = GroundPressAt(q);
            }
            float e = _GroundPressLook.y;
            float4 x1 = GroundPressAt(q + float2(e, 0)), x0 = GroundPressAt(q - float2(e, 0)), z1 = GroundPressAt(q + float2(0, e)), z0 = GroundPressAt(q - float2(0, e));
            float2 slope = float2((x1.g - x1.r) - (x0.g - x0.r), (z1.g - z1.r) - (z0.g - z0.r)) * (deep / (2.0 * e));
            slope = clamp(slope, -1.1, 1.1) * here;
            n = normalize(n - float3(slope.x, 0.0, slope.y));

            float down = saturate(press.r * 16.0) * here, up = saturate(press.g * 30.0) * here, torn = saturate(press.a) * down;
            // the rut's own wall stands between its floor and a low sun
            float3 sun = _MainLightPosition.xyz;
            float wall = GroundPressAt(q + sun.xz / max(sun.y, 0.35) * press.r * deep * 1.2).r;
            float shade = saturate((press.r - wall) * 22.0) * here;
            // turf is crushed darker and yellower and opens to its soil; sand, snow and earth only pack
            float green = saturate((min(albedo.g - albedo.r, albedo.g - albedo.b * 1.1)) * 14.0);
            half3 packed = lerp(albedo * 0.80, albedo * half3(0.80, 0.72, 0.50), green);
            packed = lerp(packed, half3(0.165, 0.105, 0.06) * (0.7 + 0.6 * saturate(dot(albedo, 1.0))), green * saturate(torn * 1.1) * 0.85);
            albedo = lerp(albedo, packed, down);
            albedo *= (1.0 - 0.34 * shade) * (1.0 + 0.10 * up * (1.0 - green));
            occlusion *= 1.0 - 0.38 * down;
            smoothness = lerp(smoothness, smoothness * 0.7, down);
        }
    }
}

#endif
