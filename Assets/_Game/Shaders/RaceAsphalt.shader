// the countryside race tracks' road: grain, old and newer asphalt in big drifts, a rubbered racing line with tyre streaks,
// dust and marbles off line, repair patches with sealed seams, tar-sealed cracks. With Paint on it is the paint laid on that asphalt
// (edge lines, run-off): the road shows through where chipped, rubbered where cars cross it
// UV0 is the track's metres (x across from the middle, y along); UV1.x runs 0..1 across the road
Shader "CarParty/Race Asphalt"
{
    Properties
    {
        _Color ("Asphalt", Color) = (0.13, 0.13, 0.135, 1)
        _ColorAged ("Asphalt aged", Color) = (0.25, 0.245, 0.24, 1)
        _Aged ("Aged drifts", Range(0, 1)) = 0.5
        _Grain ("Aggregate grain", Range(0, 1)) = 0.6
        _Rubber ("Racing line rubber", Range(0, 1)) = 0.6
        _Streaks ("Tyre streaks", Range(0, 1)) = 0.6
        _Dust ("Dust off line", Range(0, 1)) = 0.4
        _DustColor ("Dust", Color) = (0.42, 0.38, 0.32, 1)
        _Patches ("Repair patches", Range(0, 1)) = 0.3
        _PatchColor ("Patch asphalt", Color) = (0.085, 0.085, 0.09, 1)
        _Cracks ("Sealed cracks", Range(0, 1)) = 0.4
        _Smoothness ("Smoothness", Range(0, 1)) = 0.22
        [ToggleUI] _Paint ("Paint (lines, run-off)", Float) = 0
        _PaintColor ("Paint", Color) = (0.86, 0.86, 0.84, 1)
        _Chips ("Paint chipped", Range(0, 1)) = 0.3
        _DetailFar ("Fine detail gone by (m)", Float) = 26
        _Drift ("Drift yard (slide marks, polish)", Range(0, 1)) = 0
        _Stones ("Sharp stones (close-up aggregate)", Range(0, 1)) = 0
        _Gloss ("Gloss (scales all of the smoothness)", Range(0, 1)) = 1
        [Header(Asphalt texture set from Art Roads)]
        _AsphaltMix ("Real asphalt texture", Range(0, 1)) = 0
        [NoScaleOffset] _AsphaltTex ("Albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _AsphaltNrm ("Normal", 2D) = "bump" {}
        _AsphaltTile ("Tile size (m)", Float) = 2
        _AsphaltFar ("Five-times-larger read from (m)", Float) = 28
        _AsphaltKeep ("Contrast given back far off", Range(0, 2)) = 0.8
        _AsphaltMean ("Texture's mean albedo (linear, from the bake)", Float) = 0.128
        _AsphaltSmooth ("Texture's mean smoothness (from the bake)", Float) = 0.25
        [NoScaleOffset] _CrackMap ("Cracks map (R tone, G height, B gloss, A crack; linear)", 2D) = "grey" {}
        _CrackAmount ("Cracks map strength", Range(0, 1)) = 0
        _CrackSize ("Cracks map tile (m)", Float) = 8
        _CrackDepth ("Crack depth (m)", Range(0, 0.05)) = 0.015
        _CrackVary ("Second, mirrored read of the map by stretches", Range(0, 1)) = 0
        [ToggleUI] _OnRoad ("Texture laid on the road's own metres (loops, walls), not the world's", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ColorAged, _DustColor, _PatchColor, _PaintColor;
            float _Aged, _Grain, _Rubber, _Streaks, _Dust, _Patches, _Cracks, _Smoothness, _Paint, _Chips, _DetailFar, _Drift, _Stones, _Gloss;
            float _AsphaltMix, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean, _AsphaltSmooth;
            float _CrackAmount, _CrackSize, _CrackDepth, _CrackVary, _OnRoad;
        CBUFFER_END
        TEXTURE2D(_CrackMap); SAMPLER(sampler_CrackMap);
        #define CARPARTY_RACE_DEPTH_PASSES
        #define CARPARTY_RACE_SEAM
        #define CARPARTY_RACE_WET
        #define RACE_HARD
        #include "RaceShared.hlsl"
        #include "RoadTexture.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            TEXTURE2D(_AsphaltTex); SAMPLER(sampler_AsphaltTex);
            TEXTURE2D(_AsphaltNrm); SAMPLER(sampler_AsphaltNrm);

            float AggregateHeight(float2 w, float fine)
            {
                return lerp(0.5, MapNoise(w * 15.0), fine) * 0.7 + MapNoise(w * 3.1 + 7.7) * 0.3;
            }

            // the aggregate as real chips: each cell of a jittered grid one stone, cut off from its neighbours by a line of
            // binder. x: 0 in the binder .. 1 on the stone's crown, y: that stone's own shade 0..1
            float2 Chips(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float best = 8.0, second = 8.0, shade = 0.5;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = float2(x, y);
                    float2 to = cell + 0.12 + 0.76 * MapHash22(i + cell) - f;
                    float d = dot(to, to);
                    if (d < best) { second = best; best = d; shade = MapHash21(i + cell + 7.3); }
                    else if (d < second) second = d;
                }
                // how far inside its own cell, as the gap to the next stone's distance
                float inside = sqrt(second) - sqrt(best);
                return float2(smoothstep(0.03, 0.3, inside), shade);
            }

            // real asphalt's aggregate: a dense grit of 7 mm chips with a sparse few of 16 mm among them; each size shows only
            // where a pixel can hold it (keepSmall, keepBig), else its average. x: height for the bump, y: the visible chip, z: shade
            float3 StoneField(float2 w, float keepSmall, float keepBig)
            {
                float2 small = Chips(w * 140.0);
                float2 big = Chips(w * 62.0 + 5.3);
                float bigHere = step(0.72, big.y) * keepBig;
                small = lerp(float2(0.55, 0.5), small, keepSmall);
                float top = lerp(small.x, big.x, bigHere);
                float shade = lerp(small.y, big.y, bigHere);
                return float3(top * lerp(0.7, 1.0, bigHere), top, shade);
            }

            // one tyre's mark across x (m from its middle): 24 cm of rubber, a little lighter in the tread's grooves up close
            float Tyre(float x, float w, float small)
            {
                float band = RaceBox(x, -0.12, 0.12, w);
                float grooves = 0.78 + 0.22 * RaceStripe(x * 22.0, w * 22.0);
                return band * lerp(0.88, grooves, small);
            }

            // a drift yard is driven sideways, not round one line: long sweeping arcs of four tyre marks (the rear pair stepped
            // out by the slide), laid over each other where most cars slid; zone: the rubber haze round them
            float DriftMarks(float across, float along, float w, float small, out float zone)
            {
                float marks = 0.0;
                zone = 0.0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float seed = 3.1 + k * 17.3;
                    float centre = (MapNoise(float2(along * 0.018 + seed, seed)) - 0.5) * 9.0
                        + (MapNoise(float2(along * 0.07 + seed, seed + 3.0)) - 0.5) * 1.2;
                    float here = smoothstep(0.4, 0.62, MapNoise(float2(along * 0.011 + seed * 0.37, seed + 5.0)));
                    float slip = 0.25 + 0.4 * MapNoise(float2(along * 0.025 + seed, seed + 9.0));
                    // grip comes and goes: the mark thickens and thins along the slide
                    float grip = 0.5 + 0.5 * MapNoise(float2(along * 0.35 + seed, seed + 2.0));
                    float x = across - centre;
                    float tyres = max(max(Tyre(x - 0.8, w, small), Tyre(x + 0.8, w, small)),
                        max(Tyre(x - 0.8 - slip, w, small), Tyre(x + 0.8 - slip, w, small)) * 0.85);
                    marks = max(marks, tyres * here * grip);
                    zone = max(zone, here * (1.0 - smoothstep(1.2, 3.5, abs(x - slip * 0.5))));
                }
                return marks;
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float across = input.uv.x;          // metres from the middle
                float along = input.uv.y;           // metres along the lap
                float side = input.uv.z;            // 0..1 across the road (beyond it on painted bands outside)

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.07) * near;
                float small = RaceKeep(fp, 0.3) * near;
                float mid = RaceKeep(fp, 1.5);

                float drift = MapFbm(float2(along * 0.012, across * 0.05) + w * 0.01 + 3.1);
                float3 albedo = lerp(_Color.rgb, _ColorAged.rgb, saturate(drift * 1.4 - 0.35) * _Aged);
                float mottle = lerp(0.5, MapNoise(w * 0.9 + 2.3), mid);
                // the drawn stones, only where no texture set lies (the drift yard's polish still reads them)
                float stone = 0.5, pale = 0.0;
                [branch] if (_AsphaltMix < 0.5 || _Drift > 0.0)
                {
                    stone = lerp(0.5, MapNoise(w * 15.0), fine);
                    pale = smoothstep(0.7, 0.85, MapNoise(w * 15.0 + 31.0)) * fine;
                }
                // the asphalt set's stones, binder and pores carry the road's tone, which the drifts, marks and wet still shade
                float texW = _AsphaltMix;
                float camDist = distance(_WorldSpaceCameraPos, p);
                RoadStones set;
                set.ratio = 1.0;
                set.gloss = _AsphaltSmooth;
                set.lean = 0.0;
                float2 texAt = _OnRoad > 0.5 ? float2(across, along) : w;
                if (texW > 0.0)
                {
                    set = RoadStonesAt(TEXTURE2D_ARGS(_AsphaltTex, sampler_AsphaltTex), TEXTURE2D_ARGS(_AsphaltNrm, sampler_AsphaltNrm),
                        texAt, camDist, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean);
                    albedo *= lerp(1.0, set.ratio, texW);
                }
                float blobs = _Grain * (1.0 - 0.75 * _Stones) * (1.0 - texW);
                albedo *= (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.4 * blobs);
                albedo = lerp(albedo, _ColorAged.rgb * 1.5, pale * 0.35 * blobs);

                // repair patches: one chance in every 16 m, a box across part of the road
                float cellLen = 16.0;
                float cell = floor(along / cellLen);
                float2 h = MapHash22(float2(cell, 3.7));
                float h2 = MapHash21(float2(cell, 9.1));
                float has = step(h2, _Patches * 0.6);
                float lo = h.x * 0.6, hi = lo + 0.2 + h.y * 0.35;
                float start = cell * cellLen + 2.0 + h.y * 5.0, stop = start + 2.5 + h.x * 7.0;
                float sideW = max(fwidth(side), 1e-5);
                float alongW = max(fwidth(along), 1e-4);
                float repair = has * RaceBox(side, lo, hi, sideW) * RaceBox(along, start, stop, alongW);
                float inner = has * RaceBox(side, lo + 0.006, hi - 0.006, sideW) * RaceBox(along, start + 0.06, stop - 0.06, alongW);
                float seam = saturate(repair - inner) * small;
                albedo = lerp(albedo, _PatchColor.rgb * (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.25), inner);

                float crack = 0.0;
                [branch] if (_Cracks > 0.0)
                {
                    float crackZone = smoothstep(0.5, 0.7, MapFbm(w * 0.03 + 17.0)) * _Cracks * (1.0 - inner);
                    // cell walls whole would read as a honeycomb: they wander, and only broken runs of them were ever sealed
                    float2 cw = w * 0.4 + 5.0 + (float2(MapNoise(w * 0.7 + 1.3), MapNoise(w * 0.7 + 8.9)) - 0.5) * 0.9;
                    float crackRuns = smoothstep(0.55, 0.68, MapNoise(w * 0.35 + 23.0));
                    crack = (1.0 - smoothstep(0.0, 0.025, MapCrack(cw))) * crackZone * crackRuns * small;
                }

                // the racing line wanders across the road; two darker wheel tracks
                float lineAt = RaceLine(along);
                float d = side - lineAt;
                float onLine = exp(-d * d * 30.0);
                float wk = (abs(d) - 0.085) * 26.0;
                float wheels = exp(-wk * wk);
                float brake = 0.6 + 0.8 * MapFbm(float2(along * 0.02, 8.0));
                float rubber = saturate((onLine * 0.55 + wheels * 0.45) * brake) * _Rubber * (1.0 - 0.7 * _Drift);
                float streak = MapNoise(float2(across * 7.0, along * 0.05)) * MapNoise(float2(across * 2.3 + 4.0, along * 0.11));
                // they run along the road: far off a pixel is long but still narrow, and the texture sets keep them there
                float narrow = lerp(small, RaceKeep(fwidth(across), 0.3), texW);
                streak = lerp(0.22, smoothstep(0.25, 0.6, streak), narrow) * _Streaks * (0.4 + 0.6 * onLine);
                albedo *= 1.0 - 0.45 * rubber - 0.25 * streak;

                // off line: dust towards the edges, marbles just outside the line
                float edge = min(side, 1.0 - side);
                float dusty = smoothstep(0.14, 0.0, edge) * (0.5 + 0.5 * MapNoise(w * 0.5)) * (1.0 - onLine) * _Dust;
                albedo = lerp(albedo, _DustColor.rgb, dusty * 0.6);
                float mk = (abs(d) - 0.2) * 9.0;
                float marbleZone = exp(-mk * mk) * (1.0 - _Paint);
                // up close: real chips of stone in the binder, grey and brown each its own shade, worn flat on top
                // grit this fine is only a few pixels across even close by: it is kept down to about one pixel a chip (a real
                // asphalt photo is that speckle too), fading to its average below that
                float keepSmall = saturate((0.007 / max(fp, 1e-5) - 1.0) * 0.5), keepBig = saturate((0.016 / max(fp, 1e-5) - 1.0) * 0.5);
                float chipKeep = saturate(RaceKeep(fp, 0.03) * 1.5) * near * _Stones * (1.0 - texW);
                float3 stones = float3(0.5, 0.0, 0.5);
                if (chipKeep > 0.0)
                {
                    stones = StoneField(w, keepSmall, keepBig);
                    float3 stoneColour = _ColorAged.rgb * lerp(0.8, 1.35, stones.z) * lerp(float3(1.0, 1.0, 1.0), float3(1.06, 1.0, 0.92), step(0.85, stones.z));
                    float3 binder = albedo * 0.7;
                    // where a pixel cannot hold a chip, the average of binder and stone, so the road keeps its tone at a distance
                    float3 grit = lerp(binder, stoneColour, stones.y * 0.8);
                    albedo = lerp(albedo, grit, chipKeep);
                }

                float marble = lerp(0.12, step(0.8, MapNoise(w * 22.0)), fine) * marbleZone * _Rubber * (1.0 - 0.8 * texW);
                albedo *= 1.0 - 0.5 * marble;

                float smoothness = _Smoothness * (0.85 + 0.3 * mottle) + 0.1 * rubber - 0.12 * dusty;
                // stone crowns smoother than the binder and its pores
                smoothness *= lerp(1.0, set.gloss / max(_AsphaltSmooth, 1e-3), texW * 0.8);

                // cracks from a map laid on the track's own metres, so the long fissures follow the road (_CrackMap, made by
                // ArtSource/RoadCracks/make_road_cracks.py): darker and rougher in the crack, tar sealant dark and a little glossy.
                // The map's mips average it out with distance
                float2 metres = float2(across, along), metresX = ddx(metres), metresY = ddy(metres);
                float4 crackMap = float4(0.5, 1.0, 0.5, 0.0);
                if (_CrackAmount > 0.0)
                {
                    crackMap = RoadWearAt(TEXTURE2D_ARGS(_CrackMap, sampler_CrackMap), metres, metresX, metresY, max(_CrackSize, 0.1), _CrackVary);
                    albedo *= lerp(1.0, crackMap.r * 2.0, _CrackAmount);
                    smoothness += (crackMap.b - 0.5) * 0.6 * _CrackAmount;
                }

                if (_Drift > 0.0)
                {
                    float haze;
                    float acrossW = max(fwidth(across), 1e-4);
                    float slid = DriftMarks(across, along, acrossW, small, haze) * RaceBox(side, 0.02, 0.98, sideW) * _Drift;
                    haze *= _Drift;
                    // laid rubber is near black and polished smooth, the haze round it a shade darker and a little glossy
                    albedo *= (1.0 - 0.62 * slid) * (1.0 - 0.14 * haze);
                    smoothness += 0.16 * slid + 0.05 * haze;
                    // tyres polish the binder's top stones: they catch the light, the binder between stays dull
                    float proud = lerp(smoothstep(0.55, 0.75, stone) * fine, stones.y, chipKeep);
                    smoothness += 0.1 * proud * _Drift - 0.04 * (1.0 - proud) * fine * _Drift;
                }

                if (_Paint > 0.5)
                {
                    // rubbed off along the way the cars go, in fine flakes: big blots read as camouflage
                    float flake = MapNoise(float2(across * 11.0, along * 2.2) + 11.0) * 0.45 + MapNoise(w * 27.0) * 0.55;
                    float worn = _Chips * (0.6 + 0.8 * MapFbm(w * 0.12 + 2.0));
                    float chip = smoothstep(worn - 0.04, worn + 0.04, 1.0 - flake);
                    chip = lerp(1.0 - saturate(worn * 0.45), chip, small);
                    float3 paint = _PaintColor.rgb * (0.92 + 0.16 * mottle) * (1.0 + (stone - 0.5) * 0.15);
                    paint *= 1.0 - 0.35 * rubber - 0.2 * streak;
                    // paint takes the shape of the stones under it, and wears with the road
                    paint *= lerp(1.0, set.ratio, 0.4 * texW) * lerp(1.0, crackMap.r * 2.0, _CrackAmount * texW * 0.8);
                    paint = lerp(paint, _DustColor.rgb * 1.2, dusty * 0.3);
                    albedo = lerp(albedo, paint, chip);
                    smoothness = lerp(smoothness, 0.42 - 0.1 * rubber, chip);
                    crack *= 0.5;
                }

                // a paved run-off beside turf: earth washed over its edge, thinning out between the stones
                [branch] if (input.seam.z > 1.5 && input.seam.x > 0.0 && input.seam.x < 1.0)
                {
                    float washed = smoothstep(0.08, -0.1, input.seam.x - 0.55 * RaceRagged(w) + (set.ratio.g - 1.0) * 0.12) * _Paint;
                    albedo = lerp(albedo, _DustColor.rgb * 0.75 * lerp(1.0, set.ratio, 0.6), washed * 0.65);
                    smoothness = lerp(smoothness, 0.12, washed);
                }

                // a stone's crown is smoother than the binder round it
                smoothness += (stones.y - 0.5) * 0.12 * chipKeep;
                albedo = lerp(albedo, _PatchColor.rgb * 0.55, max(seam, crack));
                smoothness = lerp(smoothness, 0.55, max(seam, crack));

                // stones stand proud of the binder a little
                float3 tu, tv;
                RaceTangents(n, tu, tv);
                [branch] if (texW < 0.5)
                {
                    const float stride = 0.02;
                    float h0 = AggregateHeight(w, fine);
                    float hu = AggregateHeight(w + tu.xz * stride, fine);
                    float hv = AggregateHeight(w + tv.xz * stride, fine);
                    n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.02 * _Grain * fine * (1.0 - 0.8 * _Stones) * (1.0 - texW));
                }
                if (chipKeep > 0.0)
                {
                    // each chip's own crown: the edge of every stone catches the light
                    const float chipStride = 0.002;
                    float c0 = stones.x;
                    float cu = StoneField(w + tu.xz * chipStride, keepSmall, keepBig).x;
                    float cv = StoneField(w + tv.xz * chipStride, keepSmall, keepBig).x;
                    n = RaceBend(n, tu, tv, c0, cu, cv, chipStride, 0.0012 * chipKeep * max(keepSmall, keepBig));
                }

                if (texW > 0.0)
                {
                    // the texture's u is world x, v world z (tv and tu on level ground); on the road's metres, across and along
                    RaceTangents(n, tu, tv);
                    if (_OnRoad > 0.5)
                    {
                        tu = normalize(input.tangentWS.xyz - n * dot(input.tangentWS.xyz, n) + 1e-6);
                        tv = cross(n, tu);
                    }
                    n = normalize(n + (tv * set.lean.x + tu * set.lean.y) * texW);
                }

                if (_CrackAmount > 0.0)
                {
                    // the crack's shoulders bend the normal: the map's height read along the road's own across and along
                    // directions in the world (from the UV's screen derivatives, flat over each triangle, so no blocks)
                    float3 pX = ddx(p), pY = ddy(p);
                    float det = metresX.x * metresY.y - metresX.y * metresY.x;
                    if (abs(det) > 1e-10)
                    {
                        float3 dU = (pX * metresY.y - pY * metresX.y) / det;
                        float3 dV = (pY * metresX.x - pX * metresY.x) / det;
                        float3 cu = normalize(dU - n * dot(dU, n) + 1e-6);
                        float3 cv = normalize(dV - n * dot(dV, n) + 1e-6);
                        float2 lean = RoadWearLean(TEXTURE2D_ARGS(_CrackMap, sampler_CrackMap), crackMap.g, metres, metresX, metresY,
                            max(_CrackSize, 0.1), _CrackVary, _CrackDepth * _CrackAmount, camDist);
                        n = normalize(n + cu * lean.x + cv * lean.y);
                    }
                }

                smoothness = saturate(smoothness * _Gloss);
                [branch] if (_MapWet > 0.0)
                {
                    // rain: the pores fill and darken, water lies flat over the stones; paint takes less of it than asphalt
                    float3 up = normalize(input.normalWS);
                    float2 wet = RaceWetness(w, side, along, up.y, fp);
                    albedo *= 1.0 - max(wet.x * 0.34, wet.y * 0.5) * (1.0 - 0.6 * _Paint);
                    smoothness = RaceWetSmoothness(smoothness, wet);
                    n = normalize(lerp(n, up, max(wet.y * 0.97, wet.x * 0.15)));
                    raceWetHere = step(0.5, wet.y);
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)smoothness, 1);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceWetVert
            #pragma fragment RaceWetNormalsFrag
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
