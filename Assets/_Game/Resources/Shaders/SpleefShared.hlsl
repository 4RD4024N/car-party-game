// shared by the Spleef arena shaders (SpleefKitchen*, SpleefShip*, SpleefStation*, SpleefTemple*): forward vertex stage, URP lighting, palette, height-field normal
// depth, normals, shadow passes and noise are MapShared.hlsl's
// SPLEEF_FLOOR: the arena's floor of small pieces; its fragment stage calls SpleefSettle first
// include after Core.hlsl, Lighting.hlsl and the material's CBUFFER
#ifndef CARPARTY_SPLEEF_SHARED_INCLUDED
#define CARPARTY_SPLEEF_SHARED_INCLUDED

#ifndef CARPARTY_MAP_DEPTH_PASSES
#define CARPARTY_MAP_DEPTH_PASSES
#endif

#ifdef SPLEEF_FLOOR
// the floor of small pieces (SpleefFloorView.cs): meshes in metres from its middle, moved piece by piece
// _SpleefChips, a texel each: the second it goes (1e9: it stays), by the clock _SpleefNow. A whole block is one piece, numbered below 0
// _SpleefBlocks, a texel per block of the pattern: its picture, how it lies (radians), the map's own heat (below 0: how red it is, about to close)
// _SpleefFloor: middle x and z, block to block, blocks across (below 0: squares); _SpleefCut: where the grid of pieces starts (m), piece to piece, thickness, row to row
TEXTURE2D(_SpleefChips);
TEXTURE2D(_SpleefBlocks);
float4 _SpleefFloor, _SpleefCut;
float _SpleefNow;

// the block over a point (m from the floor's middle): its texel, and its middle
float2 SpleefSlot(float2 w, out float2 middle)
{
    float pitch = _SpleefFloor.z, across = abs(_SpleefFloor.w);
    float2 slot;
    if (_SpleefFloor.w > 0.0)
    {
        float2 g = w / pitch;
        float3 cube = float3(g.x - g.y * 0.5773503, g.y * 1.1547005, 0.0);
        cube.z = -cube.x - cube.y;
        float3 whole = round(cube), off = abs(whole - cube);
        if (off.x > off.y && off.x > off.z) whole.x = -whole.y - whole.z;
        else if (off.y > off.z) whole.y = -whole.x - whole.z;
        middle = float2(whole.x + whole.y * 0.5, whole.y * 0.8660254) * pitch;
        slot = whole.xy + floor(across * 0.5);
    }
    else
    {
        slot = floor(w / pitch + across * 0.5);
        middle = (slot + 0.5 - across * 0.5) * pitch;
    }
    return clamp(slot, 0.0, across - 1.0);
}

// the small piece over a point: its middle, and metres to its nearest side
float2 SpleefPiece(float2 w, out float rim)
{
    float d = _SpleefCut.y;
    // on square blocks the hexagons are a hair flatter
    float2 k = float2(1.0, 0.8660254 * d / _SpleefCut.w), g = (w - _SpleefCut.x) * k / d;
    float3 cube = float3(g.x - g.y * 0.5773503, g.y * 1.1547005, 0.0);
    cube.z = -cube.x - cube.y;
    float3 whole = round(cube), off = abs(whole - cube);
    if (off.x > off.y && off.x > off.z) whole.x = -whole.y - whole.z;
    else if (off.y > off.z) whole.y = -whole.x - whole.z;
    float2 middle = float2(whole.x + whole.y * 0.5, whole.y * 0.8660254), a = abs(g - middle);
    rim = d * (0.5 - max(a.x, a.x * 0.5 + a.y * 0.8660254));
    return middle * d / k + _SpleefCut.x;
}

// what the map does to the block a piece is of; one right on the edge of two takes the stronger, so its parts stay alike
float SpleefWoken(float2 middle)
{
    const float2 aside = float2(0.021, 0.013);
    float2 m;
    float a = LOAD_TEXTURE2D_LOD(_SpleefBlocks, (uint2)SpleefSlot(middle + aside, m), 0).z, b = LOAD_TEXTURE2D_LOD(_SpleefBlocks, (uint2)SpleefSlot(middle - aside, m), 0).z;
    return abs(a) > abs(b) ? a : b;
}

