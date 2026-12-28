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
        _DetailTile ("Detail tile (m)", Float) = 2.5
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.5
        _FloorStrength ("On upward faces", Range(0, 1)) = 0.4
        _Mottle ("Slow shade", Range(0, 0.2)) = 0.05
        _DetailFar ("Detail gone by (m)", Float) = 70
        _DetailBump ("Joint depth (m)", Float) = 0.015
        [Enum(Detail map, 0, Race asphalt, 1, Race grass, 2, Earth, 3, Sand, 4, Gravel, 5, Rock, 6, Snow, 7, Concrete, 8)] _Ground ("Ground drawing", Float) = 0
        _GroundDrift ("Ground's dry and damp drifts", Range(0, 1)) = 1
        _GroundAmount ("Ground's texture set", Range(0, 1)) = 1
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
            float _Metallic, _Smoothness, _DetailTile, _DetailStrength, _FloorStrength, _Mottle, _DetailFar, _DetailBump, _Cull, _Ground, _GroundDrift, _GroundAmount;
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

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                half3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvLightmap.xy).rgb;
                half smoothness = _Smoothness;
                half occlusion = 1;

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
                    const float sets[8] = { MAPSET_ASPHALT, MAPSET_TURF, MAPSET_EARTH, MAPSET_SAND, MAPSET_GRAVEL, MAPSET_CLIFF, MAPSET_DUNE, MAPSET_CONCRETE };
                    float kind = named > -0.5 ? named : sets[clamp((int)(_Ground - 0.5), 0, 7)];
                    MapSet set = MapSetFade(MapSetAt(kind, p, worldDx, worldDy, n, distance(_WorldSpaceCameraPos, p)), _GroundAmount);
                    albedo = lerp(albedo, MapSetDrift(kind, p.xz + p.y * 0.6, albedo), _GroundDrift) * set.ratio;
                    smoothness = (kind > 6.5 ? 0.24 : 0.12) * set.gloss;
                    groundN = MapSetNormal(n, set.lean);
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
                [branch] if (strength > 0.01)
                    d = Detail(input.positionMS, normalize(input.normalOS), dx, dy, MapDetailRelief(_DetailBump, _DetailTile) * strength, lean);
                // G is a height now (joints, rivets, domes): only the deep part darkens, the rest is left to the bent normal
                half cavity = saturate(d.g * 1.5);
                albedo *= 1.0 + (d.r - 0.5) * 1.6 * strength;
                occlusion = lerp(1.0, cavity, strength);
                albedo *= lerp(1.0, cavity, strength * 0.6);
                smoothness = saturate(smoothness + (d.b - 0.5) * 0.6 * strength);

                // the object's axes in the world, without its scale; the map's own mips flatten the joints far off
                float4x4 m = GetObjectToWorldMatrix();
                float3 turned = SafeNormalize(m._m00_m10_m20) * lean.x + SafeNormalize(m._m01_m11_m21) * lean.y + SafeNormalize(m._m02_m12_m22) * lean.z;
                float3 lit = onSet || _Ground > 0.5 ? groundN : normalize(n + turned - n * dot(turned, n));
                // a slow shade over the whole surface, so big flat walls are not one colour edge to edge
                float slow = MapFbm(p.xz * 0.04 + p.y * 0.06 + 1.7);
                albedo *= 1.0 + (slow - 0.5) * 2.0 * _Mottle * (1.0 - _MapPaintDetailOff);
                albedo = RaceGroundDust(p, n, albedo);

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
                surface.emission = _EmissionColor.rgb;
                half3 colour = RaceSunTone(UniversalFragmentPBR(inputData, surface).rgb, p, lit, inputData.shadowCoord)
                    + RaceRim(n, inputData.viewDirectionWS);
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
