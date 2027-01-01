// the labyrinth's four kits (PrototypeBuilder.MazeKit): the piece's painted texture, with relief taken from the paint itself
// (dark joints and gaps lie deeper, so no normal maps are kept), slow tone drift over the world so the 7 m tiles don't repeat
// to the eye, less sky light and some earth at a wall's foot, and for leaves (cut-outs) wind and light through them.
// Heights go by _MazeFloor (LabyrinthMode), not the object, so batching doesn't change them
Shader "CarParty/Maze Kit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Paint", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _Relief ("Relief from the paint", Range(0, 3)) = 1
        _Drift ("Tone drift", Range(0, 1)) = 0.5
        _Foot ("Earth at the foot", Range(0, 1)) = 0.5
        _FootColor ("Earth tint", Color) = (0.6, 0.5, 0.4, 1)
        _Soil ("Trodden soil", Range(0, 1)) = 0
        _Sway ("Sway", Range(0, 2)) = 0
        _Backlight ("Light through the leaves", Range(0, 1)) = 0
        _Cutoff ("Cut", Range(0, 1)) = 0.5
        [HDR] _EmissionColor ("Glow", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseMap_TexelSize;
            half4 _BaseColor, _FootColor, _EmissionColor;
            float _Metallic, _Smoothness, _Relief, _Drift, _Foot, _Soil, _Sway, _Backlight, _Cutoff, _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        float _MazeFloor;

        #define RACE_HARD
        #include "RaceShared.hlsl"

        // stalks lean from the foot in slow gusts that cross the maze, leaves tremble on them
        float3 MazeSway(float3 p)
        {
            if (_Sway <= 0.0) return p;
            float h = max(p.y - _MazeFloor, 0.0);
            float t = _Time.y;
            float gust = 0.55 + 0.45 * sin(t * 0.8 + dot(p.xz, float2(0.11, 0.07)));
            float lean = saturate(h / 14.0) * 0.16 * gust;
            float tremble = saturate(h / 1.5) * 0.022;
            p.xz += _Sway * (float2(0.8, 0.6) * lean * (0.7 + 0.3 * sin(t * 1.9 + p.x * 0.4 + p.z * 0.3))
                  + tremble * float2(sin(t * 4.3 + dot(p, float3(2.1, 1.3, 1.7))), sin(t * 3.7 + dot(p, float3(1.4, 1.9, 2.3)))));
            return p;
        }

        void MazeClip(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
            #endif
        }

        struct FlatAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct FlatVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
        };

        FlatVaryings FlatVert(FlatAttributes input)
        {
            FlatVaryings o;
            UNITY_SETUP_INSTANCE_ID(input);
            o.positionCS = TransformWorldToHClip(MazeSway(TransformObjectToWorld(input.positionOS.xyz)));
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(FlatAttributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = MazeSway(TransformObjectToWorld(input.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half Lum(float2 uv) { return dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb, half3(0.3, 0.6, 0.1)); }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 uv = input.uvFog.xy;
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                #if defined(_ALPHATEST_ON)
                    clip(paint.a - _Cutoff);
                #endif
                half3 albedo = paint.rgb * _BaseColor.rgb;
                // a card's normal is painted to face out of the wall on both its sides: never turned
                float3 n = normalize(input.normalWS);
                float3 flat3 = n;
                float height = p.y - _MazeFloor;
                float level = smoothstep(0.55, 0.85, flat3.y);

                // relief: the paint's brightness as a height field along the UVs' own directions in the world
                float3 dpx = ddx(p), dpy = ddy(p);
                float2 dux = ddx(uv), duy = ddy(uv);
                float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
                float3 tu = r1 * dux.x + r2 * duy.x, tv = r1 * dux.y + r2 * duy.y;
                float size = max(dot(tu, tu), dot(tv, tv));
                if (_Relief > 0.0 && size > 1e-16)
                {
                    float2 texel = _BaseMap_TexelSize.xy * 2.5;
                    half h0 = dot(paint.rgb, half3(0.3, 0.6, 0.1));
                    float2 slope = float2(Lum(uv + float2(texel.x, 0.0)) - h0, Lum(uv + float2(0.0, texel.y)) - h0) * _Relief * 3.0;
                    slope = clamp(slope, -0.8, 0.8);
                    float inv = rsqrt(size);
                    n = normalize(n - (tu * slope.x + tv * slope.y) * inv);
                }

                // a normal that leans away from the eye (leaves, relief at a slant) mirrored the whole sky: held just this side
                float3 view = GetWorldSpaceNormalizeViewDir(p);
                n = normalize(n + view * max(0.25 - dot(n, view), 0.0));

                // slow drift of tone: lighter and darker, a touch warmer where lighter
                float drift = MapFbm(p.xz * 0.045 + p.y * 0.03 + 7.3) - 0.5;
                float mottle = MapNoise(p.xz * 0.31 + p.y * 0.23 + 2.1) - 0.5;
                float tone = (drift * 0.55 + mottle * 0.25) * _Drift;
                albedo *= 1.0 + tone * half3(1.1, 1.0, 0.8);

                half smoothness = _Smoothness;
                if (_Soil > 0.0)
                {
                    // damp, trodden earth in hollows: darker and a little sheen; dry crust pale between
                    float damp = smoothstep(0.52, 0.72, MapFbm(p.xz * 0.13 + 31.0)) * _Soil * level;
                    albedo *= lerp(1.0, half3(0.74, 0.7, 0.68), damp);
                    smoothness = lerp(smoothness, 0.34, damp);
                    float fine = RaceKeep(max(length(dpx), length(dpy)), 0.12) * level * _Soil;
                    float crumb = MapNoise(p.xz * 11.0) * 0.6 + MapNoise(p.xz * 27.0) * 0.4 - 0.5;
                    albedo *= 1.0 + crumb * 0.26 * fine;
                    float3 a, b;
                    RaceTangents(flat3, a, b);
                    const float stride = 0.03;
                    n = normalize(n - (a * (MapNoise((p.xz + a.xz * stride) * 11.0) - MapNoise(p.xz * 11.0))
                                     + b * (MapNoise((p.xz + b.xz * stride) * 11.0) - MapNoise(p.xz * 11.0))) * fine * 0.9);
                }

                // earth thrown up on what stands: a ragged band at the foot
                float reach = 0.35 + 0.75 * MapNoise(p.xz * 1.3 + p.y * 0.4);
                float foot = (1.0 - smoothstep(0.0, reach, height)) * (1.0 - level) * _Foot;
                albedo = lerp(albedo, albedo * _FootColor.rgb, foot);
                // the corridor is a deep trench: its walls see less sky the lower they are
                half open = lerp(lerp(0.62, 1.0, saturate(height / 9.0)), 0.92, level);

                half3 colour = RaceLit(p, input.positionCS, input.uvFog.z, n, albedo, _Metallic, smoothness, open);
                if (_Backlight > 0.0)
                {
                    Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                    half through = saturate(dot(-flat3, sun.direction) * 0.8 + 0.2) * sun.shadowAttenuation;
                    colour += albedo * half3(1.15, 1.1, 0.55) * sun.color * through * _Backlight;
                }
                colour += _EmissionColor.rgb * paint.rgb;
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection, _LightPosition;

            FlatVaryings Vert(FlatAttributes input)
            {
                FlatVaryings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = MazeSway(TransformObjectToWorld(input.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 toLight = normalize(_LightPosition - p);
                #else
                    float3 toLight = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(p, o.normalWS, toLight));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(FlatVaryings input) : SV_Target
            {
                MazeClip(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex FlatVert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing

            half Frag(FlatVaryings input) : SV_Target
            {
                MazeClip(input.uv);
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
            #pragma vertex FlatVert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(FlatVaryings input) : SV_Target
            {
                MazeClip(input.uv);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
