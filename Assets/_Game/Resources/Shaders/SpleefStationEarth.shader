// the planet under the Space Station (SpleefStationEarth): its palette colours told apart (sea, land, cloud) and each given what the
// blocky cap lacks: the sea smooth so the sun glints off it and swelling in tone, the land broken up in soft patches, the clouds
// mottled and lit a little from within, and the air thickening into a blue haze toward the limb. _Haze is set by the map.
Shader "CarParty/Spleef Station Earth"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Detail ("Land and sea detail", Range(0, 1)) = 0.5
        _OceanSmooth ("Sea smoothness", Range(0, 1)) = 0.86
        _LandSmooth ("Land smoothness", Range(0, 1)) = 0.18
        _CloudLift ("Clouds lit from within", Range(0, 1)) = 0.12
        _Haze ("Haze", Color) = (0.42, 0.68, 1, 1)
        _HazeGlow ("Haze glow", Float) = 0.7
        _HazePower ("Haze toward the limb", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Haze;
            float _Detail, _OceanSmooth, _LandSmooth, _CloudLift, _HazeGlow, _HazePower;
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float nv = saturate(dot(n, v));
                float2 q = SpleefLocal(input).xz;
                float px = max(length(fwidth(q)) * 0.71, 1e-4);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float hi = max(base.r, max(base.g, base.b));
                float lo = min(base.r, min(base.g, base.b));
                float sat = (hi - lo) / max(hi, 1e-3);

                float sea = step(base.r * 1.5, base.b) * step(base.g, base.b);
                float cloud = (1.0 - sea) * step(0.5, lo) * step(sat, 0.12);
                float land = (1.0 - sea) * (1.0 - cloud);

                // soft patches over the cap's blocks; the fine layer goes before it is a pixel wide
                float broad = MapFbm(q / 45.0 + 3.7);
                float fine = lerp(0.5, MapNoise(q / 8.0 + 9.1), saturate(1.0 - px / 4.0));
                float swell = MapNoise(q / 120.0 + 1.3);
                float puff = MapFbm(q / 25.0 + 6.2);

                half3 albedo = base;
                albedo *= lerp(1.0, (0.75 + 0.5 * broad) * (0.9 + 0.2 * fine), land * _Detail);
                albedo *= lerp(1.0, 0.85 + 0.3 * swell, sea * _Detail);
                albedo *= lerp(1.0, 0.88 + 0.14 * puff, cloud);
                half smoothness = sea * _OceanSmooth + land * _LandSmooth * (0.7 + 0.6 * broad) + cloud * 0.05;

                // the air: thicker toward the limb, over everything
                float haze = pow(1.0 - nv, max(_HazePower, 0.5));
                albedo = lerp(albedo, _Haze.rgb * 0.5, haze * 0.6);
                half3 emission = albedo * (cloud * _CloudLift) + _Haze.rgb * (haze * _HazeGlow);

                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, 1.0, emission);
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
