// the deadly parts standing on the Tron arena Circuit Board (CircuitMap) (chips, memory, capacitors...): palette colour under URP
// lighting, and three lights of their own, all low: the glow of the skirt round the foot climbing the sides (beating with the skirt),
// a thin rim in the skirt's colour so the part reads against the dark, and a band of light sweeping across the lids now and then
// (each part in its own time). _FloorY and _EdgeColor are set by the map; _Beat is the skirt's (CarParty/Tron Circuit Skirt).
Shader "CarParty/Tron Circuit Part"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.4
        _EdgeColor ("Skirt colour", Color) = (0.2, 0.9, 1, 1)
        _FootGlow ("Skirt glow on the foot", Range(0, 2)) = 0.5
        _FootHeight ("Skirt glow reach (m)", Float) = 0.9
        _FloorY ("Floor height (world)", Float) = 0
        _Beat ("Beat (rad/s)", Float) = 2.6
        _Rim ("Rim", Range(0, 2)) = 0.22
        _ScanColor ("Scan colour", Color) = (0.55, 0.9, 1, 1)
        _Scan ("Scan", Range(0, 2)) = 0.35
        _ScanWidth ("Scan width (m)", Float) = 0.9
        _ScanPeriod ("Scan every (s)", Float) = 6
        _ScanSpan ("Scan travel (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EdgeColor, _ScanColor;
            float _Smoothness, _FootGlow, _FootHeight, _FloorY, _Beat, _Rim, _Scan, _ScanWidth, _ScanPeriod, _ScanSpan;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "TronCircuitShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CircuitVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(CircuitVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float nv = saturate(dot(n, v));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                // dark plastic still takes a little of the light thrown on it
                half3 takes = albedo + 0.06;
                float upright = 1.0 - abs(n.y);
                float lid = smoothstep(0.5, 0.9, n.y);

                // the skirt's light on the foot, with the skirt's beat
                float beat = 0.8 + 0.2 * sin(_Time.y * _Beat);
                float foot = exp(-max(p.y - _FloorY, 0.0) / max(_FootHeight, 0.05)) * upright;
                half3 emission = _EdgeColor.rgb * takes * (_FootGlow * foot * beat);
                emission += _EdgeColor.rgb * takes * (_Rim * upright * pow(1.0 - nv, 3.0));

                // a band of light crossing the lids: the part's own middle sets when
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float span = max(_ScanSpan, 1.0);
                float when = frac(_Time.y / max(_ScanPeriod, 0.1) + MapHash21(middle.xz * 0.173 + 2.9));
                float across = dot(p.xz - middle.xz, float2(0.8, 0.6)) - (when - 0.5) * span;
                float width = max(_ScanWidth, 0.05);
                float band = exp(-across * across / (width * width));
                emission += _ScanColor.rgb * takes * (_Scan * band * lid);

                half3 colour = CircuitLit(input, n, v, albedo, 0, _Smoothness, emission);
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
