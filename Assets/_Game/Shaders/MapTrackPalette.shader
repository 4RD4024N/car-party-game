// the one look of every palette-coloured map mesh (docs/ART_DIRECTION.md): flat colours as clean paint,
// ground cells drawn like the race tracks: asphalt as RaceAsphalt's, grass as RaceGround's. A cell's kind comes
// from the surface table (_SurfaceIds, built by SurfaceSetup); only up-facing faces take the ground drawing
Shader "CarParty/Map Track Palette"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _SurfaceIds ("Palette cell surfaces", 2D) = "black" {}
        _Asphalt ("Asphalt", Color) = (0.225, 0.24, 0.28, 1)
        _AsphaltAged ("Asphalt aged", Color) = (0.33, 0.345, 0.38, 1)
        _Drift ("Asphalt drifts", Range(0, 1)) = 0.35
        _Patches ("Model's own asphalt tones kept", Range(0, 1)) = 0.4
        _Grain ("Asphalt grain", Range(0, 1)) = 0.3
        [Header(Asphalt texture set from Art Roads)]
        _AsphaltMix ("Texture set on asphalt", Range(0, 1)) = 0
        [NoScaleOffset] _AsphaltTex ("Albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _AsphaltNrm ("Normal", 2D) = "bump" {}
        _AsphaltTile ("Tile size (m)", Float) = 3
        _AsphaltFar ("Five-times-larger read from (m)", Float) = 28
        _AsphaltKeep ("Contrast given back far off", Range(0, 2)) = 0.8
        _AsphaltMean ("Texture's mean albedo (linear)", Float) = 0.18
        _AsphaltSmooth ("Texture's mean smoothness", Float) = 0.25
        [NoScaleOffset] _WearMap ("Wear (R tone, G height, B gloss, A crack; linear)", 2D) = "grey" {}
        _WearAmount ("Wear map strength", Range(0, 1)) = 0
        _WearSize ("Wear map tile (m)", Float) = 24
        _WearDepth ("Crack depth (m)", Range(0, 0.05)) = 0.012
        _GrassLush ("Grass lush", Color) = (0.35, 0.6, 0.15, 1)
        _GrassDry ("Grass dry", Color) = (0.66, 0.64, 0.36, 1)
        _GrassDark ("Grass dark patches", Color) = (0.2, 0.4, 0.1, 1)
        [Enum(Painted, 0, By the palette cell, 1, Everywhere level, 2)] _Grass ("Grass", Float) = 1
        [Header(Texture sets (Art Ground))] // a set: tile m, mean albedo, mean smoothness, 1 = laid straight
        _GroundMix ("Texture sets over the drawn ground", Range(0, 1.5)) = 0
        [NoScaleOffset] _GrassTex ("Grass: albedo, smoothness in A", 2D) = "white" {}
        [NoScaleOffset] [Normal] _GrassNrm ("Grass: normal", 2D) = "bump" {}
        _GrassSet ("Grass set", Vector) = (3, 0.169, 0.19, 0)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.2
        _FlowerColor ("Flowers", Color) = (1, 0.86, 0.25, 1)
        _Flowers ("Flower fields", Range(0, 1)) = 0
        _DirtColor ("Earth", Color) = (0.47, 0.36, 0.24, 1)
        _RockColor ("Rock light", Color) = (0.64, 0.61, 0.56, 1)
        _RockDark ("Rock dark", Color) = (0.37, 0.35, 0.32, 1)
        _Mottle ("Paint's slow shade", Range(0, 0.2)) = 0.05
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.28
        _DetailFar ("Fine detail gone by (m)", Float) = 26
        _Runs ("Rain runs on concrete, brick and sheet walls", Range(0, 1)) = 0
        _PaintWear ("Road paint worn through", Range(0, 1)) = 0
        _CellDetail ("Detail maps on painted cells (Art/MapPaint)", Range(0, 1)) = 0
        [NoScaleOffset] _ConcreteMap ("Concrete detail", 2D) = "grey" {}
        [NoScaleOffset] _BrickMap ("Brick detail", 2D) = "grey" {}
        [NoScaleOffset] _WoodMap ("Wood detail", 2D) = "grey" {}
        [NoScaleOffset] _MetalMap ("Metal detail", 2D) = "grey" {}
        [NoScaleOffset] _CorrugatedMap ("Corrugated detail", 2D) = "grey" {}
        [NoScaleOffset] _StoneMap ("Stone detail", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _ConcreteNormal ("Concrete detail's normal map", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _BrickNormal ("Brick detail's normal map", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _WoodNormal ("Wood detail's normal map", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _MetalNormal ("Metal detail's normal map", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _CorrugatedNormal ("Corrugated detail's normal map", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _StoneNormal ("Stone detail's normal map", 2D) = "bump" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Asphalt, _AsphaltAged, _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _DirtColor, _RockColor, _RockDark;
            float _Drift, _Patches, _Grain, _Grass, _DryAmount, _Flowers, _Mottle, _Smoothness, _DetailFar, _CellDetail, _Runs, _PaintWear;
            float _AsphaltMix, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean, _AsphaltSmooth, _WearAmount, _WearSize, _WearDepth;
            float4 _GrassSet;
            float _GroundMix;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SurfaceIds);
        TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
        TEXTURE2D(_GrassNrm);
        #define CARPARTY_GROUND_TEXTURES
        TEXTURE2D(_ConcreteMap); SAMPLER(sampler_ConcreteMap);
        TEXTURE2D(_BrickMap);
        TEXTURE2D(_WoodMap);
        TEXTURE2D(_MetalMap);
        TEXTURE2D(_CorrugatedMap);
        TEXTURE2D(_StoneMap);
        TEXTURE2D(_ConcreteNormal); TEXTURE2D(_BrickNormal); TEXTURE2D(_WoodNormal); TEXTURE2D(_MetalNormal); TEXTURE2D(_CorrugatedNormal); TEXTURE2D(_StoneNormal);
        TEXTURE2D(_AsphaltTex); SAMPLER(sampler_AsphaltTex);
        TEXTURE2D(_AsphaltNrm);
        TEXTURE2D(_WearMap);
        float _MapPaintDetailOff;

        // the race terrain's rock beds and snow are not drawn here
        #define _Strata 0.0
        #define _Lichen 0.0
        #define _Snow 0.0
        #define _SnowLine 0.0
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "RaceGround.hlsl"
        #include "MapDetail.hlsl"
        #include "RoadTexture.hlsl"
        #include "MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // a painted cell's detail map by its surface (surfaces.json order plus one), from three sides in world metres
            half3 CellDetail(float kind, float3 p, float3 pdx, float3 pdy, float3 n, out float strength, out float3 lean)
            {
                lean = 0;
                // 3 brick, 4-5 concrete, 6 dirt, 9 gravel, 10 hay, 12 ice, 13 corrugated, 14-15 metal, 16 plaster, 17 plastic, 18 cliff, 20 sand, 21 stone, 23 wood
                float tile = 2.0;
                int map = -1;
                strength = 0.6;
                if (kind > 2.5 && kind < 3.5) { map = 1; strength = 0.8; }
                else if ((kind > 3.5 && kind < 5.5) || (kind > 15.5 && kind < 16.5)) { map = 0; tile = 3.0; }
                else if (kind > 12.5 && kind < 13.5) { map = 4; strength = 0.7; }
                else if (kind > 13.5 && kind < 15.5) { map = 3; strength = 0.55; }
                else if ((kind > 17.5 && kind < 18.5) || (kind > 20.5 && kind < 21.5)) { map = 5; tile = 3.0; strength = 0.7; }
                else if (kind > 22.5 && kind < 23.5) { map = 2; tile = 1.6; strength = 0.75; }
                // bare ground (dirt, gravel, sand): the concrete's grain, larger
                else if ((kind > 5.5 && kind < 6.5) || (kind > 8.5 && kind < 9.5) || (kind > 19.5 && kind < 20.5)) { map = 0; tile = 5.0; strength = 0.75; }
                // hay as coarse fibres, ice and plastic only faintly grained
                else if (kind > 9.5 && kind < 10.5) { map = 2; tile = 0.9; strength = 0.6; }
                else if (kind > 11.5 && kind < 12.5) { map = 0; tile = 6.0; strength = 0.3; }
                else if (kind > 16.5 && kind < 17.5) { map = 0; tile = 4.0; strength = 0.25; }
                if (map < 0) { strength = 0; return 0.5; }

                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float3 q = p / tile;
                float3 dx = pdx / tile, dy = pdy / tile;
                float2 uv[3] = { q.zy, q.xz, q.xy };
                float2 gx[3] = { dx.zy, dx.xz, dx.xy };
                float2 gy[3] = { dy.zy, dy.xz, dy.xy };
                half3 d = 0;
                float relief = MapDetailRelief(0.015, tile);
                float used = 0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    // a face is mostly one side
                    [branch] if (w[i] < 0.02) continue;
                    half3 t;
                    half4 bump;
                    if (map == 0) { t = SAMPLE_TEXTURE2D_GRAD(_ConcreteMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_ConcreteNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    else if (map == 1) { t = SAMPLE_TEXTURE2D_GRAD(_BrickMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_BrickNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    else if (map == 2) { t = SAMPLE_TEXTURE2D_GRAD(_WoodMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_WoodNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    else if (map == 3) { t = SAMPLE_TEXTURE2D_GRAD(_MetalMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_MetalNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    else if (map == 4) { t = SAMPLE_TEXTURE2D_GRAD(_CorrugatedMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_CorrugatedNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    else { t = SAMPLE_TEXTURE2D_GRAD(_StoneMap, sampler_ConcreteMap, uv[i], gx[i], gy[i]).rgb; bump = SAMPLE_TEXTURE2D_GRAD(_StoneNormal, sampler_ConcreteMap, uv[i], gx[i], gy[i]); }
                    float2 l = MapDetailLean(bump, relief) * w[i];
                    lean += i == 0 ? float3(0, l.y, l.x) : i == 1 ? float3(l.x, 0, l.y) : float3(l, 0);
                    d += t * w[i];
                    used += w[i];
                }
                lean /= max(used, 1e-4);
                return d / max(used, 1e-4);
            }

            // the texture set a bare cell is made of (same numbers as above): earth, gravel, sand and rock anywhere, concrete and
            // plaster only where a car drives or a crowd stands; x the set, y how much of it
            float2 CellSet(float kind, float up)
            {
                // level green on a painted model is paint (a ferry's deck), not turf
                if (_Grass < 0.5 && up > 0.5 && kind > 6.5 && kind < 8.5) return float2(MAPSET_NONE, 0.0);
                if (kind > 5.5 && kind < 6.5) return float2(MAPSET_EARTH, 1.0);
                if (kind > 8.5 && kind < 9.5) return float2(MAPSET_GRAVEL, 1.0);
                if (kind > 19.5 && kind < 20.5) return float2(MAPSET_SAND, 1.0);
                if (kind > 17.5 && kind < 18.5) return float2(MAPSET_CLIFF, 1.0);
                // cut stone: slabs underfoot, its own blocks on a wall (a map whose stone is rock says so in GroundTones)
                if (kind > 20.5 && kind < 21.5) return float2(up > 0.5 ? MAPSET_CONCRETE : MAPSET_NONE, 1.0);
                if (kind > 11.5 && kind < 12.5) return float2(MAPSET_DUNE, 0.6);
                // straw lying down; needles, leaves and moss that stand up
                if (up > 0.5 && kind > 9.5 && kind < 10.5) return float2(MAPSET_TURF, 0.9);
                if ((kind > 6.5 && kind < 8.5) || (kind > 10.5 && kind < 11.5)) return float2(MAPSET_TURF, 0.8);
                if (up > 0.5 && ((kind > 3.5 && kind < 5.5) || (kind > 15.5 && kind < 16.5))) return float2(MAPSET_CONCRETE, 1.0);
                return float2(MAPSET_NONE, 0.0);
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float2 uv = input.uv.xy;

                float fp = RaceFootprint(p);
                float3 pdx = ddx(p), pdy = ddy(p);
                float fine = RaceKeep(fp, 0.1) * RaceNear(p, _DetailFar);
                float mid = RaceKeep(fp, 1.2);

                // each face's UVs sit in one palette cell: mip 0, or far faces bleed into the next
                half3 flat = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw, 0).rgb * _BaseColor.rgb;
                int2 cell = clamp((int2)floor(frac(uv) * 16.0), 0, 15);
                float3 id = round(LOAD_TEXTURE2D(_SurfaceIds, cell).rgb * 255.0);
                // table order is surfaces.json's plus one: 1-2 asphalt, 7-8 grass, 11 hedge; finish 1 gloss, 3 chrome, 4 glass, 5 rubber
                float up = step(0.75, n.y);
                // level ground in a dark neutral tone is asphalt too
                float lum = dot(flat, float3(0.2126, 0.7152, 0.0722));
                float neutral = step(max(flat.r, max(flat.g, flat.b)) - min(flat.r, min(flat.g, flat.b)), 0.02) * step(lum, 0.06);
                float asphalt = max(step(0.5, id.r) * step(id.r, 2.5), neutral) * up;
                float green = step(flat.r, flat.g) * step(flat.b, flat.g);
                float grass = max(step(6.5, id.r) * step(id.r, 8.5), step(10.5, id.r) * step(id.r, 11.5)) * up * green;
                // green paint is paint (a ferry's deck); bare land round a lot is grass
                grass = _Grass < 0.5 ? 0.0 : _Grass > 1.5 ? up : grass;
                asphalt *= step(_Grass, 1.5);
                half3 tint;
                float named = MapGroundOf(flat, up, tint);
                flat *= tint;
                asphalt *= step(named, -0.5);
                grass *= step(named, -0.5);

                // road paint: chipped off the stones' tops, more where the traffic takes it
                [branch] if (_PaintWear > 0.0)
                {
                    float took = MapFbm(w * 0.31 + 5.0), chip = MapFbm(w * 9.0) * 0.6 + MapNoise(w * 31.0) * 0.4;
                    clip(chip + 0.62 - _PaintWear * (0.35 + 0.75 * took) * lerp(0.55, 1.0, fine));
                    flat *= 1.0 - _PaintWear * 0.3 * took * (0.5 + chip);
                }

                float slow = MapFbm(w * 0.045 + p.y * 0.07 + 2.3);
                float3 albedo = flat * (1.0 + (slow - 0.5) * 2.0 * _Mottle);
                float smoothness = _Smoothness;
                smoothness = lerp(smoothness, 0.55, step(0.5, id.b) * step(id.b, 3.5));
                smoothness = lerp(smoothness, 0.85, step(3.5, id.b) * step(id.b, 4.5));
                smoothness = lerp(smoothness, 0.12, step(4.5, id.b) * step(id.b, 5.5));

                if (asphalt > 0.5 && _AsphaltMix > 0.0)
                {
                    float tone = clamp(pow(max(lum, 1e-4) / 0.027, _Patches), 0.82, 1.2);
                    float camDist = distance(_WorldSpaceCameraPos, p);
                    RoadStones set = RoadStonesAt(TEXTURE2D_ARGS(_AsphaltTex, sampler_AsphaltTex), TEXTURE2D_ARGS(_AsphaltNrm, sampler_AsphaltTex),
                        w, camDist, _AsphaltTile, _AsphaltFar, _AsphaltKeep, _AsphaltMean);
                    float2 wx = pdx.xz, wy = pdy.xz;
                    float4 worn = RoadWearAt(TEXTURE2D_ARGS(_WearMap, sampler_AsphaltTex), w, wx, wy, _WearSize, 1.0);
                    float2 lean = set.lean * _AsphaltMix + RoadWearLean(TEXTURE2D_ARGS(_WearMap, sampler_AsphaltTex), worn.g, w, wx, wy, _WearSize, 1.0, _WearDepth * _WearAmount, camDist);
                    // newer and older streets in broad drifts
                    float age = saturate(MapFbm(w * 0.02 + 3.1) * 1.4 - 0.35) * max(_Drift, 0.5);
                    albedo = lerp(_Asphalt.rgb, _AsphaltAged.rgb, age) * lerp(1.0, set.ratio, _AsphaltMix) * lerp(1.0, worn.r * 2.0, _WearAmount) * tone;
                    smoothness = 0.24 * lerp(1.0, set.gloss / max(_AsphaltSmooth, 1e-3), 0.8) + (worn.b - 0.5) * 0.6 * _WearAmount;
                    n = normalize(n + float3(lean.x, 0.0, lean.y));
                }
                else if (asphalt > 0.5 && _MapSetsOn > 0.5)
                {
                    float tone = clamp(pow(max(lum, 1e-4) / 0.027, _Patches), 0.82, 1.2);
                    MapSet set = MapSetAt(MAPSET_ASPHALT, p, pdx, pdy, float3(0, 1, 0), distance(_WorldSpaceCameraPos, p));
                    // drifts, repair patches and cracks as on the tracks, the stones from the set
                    RaceAsphaltWorld(p, w, fp, _DetailFar, _Asphalt.rgb, _AsphaltAged.rgb, max(_Drift, 0.5), 0.0, 0.3, 0.4, n, albedo, smoothness);
                    albedo *= lerp(1.0, set.ratio, 0.8) * tone;
                    smoothness *= set.gloss;
                    n = MapSetNormal(n, set.lean * 0.8);
                }
                else if (asphalt > 0.5)
                {
                    // the model's own patches stay, pulled round the tracks' slate
                    float tone = clamp(pow(max(lum, 1e-4) / 0.027, _Patches), 0.82, 1.2);
                    // drawn as the race tracks' asphalt (RaceShared's RaceAsphaltWorld), at least as grainy and drifted as theirs
                    RaceAsphaltWorld(p, w, fp, _DetailFar, _Asphalt.rgb, _AsphaltAged.rgb, max(_Drift, 0.5), max(_Grain, 0.6), 0.3, 0.4,
                        n, albedo, smoothness);
                    albedo *= tone;
                }
                else if (grass > 0.5)
                {
                    float hg;
                    float tone = _Grass > 1.5 ? 1.0 : clamp(lum / 0.1, 0.72, 1.12);
                    smoothness = 0.1;
                    [branch] if (_GroundMix > 0.0)
                    {
                        GroundLayer g = GroundGrass(w, pdx.xz, pdy.xz, distance(_WorldSpaceCameraPos, p), fine, mid);
                        albedo = g.colour * tone;
                        smoothness *= g.gloss;
                        n = normalize(n + g.lean);
                    }
                    else
                    {
                        albedo = RaceGrassColour(w, _MapSetsOn > 0.5 ? 0.0 : fine, mid, hg) * tone;
                        [branch] if (_MapSetsOn > 0.5)
                        {
                            MapSet set = MapSetAt(MAPSET_TURF, p, pdx, pdy, float3(0, 1, 0), distance(_WorldSpaceCameraPos, p));
                            albedo *= set.ratio;
                            smoothness *= set.gloss;
                            n = MapSetNormal(n, set.lean);
                        }
                    }
                }
                else if (_MapSetsOn > 0.5 && _CellDetail > 0.01 && named > -1.5 && max(named, CellSet(id.r, up).x) > -0.5)
                {
                    float2 pick = named > -0.5 ? float2(named, 1.0) : CellSet(id.r, up);
                    MapSet set = MapSetFade(MapSetAt(pick.x, p, pdx, pdy, n, distance(_WorldSpaceCameraPos, p)), pick.y);
                    albedo = MapSetDrift(pick.x, w + p.y * 0.6, albedo) * set.ratio;
                    smoothness = min(smoothness, 0.2) * set.gloss;
                    n = MapSetNormal(n, set.lean);
                }
                else if (_CellDetail > 0.01 && _MapPaintDetailOff < 0.5)
                {
                    float kindStrength;
                    float3 lean;
                    half3 d = CellDetail(id.r, p, pdx, pdy, n, kindStrength, lean);
                    float s = kindStrength * _CellDetail * RaceNear(p, 70.0) * lerp(1.0, 0.45, up);
                    albedo *= (1.0 + (d.r - 0.5) * 1.6 * s) * lerp(1.0, saturate(d.g * 1.5), s * 0.6);
                    smoothness = saturate(smoothness + (d.b - 0.5) * 0.6 * s);
                    lean *= s;
                    n = normalize(n + lean - n * dot(lean, n));
                }

                // brick, concrete, sheet, plaster and cut stone standing in the rain
                [branch] if (_Runs > 0.0 && n.y < 0.5 && ((id.r > 2.5 && id.r < 5.5) || (id.r > 12.5 && id.r < 13.5) || (id.r > 15.5 && id.r < 16.5) || (id.r > 20.5 && id.r < 21.5)))
                    albedo *= RaceRuns(p, n, fp, _Runs);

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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
