// shared by the countryside race track shaders (RaceTerrain has its own vertex stage): instanced forward, depth,
// normals and shadow passes, URP lighting with fog, anti-shimmer helpers. Noise is MapShared.hlsl's.
// Include after Core.hlsl, Lighting.hlsl and the material's CBUFFER
#ifndef CARPARTY_RACE_SHARED_INCLUDED
#define CARPARTY_RACE_SHARED_INCLUDED

#include "Assets/_Game/Shaders/MapShared.hlsl"

// LOD cross-fade: a pass that adds "#pragma multi_compile_fragment _ LOD_FADE_CROSSFADE" dithers out between levels
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
    #define RACE_LOD_FADE(positionCS) LODFadeCrossFade(positionCS)
#else
    #define RACE_LOD_FADE(positionCS)
#endif

struct RaceAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
#ifdef CARPARTY_RACE_SEAM
    float3 seam : TEXCOORD2;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RaceVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv : TEXCOORD2;          // xy: UV0 (the track's metres: across, along), zw: UV1 (across the road 0..1, lap 0..1)
    float4 tangentWS : TEXCOORD3;
    float4 pivotFog : TEXCOORD4;    // xyz: the object's origin in the world (a rock's own tint), w: fog
#ifdef CARPARTY_RACE_SEAM
    float3 seam : TEXCOORD5;        // the track's seam between verge and outer band (RoadMeshBuilder): m past it, m in from the band's far edge, kind
#endif
};

RaceVaryings RaceVert(RaceAttributes input)
{
    RaceVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = float4(input.uv, input.uv2);
    o.pivotFog = float4(TransformObjectToWorld(float3(0.0, 0.0, 0.0)), ComputeFogFactor(o.positionCS.z));
    #ifdef CARPARTY_RACE_SEAM
        o.seam = input.seam;
    #endif
    return o;
}

// metres a pixel covers at this point
float RaceFootprint(float3 p)
{
    return max(length(ddx(p)), length(ddy(p)));
}

// how far a ragged edge wanders from its line, 0..1 of its reach: bays metres long, nibbled at a hand's scale
float RaceRagged(float2 w)
{
    float bays = smoothstep(0.2, 0.8, MapNoise(w * 0.42 + 13.7) * 0.65 + MapNoise(w * 1.1 + 4.9) * 0.35);
    return saturate(bays * 0.8 + 0.1 + (MapNoise(w * 3.1 + 2.2) - 0.5) * 0.35 + MapVoronoiStep(w * 2.3 + 6.4) * 0.08);
}

// share of a feature `size` metres across a pixel can hold: 1 from six pixels, 0 by two; none past `far`
float RaceKeep(float footprint, float size)
{
    return saturate((size / max(footprint, 1e-5) - 2.0) * 0.25);
}

float RaceNear(float3 p, float far)
{
    return saturate(1.6 - distance(_WorldSpaceCameraPos, p) / max(far, 1.0));
}

// square wave (1 on the second half of each period) box-filtered over `w` periods
float RaceStripe(float x, float w)
{
    w = max(w, 1e-4);
    float2 a = float2(x - 0.5 * w, x + 0.5 * w);
    float2 f = floor(a) * 0.5 + max(frac(a) - 0.5, 0.0);
    return saturate((f.y - f.x) / w);
}

// box from 0 to 1 on x, edges softened over the pixel footprint `w`
float RaceBox(float x, float lo, float hi, float w)
{
    w = max(w, 1e-4);
    return saturate((x - lo) / w + 0.5) * saturate((hi - x) / w + 0.5);
}

