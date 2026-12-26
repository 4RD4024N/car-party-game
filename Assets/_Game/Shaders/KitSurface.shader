// what the trackside kit is built of, drawn from metres (UV0: along the piece and up or across it), so a part of any length
// needs no texture: boards with grain and nails, corrugated sheet, dressed stone in courses, or cloth in stripes. Every line is as
// wide as it covers of a pixel and turns into its own mean far off, so nothing flickers. _SCALLOP: cloth cut in rounds along its
// lower edge where UV1.x is 1 (awnings)
Shader "CarParty/Kit Surface"
{
    Properties
    {
        [Enum(Boards, 0, Sheet, 1, Stone, 2, Cloth, 3)] _Kind ("Made of", Float) = 0
        _BaseColor ("Colour", Color) = (0.5, 0.34, 0.2, 1)
        _Second ("Second colour (stripes, joints)", Color) = (0.36, 0.23, 0.13, 1)
        _Size ("Board, rib, course or stripe (m)", Range(0.05, 2)) = 0.16
        _Length ("Board or stone length (m)", Range(0.2, 6)) = 2.4
        _Vary ("How much pieces differ", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.15
        _Metallic ("Metal", Range(0, 1)) = 0
        _Glow ("Light through cloth", Range(0, 1)) = 0
        [Toggle(_SCALLOP)] _Scallop ("Scalloped lower edge", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Second;
            float _Kind, _Size, _Length, _Vary, _Smoothness, _Metallic, _Glow;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"

        void KitCut(RaceVaryings input)
        {
            #ifdef _SCALLOP
                float x = (frac(input.uv.x / _Size) - 0.5) * 2.0;
                clip(input.uv.z > 0.5 ? input.uv.y - 0.16 * (1.0 - sqrt(saturate(1.0 - x * x * 0.96))) : 1.0);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma shader_feature_local _SCALLOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                KitCut(input);
                float2 m = input.uv.xy;
                float3 p = input.positionWS, n = normalize(input.normalWS);
                float fp = RaceFootprint(p);
                float near = RaceNear(p, 40.0);
                float fine = RaceKeep(fp, 0.02) * near, small = RaceKeep(fp, 0.05);
                float3 along = normalize(cross(float3(0, 1, 0), n) + float3(1e-4, 0, 0));
                float3 up = cross(n, along);
                float3 albedo = _BaseColor.rgb;
                float smoothness = _Smoothness, occlusion = 1.0;
                float slow = MapNoise(p.xz * 0.31 + p.y * 0.4);

                if (_Kind < 0.5)
                {
                    float board = floor(m.y / _Size + 1e-3), y = (m.y / _Size - board) * _Size;
                    float shift = MapHash21(float2(board, 3.1)) * _Length;
                    float piece = floor((m.x + shift) / _Length), x = frac((m.x + shift) / _Length) * _Length;
                    float2 id = float2(board, piece);
                    float key = MapHash21(id + 0.7);
                    float keep = RaceKeep(fp, _Size);
                    albedo = lerp(albedo, _Second.rgb, lerp(0.35, key, keep) * _Vary);
                    // grain runs with the board and bends round a knot now and then
                    float wave = MapNoise(float2(m.x * 1.1, board * 5.0)) * 0.05;
                    float grain = MapNoise(float2(m.x * 1.6 + key * 9.0, (y + wave) * 60.0));
                    float rings = MapNoise(float2(m.x * 0.7 + key * 31.0, (y + wave) * 22.0));
                    albedo *= 1.0 + ((rings - 0.5) * 0.3 * small + (grain - 0.5) * 0.22 * fine);
                    float edge = min(y, _Size - y), seam = RaceBox(edge, -1.0, 0.005, fp) * keep;
                    float end = RaceBox(min(x, _Length - x), -1.0, 0.004, fp) * small;
                    float2 nail = float2(min(x, _Length - x) - 0.05, abs(y - _Size * 0.5) - _Size * 0.25);
                    float head = saturate((0.007 - length(nail)) / max(fp, 0.001) + 0.5) * fine;
                    float dark = max(max(seam, end) * 0.7, head * 0.6);
                    albedo *= 1.0 - dark;
                    occlusion = 1.0 - 0.6 * dark;
                    n = normalize(n + up * (smoothstep(0.02, 0.0, _Size - y) - smoothstep(0.02, 0.0, y)) * 0.5 * small);
                }
                else if (_Kind < 1.5)
                {
                    // ribs run up the sheet; laps between the sheets
                    float w = m.x / _Size * TWO_PI, keep = RaceKeep(fp, _Size);
                    n = normalize(n + along * cos(w) * 0.55 * keep);
                    occlusion = lerp(0.9, 0.82 + 0.18 * sin(w), keep);
                    float sheet = floor(m.x / _Length);
                    float x = frac(m.x / _Length) * _Length;
                    albedo = lerp(albedo, _Second.rgb, MapHash21(float2(sheet, 5.0)) * _Vary * 0.6);
                    albedo *= 1.0 - 0.45 * RaceBox(x, 0.0, 0.012, fp) * small;
                    float2 screw = float2((frac(m.x / _Size - 0.25) - 0.5) * _Size, (frac(m.y / 0.9) - 0.5) * 0.9);
                    albedo *= 1.0 - 0.5 * saturate((0.012 - length(screw)) / max(fp, 0.001) + 0.5) * fine;
                    albedo *= 0.95 + 0.1 * slow;
                }
                else if (_Kind < 2.5)
                {
                    float course = floor(m.y / _Size + 1e-3), y = (m.y / _Size - course) * _Size;
                    float shift = (fmod(abs(course), 2.0) * 0.5 + (MapHash21(float2(course, 8.0)) - 0.5) * 0.3) * _Length;
                    float block = floor((m.x + shift) / _Length), x = frac((m.x + shift) / _Length) * _Length;
                    float key = MapHash21(float2(course, block) + 1.9);
                    float keep = RaceKeep(fp, _Size);
                    albedo *= lerp(1.0, 0.86 + 0.28 * key, keep * _Vary);
                    float chisel = MapNoise(m * 26.0 + key * 13.0), dent = MapNoise(m * 5.0 + key * 7.0);
                    albedo *= 1.0 + (chisel - 0.5) * 0.14 * fine + (dent - 0.5) * 0.16 * small;
                    float edge = min(min(y, _Size - y), min(x, _Length - x));
                    float joint = RaceBox(edge + (dent - 0.5) * 0.008, -1.0, 0.009, fp) * keep;
                    albedo = lerp(albedo, _Second.rgb, joint);
                    occlusion = 1.0 - 0.4 * joint;
                    // pillowed a little at the edges
                    float round_ = 0.035;
                    n = normalize(n + (up * (smoothstep(round_, 0.0, _Size - y) - smoothstep(round_, 0.0, y))
                        + along * (smoothstep(round_, 0.0, _Length - x) - smoothstep(round_, 0.0, x))) * 0.45 * keep);
                }
                else
                {
                    float w = fwidth(m.x) / (_Size * 2.0);
                    albedo = lerp(albedo, _Second.rgb, RaceStripe(m.x / (_Size * 2.0), w) * step(0.01, _Vary));
                    float weave = MapNoise(m * float2(70.0, 70.0));
                    albedo *= (0.94 + 0.12 * slow) * (1.0 + (weave - 0.5) * 0.08 * fine);
                    float fold = MapNoise(float2(m.x * 1.7, m.y * 0.35));
                    n = normalize(n + along * (fold - 0.5) * 0.25);
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, (half)_Metallic, (half)smoothness, (half)occlusion);
                // cloth lets the sun through to its shady side
                if (_Glow > 0.001)
                {
                    Light sun = GetMainLight();
                    colour += albedo * sun.color * saturate(-dot(n, sun.direction)) * _Glow * 0.35;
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
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma shader_feature_local _SCALLOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            half Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                KitCut(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma shader_feature_local _SCALLOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                KitCut(input);
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
