// the kitchenware of the Spleef map Giant Kitchen (oven, baking tray, whisk, pot, bowl, jars, eggs, fridge): what each bit is made of is
// read from its palette colour. Grey is brushed steel (horizontal lathe lines on the sides, one way across the tops, a few smudges),
// pale warm is paper or shell (matte, the tray's baking paper creased), near black is satin plastic, bright orange is the oven's
// heating strip (glows, brighter while the oven heats: _Heat each frame from SpleefKitchenRig), any other colour glossy enamel or glass.
// Static scenery: the patterns are in the world. Steel is not metallic and _Smudge stays 0 (ART_DIRECTION: metallic 0, no smudges).
Shader "CarParty/Spleef Kitchen Ware"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Metal ("Steel metallic", Range(0, 1)) = 0
        _SteelGloss ("Steel smoothness", Range(0, 1)) = 0.45
        _Brush ("Brushing", Range(0, 1)) = 0.6
        _BrushScale ("Brush scale", Float) = 1
        _Smudge ("Smudges", Range(0, 1)) = 0
        _Glaze ("Enamel smoothness", Range(0, 1)) = 0.5
        _Matte ("Paper smoothness", Range(0, 1)) = 0.22
        _Crinkle ("Paper creases", Range(0, 1)) = 0
        _Dark ("Plastic smoothness", Range(0, 1)) = 0.45
        _Element ("Heating strip glow", Float) = 1.2
        _Heat ("Oven heat", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Metal, _SteelGloss, _Brush, _BrushScale, _Smudge, _Glaze, _Matte, _Crinkle, _Dark, _Element, _Heat;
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

                // what the colour is made of (linear palette values)
                float hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                float sat = (hi - lo) / max(hi, 1e-3);
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float neutral = 1.0 - smoothstep(0.1, 0.18, sat);
                float dark = 1.0 - smoothstep(0.05, 0.09, lum);
                float steel = neutral * (1.0 - dark) * (1.0 - smoothstep(0.68, 0.76, lum));
                float strip = smoothstep(0.85, 0.95, albedo.r) * (1.0 - smoothstep(0.32, 0.45, albedo.g)) * (1.0 - smoothstep(0.1, 0.2, albedo.b));
                float paper = smoothstep(0.28, 0.34, sat) * (1.0 - smoothstep(0.58, 0.64, sat)) * smoothstep(0.42, 0.5, lum)
                    * step(albedo.b * 1.4, albedo.r) * (1.0 - strip);
                float enamel = saturate(1.0 - steel - dark - strip - paper);

                // brushing: round the sides (lathe lines), one way across the tops
                float level = smoothstep(0.6, 0.85, abs(n.y));
                float2 bq = lerp(float2(p.y, p.x + p.z), float2(p.z, p.x), level) * _BrushScale;
                float detail = saturate(1.5 - length(fwidth(bq)) * 5.0);
                float streak = MapNoise(float2(bq.x * 2.5, bq.y * 0.04)) * 0.65 + MapNoise(float2(bq.x * 7.0, bq.y * 0.1) + 13.0) * 0.35;
                streak = lerp(0.5, streak, detail * _Brush);
                float smudge = smoothstep(0.55, 0.8, MapFbm(float2(p.x + p.y * 0.7, p.z - p.y * 0.7) * 0.05)) * _Smudge;
                albedo *= lerp(1.0, lerp(0.9, 1.06, streak), steel);

                // the baking paper's creases on flat paper
                float crinkle = _Crinkle * paper * level * detail;
                if (crinkle > 0.001)
                {
                    float3 tu, tv;
                    SpleefTangents(n, tu, tv);
                    const float e = 0.3;
                    float2 c = float2(dot(p, tu), dot(p, tv)) * 0.09;
                    float h0 = 1.0 - abs(2.0 * MapNoise(c) - 1.0);
                    float hu = 1.0 - abs(2.0 * MapNoise(c + float2(e * 0.09, 0.0)) - 1.0);
                    float hv = 1.0 - abs(2.0 * MapNoise(c + float2(0.0, e * 0.09)) - 1.0);
                    n = SpleefBend(n, tu, tv, h0, hu, hv, e, crinkle * 1.5);
                }

                float steelGloss = _SteelGloss + (streak - 0.5) * 0.3 - smudge * 0.3;
                float smoothness = steel * steelGloss + enamel * _Glaze + paper * _Matte + dark * _Dark + strip * 0.4;
                float metallic = steel * _Metal;
                float3 emission = albedo * strip * _Element * (1.0 + 2.5 * _Heat);

                half3 colour = SpleefLit(input, n, v, (half3)albedo, (half)metallic, (half)saturate(smoothness), 1, (half3)emission);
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
