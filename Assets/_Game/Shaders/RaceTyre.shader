// tyres stacked flat into walls (TrackGen's TyreStacks: its comment says what the UVs carry). The mesh is a few rings; the
// tread and its grooves, the pinch between two tyres, sidewall ribs and lettering, the hole, dust and paint worn off where
// cars rub are drawn here, so a wall reads as tyres near and the same wall as one flat strip far off
Shader "CarParty/Race Tyre"
{
    Properties
    {
        _Rubber ("Rubber", Color) = (0.12, 0.12, 0.13, 1)
        _Red ("Red paint", Color) = (0.69, 0.11, 0.08, 1)
        _White ("White paint", Color) = (0.8, 0.79, 0.76, 1)
        _Yellow ("Yellow paint", Color) = (0.86, 0.62, 0.1, 1)
        _Wear ("Paint worn off", Range(0, 1)) = 0.4
        _Dust ("Dust", Range(0, 1)) = 0.3
        _DustColor ("Dust colour", Color) = (0.42, 0.38, 0.32, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.24
        _DetailFar ("Fine detail gone by (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Rubber, _Red, _White, _Yellow, _DustColor;
            float _Wear, _Dust, _Smoothness, _DetailFar;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #define CARPARTY_RACE_SOFT_RIM
        #define RACE_HARD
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

            #define TYRE_RADIUS 0.34

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.035) * near;
                float tyreKeep = RaceKeep(fp, 0.24);
                float stackKeep = RaceKeep(fp, 0.62);

                float2 uv = input.uv.xy;
                float kind = input.uv.z;
                float paint = round(input.uv.w);
                float stack = floor(uv.x), around = frac(uv.x);

                // where the wall runs, for bending a strip's face round each stack
                float3 px = ddx(p), py = ddy(p);
                float3 along = cross(py, n) * ddx(uv.x) + cross(n, px) * ddy(uv.x);
                along = along / max(length(along), 1e-6);

                float occlusion = 1.0, groove = 0.0, rub = 0.0, shoulder = 0.0, hole = 0.0, letters = 0.0, gap = 0.0;
                float tyre;

                if (kind > -0.5 || kind < -2.5)
                {
                    // ---- the top tyre's sidewall
                    float r = kind;
                    float3 outward = 0;
                    if (kind < -2.5)
                    {
                        float row = floor(max(uv.y - 0.1, 0.0) / 1.8);
                        float x = uv.x - 0.5 * fmod(row, 2.0);
                        stack = floor(x) + row * 37.0;
                        float2 c = float2((frac(x) - 0.5) * 1.95, uv.y - 1.0 - row * 1.8);
                        r = length(c);
                        around = atan2(c.y, c.x) / TWO_PI + 0.5;
                        gap = smoothstep(0.96, 1.06, r);
                        r = lerp(0.8, r, stackKeep);
                        gap = lerp(0.12, gap, stackKeep);
                    }
                    tyre = 97.0;
                    hole = 1.0 - smoothstep(0.5, 0.56, r);
                    float metres = RaceKeep(fp, 0.05) * near;
                    float rib = RaceBox(abs(r - 0.64), -1.0, 0.012, fp / TYRE_RADIUS) + RaceBox(abs(r - 0.9), -1.0, 0.012, fp / TYRE_RADIUS);
                    groove = saturate(rib) * metres;
                    // raised lettering: two words of blocks round the wall
                    float letter = around * 46.0;
                    float word = step(0.12, frac(around * 2.0 + stack * 0.37)) * step(frac(around * 2.0 + stack * 0.37), 0.62);
                    float shape = step(0.3, MapHash21(float2(floor(letter * 2.0), floor(r * 34.0)) + stack * 3.1));
                    letters = word * step(0.2, frac(letter)) * shape * RaceBox(r, 0.7, 0.82, fp / TYRE_RADIUS) * metres;
                    rub = 0.35;
                    shoulder = smoothstep(0.86, 1.0, r);
                    occlusion = 1.0 - 0.92 * hole - 0.75 * gap;
                    occlusion *= 1.0 - 0.35 * (1.0 - smoothstep(0.56, 0.66, r)) * (1.0 - hole);
                }
                else
                {
                    // ---- the tread side, up to the pinch above and below
                    float y = max(uv.y - 1e-3, 0.0);
                    tyre = floor(y);
                    float e = (frac(y) - 0.5) * 2.0;
                    if (kind < -1.5)
                    {
                        // a flat strip far off: each stack's round face
                        float s = (around - 0.5) * 2.0;
                        float bend = stackKeep;
                        n = normalize(n * sqrt(max(1.0 - s * s * 0.92 * bend, 0.05)) + along * s * 0.95 * bend);
                        gap = lerp(0.14, smoothstep(0.84, 1.0, abs(s)), stackKeep);
                        occlusion *= 1.0 - 0.85 * gap;
                        around = asin(clamp(s, -1.0, 1.0)) / TWO_PI + 0.5;
                    }
                    float3 level = normalize(float3(n.x, 0.0, n.z) + float3(1e-5, 0, 0));
                    n = normalize(level + float3(0, 1, 0) * e * (0.25 + 1.1 * e * e) * tyreKeep);
                    float pinch = smoothstep(0.62, 1.0, abs(e));
                    occlusion *= lerp(0.8, 1.0 - 0.88 * pinch * pinch, tyreKeep);
                    shoulder = smoothstep(0.5, 0.62, abs(e));

                    // tread: ribs run round the tyre, blocks cut across them, each rib a little on from the last
                    float w = max(fp / 0.13, 0.01);
                    float lanes = RaceBox(abs(abs(e) - 0.17), -1.0, 0.035, w) + RaceBox(abs(abs(e) - 0.52), -1.0, 0.03, w);
                    float lane = floor((e + 0.52) / 0.345);
                    float blocks = around * 44.0 + lane * 0.43 + e * 0.8;
                    float cut = RaceBox(abs(frac(blocks) - 0.5), -1.0, 0.1, max(fp * 44.0 / (TWO_PI * TYRE_RADIUS), 0.01)) * (1.0 - shoulder);
                    float slots = RaceBox(abs(frac(around * 44.0) - 0.5), -1.0, 0.07, max(fp * 44.0 / (TWO_PI * TYRE_RADIUS), 0.01))
                        * shoulder * step(abs(e), 0.8) * 0.7;
                    groove = saturate(max(lanes, max(cut, slots))) * fine;
                    rub = 1.0 - shoulder;
                }

                // ---- rubber, no two tyres the same age
                float key = MapHash21(float2(stack, tyre) + 3.7);
                float2 at = float2(stack * 5.3 + around * 4.0, uv.y * 1.0 + tyre * 2.1);
                float blot = MapNoise(float2(around * 9.0 + key * 40.0, uv.y * 3.0 + stack));
                float grain = lerp(0.5, MapNoise(at * 23.0), fine);
                half3 albedo = _Rubber.rgb * (0.75 + 0.45 * key) * (0.85 + 0.3 * blot);
                // ozone and sun grey the sidewalls
                albedo = lerp(albedo, albedo * 1.35 + 0.012, (1.0 - rub) * 0.6);
                float smoothness = _Smoothness * (0.8 + 0.5 * key) * (0.8 + 0.4 * grain);

                // ---- paint: thin in the grooves, gone in scuffs where cars and the next tyre rub
                float colour = paint > 3.5 ? (fmod(tyre, 2.0) > 0.5 ? 2.0 : 0.0) : paint;
                if (colour > 0.5)
                {
                    half3 dye = colour < 1.5 ? _Red.rgb : colour < 2.5 ? _White.rgb : _Yellow.rgb;
                    float scuff = MapNoise(float2(around * 8.0 + key * 31.0, uv.y * 1.3 + key * 9.0)) * 0.72 + lerp(0.5, MapNoise(float2(around * 42.0, uv.y * 6.0) + key * 17.0), fine) * 0.28;
                    float worn = smoothstep(0.64, 0.8, scuff + (key - 0.5) * 0.14 + (_Wear - 0.5) * 0.3) * 0.85;
                    float cover = (1.0 - worn * lerp(0.5, 1.0, tyreKeep)) * (1.0 - 0.2 * groove) * (1.0 - hole) * (1.0 - gap);
                    dye *= (0.88 + 0.2 * blot) * lerp(0.94, 1.04, key);
                    albedo = lerp(albedo, dye, cover);
                    smoothness = lerp(smoothness, 0.34, cover);
                }
                albedo *= 1.0 + 0.5 * letters;
                // a painted tread is filled in: its grooves show as shade, not as ink
                albedo *= 1.0 - (colour > 0.5 ? 0.4 : 0.72) * groove;
                occlusion *= 1.0 - 0.35 * groove;

                // ---- dust lies on what faces up and in the grooves
                float lie = saturate(n.y * 0.9 + 0.12) * (0.55 + 0.45 * blot) * _Dust;
                albedo = lerp(albedo, _DustColor.rgb, saturate(lie + groove * 0.08) * (1.0 - hole));
                smoothness *= 1.0 - 0.6 * lie;

                // the pinch and the hole hide from the lamp as well as from the sky
                albedo *= lerp(0.25, 1.0, occlusion);
                half3 lit = RaceLit(p, input.positionCS, input.pivotFog.w, n, albedo, 0, (half)smoothness, (half)occlusion);
                return half4(lit, 1);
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
