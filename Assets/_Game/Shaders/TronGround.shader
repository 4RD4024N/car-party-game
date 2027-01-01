// the floors of the light trails arenas (TronMode): wet street, glass over a city, obsidian, station deck. Each is a pattern (albedo, normal,
// smoothness, own light) over one common part: lamps, the surroundings mirrored from a baked cube (box projected, smeared upright where the
// floor is rough), the deadly edge mirrored by plain maths, and a pool of light round every car.
// Drawn after everything else that is solid, so it marks the picture (stencil 64) where the floor shows: the trails' mirror images
// (TronTrailFloor.shader) go there only.
Shader "CarParty/Tron Ground"
{
    Properties
    {
        [KeywordEnum(Street, Glass, Obsidian, Deck)] _Kind ("Kind", Float) = 0
        _BaseColor ("Colour", Color) = (0.06, 0.065, 0.075, 1)
        _SecondColor ("Second colour (wear, frames, ash)", Color) = (0.12, 0.12, 0.13, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
        [NoScaleOffset] _Mirror ("Surroundings", Cube) = "black" {}
        _Box ("Surroundings stand at: x, height, z", Vector) = (105, 90, 105, 0)
        _MirrorStrength ("Mirror strength", Range(0, 3)) = 1
        _Facing ("Mirror seen from above", Range(0, 1)) = 0.06
        _Wet ("Standing water", Range(0, 1)) = 0
        _Rain ("Rain rings", Range(0, 1)) = 0
        _Cell ("Panel or plate (m)", Float) = 6
        [HDR] _LineColor ("Lines, cracks", Color) = (0.1, 0.5, 0.7, 1)
        _LineEvery ("Lines every (m)", Float) = 12
        _CarLight ("Light round a car", Range(0, 2)) = 0.5
        _Deep ("City below (m)", Float) = 150
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+440" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Shaders/SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _SecondColor, _LineColor;
            float4 _Box;
            float _Smoothness, _MirrorStrength, _Facing, _Wet, _Rain, _Cell, _LineEvery, _CarLight, _Deep, _Kind;
        CBUFFER_END
        #define MAP_SMOOTHNESS _Smoothness

        TEXTURECUBE(_Mirror); SAMPLER(sampler_Mirror);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _KIND_STREET _KIND_GLASS _KIND_OBSIDIAN _KIND_DECK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fog

            // set by TronMode: middle of the arena; the edge now (half size, sides or 0 for a ring, its height, warning); cars (x, z from the
            // middle, how lit) and their colours
            float4 _TronMiddle, _TronEdge, _TronEdgeColor;
            float4 _TronCars[12], _TronTints[12];
            float _TronCarCount;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 place : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.place.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.place.xyz);
                o.place.w = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            struct Ground
            {
                half3 albedo, light;    // own colour, own light
                float2 tilt;            // of the normal
                half smoothness, metal;
                half mirror;            // share of the mirror image that shows
            };

            // a line w wide at distance d from its middle, never thinner than a pixel, only fainter
            float Line(float d, float w, float pixel)
            {
                float wide = max(w, pixel);
                return saturate((wide * 0.5 - d) / max(pixel, 1e-4) + 0.5) * (w / wide);
            }

            float ToLine(float x, float every) { return abs(frac(x / every + 0.5) - 0.5) * every; }

            float2 Ripple(float2 q, float clock)
            {
                float2 cell = floor(q);
                clock += MapHash21(cell) * 9.7;
                float age = frac(clock), turn = fmod(floor(clock), 61.0);
                float2 d = frac(q) - (0.32 + 0.36 * MapHash22(cell + turn * float2(7.13, 3.71)));
                float r = length(d), x = (r - age * 0.3) / 0.05;
                return d / max(r, 1e-3) * (-2.0 * x * exp(-x * x) * (1.0 - age) * (1.0 - age));
            }

            // --- a street after hours of rain: aggregate, patches, cracks, water in the low places
            Ground Street(float2 at, float away, float pixel)
            {
                Ground g = (Ground)0;
                float near = saturate(1.3 - away / 38.0);
                float2 patchAt = at / float2(17.0, 11.0) + MapNoise(floor(at / 41.0)) * 3.0;
                float patchId = MapHash21(floor(patchAt));
                float2 toSeam = (0.5 - abs(frac(patchAt) - 0.5)) * float2(17.0, 11.0);
                float seam = Line(min(toSeam.x, toSeam.y), 0.09, pixel) * step(0.45, patchId);
                float wear = MapFbm(at * 0.11);
                float grain = MapNoise(at * 23.0);
                float crack = near > 0.0 ? Line(MapCrack(at * 0.16 + (MapNoise(at * 1.1) - 0.5) * 0.22) / 0.16, 0.035, pixel) * step(0.52, MapNoise(at * 0.06 + 7.0)) * near : 0.0;
                half3 tone = lerp(_BaseColor.rgb, _SecondColor.rgb, saturate(wear * 0.9 - 0.15) * (0.4 + 0.6 * step(0.6, patchId)));
                tone *= 1.0 + (grain - 0.5) * 0.4 * near;
                tone *= 1.0 - 0.55 * max(seam, crack);

                // wheel lanes are dry, the rest holds a film; puddles where the ground is low
                float low = MapFbm(at * 0.055 + 31.0) + (MapNoise(at * 0.9) - 0.5) * 0.06;
                float pool = smoothstep(0.5, 0.57, low) * _Wet;
                float film = saturate(smoothstep(0.2, 0.5, low) * _Wet + max(seam, crack) * 0.5);
                float e = 0.03;
                float2 bump = float2(MapNoise((at + float2(e, 0)) * 23.0), MapNoise((at + float2(0, e)) * 23.0)) - grain;
                g.tilt = bump * (-0.45 * near * (1.0 - pool));
                // long soft undulation: the picture in the water leans with it
                g.tilt += (float2(MapNoise(at * 0.7 + 3.0), MapNoise(at * 0.7 + 19.0)) - 0.5) * 0.03 * (1.0 - pool * 0.7);
                if (_Rain > 0.0 && away < 30.0)
                    g.tilt += (Ripple(at * 0.9, _Time.y * 1.1) + Ripple(at * 1.45 + 11.7, _Time.y * 1.3 + 0.37)) * (_Rain * 0.11 * (0.15 + pool) * saturate(1.5 - away / 20.0));
                g.albedo = tone * (1.0 - 0.45 * film);
                g.smoothness = lerp(lerp(_Smoothness, 0.82, film), 0.97, pool);
                g.mirror = lerp(0.45 + 0.4 * film, 1.0, pool) * (0.8 + 0.4 * grain * (1.0 - pool));
                return g;
            }

            // --- glass: a city far below, its houses cut at six heights so they stand up as you pass over
            half3 CityBelow(float2 at, float3 view, float away)
            {
                // the glass bends the look down, so a low look still finds the streets
                float2 slope = -view.xz / (view.y + 0.42);
                const float Block = 46.0, Street = 13.0;
                float2 ground = at + slope * _Deep;
                float wide = max(length(fwidth(ground)), 0.01);
                half3 lit = 0;
                float2 cell = floor(ground / Block), f = frac(ground / Block) * Block;
                // streets: lamps along them, cars both ways
                float2 off = min(f, Block - f);
                float2 roadHalf = Street * 0.5;
                float onX = step(off.y, roadHalf.y), onZ = step(off.x, roadHalf.x);
                float road = max(onX, onZ);
                float clear = saturate(1.6 - wide / 5.0);
                float2 lampAt = float2(ToLine(ground.x, 9.0), ToLine(ground.y, 9.0));
                float lamps = max(onX * exp(-dot(float2(lampAt.x, off.y - 5.0), float2(lampAt.x, off.y - 5.0)) * 0.35), onZ * exp(-dot(float2(lampAt.y, off.x - 5.0), float2(lampAt.y, off.x - 5.0)) * 0.35));
                lit += road * half3(0.32, 0.17, 0.07) * 0.45 + lamps * half3(1.0, 0.62, 0.28) * 0.6 * clear;
                float2 lane = float2(f.y > Block * 0.5 ? f.y - Block : f.y, f.x > Block * 0.5 ? f.x - Block : f.x);
                float2 run = float2(ground.x * sign(lane.x), ground.y * sign(lane.y)) + _Time.y * 11.0;
                float2 row = float2(round(ground.y / Block), round(ground.x / Block)) * 7.0 + sign(lane) * 3.0;
                float carX = onX * step(0.55, MapHash21(float2(floor(run.x / 11.0), row.x))) * exp(-pow(frac(run.x / 11.0) * 11.0 - 5.0, 2.0) * 0.5 - pow(abs(lane.x) - 2.2, 2.0) * 0.9);
                float carZ = onZ * step(0.55, MapHash21(float2(floor(run.y / 11.0), row.y + 91.0))) * exp(-pow(frac(run.y / 11.0) * 11.0 - 5.0, 2.0) * 0.5 - pow(abs(lane.y) - 2.2, 2.0) * 0.9);
                lit += (carX * (lane.x > 0 ? half3(1, 0.95, 0.85) : half3(1, 0.12, 0.05)) + carZ * (lane.y > 0 ? half3(1, 0.95, 0.85) : half3(1, 0.12, 0.05))) * 1.4 * clear;

                [unroll] for (int i = 0; i < 6; i++)
                {
                    float level = (i + 1) / 6.0;
                    float2 q = at + slope * (_Deep * (1.0 - level * 0.52));
                    // four houses to a block, none on the streets
                    float2 inBlock = frac(q / Block) * Block - roadHalf;
                    float plot = (Block - Street) * 0.5;
                    float2 k = floor(inBlock / plot);
                    if (any(k < 0.0) || any(k > 1.0)) continue;
                    float2 id = floor(q / Block) * 2.0 + k;
                    float2 h = MapHash22(id + 5.3);
                    float2 m = abs(inBlock - (k + 0.5) * plot) - plot * (0.3 + 0.16 * h.y);
                    float inside = max(m.x, m.y);
                    if (h.x < level - 0.16 || inside > 0.0) continue;
                    float top = step(h.x, level + 0.01);
                    float pane = smoothstep(-1.1 - wide, -0.5, inside);
                    half3 tint = h.y < 0.3 ? half3(0.35, 0.75, 1.0) : h.y < 0.75 ? half3(1.0, 0.72, 0.4) : half3(1.0, 0.35, 0.75);
                    float window = step(0.42, MapHash21(floor(q / 2.6) + i * 13.0)) * clear + 0.4 * (1.0 - clear);
                    lit = half3(0.014, 0.018, 0.032) * (1.0 + level) + tint * (pane * window * (0.2 + 0.2 * top));
                    // the beacon on the tall ones
                    if (h.x > 0.8 && level > 0.9) lit += half3(1.0, 0.1, 0.06) * exp(-dot(m + plot * 0.3, m + plot * 0.3) * 0.9) * step(0.5, frac(_Time.y * 0.5 + h.y));
                }
                // haze lies over the far parts
                float far = saturate(length(slope) * 0.42);
                return lerp(lit, half3(0.055, 0.06, 0.12), far * far);
            }

            Ground Glass(float2 at, float away, float pixel, float3 view)
            {
                Ground g = (Ground)0;
                float2 cell = floor(at / _Cell);
                float2 edge = (0.5 - abs(frac(at / _Cell) - 0.5)) * _Cell;
                float d = min(edge.x, edge.y);
                float2 big = float2(ToLine(at.x, _Cell * 4.0), ToLine(at.y, _Cell * 4.0));
                float girder = Line(min(big.x, big.y), 0.62, pixel);
                float frame = max(Line(d, 0.2, pixel), girder);
                float seal = Line(abs(d - 0.16), 0.07, pixel);
                float2 h = MapHash22(cell + 3.0);
                float near = saturate(1.4 - away / 40.0);
                // fine scratches and the smears left by tyres: the glass is used
                float smear = smoothstep(0.55, 0.8, MapFbm(at * float2(0.5, 0.13) + h * 5.0)) * 0.5 + smoothstep(0.6, 0.75, MapFbm(at * 0.22 + 9.0)) * 0.4;
                float scratch = near * Line(ToLine(at.x * (0.8 + h.x) + at.y * (h.y - 0.5) * 2.0 + MapNoise(at * 0.4) * 2.0, 2.3), 0.012, pixel) * 0.5;
                // bolts where the frames meet
                float2 corner = float2(ToLine(at.x, _Cell), ToLine(at.y, _Cell)) - 0.42;
                float bolt = smoothstep(0.1, 0.08, length(corner)) * near;
                half3 below = CityBelow(at, view, away) * half3(0.5, 0.62, 0.72) * (1.0 - 0.55 * smear);
                float plate = saturate(frame + seal);
                g.albedo = lerp(_BaseColor.rgb * (0.5 + smear), _SecondColor.rgb * (1.0 + 0.5 * bolt), saturate(frame + bolt));
                g.albedo = lerp(g.albedo, 0.01, seal * (1.0 - frame));
                g.light = below * (1.0 - plate) * (1.0 - bolt) + scratch * 0.03;
                g.metal = frame * 0.6;
                g.tilt = (h - 0.5) * 0.008 * (1.0 - frame);
                g.smoothness = lerp(_Smoothness - 0.25 * smear, 0.55, saturate(frame + bolt));
                g.mirror = lerp(1.0 - 0.45 * smear, 0.35, frame);
                // light runs in the girders, and a fine measured net between them
                float2 net = float2(ToLine(at.x, _LineEvery), ToLine(at.y, _LineEvery));
                float run = pow(saturate(sin((big.x < big.y ? at.y : at.x) * 0.13 - _Time.y * 1.7 + (cell.x + cell.y) * 0.02) * 0.5 + 0.5), 12.0);
                g.light += _LineColor.rgb * (Line(min(big.x, big.y), 0.1, pixel) * (0.55 + 1.6 * run) + Line(min(net.x, net.y), 0.035, pixel) * 0.18);
                return g;
            }

            // --- obsidian: plates broken like glass, ash in the hollows, the heat still in some of the joints
            Ground Obsidian(float2 at, float away, float pixel)
            {
                Ground g = (Ground)0;
                float2 bend = (float2(MapNoise(at * 0.35), MapNoise(at * 0.35 + 23.0)) - 0.5) * 1.6;
                float2 p = (at + bend) / _Cell;
                float wall = MapCrack(p) * _Cell;
                float2 v = MapVoronoi(p + 0.0);
                float2 lean = MapHash22(float2(v.x * 91.0, 7.0)) - 0.5;
                float near = saturate(1.4 - away / 42.0);
                // shell-shaped breaks: rings round a point of each plate
                float2 from = at - (lean * 9.0 + floor(p) * _Cell);
                float shell = sin(length(from) * 3.1 + MapNoise(at * 0.8) * 3.0);
                float ash = smoothstep(0.5, 0.72, MapFbm(at * 0.09 + 4.0) + (MapNoise(at * 3.0) - 0.5) * 0.12);
                float joint = Line(wall, 0.11, pixel);
                float lip = smoothstep(0.5, 0.06, wall);
                half3 tone = _BaseColor.rgb * (0.65 + 0.9 * v.x);
                tone += half3(0.02, 0.012, 0.03) * (0.5 + 0.5 * shell) * near;
                g.albedo = lerp(tone, _SecondColor.rgb * (0.75 + 0.5 * MapNoise(at * 9.0)), ash * 0.85);
                g.albedo *= 1.0 - 0.7 * joint;
                g.tilt = lean * 0.07 + normalize(from + 1e-3) * shell * 0.012 * near * (1.0 - ash);
                g.tilt += (float2(MapNoise(at * 11.0), MapNoise(at * 11.0 + 31.0)) - 0.5) * 0.35 * ash * near;
                g.smoothness = lerp(_Smoothness, 0.25, ash) * (1.0 - 0.4 * joint);
                g.mirror = lerp(1.0, 0.1, ash) * (1.0 - joint);
                // hot veins: only along some of the joints, more toward the rim, heat creeping along
                float rim = saturate(length(at) / 92.0);
                float vein = smoothstep(0.56 - 0.13 * rim, 0.72, MapFbm(at * 0.035 + 11.0));
                float creep = 0.55 + 0.45 * sin(MapNoise(at * 0.13) * 17.0 - _Time.y * 0.9);
                g.light = _LineColor.rgb * vein * creep * (joint * 1.3 + lip * lip * 0.1);
                return g;
            }

            // --- a deck of hull plates: three sizes of them, bevelled, scuffed, painted lanes, lights let into the joints
            Ground Deck(float2 at, float away, float pixel)
            {
                Ground g = (Ground)0;
                float2 cell = floor(at / _Cell);
                float2 f = frac(at / _Cell);
                float pick = MapHash21(cell + 17.0);
                float2 parts = pick < 0.34 ? float2(1, 1) : pick < 0.6 ? float2(2, 1) : pick < 0.82 ? float2(1, 2) : float2(2, 2);
                float2 sub = f * parts, subId = cell * 2.0 + floor(sub);
                float2 edge = (0.5 - abs(frac(sub) - 0.5)) * _Cell / parts;
                float d = min(edge.x, edge.y);
                float2 h = MapHash22(subId + parts * 5.0);
                float near = saturate(1.4 - away / 45.0);
                float joint = Line(d, 0.07, pixel);
                float bevel = smoothstep(0.16, 0.04, d) * saturate(1.3 - pixel * 6.0);
                float2 way = edge.x < edge.y ? float2(sign(frac(sub.x) - 0.5), 0) : float2(0, sign(frac(sub.y) - 0.5));
                half3 tone = lerp(_BaseColor.rgb, _SecondColor.rgb, h.x > 0.86 ? 0.7 : 0.0) * (0.86 + 0.28 * h.y);
                // tread plate on some, rivets along the joints
                float2 t = at * 5.0;
                float2 tc = frac(t) - 0.5;
                float flip = fmod(abs(floor(t.x) + floor(t.y)), 2.0);
                float stud = smoothstep(0.16, 0.08, abs(flip > 0.5 ? tc.x + tc.y : tc.x - tc.y)) * smoothstep(0.5, 0.34, length(tc)) * step(h.y, 0.2) * near * saturate(1.0 - pixel * 9.0);
                float2 rivetAt = float2(ToLine(dot(at, abs(way.yx)), 0.8), d - 0.3);
                float rivet = smoothstep(0.07, 0.045, length(rivetAt)) * near * step(0.2, h.y);
                float scuff = smoothstep(0.52, 0.78, MapFbm(at * float2(0.17, 0.6) + h * 3.0)) + 0.6 * smoothstep(0.6, 0.8, MapFbm(at * 0.4 + 40.0));
                tone = lerp(tone, tone * 1.7 + 0.015, scuff * 0.35);
                tone *= 1.0 - 0.75 * joint;
                tone += rivet * 0.03 + stud * 0.03;
                g.albedo = tone;
                g.metal = 0.35;
                g.tilt = way * bevel * 0.35 + (h - 0.5) * 0.012 + tc * stud * 0.4 + rivetAt * rivet * 3.0;
                g.smoothness = saturate(_Smoothness + (h.y - 0.5) * 0.25 - scuff * 0.22) * (1.0 - 0.5 * joint);
                g.mirror = (0.55 + 0.5 * h.y) * (1.0 - 0.5 * scuff) * (1.0 - joint);
                float2 big = float2(ToLine(at.x, _LineEvery), ToLine(at.y, _LineEvery));
                float along = big.x < big.y ? at.y : at.x;
                float seg = step(0.12, frac(along / 4.0));
                float run = pow(saturate(sin(along * 0.11 - _Time.y * 1.3) * 0.5 + 0.5), 14.0);
                float strip = min(big.x, big.y);
                g.albedo = lerp(g.albedo, 0.012, Line(strip, 0.34, pixel));
                g.light = _LineColor.rgb * (Line(strip, 0.13, pixel) * seg * (0.5 + 1.5 * run));
                return g;
            }

            half3 Surroundings(float3 from, float3 ray, half lod)
            {
                float3 reach = (sign(ray) * _Box.xyz - from) / (abs(ray) < 1e-4 ? 1e-4 : ray);
                float t = min(reach.x, min(ray.y > 0.0 ? reach.y : 1e5, reach.z));
                // the moon itself would burn a hole in the floor
                return min(SAMPLE_TEXTURECUBE_LOD(_Mirror, sampler_Mirror, from + ray * t - float3(0, 3, 0), lod).rgb, 2.0);
            }

            // metres from a place in to the deadly edge, along a way over the floor
            float ToEdge(float2 p, float2 way)
            {
                float edge = _TronEdge.x;
                if (_TronEdge.y < 1.0)
                {
                    float b = dot(p, way), c = dot(p, p) - edge * edge;
                    return c > 0.0 ? -1.0 : sqrt(b * b - c) - b;
                }
                float best = 1e5;
                int pairs = (int)(_TronEdge.y * 0.5 + 0.5);
                for (int i = 0; i < pairs; i++)
                {
                    float a = PI * i / pairs;
                    float2 n = float2(cos(a), sin(a));
                    float on = dot(p, n), go = dot(way, n);
                    if (abs(on) > edge) return -1.0;
                    best = min(best, (edge - on * sign(go)) / max(abs(go), 1e-4));
                }
                return best;
            }

            float EdgeRoom(float2 p)
            {
                float edge = _TronEdge.x;
                if (_TronEdge.y < 1.0) return edge - length(p);
                if (_TronEdge.y < 5.0) return edge - max(abs(p.x), abs(p.y));
                p = abs(p);
                return edge - max(p.x, dot(p, float2(0.5, 0.8660254)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.place.xyz;
                float2 at = p.xz - _TronMiddle.xz;
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                float away = distance(p, _WorldSpaceCameraPos);
                float pixel = max(fwidth(at.x), fwidth(at.y));

                Ground g;
                #if defined(_KIND_GLASS)
                    g = Glass(at, away, pixel, view);
                #elif defined(_KIND_OBSIDIAN)
                    g = Obsidian(at, away, pixel);
                #elif defined(_KIND_DECK)
                    g = Deck(at, away, pixel);
                #else
                    g = Street(at, away, pixel);
                #endif
                // far off the floor's small tilts fall under a pixel: they blur the mirror instead of sparkling
                float steady = saturate(1.2 - away / 90.0);
                float3 n = normalize(float3(g.tilt.x * steady, 1.0, g.tilt.y * steady));

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half alpha = 1;
                BRDFData brdf;
                // lamps and moon as broad sheens: a pinpoint one would outshine the trails
                InitializeBRDFData(g.albedo, g.metal, 0, min(g.smoothness, 0.68), alpha, brdf);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                #if defined(_KIND_OBSIDIAN)
                    // the moon lights the black glass but lays no pale sheen on it
                    half3 colour = brdf.diffuse * sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                #else
                    half3 colour = LightingPhysicallyBased(brdf, sun, n, view);
                #endif
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        colour += LightingPhysicallyBased(brdf, GetAdditionalLight(lightIndex, p, half4(1, 1, 1, 1)), n, view);
                    LIGHT_LOOP_END
                #endif
                colour = min(colour, 0.38) + SampleSH(n) * brdf.diffuse + g.light;

                // the mirror image
                float3 ray = reflect(-view, n);
                ray.y = max(ray.y, 0.012);
                half rough = 1.0 - g.smoothness;
                half lod = rough * 5.0 + (1.0 - steady) * 0.8;
                float3 from = float3(at.x, 0, at.y);
                half3 seen = Surroundings(from, ray, lod);
                // rough and wet: lights draw out upright
                half smear = saturate(rough * 2.4);
                if (smear > 0.02)
                {
                    half3 more = Surroundings(from, normalize(float3(ray.x, ray.y * 2.1 + 0.05, ray.z)), lod + 1.0) * 0.6
                               + Surroundings(from, normalize(float3(ray.x, ray.y * 0.45 + 0.01, ray.z)), lod + 1.0) * 0.4;
                    seen = lerp(seen, more, smear * 0.7);
                }
                #if defined(_KIND_OBSIDIAN)
                    seen *= 1.0 - 0.9 * smoothstep(0.7, 0.95, dot(ray, sun.direction));
                #endif
                half4 screen = GetScreenSpaceReflection(inputData.normalizedScreenSpaceUV, p, rough);
                seen = lerp(seen, screen.rgb, saturate(screen.a));
                // the edge: a wall of light as high as it stands
                float3 glow = 0;
                float flat = length(ray.xz);
                float reach = ToEdge(at, ray.xz / max(flat, 1e-4));
                half3 edgeTint = _TronEdgeColor.rgb;
                float room = EdgeRoom(at);
                if (reach > 0.0)
                {
                    float up = ray.y / max(flat, 1e-4) * reach / max(_TronEdge.z, 0.1);
                    glow = edgeTint * saturate(1.0 - up) * saturate(1.0 - up) * 0.9;
                }
                half fresnel = _Facing + (1.0 - _Facing) * pow(1.0 - saturate(dot(n, view)), 4.0);
                half3 shown = (seen * _MirrorStrength + glow) * (fresnel * g.mirror);
                colour = colour * (1.0 - fresnel * g.mirror * 0.7) + shown;

                // light the edge throws on the floor; past it the floor is lost
                colour += edgeTint * (g.albedo * 2.5 + 0.03) * exp(-max(room, 0.0) * 0.33) * step(-0.5, room) * 0.8;
                colour *= room < 0.0 ? 0.35 : 1.0;

                // the cars' own colour round them, and a wave of it running out through the lines
                int cars = (int)min(_TronCarCount, 12.0);
                for (int c = 0; c < cars; c++)
                {
                    float2 d = at - _TronCars[c].xy;
                    float r2 = dot(d, d);
                    if (r2 > 900.0) continue;
                    float r = sqrt(r2);
                    float ring = pow(saturate(sin(r * 0.55 - _Time.y * 5.0) * 0.5 + 0.5), 6.0) * saturate(1.0 - r / 28.0);
                    half3 tint = _TronTints[c].rgb * (_TronCars[c].z * _CarLight);
                    colour += tint * ((g.albedo * 2.0 + 0.02) * exp(-r2 * 0.03) + dot(g.light, 0.33) * ring * 1.6);
                }
                colour = MixFog(colour, input.place.w);
                return half4(Finite(colour), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            ENDHLSL
        }
    }
    FallBack Off
}
