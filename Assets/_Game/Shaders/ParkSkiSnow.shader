// snow: palette colour under URP lighting, never grey, shade goes blue; level snow in slow wind-packed swells (normal leans with a noise)
// crystals glint as the camera moves (two cell sizes, each fading before a pixel outgrows it), pale rim, plough grit on steep cuts
Shader "CarParty/ParkSki Snow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shadow tint", Color) = (0.6, 0.76, 1, 1)
        _ShadeAmount ("Shadow tint amount", Range(0, 1)) = 0.6
        _Smoothness ("Smoothness", Range(0, 1)) = 0.22
        _Drift ("Wind-packed swells", Range(0, 2)) = 0.7
        _DriftSize ("Swell size (m)", Float) = 4
        _Sparkle ("Glints", Range(0, 6)) = 2.2
        _SparkleSize ("Glint cell (m)", Float) = 0.035
        _SparkleFar ("Glints seen to (m)", Float) = 45
        _Rim ("Pale rim", Range(0, 2)) = 0.35
        _Grit ("Plough grit (steep faces)", Range(0, 1)) = 0.35
        _GritColor ("Grit tint", Color) = (0.62, 0.6, 0.58, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadeColor, _GritColor;
            float _ShadeAmount, _Smoothness, _Drift, _DriftSize, _Sparkle, _SparkleSize, _SparkleFar, _Rim, _Grit;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"
        #include "MapSets.hlsl"
        #include "Assets/_Game/Shaders/GroundPress.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            // one crystal size: a cell's tilted facet flashes when it mirrors the sun into the eye
            float Glint(float3 p, float3 n, float3 halfway, float cell)
            {
                float2 c = float2(p.x + p.y * 0.71, p.z + p.y * 0.53) / max(cell, 0.001);
                float2 id = floor(c);
                float2 r = MapHash22(id);
                float3 facet = normalize(n + (float3(r.x, MapHash21(id + 7.7), r.y) - 0.5) * 1.5);
                float lit = step(0.7, MapHash21(id + 3.3));
                float2 f = frac(c) - 0.5;
                float dot2 = 1 - smoothstep(0.1, 0.24, dot(f, f));
                return pow(saturate(dot(facet, halfway)), 140) * lit * dot2;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 ng = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float away = distance(p, _WorldSpaceCameraPos);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float level = smoothstep(0.35, 0.8, ng.y);
                float steep = 1 - smoothstep(0.5, 0.85, abs(ng.y));

                // swells: slope of a slow noise leans the normal; gone before the noise is smaller than a pixel
                float size = max(_DriftSize, 0.1);
                float2 q = p.xz / size;
                float h0 = MapFbm(q), hx = MapFbm(q + float2(0.35, 0)), hz = MapFbm(q + float2(0, 0.35));
                float swell = _Drift * level * saturate(1 - away / (size * 90));
                float3 n = normalize(ng + float3(h0 - hx, 0, h0 - hz) * (swell * 2.2));

                float3 side = cross(float3(0, 1, 0), ng);
                side = dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0);
                float grit = MapFbm(float2(dot(p, side) * 1.3, p.y * 2.6));
                float gritty = steep * _Grit * smoothstep(0.42, 0.72, grit) * saturate(1 - away / 110);
                base = lerp(base, base * _GritColor.rgb, gritty);

                float gloss = 1.0;
                MapSetOver(MAPSET_DUNE, 0.6 * (1.0 - gritty), p, base, gloss, n);

                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light sun = GetMainLight(shadowCoord);
                float lit = saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                half3 albedo = base * lerp(lerp(half3(1, 1, 1), _ShadeColor.rgb, _ShadeAmount), half3(1, 1, 1), smoothstep(0.0, 0.45, lit));

                half smooth = _Smoothness * (1 - gritty), shade = 1;
                GroundPress(p, n, albedo, smooth, shade);

                float3 halfway = normalize(sun.direction + v);
                float glints = Glint(p, n, halfway, _SparkleSize) * saturate(1 - away / max(_SparkleFar, 1))
                             + Glint(p, n, halfway, _SparkleSize * 4) * saturate(1 - away / max(_SparkleFar * 4, 1)) * 0.6;
                float nv = saturate(dot(n, v));

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.shadowCoord = shadowCoord;
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = smooth;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = shade;
                surface.alpha = 1;
                surface.emission = sun.color * (glints * _Sparkle * lit) + albedo * (pow(1 - nv, 4) * _Rim * 0.35);

                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.uvFog.z);
                return half4(colour.rgb, 1);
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
