// ploughed asphalt of the ski resort's car park (Map_Park_Ski): the palette's colour under URP's own lighting, dark and wet where the tyres keep it clear
// (the model's darker cells are the lanes), drier and salt-bloomed in the bays; meltwater stands in a few slow patches that mirror the sky and carry the sun's
// streak; a fine aggregate grain near the camera. Smoothness is the whole effect: no textures but the palette.
Shader "CarParty/ParkSki Asphalt"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _LaneDark ("Lane cells darker than (linear)", Float) = 0.016
        _LaneLight ("Bay cells lighter than (linear)", Float) = 0.032
        _DrySmoothness ("Smoothness dry", Range(0, 1)) = 0.28
        _DampSmoothness ("Smoothness damp (lanes)", Range(0, 1)) = 0.42
        _WetSmoothness ("Smoothness wet (standing water)", Range(0, 1)) = 0.84
        _Puddles ("Meltwater patches", Range(0, 1)) = 0.8
        _PuddleSize ("Patch size (m)", Float) = 7
        _Darken ("Wet darkening", Range(0, 1)) = 0.3
        _Grain ("Aggregate grain", Range(0, 1)) = 0.5
        _Salt ("Salt bloom (dry)", Range(0, 1)) = 0.4
        _SaltColor ("Salt tint", Color) = (0.42, 0.45, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _SaltColor;
            float _LaneDark, _LaneLight, _DrySmoothness, _DampSmoothness, _WetSmoothness, _Puddles, _PuddleSize, _Darken, _Grain, _Salt;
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float away = distance(p, _WorldSpaceCameraPos);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float tone = dot(base, half3(0.3, 0.59, 0.11));

                // damp: all of a lane; standing water: a few slow patches anywhere
                float lane = 1 - smoothstep(_LaneDark, _LaneLight, tone);
                float puddle = smoothstep(0.56, 0.68, MapFbm(p.xz / max(_PuddleSize, 0.1) + 5.7)) * _Puddles;
                float wet = saturate(lane * 0.5 + puddle);

                // grain: a fine speckle that fades before it shimmers, and a broader mottle
                float near = saturate(1 - away / 22);
                float fine = MapNoise(p.xz * 9.0) - 0.5;
                float broad = MapNoise(p.xz * 2.3 + 11.1) - 0.5;
                half3 albedo = base * (1 + fine * _Grain * 0.6 * near + broad * _Grain * 0.35);

                // salt and blown snow where it has dried
                float salt = smoothstep(0.5, 0.72, MapFbm(p.xz / 2.7 + 40.3)) * (1 - wet) * _Salt;
                albedo = lerp(albedo, _SaltColor.rgb, salt * 0.45);
                albedo *= 1 - _Darken * wet;

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                // a damp lane only sheens (a mirror at a driver's low angle would wash the whole lot pale); the standing water mirrors
                surface.smoothness = lerp(lerp(_DrySmoothness, _DampSmoothness, lane), _WetSmoothness, puddle) * (1 - 0.5 * salt);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = 0;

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