// 0..1 and back once a beat, quick to light and slower to go out
float SpleefBlink(float beats)
{
    float t = frac(beats);
    return t < 0.25 ? smoothstep(0.0, 1.0, t * 4.0) : 1.0 - smoothstep(0.0, 1.0, (t - 0.25) / 0.75);
}

// a number of its own for each piece, the same for the parts of one cut by a block's edge
float SpleefSeed(float2 middle) { return dot(middle, float2(3.17, 5.43)); }

// how a piece is off its place: red (above 1: glowing hot), tremble, metres down (1000: gone), turn while falling
float4 SpleefPose(float chip, float2 middle)
{
    float due = 1e9;
    if (chip > -0.5)
    {
        uint i = (uint)(chip + 0.5);
        due = LOAD_TEXTURE2D_LOD(_SpleefChips, uint2(i % 256u, i / 256u), 0).r;
    }
    if (due > 9e8) return 0.0;
    float left = due - _SpleefNow;
    if (left <= 0.0)
    {
        float age = -left;
        if (age >= 2.2) return float4(0.0, 0.0, 1000.0, 0.0);
        return float4(0.9 * saturate(1.0 - age / 0.7), 0.0, max(0.001, 11.0 * age * age), age * lerp(0.5, 1.7, 0.5 + 0.5 * sin(SpleefSeed(middle) * 1.7)));
    }
    // red the moment it is told to go. From a beat and a quarter a second to three, never quicker: what goes together blinks together. Hardly trembles at first, hard in the last second
    float p = saturate(1.0 - left / 2.0);
    float red = lerp(0.03, 0.15, p) + lerp(0.75, 0.85, p) * SpleefBlink(0.2 + 2.5 * p + 1.75 * p * p);
    float block = SpleefWoken(middle);
    if (block > 0.0) red = 1.15 + 0.85 * saturate(block);
    return float4(red, lerp(0.6, 3.0, p * p), 0.0, 0.0);
}

float3 SpleefRoll(float3 v, float3 axis, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
}

void SpleefMove(inout float3 p, inout float3 n, float2 middle, float4 pose)
{
    if (pose.z >= 999.0) { p = float3(middle.x, -500.0, middle.y); return; }
    if (pose.y + pose.z <= 0.0) return;
    float3 pivot = float3(middle.x, -0.5 * _SpleefCut.z, middle.y), l = p - pivot;
    float seed = SpleefSeed(middle);
    if (pose.z > 0.0)
    {
        float3 axis = float3(cos(seed), 0.0, sin(seed));
        l = SpleefRoll(l, axis, pose.w);
        n = SpleefRoll(n, axis, pose.w);
        pivot.y -= pose.z;
    }
    else
    {
        // two beats that never meet: a rattle, no sway
        float3 beat = sin(_Time.y * float3(47.0, 61.0, 39.0) + seed * float3(1.0, 1.7, 0.6)) * pose.y;
        float3 tip = float3(beat.y, beat.z * 0.5, beat.x) * 0.02;
        l += cross(tip, l);
        n = normalize(n + cross(tip, n));
        pivot += float3(beat.x * 0.018, beat.y * 0.03 - 0.02 * pose.y, beat.z * 0.018);
    }
    p = pivot + l;
}
#define MAP_VERTEX_MORE float4 chip : TEXCOORD0; float2 chipMiddle : TEXCOORD1;
#define MAP_VERTEX_MOVE(input) SpleefMove(input.positionOS.xyz, input.normalOS, input.chipMiddle, SpleefPose(input.chip.x, input.chipMiddle));
#endif
#include "Assets/_Game/Shaders/MapShared.hlsl"

struct SpleefAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
#ifdef SPLEEF_FLOOR
    float4 chip : TEXCOORD0;        // number, -, 0 top 1 side 2 under, light
    float2 chipMiddle : TEXCOORD1;
#else
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
#endif
};

struct SpleefVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 uvFog : TEXCOORD2;       // xy: palette UV, z: fog
    float2 uv2 : TEXCOORD3;         // the floor: 0 top 1 side, light
    float3 pivotWS : TEXCOORD4;     // object origin in the world: a falling cell keeps its own pattern
