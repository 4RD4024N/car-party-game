// the tracks' walls and rails. Concrete: smooth cast panels in broad tones, a painted cap, joints and drain slots.
// Metal on: galvanised rail, lapped and bolted at every post, a few bright scrapes where cars hit, rust only at some bolts.
// The kit's meshes (BarrierMeshBuilder) say so with UV1.x = 1 and give UV0 = (metres along, metres up from the ground), UV1.y =
// how open the spot lies; any other model takes the plain material, world-projected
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
        _CapColor ("Painted cap (A: how much)", Color) = (0.93, 0.92, 0.88, 0)
        _CapFrom ("Cap from (m up)", Float) = 0.82
        _CapBlock ("Cap's second colour every (m), 0 none", Float) = 0
        _CapSecond ("Cap's second colour", Color) = (0.8, 0.09, 0.07, 1)
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _Dark, _MossColor, _RustColor, _CapColor, _CapSecond;
            float _Metal, _Smoothness, _Streaks, _Moss, _Rust, _PostSpacing, _Scrapes, _CapFrom, _CapBlock, _DetailFar;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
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

                float3 level = normalize(float3(-n.z, 0.0, n.x) + float3(1e-4, 0.0, 0.0));
                float upright = saturate(1.4 - abs(n.y) * 1.6);
                float run = dot(p, level);
                float2 face = abs(n.y) < 0.7 ? float2(run, p.y) : p.xz;
                float kit = step(0.5, input.uv.z);
                float open = lerp(1.0, input.uv.w, kit);
                float along = input.uv.x, up = input.uv.y;
                // metres from the nearest post or panel joint
                float bay = max(_PostSpacing, 0.5);
                float dx = (frac(along / bay + 0.5) - 0.5) * bay, number = floor(along / bay + 0.5);

                float tone = MapNoise(face * 0.35 + 1.7);
                float grain = lerp(0.5, MapNoise(face * 11.0), fine);
                // rain runs: few, soft and as long as the face
                float streak = smoothstep(0.62, 0.9, MapNoise(float2(run * 1.7, p.y * 0.25 + 3.0))) * upright * _Streaks * mid;

                float3 albedo;
                float metallic, smoothness, occlusion = open;
                if (_Metal > 0.5)
                {
                    float oxide = smoothstep(0.45, 0.8, tone);
                    albedo = lerp(_Color.rgb, _Dark.rgb * 1.25, oxide * 0.3) * (0.97 + 0.06 * grain) * (1.0 - 0.18 * streak);
                    metallic = 0.55;
                    smoothness = lerp(_Smoothness, 0.32, oxide * 0.6);

                    // lengths of rail lap over each other at the post, eight bolts through both
                    float lap = RaceBox(dx, 0.155, 0.167, fp) * small * kit;
                    float2 bolt = float2(abs(abs(dx) - 0.09), abs(frac(up / 0.17 + 0.21) - 0.5) * 0.17);
                    float head = saturate((0.014 - length(bolt)) / max(fp, 0.002) + 0.5) * fine * kit;
                    float ring = saturate((0.024 - length(bolt)) / max(fp, 0.002) + 0.5) * fine * kit - head;
                    albedo *= 1.0 - 0.55 * max(lap, saturate(ring));
                    float rust = exp(-dx * dx * 60.0) * step(0.62, MapHash21(float2(number, 3.0))) * smoothstep(0.4, 0.7, MapNoise(float2(dx * 9.0, up * 2.5 + number))) * _Rust * small * kit;
                    albedo = lerp(albedo, _RustColor.rgb, rust);
                    metallic *= 1.0 - rust;

                    // a car went along it here: bright steel in long lines, some rubber
                    float zone = smoothstep(0.66, 0.8, MapNoise(float2(along * 0.06 + number * 0.0, 2.0))) * _Scrapes * kit;
                    float rubbed = smoothstep(0.6, 0.75, MapNoise(float2(along * 0.45, up * 34.0))) * small * open;
                    albedo = lerp(albedo, float3(0.8, 0.81, 0.82), rubbed * zone * 0.55);
                    albedo *= 1.0 - 0.55 * smoothstep(0.66, 0.8, MapNoise(float2(along * 0.7, up * 6.0 + 1.0))) * zone * small;
                }
                else
                {
                    albedo = lerp(_Color.rgb, _Dark.rgb, smoothstep(0.35, 0.95, tone) * 0.4) * (0.96 + 0.08 * grain);
                    // every panel was cast on another day
                    albedo *= lerp(1.0, 0.94 + 0.12 * MapHash21(float2(floor(along / bay), 7.0)), kit);
                    albedo *= 1.0 - 0.2 * streak;
                    metallic = 0.0;
                    smoothness = _Smoothness;
                    float worn = MapNoise(float2(along * 1.3, up * 5.0));
                    float cap = smoothstep(_CapFrom - fp, _CapFrom + fp, up) * _CapColor.a * kit;
                    cap *= 1.0 - smoothstep(0.7, 0.78, worn) * small * 0.8;
                    float3 paint = _CapColor.rgb;
                    if (_CapBlock > 0.05) paint = lerp(paint, _CapSecond.rgb, RaceStripe(along / (_CapBlock * 2.0), fwidth(along) / (_CapBlock * 2.0)));
                    albedo = lerp(albedo, paint * (0.95 + 0.1 * grain), cap);
                    // joints between the panels, the slots water drains through, soil at the foot
                    float joint = RaceBox(abs(dx), -1.0, 0.012, fp) * RaceKeep(fp, 0.09) * kit;
                    float half_ = abs(abs(dx) - bay * 0.25);
                    float slot = saturate((0.045 - length(float2(max(half_ - 0.2, 0.0), up - 0.045))) / max(fp, 0.004) + 0.5) * small * kit;
                    float dark = max(joint * 0.75, slot * 0.85);
                    albedo *= 1.0 - dark;
                    occlusion *= 1.0 - 0.5 * dark;
                    albedo *= 1.0 - 0.22 * exp(-max(up, 0.0) * 7.0) * kit;
                    float moss = smoothstep(0.55, 0.9, n.y) * smoothstep(0.5, 0.75, MapNoise(p.xz * 0.6 + 4.0) + (grain - 0.5) * 0.3) * _Moss * (1.0 - cap);
                    albedo = lerp(albedo, _MossColor.rgb, moss * 0.6);
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, (half)metallic, (half)saturate(smoothness), (half)occlusion);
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
