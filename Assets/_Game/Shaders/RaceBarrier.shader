// the countryside race tracks' walls. Concrete: world-projected mottled cast concrete, rain streaks, moss and grime on the tops.
// Metal on: galvanised armco with zinc spangle near, oxidised patches, rust from the post bolts, bright scrapes where cars hit.
// UV0 on barriers is metres along (x) and up the face (y)
Shader "CarParty/Race Barrier"
{
    Properties
    {
        _Color ("Colour", Color) = (0.6, 0.59, 0.56, 1)
        _Dark ("Weathered", Color) = (0.36, 0.36, 0.34, 1)
        [ToggleUI] _Metal ("Galvanised steel", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
        _Streaks ("Rain streaks", Range(0, 1)) = 0.5
        _Moss ("Moss on tops", Range(0, 1)) = 0.3
        _MossColor ("Moss", Color) = (0.2, 0.27, 0.1, 1)
        _Rust ("Rust", Range(0, 1)) = 0.35
        _RustColor ("Rust colour", Color) = (0.36, 0.17, 0.07, 1)
        _PostSpacing ("Post spacing (m)", Float) = 4
        _Scrapes ("Scrapes", Range(0, 1)) = 0.5
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _Dark, _MossColor, _RustColor;
            float _Metal, _Smoothness, _Streaks, _Moss, _Rust, _PostSpacing, _Scrapes, _DetailFar;
        CBUFFER_END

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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.05) * near;
                float small = RaceKeep(fp, 0.25) * near;
                float mid = RaceKeep(fp, 1.0);

                // world-projected so any model takes the same weathering
                float3 tu, tv;
                RaceTangents(n, tu, tv);
                float upright = 1.0 - abs(n.y);
                float3 level = normalize(float3(-n.z, 0.0, n.x) + float3(1e-4, 0.0, 0.0));
                float run = dot(p, level);
                float2 face = upright > 0.3 ? float2(run, p.y) : p.xz;

                float tone = MapFbm(face * 0.6 + 1.7);
                float pores = lerp(0.5, MapNoise(face * 14.0), fine);
                float streak = MapNoise(float2(run * 4.0, p.y * 0.35)) * MapNoise(float2(run * 1.3 + 3.0, p.y * 0.8));
                streak = lerp(0.18, smoothstep(0.2, 0.5, streak), small) * upright * _Streaks;

                float3 albedo;
                float metallic, smoothness;
                if (_Metal > 0.5)
                {
                    float along = input.uv.x;
                    // spangle: zinc crystals catch the light one by one near, an even sheen far
                    float spangle = lerp(0.5, MapHash21(floor(face * 30.0)), fine);
                    float oxide = smoothstep(0.45, 0.7, tone + (MapNoise(face * 3.0) - 0.5) * 0.3);
                    albedo = lerp(_Color.rgb, _Dark.rgb * 1.5, oxide * 0.5) * (0.95 + 0.1 * spangle);
                    metallic = lerp(0.9, 0.45, oxide);
                    smoothness = lerp(_Smoothness + (spangle - 0.5) * 0.25, 0.25, oxide);

                    // rust weeping from each post's bolts
                    float post = along / max(_PostSpacing, 0.5);
                    float dx = (frac(post + 0.5) - 0.5) * max(_PostSpacing, 0.5);
                    float wet = MapNoise(float2(dx * 5.0, p.y * 1.5 + floor(post + 0.5) * 3.1));
                    float rust = exp(-dx * dx * 30.0) * smoothstep(0.35, 0.7, wet) * lerp(0.5, 1.0, small);
                    rust = saturate(rust + smoothstep(0.75, 0.85, MapNoise(face * 4.0 + 7.0)) * 0.6 * small) * _Rust;
                    albedo = lerp(albedo, _RustColor.rgb * (0.8 + 0.4 * pores), rust);
                    metallic = lerp(metallic, 0.1, rust);
                    smoothness = lerp(smoothness, 0.15, rust);

                    // scrapes where cars ran into the rail: bare steel and black rubber
                    float scrapeZone = smoothstep(0.6, 0.8, MapNoise(float2(along * 0.08, 2.0))) * _Scrapes;
                    float scratch = MapNoise(float2(along * 0.6, p.y * 60.0));
                    scratch = lerp(0.3, smoothstep(0.55, 0.75, scratch), small) * scrapeZone;
                    float rubber = smoothstep(0.65, 0.8, MapNoise(float2(along * 0.9, p.y * 8.0 + 1.0))) * scrapeZone * small;
                    albedo = lerp(albedo, float3(0.75, 0.76, 0.78), scratch * 0.6);
                    smoothness = lerp(smoothness, 0.7, scratch * 0.6);
                    albedo *= 1.0 - 0.7 * rubber;
                    metallic = lerp(metallic, 0.0, rubber);
                    albedo *= 1.0 - 0.25 * streak;
                }
                else
                {
                    albedo = lerp(_Dark.rgb, _Color.rgb, saturate(tone * 1.2 - 0.05)) * (0.92 + 0.16 * pores);
                    albedo *= 1.0 - 0.35 * streak;
                    metallic = 0.0;
                    smoothness = _Smoothness * (0.8 + 0.4 * pores);
                    // moss and grime on what faces up
                    float moss = smoothstep(0.55, 0.9, n.y) * smoothstep(0.4, 0.65, MapFbm(p.xz * 0.5 + 4.0) + (pores - 0.5) * 0.3) * _Moss;
                    albedo = lerp(albedo, _MossColor.rgb * (0.8 + 0.4 * pores), moss);
                    smoothness *= 1.0 - 0.5 * moss;
                }

                const float stride = 0.02;
                float h0 = MapNoise(face * 14.0);
                float hu = MapNoise((face + float2(stride, 0.0)) * 14.0);
                float hv = MapNoise((face + float2(0.0, stride)) * 14.0);
                n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.015 * fine * (1.0 - _Metal * 0.7));

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, (half)metallic, (half)saturate(smoothness), (half)(1.0 - 0.15 * streak));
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
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