#ifdef SPLEEF_FLOOR
    float3 rest : TEXCOORD5;        // where the point lies when nothing moves, m from the floor's middle
    float red : TEXCOORD6;
#endif
};

SpleefVaryings SpleefVert(SpleefAttributes input)
{
    SpleefVaryings o = (SpleefVaryings)0;
#ifdef SPLEEF_FLOOR
    float4 pose = SpleefPose(input.chip.x, input.chipMiddle);
    o.rest = input.positionOS.xyz;
    o.red = pose.x;
    SpleefMove(input.positionOS.xyz, input.normalOS, input.chipMiddle, pose);
    o.uv2 = float2(saturate(input.chip.z), input.chip.w);
    float2 uv = 0.0;
#else
    o.uv2 = input.uv2;
    float2 uv = input.uv;
#endif
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uvFog = float3(uv, ComputeFogFactor(o.positionCS.z));
    o.pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
    return o;
}

#ifdef SPLEEF_FLOOR
// the block of the pattern under this point, found by SpleefSettle: the point from its middle as the block lies (m), its two level ways in the world,
// its picture, and metres to its edge
static float3 spleefAt, spleefAx, spleefAz;
static float2 spleefMiddle;     // that block's own, from the floor's
static float spleefPicture, spleefRim, spleefPieceRim;

// to call first: the pattern goes by whole blocks, whatever the pieces they are cut into
void SpleefSettle(inout SpleefVaryings input)
{
    float2 w = input.rest.xz, middle, slot = SpleefSlot(w, middle), a = abs(w - middle);
    spleefRim = _SpleefFloor.z * 0.5 - (_SpleefFloor.w > 0.0 ? max(a.x, a.x * 0.5 + a.y * 0.8660254) : max(a.x, a.y));
    float2 own = LOAD_TEXTURE2D_LOD(_SpleefBlocks, (uint2)slot, 0).xy;
    spleefPicture = own.x;
    spleefMiddle = middle;
    float woken = SpleefWoken(SpleefPiece(w, spleefPieceRim));
    // the ring that closes next: its edge runs along the small pieces
    if (input.red <= 0.0 && woken < 0.0) input.red = -woken;
    float s, c;
    sincos(own.y, s, c);
    float2 l = w - middle;
    spleefAt = float3(l.x * c - l.y * s, input.rest.y + 0.5 * _SpleefCut.z, l.x * s + l.y * c);
    spleefAx = float3(c, 0.0, -s);
    spleefAz = float3(s, 0.0, c);
    input.pivotWS = float3(_SpleefFloor.x + middle.x, input.positionWS.y - input.rest.y - 0.5 * _SpleefCut.z, _SpleefFloor.y + middle.y);
}

#define SPLEEF_AX spleefAx
#define SPLEEF_AZ spleefAz

float3 SpleefLocal(SpleefVaryings input) { return spleefAt; }

// from the block's middle, along the world's ways
float3 SpleefAt(SpleefVaryings input)
{
    return float3(input.rest.x + _SpleefFloor.x - input.pivotWS.x, spleefAt.y - 0.5 * _SpleefCut.z, input.rest.z + _SpleefFloor.y - input.pivotWS.z);
}

// the joints between the pieces: a thin dark line with its lips rolled over, only on those about to go: the floor that stands is one clean surface
// nothing drawn where it would flicker
void SpleefJoint(SpleefVaryings input, inout float3 n, inout half3 albedo)
{
    float edge = spleefPieceRim, px = max(fwidth(edge), 1e-4), top = 1.0 - input.uv2.x;
    float keep = top * saturate(1.25 - px * 9.0) * step(0.001, input.red);
    float gap = (1.0 - smoothstep(0.016, 0.03 + px, edge)) * keep * saturate(0.05 / (0.03 + px));
    float lip = (1.0 - smoothstep(0.03, 0.1, edge)) * keep * saturate(1.0 - px * 16.0);
    float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
    float3 inward = cross(dy, n) * ddx(edge) + cross(n, dx) * ddy(edge);
    float size = dot(inward, inward);
    if (size > 1e-16) n = normalize(n - inward * rsqrt(size) * (dot(dx, cross(dy, n)) >= 0.0 ? 1.0 : -1.0) * lip * 0.4);
    albedo *= 1.0 - 0.72 * gap;
}
#else
#define SPLEEF_AX normalize(GetObjectToWorldMatrix()._m00_m10_m20)
#define SPLEEF_AZ normalize(GetObjectToWorldMatrix()._m02_m12_m22)