// two tangents across a normal (any pair: the height fields are world-aligned noise)
void RaceTangents(float3 n, out float3 tu, out float3 tv)
{
    float3 up = abs(n.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
    tu = normalize(cross(up, n));
    tv = cross(n, tu);
}

// a normal bent by the slope of a height field (h0 at the point, hu and hv `step` along the two tangents)
float3 RaceBend(float3 n, float3 tu, float3 tv, float h0, float hu, float hv, float step, float strength)
{
    float2 slope = float2(hu - h0, hv - h0) / max(step, 1e-4) * strength;
    return normalize(n - tu * slope.x - tv * slope.y);
}

// the race tracks' asphalt (RaceAsphalt.shader) on any ground, from the world position alone (no track UVs, so no racing line):
// newer and older asphalt in big drifts, mottle, aggregate grain with pale stones, repair patches with sealed seams (one
// chance in each 12 m square), tar-sealed cracks, and the stones standing proud of the binder (bends n on level faces).
// w: the plane it lies in (p.xz on the ground); fresh and aged the two asphalt tones; patch tone is fresh's, darker
float RaceAggregate(float2 w, float fine)
{
    return lerp(0.5, MapNoise(w * 15.0), fine) * 0.7 + MapNoise(w * 3.1 + 7.7) * 0.3;
}

void RaceAsphaltWorld(float3 p, float2 w, float fp, float far, half3 fresh, half3 aged, float agedAmount, float grain,
    float patches, float cracks, inout float3 n, out float3 albedo, out float smoothness)
{
    float near = RaceNear(p, far);
    float fine = RaceKeep(fp, 0.07) * near;
    float small = RaceKeep(fp, 0.3) * near;
    float mid = RaceKeep(fp, 1.5);

    float drift = MapFbm(w * 0.02 + 3.1);
    albedo = lerp(fresh, aged, saturate(drift * 1.4 - 0.35) * agedAmount);
    float mottle = lerp(0.5, MapNoise(w * 0.9 + 2.3), mid);
    float stone = lerp(0.5, MapNoise(w * 15.0), fine);
    float pale = smoothstep(0.7, 0.85, MapNoise(w * 15.0 + 31.0)) * fine;
    albedo *= (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.4 * grain);
    albedo = lerp(albedo, aged * 1.5, pale * 0.35 * grain);

    float2 cell = floor(w / 12.0);
    float2 h = MapHash22(cell + 3.7);
    float has = step(MapHash21(cell + 9.1), patches * 0.6);
    float2 lo = cell * 12.0 + 1.0 + h * 5.0;
    float2 hi = lo + 2.5 + h.yx * 4.5;
    float2 fw = max(fwidth(w), 1e-4);
    float repair = has * RaceBox(w.x, lo.x, hi.x, fw.x) * RaceBox(w.y, lo.y, hi.y, fw.y);
    float inner = has * RaceBox(w.x, lo.x + 0.06, hi.x - 0.06, fw.x) * RaceBox(w.y, lo.y + 0.06, hi.y - 0.06, fw.y);
    float seam = saturate(repair - inner) * small;
    float3 patchTone = fresh * 0.65;
    albedo = lerp(albedo, patchTone * (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.25), inner);

    float crackZone = smoothstep(0.5, 0.7, MapFbm(w * 0.03 + 17.0)) * cracks * (1.0 - inner);
    // cell edges would read as a honeycomb of closed polygons: the edges wander and only broken runs of them show
    float2 cw = w * 0.4 + 5.0 + (float2(MapNoise(w * 0.7 + 1.3), MapNoise(w * 0.7 + 8.9)) - 0.5) * 0.9;
    float runs = smoothstep(0.55, 0.68, MapNoise(w * 0.35 + 23.0));
    float crack = (1.0 - smoothstep(0.0, 0.025, MapCrack(cw))) * crackZone * runs * small;
    albedo = lerp(albedo, patchTone * 0.55, max(seam, crack * 0.8));
    smoothness = lerp(0.22 * (0.85 + 0.3 * mottle), 0.55, max(seam, crack));

    float3 tu, tv;
    RaceTangents(n, tu, tv);
    const float stride = 0.02;
    float h0 = RaceAggregate(w, fine);
    float hu = RaceAggregate(w + tu.xz * stride, fine);
    float hv = RaceAggregate(w + tv.xz * stride, fine);
    n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.02 * grain * fine * step(0.6, n.y));
}

// the race verges' grass (RaceGround.hlsl's) round one colour: lush is the colour, dry drifts toward straw, darker patches,
// clumps near and blades nearer; height for a bump
float3 RaceGrassTinted(float2 w, float fine, float mid, float3 lush, out float height)
{
    float drift = MapFbm(w * (1.0 / 60.0) + 3.7);
    float patchy = MapFbm(w * (1.0 / 11.0) + 11.2);
    float clump = lerp(0.5, MapNoise(w * (1.0 / 1.1) + 5.1), mid);
    float blade = lerp(0.5, MapNoise(w * 9.0 + 0.7), fine);
    float dry = smoothstep(0.42, 0.8, drift * 0.75 + patchy * 0.35) * 0.25;
    float3 c = lerp(lush, lerp(lush, float3(0.66, 0.64, 0.36), 0.7), dry);
    c = lerp(c, lush * 0.6, smoothstep(0.5, 0.85, patchy) * 0.6 * (1.0 - dry));
    c *= (0.84 + 0.32 * clump) * (0.88 + 0.24 * blade);
    height = clump * 0.6 + blade * 0.4;
    return c;
}

// road width in metres from how fast the UV sets run across it; `fallback` where flat
float RaceRoadWidth(float4 uv, float fallback)
{
    float d0 = abs(ddx(uv.x)) + abs(ddy(uv.x));
    float d1 = abs(ddx(uv.z)) + abs(ddy(uv.z));
    return d1 > 1e-7 && d0 > 1e-5 ? clamp(d0 / d1, 4.0, 40.0) : fallback;
}

