// The minefields' ground (PartyMine.py, MineCourse): a crust of turf, sand or snow, what lies under it where it was churned, stones, and what a blast
// throws up. Patterns are the ground sets (MapSets.hlsl); the clods, the standing water and the soot are drawn here. Ruts by GroundPress.
// uv0: x churned, y stones. uv1: x how deep in a hole a mine dug, y water, z earth thrown out round it, w 1 - soot. The far land has a uv1 of two zeros, read as 0 0 0 1: untouched
Shader "CarParty/Mine Ground"
{
    Properties
    {
        [MainColor] _BaseColor ("Crust", Color) = (0.42, 0.38, 0.28, 1)
        _Under ("Under it, churned", Color) = (0.30, 0.24, 0.18, 1)
        _Deep ("Deep down", Color) = (0.18, 0.14, 0.11, 1)
        _Stone ("Stones and steep faces", Color) = (0.48, 0.46, 0.42, 1)
        _Pool ("Standing water", Color) = (0.12, 0.10, 0.08, 1)
        [Enum(Turf, 0, Earth, 1, Sand, 2, Dune, 3, Gravel, 4, Cliff, 5)] _CrustSet ("Crust's set", Float) = 1
        [Enum(Turf, 0, Earth, 1, Sand, 2, Dune, 3, Gravel, 4, Cliff, 5)] _UnderSet ("Churned set", Float) = 1
        [Enum(Turf, 0, Earth, 1, Sand, 2, Dune, 3, Gravel, 4, Cliff, 5)] _StoneSet ("Stone set", Float) = 4
        _Clods ("Clods", Range(0, 1.5)) = 0.8
        _Damp ("Damp of what is churned", Range(0, 1)) = 0.3
        _Steep ("Steep faces show stone", Range(0, 1)) = 0.5
        _Ripples ("Wind ripples in the crust", Range(0, 1)) = 0
        _Glint ("Snow glint", Range(0, 1)) = 0
        _Ice ("Standing water is frozen", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Under, _Deep, _Stone, _Pool;
            float _CrustSet, _UnderSet, _StoneSet, _Clods, _Damp, _Steep, _Ripples, _Glint, _Ice;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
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
                float4 blast : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;  // w: fog
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 blast : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS.xyz);
                o.positionWS.w = ComputeFogFactor(o.positionCS.z);
                o.uv = input.uv;
                o.blast = float4(input.blast.xyz, 1.0 - input.blast.w);
                return o;
            }

            // lumps the size of a spade's throw and the cracks between them, 0..1
            float Clods(float2 w)
            {
                float2 bent = w + (MapNoise(w * 0.7) - 0.5) * 0.9;
                float lumps = 1.0 - abs(MapNoise(bent * 1.55) * 2.0 - 1.0), small = 1.0 - abs(MapNoise(bent * 3.9 + 7.7) * 2.0 - 1.0);
                return saturate(1.0 - lumps * 0.62 - small * 0.34);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = input.positionWS.xyz;
                float3 n = normalize(input.normalWS);
                float3 dx = ddx(p), dy = ddy(p);
                float away = distance(_WorldSpaceCameraPos, p), fp = RaceFootprint(p);
                float broad = MapFbm(p.xz * 0.09 + 3.1), mid = MapFbm(p.xz * 0.42), fine = MapNoise(p.xz * 2.3 + 5.0);
                float ragged = (broad - 0.5) * 0.55 + (mid - 0.5) * 0.5 + (fine - 0.5) * 0.22 * RaceKeep(fp, 0.5);
                float4 blast = input.blast;

                // how much of each lies open
                float open = smoothstep(0.36, 0.60, input.uv.x + ragged + blast.x * 1.4 + blast.z * 0.9);
                float stony = smoothstep(0.42, 0.62, input.uv.y + ragged * 0.9 + saturate((0.80 - n.y) * 4.0) * _Steep) * (1.0 - saturate(blast.z));

                half3 albedo = 0;
                float smoothness = 0;
                float3 lean = 0;
                float sets = step(0.5, _MapSetsOn);
                float crust = (1.0 - open) * (1.0 - stony), under = open * (1.0 - stony);
                MapSet plain;
                plain.ratio = 1; plain.gloss = 1; plain.lean = 0;
                float clod = 0.5;
                [branch] if (crust > 0.004)
                {
                    MapSet set = plain;
                    [branch] if (sets > 0.5) set = MapSetAt(_CrustSet, p, dx, dy, n, away);
                    albedo += MapSetDrift(_CrustSet, p.xz, _BaseColor.rgb) * (0.90 + 0.22 * mid) * set.ratio * crust;
                    smoothness += 0.14 * set.gloss * crust;
                    // snow lies softer than the sand whose set it wears
                    lean += set.lean * crust * (_Glint > 0.0 ? 0.45 : 1.0);
                    [branch] if (_Ripples > 0.0)
                    {
                        // across the wind, uneven, gone where the ground is steep
                        float2 w = p.xz + (float2(mid, broad) - 0.5) * 3.2;
                        float phase = dot(w, float2(0.86, 0.51)) * 9.5, keep = RaceKeep(fp, 0.5) * _Ripples * smoothstep(0.35, 0.65, broad + 0.1) * smoothstep(0.85, 0.96, n.y);
                        lean += float3(0.86, 0.0, 0.51) * cos(phase) * 0.20 * keep * crust;
                        albedo *= 1.0 + sin(phase + 0.9) * 0.05 * keep * crust;
                    }
                }
                [branch] if (under > 0.004)
                {
                    MapSet set = plain;
                    [branch] if (sets > 0.5) set = MapSetAt(_UnderSet, p, dx, dy, n, away);
                    half3 earth = lerp(_Under.rgb, _Deep.rgb, saturate(smoothstep(0.12, 0.75, blast.x) * 0.85 + (1.0 - mid) * 0.35 * (1.0 - blast.z)));
                    float near = RaceKeep(fp, 0.45) * _Clods;
                    [branch] if (near > 0.01)
                    {
                        const float e = 0.09;
                        float h = Clods(p.xz), hx = Clods(p.xz + float2(e, 0)), hz = Clods(p.xz + float2(0, e));
                        clod = h;
                        lean -= float3(hx - h, 0.0, hz - h) * (0.085 / e) * near * under * 1.6;
                        earth *= lerp(1.0, lerp(0.58, 1.18, smoothstep(0.05, 0.55, h)), near);
                    }
                    albedo += MapSetDrift(_UnderSet, p.xz, earth) * set.ratio * under;
                    smoothness += lerp(0.12, 0.42, _Damp * (0.55 + 0.45 * mid)) * set.gloss * under;
                    lean += set.lean * under;
                }
                [branch] if (stony > 0.004)
                {
                    MapSet set = plain;
                    [branch] if (sets > 0.5) set = MapSetAt(n.y < 0.72 ? MAPSET_CLIFF : _StoneSet, p, dx, dy, n, away);
                    albedo += MapSetDrift(_StoneSet, p.xz, _Stone.rgb) * set.ratio * stony;
                    smoothness += 0.18 * set.gloss * stony;
                    lean += set.lean * stony;
                }
                float3 lit = MapSetNormal(n, lean);

                // soot: thick in the hole, thrown out in tongues round it
                float soot = saturate(blast.w * (0.75 + 0.7 * mid) + (fine - 0.5) * 0.25 * blast.w);
                albedo *= 1.0 - 0.72 * soot;
                smoothness *= 1.0 - 0.6 * soot;

                // water in the low places, its rim dark and damp
                float occlusion = 1.0;
                [branch] if (blast.y > 0.01)
                {
                    float level = blast.y + (mid - 0.5) * 0.30 + (broad - 0.5) * 0.18;
                    float damp = smoothstep(0.28, 0.48, level), pool = smoothstep(0.545, 0.565 + fp * 0.1, level) * smoothstep(0.86, 0.94, n.y);
                    albedo *= 1.0 - 0.42 * damp;
                    smoothness = lerp(smoothness, 0.58, damp * 0.8);
                    half3 sheet = _Pool.rgb;
                    float gloss = 0.93;
                    [branch] if (_Ice > 0.0)
                    {
                        // frozen in plates: pale cracks between them, darker where it is clear, snow blown over it
                        float2 bent = p.xz + (float2(mid, fine) - 0.5) * 1.6;
                        float crack = min(abs(MapNoise(bent * 0.23 + 11.0) - 0.5), abs(MapNoise(bent * 0.31 + 41.0) - 0.5) * 1.3);
                        float thin = saturate(1.0 - crack / (0.010 + fp * 0.06)) * RaceKeep(fp, 1.2);
                        sheet *= lerp(0.62, 1.12, smoothstep(0.30, 0.72, broad));
                        sheet = lerp(sheet, half3(0.80, 0.88, 0.92), 0.55 * thin);
                        float drift = smoothstep(0.50, 0.72, mid + (broad - 0.5) * 0.7);
                        sheet = lerp(sheet, _BaseColor.rgb * 0.95, drift * 0.9);
                        gloss = lerp(0.80, 0.25, max(drift, thin * 0.5));
                    }
                    albedo = lerp(albedo, sheet, pool * (_Ice > 0.0 ? 1.0 : 0.85));
                    smoothness = lerp(smoothness, gloss, pool);
                    lit = normalize(lerp(lit, float3((fine - 0.5) * 0.02, 1.0, (mid - 0.5) * 0.02), pool));
                }
                else occlusion = lerp(1.0, 0.72 + 0.28 * smoothstep(0.0, 0.4, clod), under * RaceKeep(fp, 0.45));

                GroundPress(p, lit, albedo, smoothness, occlusion);

                [branch] if (_Glint > 0.0 && away < 26.0)
                {
                    float2 cell = floor(p.xz * 46.0);
                    float spark = step(0.9975, MapHash21(cell)) * saturate(1.0 - away / 26.0) * crust;
                    albedo += spark * _Glint * 1.6;
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = lit;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.positionWS.w;
                inputData.bakedGI = SampleSH(lit);
                inputData.vertexLighting = VertexLighting(p, lit);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = saturate(smoothness);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = occlusion;
                surface.alpha = 1;
                half3 colour = RaceSunTone(UniversalFragmentPBR(inputData, surface).rgb, p, lit, inputData.shadowCoord);
                return half4(MixFog(colour, input.positionWS.w), 1);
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
    }
    FallBack Off
}
