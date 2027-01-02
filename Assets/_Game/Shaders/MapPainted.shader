// flat-coloured map surfaces with a stylized detail map (Art/MapPaint): the colour stays the material's, the map adds
// tone, seams and a slow shade. Mapped in the object's own metres from three sides, so moving props don't swim.
// Upward faces take less of it (roads and targets stay readable), it fades with distance and the global
// _MapPaintDetailOff (low Detail setting) turns it off. Ground (asphalt, grass) is drawn instead as the race tracks draw
// theirs (RaceShared's RaceAsphaltWorld, RaceGrassTinted) round the material's colour
Shader "CarParty/Map Painted"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Albedo (optional)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        [HDR] _EmissionColor ("Emission (state lights set it per renderer)", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _DetailMap ("Detail (R tone, G cavity, B smoothness)", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _DetailNormal ("Detail's normal map", 2D) = "bump" {}
        [Toggle] _DetailUV ("Detail along each piece (UV0 in metres)", Float) = 0
        _DetailTile ("Detail tile (m)", Float) = 2.5
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.5
        _FloorStrength ("On upward faces", Range(0, 1)) = 0.4
        _Mottle ("Slow shade", Range(0, 0.2)) = 0.05
        _DetailFar ("Detail gone by (m)", Float) = 70
        _DetailBump ("Joint depth (m)", Float) = 0.015
        [Enum(Detail map, 0, Race asphalt, 1, Race grass, 2, Earth, 3, Sand, 4, Gravel, 5, Rock, 6, Snow, 7, Concrete, 8, Screed, 9, Deck, 10, Tread plate, 11, Basalt, 12, Bedded rock, 13)] _Ground ("Ground drawing", Float) = 0
        _GroundDrift ("Ground's dry and damp drifts", Range(0, 1)) = 1
        _GroundAmount ("Ground's texture set", Range(0, 1)) = 1
        _Wet ("Standing water", Range(0, 1)) = 0
        _Runs ("Rain runs on upright faces", Range(0, 1)) = 0
        _Worn ("What shows where its paint has worn off (A how much)", Color) = (0, 0, 0, 0)
        [HDR] _Heat ("Heat out of its gaps (basalt)", Color) = (0, 0, 0, 0)
        _Rim ("Light round its outline", Range(0, 1)) = 1
        _Cap ("What grows or lies on its shelves (A how level it must be, 0: nothing)", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _EmissionColor;
            float _Metallic, _Smoothness, _DetailTile, _DetailStrength, _FloorStrength, _Mottle, _DetailFar, _DetailBump, _Cull, _Ground, _GroundDrift, _GroundAmount, _Wet, _Runs, _Rim, _DetailUV;
            half4 _Heat, _Cap, _Worn;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        TEXTURE2D(_DetailNormal);
        float _MapPaintDetailOff;

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "MapDetail.hlsl"
        #include "MapSets.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uvLightmap : TEXCOORD2;  // xy: UV0, zw: lightmap
                float3 positionMS : TEXCOORD3;  // object space in metres
                float3 normalOS : TEXCOORD4;
                float fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.positionMS = input.positionOS.xyz * scale;
                o.normalOS = input.normalOS;
                float2 lightmap = 0;
                #if defined(LIGHTMAP_ON)
                    lightmap = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                #endif
                o.uvLightmap = float4(input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw, lightmap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // three sides blended by the normal; gradients taken outside the branches (a face is mostly one side).
            // lean: what the normal maps add to the normal, along the object's own axes
            half3 Detail(float3 p, float3 n, float3 dx, float3 dy, float relief, out float3 lean)
            {
                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                float s = 1.0 / _DetailTile;
                half3 d = 0;
                lean = 0;
                float used = 0;
                [branch] if (w.x > 0.02)
                {
                    d += SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, p.zy * s, dx.zy * s, dy.zy * s).rgb * w.x;
                    lean.zy += MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal, sampler_DetailMap, p.zy * s, dx.zy * s, dy.zy * s), relief) * w.x;
                    used += w.x;
                }
                [branch] if (w.y > 0.02)
                {
                    d += SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, p.xz * s, dx.xz * s, dy.xz * s).rgb * w.y;
                    lean.xz += MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal, sampler_DetailMap, p.xz * s, dx.xz * s, dy.xz * s), relief) * w.y;
                    used += w.y;
                }
                [branch] if (w.z > 0.02)
                {
                    d += SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, p.xy * s, dx.xy * s, dy.xy * s).rgb * w.z;
                    lean.xy += MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal, sampler_DetailMap, p.xy * s, dx.xy * s, dy.xy * s), relief) * w.z;
                    used += w.z;
                }
                lean /= max(used, 1e-4);
                return d / max(used, 1e-4);
            }

            // laid along each piece by its UV0; lean is in the world here
            half3 DetailAlong(float2 uv, float3 p, float3 n, float relief, out float3 lean)
            {
                float2 q = uv / _DetailTile, dx = ddx(uv), dy = ddy(uv);
                float3 a = cross(ddy(p), n), b = cross(n, ddx(p));
                float3 across = a * dx.x + b * dy.x, along = a * dx.y + b * dy.y;
                float2 l = MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal, sampler_DetailMap, q, dx / _DetailTile, dy / _DetailTile), relief);
                lean = (across * l.x + along * l.y) * rsqrt(max(max(dot(across, across), dot(along, along)), 1e-20));
                return SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, q, dx / _DetailTile, dy / _DetailTile).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                half3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvLightmap.xy).rgb;
                half smoothness = _Smoothness;
                half occlusion = 1;
                [branch] if (_Worn.a > 0.0)
                {
                    // paint on a floor: gone in flakes where it is driven over most, whole elsewhere; far off only thinner
                    float foot = RaceFootprint(p);
                    float flakes = MapFbm(p.xz * 0.45 + 5.3) * 0.5 + MapFbm(p.xz * 4.1 + 1.9) * 0.34 + MapFbm(p.xz * 15.0) * 0.16;
                    float bare = lerp(0.72, 0.46, _Worn.a), soft = 0.022 + foot * 0.6;
                    albedo = lerp(albedo, _Worn.rgb, smoothstep(bare - soft, bare + soft, flakes) * 0.86);
                }
                half3 heat = 0;

                // asphalt and grass: the race tracks' drawing in the plane the face mostly lies in, round the material's colour
                float3 groundN = n;
                half3 tint;
                float named = MapGroundOf(_BaseColor.rgb, step(0.75, n.y), tint);
                if (_Ground > 0.5) named = MAPSET_NONE;
                albedo *= tint;
                bool onSet = named > -0.5 || (_Ground > 0.5 && _MapSetsOn > 0.5);
                float3 worldDx = ddx(p), worldDy = ddy(p);
                [branch] if (onSet)
                {
                    const float sets[13] = { MAPSET_ASPHALT, MAPSET_TURF, MAPSET_EARTH, MAPSET_SAND, MAPSET_GRAVEL, MAPSET_CLIFF, MAPSET_DUNE, MAPSET_CONCRETE,
                        MAPSET_SCREED, MAPSET_DECK, MAPSET_PLATE, MAPSET_BASALT, MAPSET_BEDS };
                    float kind = named > -0.5 ? named : sets[clamp((int)(_Ground - 0.5), 0, 12)];
                    MapSet set = MapSetFade(MapSetAt(kind, p, worldDx, worldDy, n, distance(_WorldSpaceCameraPos, p)), _GroundAmount);
                    albedo = lerp(albedo, MapSetDrift(kind, p.xz + p.y * 0.6, albedo), _GroundDrift) * set.ratio;
                    smoothness = (kind > 12.5 ? 0.2 : kind > 11.5 ? 0.42 : kind > 9.5 && kind < 10.5 ? 0.34 : kind > 7.5 ? 0.24 : 0.12) * set.gloss;
                    groundN = MapSetNormal(n, set.lean);
                    [branch] if (_Cap.a > 0.0)
                    {
                        // a mountainside: beds metres thick, no two alike, and turf or scree where it is level enough to stay
                        float bend = MapFbm(p.xz * 0.02 + 2.1) * 16.0;
                        float beds = smoothstep(0.3, 0.7, MapFbm(float2((p.y + bend) * 0.24, 3.7))), wide = smoothstep(0.3, 0.7, MapFbm(float2((p.y + bend) * 0.055, 8.1)));
                        float broken = MapFbm(float2((p.x + p.z) * 0.17, p.y * 0.035)) * 0.6 + MapFbm(float2((p.x - p.z) * 0.45, p.y * 0.11)) * 0.4;
                        albedo *= (0.74 + 0.30 * beds + 0.24 * wide) * (0.72 + 0.56 * broken) * lerp(half3(1.0, 1.0, 1.0), half3(1.06, 0.97, 0.88), wide);
                        float level = n.y + (MapFbm(p.xz * 0.06 + p.y * 0.05) - 0.5) * 0.42 + (MapFbm(p.xz * 0.6) - 0.5) * 0.14;
                        float grown = smoothstep(_Cap.a - 0.05, _Cap.a + 0.05, level);
                        [branch] if (grown > 0.004)
                        {
                            float cover = _Cap.g > max(_Cap.r, _Cap.b) ? MAPSET_TURF : MAPSET_GRAVEL;
                            MapSet top = MapSetAt(cover, p, worldDx, worldDy, n, distance(_WorldSpaceCameraPos, p));
                            albedo = lerp(albedo, MapSetDrift(cover, p.xz, _Cap.rgb) * top.ratio, grown);
                            groundN = normalize(lerp(groundN, MapSetNormal(n, top.lean), grown));
                        }
                    }
                    [branch] if (kind > 12.5 && _Heat.r > 0.0)
                    {
                        // the gaps have no smoothness of their own: there it glows, breathing, more in some places than others
                        float where = MapFbm(p.xz * 0.055 + 4.3), breath = 0.8 + 0.2 * sin(_Time.y * 0.9 + where * 25.0);
                        heat = _Heat.rgb * (smoothstep(0.62, 0.24, set.gloss) * smoothstep(0.36, 0.62, where + _Heat.a) * breath);
                    }
                }
                else if (_Ground > 0.5)
                {
                    float3 an = abs(n);
                    float2 w = an.y >= max(an.x, an.z) ? p.xz : (an.x > an.z ? p.zy : p.xy);
                    float fp = RaceFootprint(p);
                    float3 ground;
                    float groundSmooth;
                    if (_Ground < 1.5)
                        RaceAsphaltWorld(p, w, fp, 40.0, albedo, saturate(albedo * 1.5), 0.5, 0.6, 0.3, 0.4, groundN, ground, groundSmooth);
                    else
                    {
                        float hg;
                        ground = RaceGrassTinted(w, RaceKeep(fp, 0.1) * RaceNear(p, 40.0), RaceKeep(fp, 1.2), albedo, hg);
                        groundSmooth = 0.1;
                    }
                    albedo = ground;
                    smoothness = groundSmooth;
                }

                float strength = _DetailStrength * (1.0 - _MapPaintDetailOff) * RaceNear(p, _DetailFar) * (onSet || _Ground > 0.5 ? 0.0 : 1.0);
                strength *= lerp(1.0, _FloorStrength, smoothstep(0.6, 0.85, n.y));
                float3 dx = ddx(input.positionMS), dy = ddy(input.positionMS);
                half3 d = half3(0.5, 1, 0.5);
                float3 lean = 0;
                float relief = MapDetailRelief(_DetailBump, _DetailTile) * strength;
                [branch] if (strength > 0.01)
                {
                    [branch] if (_DetailUV > 0.5) d = DetailAlong(input.uvLightmap.xy, p, n, relief, lean);
                    else d = Detail(input.positionMS, normalize(input.normalOS), dx, dy, relief, lean);
                }
                // G is a height now (joints, rivets, domes): only the deep part darkens, the rest is left to the bent normal
                half cavity = saturate(d.g * 1.5);
                albedo *= 1.0 + (d.r - 0.5) * 1.6 * strength;
                occlusion = lerp(1.0, cavity, strength);
                albedo *= lerp(1.0, cavity, strength * 0.6);
                smoothness = saturate(smoothness + (d.b - 0.5) * 0.6 * strength);

                // the object's axes in the world, without its scale; the map's own mips flatten the joints far off
                float4x4 m = GetObjectToWorldMatrix();
                float3 turned = _DetailUV > 0.5 ? lean : SafeNormalize(m._m00_m10_m20) * lean.x + SafeNormalize(m._m01_m11_m21) * lean.y + SafeNormalize(m._m02_m12_m22) * lean.z;
                float3 lit = onSet || _Ground > 0.5 ? groundN : normalize(n + turned - n * dot(turned, n));
                // a slow shade over the whole surface, so big flat walls are not one colour edge to edge
                float slow = MapFbm(p.xz * 0.04 + p.y * 0.06 + 1.7);
                albedo *= 1.0 + (slow - 0.5) * 2.0 * _Mottle * (1.0 - _MapPaintDetailOff);
                albedo = RaceGroundDust(p, n, albedo);
                [branch] if (_Runs > 0.0 && n.y < 0.5)
                    albedo *= RaceRuns(p, n, max(length(worldDx), length(worldDy)), _Runs);
                [branch] if (_Wet > 0.0 && n.y > 0.7)
                {
                    // water stands in the low places, its rim only damp
                    float low = MapFbm(p.xz * 0.11 + 21.0) + (MapFbm(p.xz * 0.6) - 0.5) * 0.25;
                    float damp = smoothstep(0.62 - _Wet * 0.3, 0.72 - _Wet * 0.3, low), pool = smoothstep(0.70 - _Wet * 0.3, 0.74 - _Wet * 0.3, low);
                    albedo *= 1.0 - 0.38 * damp;
                    smoothness = lerp(lerp(smoothness, 0.55, damp), 0.93, pool);
                    lit = normalize(lerp(lit, n, pool * 0.94));
                }

                // ruts only where its set is one that gives, or that has none (a pitch with its own picture)
                [branch] if (named < 7.5 && (named > -0.5 || _Ground < 0.5 || (_Ground > 1.5 && _Ground < 7.5)))
                    GroundPress(p, lit, albedo, smoothness, occlusion);

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = lit;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.fog;
                #if defined(LIGHTMAP_ON)
                    inputData.bakedGI = SampleLightmap(input.uvLightmap.zw, lit);
                #else
                    inputData.bakedGI = SampleSH(lit);
                #endif
                inputData.vertexLighting = VertexLighting(p, lit);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = occlusion;
                surface.alpha = 1;
                surface.emission = _EmissionColor.rgb + heat;
                half3 colour = RaceSunTone(UniversalFragmentPBR(inputData, surface).rgb, p, lit, inputData.shadowCoord)
                    + RaceRim(n, inputData.viewDirectionWS) * _Rim;
                colour = MixFog(colour, input.fog);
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
