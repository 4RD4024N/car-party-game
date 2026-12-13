// Marina Gecesi's painted lines (the road's edge lines, the pit lane's): white road paint, chipped and worn through to the
// asphalt in places, a little rubber on it, glossy where it is wet. UV0 in metres. The chips settle to the line's average
// coverage once they are smaller than a few pixels.
Shader "CarParty/Race Marina Line"
{
    Properties
    {
        [MainColor] _BaseColor ("Paint", Color) = (0.84, 0.84, 0.82, 1)
        _AsphaltColor ("Asphalt under it", Color) = (0.27, 0.27, 0.28, 1)
        _RubberColor ("Rubber", Color) = (0.1, 0.1, 0.105, 1)
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.42
        _Chips ("Chipped and worn", Range(0, 1)) = 0.4
        _Rubber ("Rubber", Range(0, 1)) = 0.25
        _Wet ("Standing water", Range(0, 1)) = 0.5
        _PuddleSize ("Pool size (m)", Float) = 7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _AsphaltColor, _RubberColor;
            float _Smoothness, _Chips, _Rubber, _Wet, _PuddleSize;
        CBUFFER_END

        #include "RaceMarinaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(MarinaVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 flat = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float2 m = input.uv.xy;
                float fp = MarinaFootprint(p);

                float2 grain;
                float3 asphalt = MarinaAsphalt(m, _AsphaltColor.rgb, fp, 0.6, grain);

                // worn along the line in long stretches, chipped in small flakes inside them
                float keepChip = MarinaKeep(fp, 0.06);
                float flakes = lerp(0.5, MapNoise(m * float2(14.0, 5.0)), keepChip);
                float stretch = MapFbm(float2(m.x * 0.8, m.y * 0.12) + 1.7);
                float wearAt = 0.8 - _Chips * 0.35;
                float bare = smoothstep(wearAt, wearAt + 0.03 + fp * 0.4, stretch * 0.7 + flakes * 0.3);
                // the paint itself picks up the asphalt's grain through it
                float3 albedo = _BaseColor.rgb * lerp(1.0, saturate(asphalt / max(_AsphaltColor.rgb, 0.01)) * 0.35 + 0.65, 0.6);
                albedo = lerp(albedo, asphalt, bare);
                float smoothness = lerp(_Smoothness, 0.3, bare);

                float smear = smoothstep(0.6, 0.85, MapNoise(float2(m.x * 1.5, m.y * 0.06) + 5.1)) * _Rubber;
                albedo = lerp(albedo, _RubberColor.rgb, smear * 0.6);

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float3 n = MarinaTilt(flat, tu, tv, grain * 0.4 * (0.3 + 0.7 * bare));

                float damp;
                float pool = MarinaPuddle(p.xz, _Wet, _PuddleSize, fp, damp);
                MarinaWetten(albedo, smoothness, n, flat, pool, damp, lerp(0.3, 1.0, bare));

                half3 colour = MarinaLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), 1, (half3)0);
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
