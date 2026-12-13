// the rope coils lying on the Korsan Gemisi deck (SpleefShipRope): palette colour under URP lighting, the rope laid from three
// strands twisting round each turn of the coil, dark in the grooves between them, with a little fibre fuzz. The turns are the
// model's (two low rings at 0.36 and 0.66 m, one on top at 0.52 m), so the lay follows each one round and moves with its cell.
Shader "CarParty/Spleef Ship Rope"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        _Strand ("Strand pitch (m)", Float) = 0.09
        _Relief ("Strand relief", Range(0, 1)) = 0.6
        _Fuzz ("Fibre fuzz", Range(0, 1)) = 0.5
        _DetailFar ("Strands gone by (m)", Float) = 45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness, _Strand, _Relief, _Fuzz, _DetailFar;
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
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float fade = saturate(1.3 - distance(_WorldSpaceCameraPos, p) / max(_DetailFar, 1.0));

                // which turn of the coil the point is on, and where round that turn's section
                float3 o = mul(GetWorldToObjectMatrix(), float4(p, 1.0)).xyz;
                float r = length(o.xz);
                bool upper = o.y > 0.12;
                float turn = upper ? 0.52 : (r < 0.51 ? 0.36 : 0.66);
                float height = upper ? 0.18 : 0.06;
                float theta = atan2(o.z, o.x);
                float around = atan2(o.y - height, r - turn) / 6.2831853;

                // a whole number of lays per turn so the pattern closes on itself; three strands round the core
                float lays = round(6.2831853 * turn / max(_Strand, 0.02));
                float phase = theta / 6.2831853 * lays + around * 3.0;
                float lay = frac(phase);
                float strand = sin(3.14159265 * lay);
                float fuzz = MapNoise(float2(lay * 6.0, around * 24.0 + turn * 40.0));
                albedo *= lerp(1.0, lerp(0.55, 1.08, strand) * (1.0 + (fuzz - 0.5) * 0.3 * _Fuzz), fade);

                // each strand rounds off into the groove beside it
                float3 tangent = normalize(mul((float3x3)GetObjectToWorldMatrix(), float3(-o.z, 0.0, o.x)));
                n = normalize(n - tangent * (cos(3.14159265 * lay) * 0.6 * _Relief * fade));
                float occlusion = lerp(1.0, 0.6 + 0.4 * strand, fade);

                half3 colour = SpleefLit(input, n, v, (half3)albedo, 0, (half)_Smoothness, (half)occlusion, (half3)0);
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