// metres beyond the road's edge (UV1.x outside 0..1), 0 on it
float RaceBeyondEdge(float4 uv, float width)
{
    return max(max(-uv.z, uv.z - 1.0), 0.0) * width;
}

// set by Fx.MapLook for the loaded map; all 0 (off) before it runs
float _MapRim;                  // silhouette light on walls and rocks
float4 _MapRimColour;
float _MapGroundOn;
float4 _MapGroundRect;          // xy: the height grid's corner (world xz), zw: 1 / its size
float4 _MapDustColour;          // rgb: tint of a wall's foot, a: strength
float _MapNight;                // 0 day, 0.5 dusk, 1 night: level ground glosses less in the dark
float _MapSunTone;              // 0 off .. 1: warm light, cool shade (RaceSunTone)
TEXTURE2D(_MapGroundHeight); SAMPLER(sampler_MapGroundHeight);

// a wall's or a rock's foot takes the ground's dust: darker and warmer in a ragged band over the floor below it
half3 RaceGroundDust(float3 positionWS, float3 n, half3 albedo)
{
    if (_MapGroundOn < 0.5) return albedo;
    float2 guv = (positionWS.xz - _MapGroundRect.xy) * _MapGroundRect.zw;
    if (any(guv < 0.0) || any(guv > 1.0)) return albedo;
    float ground = SAMPLE_TEXTURE2D_LOD(_MapGroundHeight, sampler_MapGroundHeight, guv, 0).r;
    float above = positionWS.y - ground;
    float side = 1.0 - smoothstep(0.55, 0.85, n.y);
    float reach = 0.45 + 0.5 * MapNoise(positionWS.xz * 0.9 + positionWS.y * 0.3);
    float band = (1.0 - smoothstep(0.0, reach, above)) * step(-0.4, above) * side;
    return lerp(albedo, albedo * _MapDustColour.rgb, saturate(band) * _MapDustColour.a);
}

// a painter's light: what the sun reaches leans to the sun's hue and its tops are a touch bleached, what it does not reach
// leans to the sky's. Hue only, within a few per cent of the lit colour, so a map's colours stay its own
half3 RaceSunTone(half3 colour, float3 positionWS, float3 n, float4 shadowCoord)
{
    if (_MapSunTone <= 0.0) return colour;
    Light sun = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
    half lit = saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation;
    half3 warm = sun.color / max(max(sun.color.r, max(sun.color.g, sun.color.b)), 1e-3);
    half3 sky = max(SampleSH(half3(0, 1, 0)), 1e-3);
    sky /= max(sky.r, max(sky.g, sky.b));
    half3 shade = lerp(1.0, sky, 0.12);
    half3 sunny = lerp(1.0, warm, 0.1) * (1.0 + 0.05 * saturate(n.y));
    return colour * lerp(1.0, lerp(shade, sunny, lit), _MapSunTone);
}

// rain runs on an upright face: narrow, long, starting at uneven heights; far off, their average. The share of the colour that stays
float RaceRuns(float3 p, float3 n, float footprint, float amount)
{
    float along = dot(p.xz, normalize(float2(n.z, -n.x) + 1e-4));
    float run = MapFbm(float2(along * 0.9, p.y * 0.045 + 7.1)) * 0.65 + MapFbm(float2(along * 3.7 + 3.0, p.y * 0.10)) * 0.35;
    return 1.0 - amount * 0.55 * lerp(0.3, smoothstep(0.46, 0.72, run), RaceKeep(footprint, 0.5));
}

float _MapWet;                  // 0 dry .. 1: how much of a wet road (CARPARTY_RACE_WET) still holds the rain
static half raceWetHere = 0;    // set by the surface: its water keeps its gloss at night

// where cars mostly go, across the road 0..1
float RaceLine(float along)
{
    return 0.5 + (MapNoise(float2(along * 0.012, 1.7)) - 0.5) * 0.75 + (MapNoise(float2(along * 0.045, 4.3)) - 0.5) * 0.12;
}

// what the rain left on a road: x damp, y standing water. It lies in the low places and by the sides; the cars have dried their line,
// and on a slope it has run off
float2 RaceWetness(float2 w, float side, float along, float level, float footprint)
{
    float d = side - RaceLine(along);
    float low = MapFbm(w * 0.075 + 21.0) + (MapFbm(w * 0.5 + 3.0) - 0.5) * 0.3 - 0.12 * exp(-d * d * 30.0);
    float t = 0.72 - 0.26 * _MapWet;
    float rim = 0.004 + footprint * 0.15;
    return float2(smoothstep(t - 0.12, t - 0.02, low), smoothstep(t - rim, t + rim, low) * smoothstep(0.985, 0.996, level)) * saturate(_MapWet * 4.0);
}

