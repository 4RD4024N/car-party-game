// the football pitches' soft floors, from the map's own picture (UV0, the whole pitch) and a tiling set laid over it by world metres:
// _Sand 0: mown turf. Blades are walked into along the eye's way (a few steps, near only), the mower's bands lean them away or toward
// _Sand 1: beach sand. Wind ripples that die out where it is trodden, grains, shells, a glitter toward the sun
// ruts of tyres and ball come from RaceLit (GroundPress.hlsl)
Shader "CarParty/Pitch Ground"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("The pitch, painted", 2D) = "white" {}
        [NoScaleOffset] _SetColour ("Set, colour", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _SetNormal ("Set, normal", 2D) = "bump" {}
        _SetMean ("The set's average colour", Color) = (0.32, 0.56, 0.25, 1)
        _SetTile ("Set, one tile (m)", Float) = 3
        _Sand ("Sand", Range(0, 1)) = 0
        _Band ("Mower's band (m)", Float) = 5.125
        _Lean ("How far bands lean the blades", Range(0, 1)) = 0.35
        _Deep ("Blades or ripples, high (m)", Float) = 0.035
        _DetailFar ("Blades and grains gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _SetMean;
            float _SetTile, _Sand, _Band, _Lean, _Deep, _DetailFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SetColour); SAMPLER(sampler_SetColour);
        TEXTURE2D(_SetNormal);

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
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
            #pragma multi_compile_fog

            // blades of grass from above: short strokes, each cell's turned its own way; height 0..1
            float Blades(float2 w, float2 lean)
            {
                float2 q = w + lean * 0.02;
                float a = MapNoise(float2(dot(q, float2(0.94, 0.34)) * 62.0, dot(q, float2(-0.34, 0.94)) * 15.0));
                float b = MapNoise(float2(dot(q, float2(0.71, -0.71)) * 15.0 + 9.0, dot(q, float2(0.71, 0.71)) * 55.0));
                float tuft = MapNoise(q * 5.5 + 3.0);
                return saturate(max(a, b * 0.92) * 0.78 + tuft * 0.3 - 0.06);
            }

            float Ripples(float2 w, float calm)
            {
                float2 bend = float2(MapNoise(w * 0.33), MapNoise(w * 0.33 + 17.0)) * 2.4;
                float phase = dot(w, float2(0.32, 0.95)) * 1.0 + bend.x + bend.y * 0.4;
                float r = frac(phase * 3.1);
                // a long windward side and a steep lee
                float wave = r < 0.72 ? r / 0.72 : (1.0 - r) / 0.28;
                return smoothstep(0.0, 1.0, wave) * calm;
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float fp = RaceFootprint(p), near = RaceNear(p, _DetailFar);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy).rgb;
                float2 dx = ddx(w) / _SetTile, dy = ddy(w) / _SetTile;
                float2 q = w;
                float smoothness, occlusion = 1.0;
                float3 v = (p - _WorldSpaceCameraPos) / max(distance(p, _WorldSpaceCameraPos), 1e-3);
                // along the pitch: the picture's own way, whatever way the map is turned
                float2 along = normalize(ddx(input.uv.x) * ddy(w) - ddy(input.uv.x) * ddx(w) + 1e-7);
                along = float2(along.y, -along.x);

                [branch] if (_Sand < 0.5)
                {
                    float fine = RaceKeep(fp, 0.045) * near;
                    float band = frac((input.uv.x - 0.5) * 96.0 / _Band * 0.5) < 0.5 ? 1.0 : -1.0;
                    float2 lean = along * band * _Lean;
                    float high = 0.5;
                    [branch] if (fine > 0.01)
                    {
                        // down the eye's way until a blade is met
                        float2 run = v.xz / max(-v.y, 0.35) * _Deep;
                        float at = 0.0;
                        [loop] for (int i = 0; i < 5; i++)
                        {
                            high = Blades(w + run * at, lean * (1.0 - at));
                            if (high >= 1.0 - at) break;
                            at += 0.2;
                        }
                        q = w + run * at * fine;
                        const float e = 0.006;
                        float2 slope = float2(Blades(q + float2(e, 0), lean), Blades(q + float2(0, e), lean)) - Blades(q, lean);
                        n = normalize(n - float3(slope.x, 0.0, slope.y) * 1.3 * fine);
                        occlusion = lerp(1.0, 0.45 + 0.55 * high, fine);
                        high = lerp(0.5, high, fine);
                    }
                    // blades leaning away show their lit length, toward the eye their shadowed tips
                    float sheen = dot(normalize(v.xz + 1e-5), along * band);
                    albedo *= 1.0 + sheen * 0.16 * saturate(1.0 + v.y);
                    n = normalize(n + float3(lean.x, 0.0, lean.y) * 0.28);
                    half3 set = SAMPLE_TEXTURE2D_GRAD(_SetColour, sampler_SetColour, q / _SetTile, dx, dy).rgb / max(_SetMean.rgb, 0.02);
                    albedo *= lerp(1.0, set, 0.85);
                    albedo *= lerp(half3(0.62, 0.66, 0.6), half3(1.28, 1.3, 1.1), high);
                    // older blades gone straw, clover in low cushions, a pale flower here and there
                    float patch = MapFbm(w * 0.23 + 8.0), straw = smoothstep(0.62, 0.9, MapNoise(q * 38.0 + 5.0)) * fine;
                    albedo = lerp(albedo, albedo * half3(1.35, 1.1, 0.62), straw * 0.45 + smoothstep(0.55, 0.8, patch) * 0.14);
                    float clover = smoothstep(0.6, 0.7, MapNoise(w * 0.8 + 41.0)) * smoothstep(0.5, 0.7, MapFbm(w * 0.1 + 3.0));
                    albedo = lerp(albedo, albedo * half3(0.72, 0.92, 0.74), clover * 0.8);
                    smoothness = 0.17 + 0.1 * high * fine;
                }
                else
                {
                    float trodden = smoothstep(0.35, 0.72, MapFbm(w * 0.16 + 2.0) + 0.25 * MapNoise(w * 0.7));
                    float calm = (1.0 - trodden) * RaceKeep(fp, 0.3) * RaceNear(p, _DetailFar * 1.8);
                    const float e = 0.03;
                    float lumps = trodden * RaceKeep(fp, 0.4);
                    #define SAND(u) (Ripples(u, calm) * 0.6 + MapNoise((u) * 3.3) * lumps * 0.9 + MapNoise((u) * 8.0 + 5.0) * lumps * 0.35)
                    float h = SAND(w);
                    float2 slope = (float2(SAND(w + float2(e, 0)), SAND(w + float2(0, e))) - h) / e;
                    n = normalize(n - float3(slope.x, 0.0, slope.y) * _Deep);
                    occlusion = lerp(1.0, 0.72 + 0.28 * saturate(h), max(calm, lumps));
                    half3 set = SAMPLE_TEXTURE2D_GRAD(_SetColour, sampler_SetColour, q / _SetTile, dx, dy).rgb / max(_SetMean.rgb, 0.02);
                    albedo *= lerp(1.0, set, 0.8) * (0.9 + 0.18 * saturate(h));
                    float fine = RaceKeep(fp, 0.02) * near;
                    float grain = MapNoise(w * 90.0);
                    albedo *= 1.0 + (grain - 0.5) * 0.34 * fine;
                    // broken shells and small stones, one in some cells
                    float2 cw = w * 3.4, id = floor(cw), r = MapHash22(id + 3.0);
                    float2 to = frac(cw) - 0.5 - (r - 0.5) * 0.6;
                    float size = 0.05 + 0.07 * r.x, d = length(to * float2(1.0, 1.0 + r.y)) - size, da = max(fwidth(d), 1e-3);
                    float shell = step(0.86, MapHash21(id + 7.0)) * saturate(0.5 - d / da) * RaceKeep(fp, 0.05) * near;
                    albedo = lerp(albedo, lerp(half3(0.80, 0.72, 0.62), half3(0.34, 0.27, 0.22), step(0.55, r.y)), shell);
                    smoothness = lerp(0.12, 0.35, shell);
                }
                float3 set_n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_SetNormal, sampler_SetColour, q / _SetTile, dx, dy));
                n = normalize(n + float3(set_n.x, 0.0, set_n.y) * 0.8 * RaceNear(p, _DetailFar * 2.0));

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, albedo, 0, (half)smoothness, (half)occlusion);
                [branch] if (_Sand > 0.5)
                {
                    // grains that happen to face between the sun and the eye
                    float2 cell = floor(w * 55.0);
                    float glint = step(0.992, MapHash21(cell)) * step(0.5, MapHash21(cell + floor(v.xz * 31.0))) * RaceKeep(fp, 0.018) * near;
                    Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                    colour += glint * sun.color * sun.shadowAttenuation * 0.55;
                }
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