// point in the object's own frame (m), so patterns move with the model
float3 SpleefLocal(SpleefVaryings input)
{
    return mul(GetWorldToObjectMatrix(), float4(input.positionWS, 1.0)).xyz
        * float3(length(GetObjectToWorldMatrix()._m00_m10_m20), length(GetObjectToWorldMatrix()._m01_m11_m21), length(GetObjectToWorldMatrix()._m02_m12_m22));
}
#endif

// paving of the floor's own, whatever it breaks into: rectangles in rows, every other row shifted by a share of one. w: metres from the floor's middle
// at: the point from its slab's middle, id: the slab, rim: metres to its nearest side
void SpleefPaving(float2 w, float2 size, float shift, out float2 at, out float2 id, out float rim)
{
    id.y = floor(w.y / size.y + 0.5);
    w.x += frac(id.y * 0.5) * 2.0 * shift * size.x;
    id.x = floor(w.x / size.x + 0.5);
    at = w - id * size;
    float2 far = size * 0.5 - abs(at);
    rim = min(far.x, far.y);
}

// normal bent by a height field's slope (h0 at the point, hu and hv a step along the two tangents)
float3 SpleefBend(float3 n, float3 tu, float3 tv, float h0, float hu, float hv, float step, float strength)
{
    float2 slope = float2(hu - h0, hv - h0) / max(step, 1e-4) * strength;
    return normalize(n - tu * slope.x - tv * slope.y);
}

// normal bent by a height (m) known only at the pixel: screen-space slopes, no extra samples; fragment stage only
float3 SpleefBump(float3 n, float3 positionWS, float h, float strength)
{
    float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
    float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
    float det = dot(dpdx, r1);
    float3 grad = (det >= 0.0 ? 1.0 : -1.0) * (ddx(h) * r1 + ddy(h) * r2);
    float3 bent = abs(det) * n - grad * strength;
    return dot(bent, bent) > 1e-20 ? normalize(bent) : n;
}

// two tangents across a normal (any pair: height fields are world-aligned noise)
void SpleefTangents(float3 n, out float3 tu, out float3 tv)
{
    float3 up = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
    tu = normalize(cross(up, n));
    tv = cross(n, tu);
}

// URP lighting plus the cars' lamps, fog over all
half3 SpleefLit(SpleefVaryings input, float3 n, float3 v, half3 albedo, half metallic, half smoothness, half occlusion, half3 emission)
{
#ifdef SPLEEF_FLOOR
    SpleefJoint(input, n, albedo);
#endif
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = v;
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    inputData.bakedGI = SampleSH(n);
    inputData.vertexLighting = VertexLighting(input.positionWS, n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.metallic = metallic;
    surface.specular = 0;
    surface.smoothness = smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = occlusion;
    surface.alpha = 1;
    surface.emission = emission;
    half4 colour = UniversalFragmentPBR(inputData, surface);
#ifdef SPLEEF_FLOOR
    // the material itself turns red, its pattern stays readable in it; above 1 it glows with the map's own heat
    half lum = dot(colour.rgb, half3(0.3, 0.59, 0.11));
    half hot = saturate(input.red - 1.0);
    half3 alarm = lerp(half3(0.95, 0.015, 0.01), lerp(half3(2.1, 0.72, 0.08), half3(3.0, 0.42, 0.04), hot), step(1.001, input.red));
    colour.rgb = lerp(colour.rgb, alarm * (0.35 + 0.95 * lum), saturate(input.red) * 0.92);
#endif
    colour.rgb = MixFog(colour.rgb, input.uvFog.z);
    return colour.rgb;
}

#endif