float RaceWetSmoothness(float dry, float2 wet)
{
    // damp is dark, not shiny, and nothing lies between it and water: half smooth, the edge would catch the moon as a white rim
    return lerp(lerp(dry, max(dry, 0.3), wet.x), 0.94, step(0.5, wet.y));
}

// rim only on what stands up: level ground at a glancing angle would whiten the whole distance
half3 RaceRim(float3 n, float3 view)
{
    half rim = pow(1.0 - saturate(dot(n, view)), 4.0) * (1.0 - smoothstep(0.45, 0.85, n.y));
    #ifdef CARPARTY_RACE_SOFT_RIM
        rim *= 0.2; // round black things (tyres) would wear it as a white outline
    #endif
    return rim * _MapRim * _MapRimColour.rgb;
}

// URP lighting on the surface, fog over all
// a shader of hard ground or of no ground at all defines RACE_HARD: no ruts on it
#ifndef RACE_HARD
#include "Assets/_Game/Shaders/GroundPress.hlsl"
#endif

half3 RaceLit(float3 positionWS, float4 positionCS, float fog, float3 n, half3 albedo, half metallic, half smoothness, half occlusion)
{
    RACE_LOD_FADE(positionCS);
    albedo = RaceGroundDust(positionWS, n, albedo);
    #ifndef RACE_HARD
        GroundPress(positionWS, n, albedo, smoothness, occlusion);
    #endif
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
    inputData.fogCoord = fog;
    inputData.bakedGI = SampleSH(n);
    inputData.vertexLighting = VertexLighting(positionWS, n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.metallic = metallic;
    surface.specular = 0;
    // at night every lamp lay in the floor as a bright smear: level ground is held matt
    half level = smoothstep(0.6, 0.9, n.y);
    surface.smoothness = smoothness * (1.0 - 0.5 * _MapNight * level * (1.0 - raceWetHere));
    surface.normalTS = half3(0, 0, 1);
    surface.occlusion = occlusion;
    surface.alpha = 1;
    surface.emission = 0;
    half4 colour = UniversalFragmentPBR(inputData, surface);
    colour.rgb = RaceSunTone(colour.rgb, positionWS, n, inputData.shadowCoord);
    colour.rgb += RaceRim(n, inputData.viewDirectionWS);
    colour.rgb = MixFog(colour.rgb, fog);
    return colour.rgb;
}

#ifdef CARPARTY_RACE_DEPTH_PASSES
// a shader that moves its vertices (Map Foliage's wind) defines this before the include, so depth and shadows move too
#ifndef RACE_DISPLACE
#define RACE_DISPLACE(positionWS, positionOS) (positionWS)
#endif

struct RaceDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RaceDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};

RaceDepthVaryings RaceDepthVert(RaceDepthAttributes input)
{
    RaceDepthVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    o.positionCS = TransformWorldToHClip(RACE_DISPLACE(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz));
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

half RaceDepthFrag(RaceDepthVaryings input) : SV_Target
{
    RACE_LOD_FADE(input.positionCS);
    return input.positionCS.z;
}

half4 RaceNormalsFrag(RaceDepthVaryings input) : SV_Target
{
    RACE_LOD_FADE(input.positionCS);
    float3 n = normalize(input.normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), 0);
    #else
        return half4(n, 0);
    #endif
}

#ifdef CARPARTY_RACE_WET
struct RaceWetAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    float2 uv2 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct RaceWetVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    float4 place : TEXCOORD1;       // xy: world xz, z: across the road 0..1, w: metres along it
};

RaceWetVaryings RaceWetVert(RaceWetAttributes input)
{
    RaceWetVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(positionWS);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.place = float4(positionWS.xz, input.uv2.x, input.uv.y);
    return o;
}

// the water's gloss goes with the normals: screen space reflections trace what is smooth there
half4 RaceWetNormalsFrag(RaceWetVaryings input) : SV_Target
{
    float3 n = normalize(input.normalWS);
    half gloss = 0;
    #if defined(_WRITE_SMOOTHNESS)
        [branch] if (_MapWet > 0.0)
            gloss = RaceWetSmoothness(0.0, RaceWetness(input.place.xy, input.place.z, input.place.w, n.y, max(length(ddx(input.place.xy)), length(ddy(input.place.xy)))));
    #endif
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
        return half4(PackFloat2To888(saturate(oct)), gloss);
    #else
        return half4(n, gloss);
    #endif
}
#endif

float3 _LightDirection;
float3 _LightPosition;

float4 RaceShadowVert(RaceDepthAttributes input) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = RACE_DISPLACE(TransformObjectToWorld(input.positionOS.xyz), input.positionOS.xyz);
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

half4 RaceShadowFrag(float4 positionCS : SV_POSITION) : SV_Target
{
    RACE_LOD_FADE(positionCS);
    return 0;
}
#endif

#endif
