// wet paint of the paint factory: pours, pools, streams, what stands in the tubs and hoppers. The palette's colour under URP's own lighting (the hall's lamps too),
// as smooth as enamel, its facets' normals pushed about by a slow noise that runs down the steep faces and creeps over the level ones, so the highlights crawl;
// a hard strip of light where the surface mirrors the hall's glazing, a pale rim, and faint darker runs in the colour.
Shader "CarParty/Map Wet Paint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
        _FlowSpeed ("Run down speed (m/s)", Float) = 0.22
        _RippleScale ("Ripple size (1/m)", Float) = 0.9
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.3
        _Runs ("Darker runs", Range(0, 0.5)) = 0.12
        _Sheen ("Glazing strip", Range(0, 2)) = 0.55
        _Rim ("Pale rim", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Smoothness, _FlowSpeed, _RippleScale, _RippleStrength, _Runs, _Sheen, _Rim;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"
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

            // height of the paint's skin and its slope along the two given axes
            float3 Skin(float2 q)
            {
                const float e = 0.07;
                float h = MapFbm(q), hx = MapFbm(q + float2(e, 0)), hy = MapFbm(q + float2(0, e));
                return float3((h - hx) / e, (h - hy) / e, h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 facet = normalize(input.normalWS);
                float steep = 1 - smoothstep(0.35, 0.8, abs(facet.y));
                float time = _Time.y * _FlowSpeed;

                // steep faces: along the wall and down it, long in the fall; level ones: the plan, creeping
                float3 side = cross(float3(0, 1, 0), facet);
                side = dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0);
                float3 fall = Skin(float2(dot(p, side) * 1.6, (p.y + time) * 0.42) * _RippleScale);
                float3 level = Skin((p.xz + float2(time, time * 0.6) * 0.12) * _RippleScale * 0.8);
                float3 push = lerp(float3(level.x, 0, level.y), side * fall.x + float3(0, fall.y * 0.4, 0), steep);
                float3 n = normalize(facet + push * _RippleStrength);
                float runs = lerp(level.z, fall.z, steep);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                albedo *= 1 - _Runs * smoothstep(0.35, 0.7, runs);

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;

                // the hall's glazing mirrored as one hard strip, and a pale rim at glancing angles
                float3 v = inputData.viewDirectionWS;
                float3 r = reflect(-v, n);
                float nv = saturate(dot(n, v));
                float strip = smoothstep(0.42, 0.5, r.y) * (1 - smoothstep(0.72, 0.8, r.y));
                half3 gleam = lerp(albedo, half3(1, 1, 1), 0.7);
                surface.emission = gleam * (strip * _Sheen * (0.25 + 0.75 * pow(1 - nv, 2)) + pow(1 - nv, 4) * _Rim);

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
    }
    FallBack Off
}
