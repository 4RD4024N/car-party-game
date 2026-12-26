// houses, trees and street furniture of the traffic maps on the palette sheet; the palette's colour says what a face is made of
// _Style 0 things and trees, 1 suburban houses (shingles, siding, brick, panes), 2 old Istanbul houses (round tiles, boards, plaster, cut stone, panes)
Shader "CarParty/Map Town"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Style ("0 things, 1 suburb, 2 Istanbul, 3 far skyline", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Style;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS), v = GetWorldSpaceNormalizeViewDir(p);
                half3 own = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uvFog.xy, 0).rgb * _BaseColor.rgb;
                half3 s = sqrt(max(own, 0.0));
                half light = dot(s, half3(0.3, 0.59, 0.11)), top = max(s.r, max(s.g, s.b)), low = min(s.r, min(s.g, s.b)), sat = (top - low) / max(top, 0.01);
                bool green = s.g > max(s.r, s.b) * 1.06 && sat > 0.2;
                // metres along the face and up it
                float3 tu, tv;
                SpleefTangents(n, tu, tv);
                float2 f = float2(dot(p, tu), dot(p, tv));
                float px = max(length(ddx(p)), length(ddy(p)));
                float close_ = 1.0 - smoothstep(0.02, 0.08, px), mid = 1.0 - smoothstep(0.06, 0.3, px);
                bool wall = abs(n.y) < 0.2, slope = n.y > 0.2 && n.y < 0.985;
                half3 colour = own, glow = 0.0;
                float height = 0.0, smoothness = 0.15;
                if (green && _Style < 1.5)
                {
                    // leaves in clumps, lighter where they look up
                    float clump = MapNoise(p.xz * 1.1 + p.y * 0.9) * 0.5 + MapNoise(float2(p.x + p.z, p.y * 1.3) * 2.7) * 0.5;
                    colour *= lerp(1.0, 0.66 + 0.68 * clump, 1.0 - smoothstep(0.3, 1.6, px)) * lerp(0.86, 1.1, saturate(n.y * 0.5 + 0.5));
                    height = clump * 0.12 * mid;
                    smoothness = 0.05;
                }
                else if (_Style > 2.5)
                {
                    // the far skyline: domes, towers and hills in the day's own blue air, paler where the model is
                    colour = lerp(half3(0.16, 0.27, 0.36), half3(0.5, 0.55, 0.56), smoothstep(0.25, 0.62, light));
                }
                else if (_Style < 0.5) colour *= lerp(0.95, 1.05, MapFbm(f * 0.8));
                else if (wall && s.b > s.r * 1.2 && light < 0.42)
                {
                    // a pane: the sky in it, a curtain behind some
                    float3 r = reflect(-v, n);
                    float fresnel = 0.12 + 0.88 * pow(1.0 - saturate(dot(n, v)), 4.0);
                    half3 sky = lerp(half3(0.2, 0.22, 0.22), unity_FogColor.rgb * 0.9, smoothstep(-0.05, 0.35, r.y + 0.15 * (MapNoise(f * 0.7) - 0.5)));
                    colour = own * 0.5;
                    glow = sky * fresnel * 0.75;
                    smoothness = 0.75;
                }
                else if (slope && !green && (_Style < 1.5 ? light < 0.42 : sat > 0.35))
                {
                    if (_Style < 1.5)
                    {
                        // shingles: each row lies over the next one down
                        float2 q = f / float2(0.5, 0.3);
                        q.x += 0.5 * fmod(abs(floor(q.y)), 2.0);
                        float up = frac(q.y), tab = MapHash21(floor(q));
                        float cut = 1.0 - smoothstep(0.02, 0.02 + max(px * 2.0, 0.02), 0.5 - abs(frac(q.x) - 0.5));
                        colour *= lerp(1.0, lerp(0.8, 1.22, tab), mid) * lerp(1.0, 0.62, max(smoothstep(0.86, 1.0, up), cut * 0.7) * mid);
                        height = (1.0 - up) * 0.02 * mid;
                    }
                    else
                    {
                        // round tiles in columns
                        float2 q = f / float2(0.34, 0.46);
                        float bow = abs(sin(q.x * PI)), up = frac(q.y), tile = MapHash21(floor(q));
                        colour *= lerp(1.0, lerp(0.82, 1.18, tile), mid) * lerp(1.0, 0.55 + 0.55 * bow, mid) * lerp(1.0, 0.72, smoothstep(0.82, 1.0, up) * mid);
                        height = (bow * 0.06 + (1.0 - up) * 0.025) * mid;
                    }
                    colour *= lerp(0.92, 1.08, MapFbm(f * 0.5));
                }
                else if (wall && s.r > s.b * 1.5 && s.r > s.g * 1.3 && s.r > 0.5 && _Style < 1.5)
                {
                    float2 q = f / float2(0.42, 0.14);
                    q.x += 0.5 * fmod(abs(floor(q.y)), 2.0);
                    float2 e = (0.5 - abs(frac(q) - 0.5)) * float2(0.42, 0.14);
                    float joint = 1.0 - smoothstep(0.008, 0.012 + max(px, 0.006), min(e.x, e.y));
                    colour *= lerp(1.0, lerp(0.8, 1.18, MapHash21(floor(q))), mid);
                    colour = lerp(colour, half3(0.55, 0.47, 0.4), joint * 0.6 * mid);
                    height = -joint * 0.01 * close_;
                }
                else if (wall && (_Style < 1.5 ? light > 0.55 : (sat > 0.3 && light < 0.62)))
                {
                    // boards, one over the next: a line of shade under each
                    float each = _Style < 1.5 ? 0.24 : 0.28, up = frac(f.y / each), board = MapHash21(float2(floor(f.y / each), floor(f.x / 3.6 + 0.37 * fmod(abs(floor(f.y / each)), 3.0))));
                    float shade = smoothstep(0.84, 0.97, up);
                    colour *= lerp(1.0, lerp(0.94, 1.05, board), mid) * lerp(1.0, 0.68, shade * mid);
                    if (_Style > 1.5) colour *= lerp(1.0, 0.86 + 0.28 * MapNoise(f * float2(1.4, 21.0)), close_);
                    height = (1.0 - up) * 0.02 * mid;
                }
                else if (wall && _Style > 1.5 && light < 0.76)
                {
                    // cut stone
                    float2 q = f / float2(0.95, 0.42);
                    q.x += 0.5 * fmod(abs(floor(q.y)), 2.0) + 0.23 * MapHash21(float2(floor(q.y), 4.0));
                    float2 e = (0.5 - abs(frac(q) - 0.5)) * float2(0.95, 0.42);
                    float joint = 1.0 - smoothstep(0.015, 0.03 + px, min(e.x, e.y));
                    colour *= lerp(1.0, lerp(0.84, 1.14, MapHash21(floor(q))), mid) * lerp(1.0, 0.6, joint * mid) * lerp(1.0, 0.9 + 0.2 * MapNoise(f * 6.0), close_);
                    height = -joint * 0.02 * mid;
                }
                else
                {
                    // plaster and painted trim
                    colour *= lerp(0.93, 1.05, MapFbm(f * 0.45)) * lerp(1.0, 0.96 + 0.08 * MapNoise(f * 9.0), close_);
                }
                n = SpleefBump(n, p, height, 1.0);
                return half4(SpleefLit(input, n, v, colour, 0.0, smoothness, 1.0, glow), 1);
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
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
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
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
