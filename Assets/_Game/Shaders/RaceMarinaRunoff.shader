// Marina Gecesi's run-off: asphalt painted teal in wide diagonal bands of two tones (the paint keeps the asphalt's grain), worn
// through to the asphalt where cars run wide, black tyre tracks along it, pools of standing water. UV0 is the road's
// (metres across, metres along). The bands are box-filtered and the fine detail fades, so it stays calm far off.
Shader "CarParty/Race Marina Runoff"
{
    Properties
    {
        [MainColor] _BaseColor ("Paint", Color) = (0.02, 0.47, 0.5, 1)
        _BandColor ("Band paint", Color) = (0.05, 0.6, 0.62, 1)
        _BandPeriod ("Band period (m, diagonal)", Float) = 2
        _AsphaltColor ("Asphalt under it", Color) = (0.27, 0.27, 0.28, 1)
        _RubberColor ("Rubber", Color) = (0.1, 0.1, 0.105, 1)
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.38
        _Wear ("Paint worn through", Range(0, 1)) = 0.3
        _Tracks ("Tyre tracks", Range(0, 1)) = 0.4
        _Wet ("Standing water", Range(0, 1)) = 0.55
        _PuddleSize ("Pool size (m)", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _BandColor, _AsphaltColor, _RubberColor;
            float _BandPeriod, _Smoothness, _Wear, _Tracks, _Wet, _PuddleSize;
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
                float3 grit = saturate(asphalt / max(_AsphaltColor.rgb, 0.01));

                float period = max(_BandPeriod, 0.2);
                float band = MarinaPulse((m.x + m.y) / period, 0.5, fp * 1.414 / period * 1.5);
                float3 paint = lerp(_BaseColor.rgb, _BandColor.rgb, band) * (0.75 + 0.25 * grit);

                float flakes = lerp(0.5, MapNoise(m * 6.0), MarinaKeep(fp, 0.12));
                float wearAt = 0.8 - _Wear * 0.35;
                float bare = smoothstep(wearAt, wearAt + 0.03 + fp * 0.3, MapFbm(m * float2(0.5, 0.18) + 8.3) * 0.75 + flakes * 0.25);
                float3 albedo = lerp(paint, asphalt, bare);
                float smoothness = lerp(_Smoothness, 0.28, bare);

                // tracks where cars ran wide, long and along the road
                float tracks = smoothstep(0.62, 0.8, MapNoise(float2(m.x * 0.7, m.y * 0.02) + 3.3));
                tracks *= lerp(0.5, MapNoise(float2(m.x * 5.0, m.y * 0.25)), MarinaKeep(fp, 0.2)) * 1.4 * _Tracks;
                albedo = lerp(albedo, _RubberColor.rgb, saturate(tracks) * 0.75);

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float3 n = MarinaTilt(flat, tu, tv, grain * lerp(0.25, 0.5, bare));

                float damp;
                float pool = MarinaPuddle(p.xz, _Wet, _PuddleSize, fp, damp);
                MarinaWetten(albedo, smoothness, n, flat, pool, damp, lerp(0.5, 1.0, bare));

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
