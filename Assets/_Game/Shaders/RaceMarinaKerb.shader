// Marina Gecesi's kerbs: red and white blocks painted on concrete, the joints between them dark, the paint worn through to
// the concrete in places and chipped at its edges, black rubber where cars have run over them, wet and glossy from the
// evening's rain. UV0 is the road's (metres across, metres along); the blocks run along it. The stripes are box-filtered:
// far off they settle to their average instead of beating against the pixels.
Shader "CarParty/Race Marina Kerb"
{
    Properties
    {
        [MainColor] _BaseColor ("Red", Color) = (0.72, 0.05, 0.05, 1)
        _StripeColor ("White", Color) = (0.86, 0.86, 0.84, 1)
        _ConcreteColor ("Concrete under the paint", Color) = (0.62, 0.61, 0.58, 1)
        _RubberColor ("Rubber", Color) = (0.1, 0.1, 0.105, 1)
        _BlockLength ("Block (m)", Float) = 1.5
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.45
        _Wear ("Paint worn through", Range(0, 1)) = 0.35
        _Rubber ("Rubber", Range(0, 1)) = 0.45
        _Wet ("Wet", Range(0, 1)) = 0.4
        _PuddleSize ("Pool size (m)", Float) = 7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _StripeColor, _ConcreteColor, _RubberColor;
            float _BlockLength, _Smoothness, _Wear, _Rubber, _Wet, _PuddleSize;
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
                float block = max(_BlockLength, 0.1);

                // red and white blocks, filtered over the pixel; a dark joint between each
                float run = m.y / (block * 2.0);
                float red = MarinaPulse(run, 0.5, fp / (block * 2.0) * 1.5);
                float3 paint = lerp(_StripeColor.rgb, _BaseColor.rgb, red);
                float joint = MarinaLine((0.5 - abs(frac(m.y / block) - 0.5)) * block, 0.012, fp);

                // concrete grain under it all; the paint wears through in patches with chipped edges
                float2 grain;
                float3 concrete = MarinaAsphalt(m * 1.6, _ConcreteColor.rgb, fp, 0.25, grain);
                float chips = lerp(0.5, MapNoise(m * float2(9.0, 7.0)), MarinaKeep(fp, 0.08));
                float wearAt = 0.78 - _Wear * 0.3;
                float worn = smoothstep(wearAt, wearAt + 0.03 + fp * 0.5, MapFbm(m * float2(1.3, 0.55) + 4.2) * 0.75 + chips * 0.25);
                float paintTone = 0.92 + 0.08 * lerp(0.5, MapNoise(m * 3.1), MarinaKeep(fp, 0.25));
                float3 albedo = lerp(paint * paintTone, concrete, worn);
                albedo *= 1.0 - 0.55 * joint;
                float smoothness = lerp(_Smoothness, 0.25, worn);

                // rubber smeared along where cars ride over them
                float smear = smoothstep(0.55, 0.8, MapNoise(float2(m.x * 1.1, m.y * 0.09) + 2.7));
                smear *= lerp(0.5, MapNoise(float2(m.x * 4.0, m.y * 0.3)), MarinaKeep(fp, 0.3)) * 1.4 * _Rubber;
                albedo = lerp(albedo, _RubberColor.rgb, saturate(smear) * 0.8);

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float3 n = MarinaTilt(flat, tu, tv, grain * 0.35 * worn);

                float damp;
                float pool = MarinaPuddle(p.xz, _Wet * 0.8, _PuddleSize, fp, damp) * 0.6; // a crowned kerb only holds a film
                MarinaWetten(albedo, smoothness, n, flat, pool, damp, lerp(0.35, 1.0, worn));

                half3 colour = MarinaLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), (half)(1.0 - 0.3 * joint), (half3)0);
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
