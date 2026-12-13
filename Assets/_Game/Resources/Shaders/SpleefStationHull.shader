// the Space Station's hull parts (modules, nodes, capsules, dish, arm, truss, solar wings): palette colour under URP lighting, told
// apart by the palette colour itself. White and grey paint gets panel seams on the model's own grid (each panel a touch its own tone)
// and soft grime; gold is crinkled foil that glints; dark blue is glass (or solar cells, with their grid where _CellGrid is set) with a
// sheen at grazing angles; the warm windows glow. In the model's own frame, so it turns with the dish.
// The map sets _SeamDark (0 on the truss) and _CellGrid (the solar wings) per material.
Shader "CarParty/Spleef Station Hull"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.5
        _Metallic ("Paint metallic", Range(0, 1)) = 0.1
        _Panel ("Panel size (m)", Float) = 1.6
        _SeamWidth ("Seam width (m)", Float) = 0.05
        _SeamDark ("Seam darkness", Range(0, 1)) = 0.4
        _Tone ("Tone from panel to panel", Range(0, 0.3)) = 0.06
        _Grime ("Grime", Range(0, 1)) = 0.18
        _FoilScale ("Foil crinkles per metre", Float) = 5
        _FoilBump ("Foil crinkle", Range(0, 0.3)) = 0.15
        _GlassSmooth ("Glass smoothness", Range(0, 1)) = 0.92
        _Sheen ("Glass sheen", Range(0, 2)) = 0.5
        _CellGrid ("Solar cell pitch (m, 0 none)", Float) = 0
        _CellLine ("Solar cell line (m)", Float) = 0.035
        _WindowGlow ("Window glow", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness, _Metallic, _Panel, _SeamWidth, _SeamDark, _Tone, _Grime, _FoilScale, _FoilBump;
            float _GlassSmooth, _Sheen, _CellGrid, _CellLine, _WindowGlow;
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

            // a thin line's share of a pixel: reach metres from its middle, wide metres across, px the pixel's size there
            float Stripe(float reach, float wide, float px)
            {
                return saturate((wide * 0.5 - reach) / (2.0 * px) + 0.5) * saturate(wide / px);
            }

            float Crinkle(float2 p)
            {
                return MapNoise(p) * 0.65 + MapNoise(p * 2.7 + 5.2) * 0.35;
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float nv = saturate(dot(n, v));
                float3 l = SpleefLocal(input);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float hi = max(base.r, max(base.g, base.b));
                float lo = min(base.r, min(base.g, base.b));
                float sat = (hi - lo) / max(hi, 1e-3);

                // the face's plane in the model's own frame: the two axes across its strongest normal
                float3 nOS = normalize(mul(n, (float3x3)GetObjectToWorldMatrix()));
                float3 an = abs(nOS);
                float onX = step(an.y, an.x) * step(an.z, an.x);
                float onY = (1.0 - onX) * step(an.z, an.y);
                float onZ = 1.0 - onX - onY;
                float2 uv = onX * l.zy + onY * l.xz + onZ * l.xy;
                float3 axisU = onX * float3(0, 0, 1) + (1.0 - onX) * float3(1, 0, 0);
                float3 axisV = onY * float3(0, 0, 1) + (1.0 - onY) * float3(0, 1, 0);
                float face = onX + onY * 2.0 + onZ * 3.0 + (dot(nOS, float3(onX, onY, onZ)) > 0.0 ? 0.0 : 4.0);
                float px = max(length(fwidth(uv)) * 0.71, 1e-4);

                // what the palette colour is: gold foil, warm window, glass or solar cells, painted hull; the rest bare dark metal
                float gold = step(0.35, base.r) * step(base.b, 0.15 * base.r) * step(base.g, 0.85 * base.r);
                float warm = step(0.9, base.r) * step(0.25 * base.r, base.b) * step(base.b, 0.6 * base.r);
                float glass = step(base.r * 2.0, base.b) * step(hi, 0.15);
                float paint = (1.0 - gold) * (1.0 - warm) * (1.0 - glass) * step(0.2, hi) * step(sat, 0.25);

                // panels: seams on the face's grid, a tone each, grime in soft drifts
                float2 cell = uv / max(_Panel, 0.05);
                float2 panelId = floor(cell);
                float2 inPanel = cell - panelId;
                float toSeam = min(min(inPanel.x, 1.0 - inPanel.x), min(inPanel.y, 1.0 - inPanel.y)) * _Panel;
                float seam = Stripe(toSeam, _SeamWidth, px) * paint;
                float tone = 1.0 + (MapHash21(panelId + face * 17.3) - 0.5) * 2.0 * _Tone;
                float grime = smoothstep(0.45, 0.85, MapFbm(uv * 0.18 + face * 3.1)) * _Grime;

                half3 albedo = base;
                albedo *= lerp(1.0, tone, paint) * (1.0 - grime * (paint + (1.0 - paint) * 0.5));
                albedo *= 1.0 - _SeamDark * seam;
                half metallic = lerp(0.6, _Metallic, paint);
                half smoothness = lerp(0.4, _Smoothness, paint) * (1.0 - 0.5 * seam) - grime * 0.2;

                // gold foil: crumpled, so it catches the sun in flecks; the crinkles go before they shimmer
                float3 tu = normalize(mul((float3x3)GetObjectToWorldMatrix(), axisU));
                float3 tv = normalize(mul((float3x3)GetObjectToWorldMatrix(), axisV));
                UNITY_BRANCH
                if (gold > 0.5)
                {
                    float2 fp = uv * _FoilScale;
                    float e = 0.15;
                    float h0 = Crinkle(fp);
                    float hu = Crinkle(fp + float2(e, 0.0));
                    float hv = Crinkle(fp + float2(0.0, e));
                    float keep = saturate(1.0 - px * _FoilScale * 1.5);
                    n = SpleefBend(n, tu, tv, h0, hu, hv, e, _FoilBump * keep);
                    albedo *= 0.8 + 0.4 * h0;
                    metallic = 1.0;
                    smoothness = 0.7 + 0.15 * h0;
                }

                // glass and solar cells: smooth, a sheen at grazing angles; the cells' grid where the wing asks for it
                float rim = pow(1.0 - nv, 3.0);
                float gridLine = 0.0;
                if (_CellGrid > 0.0)
                {
                    float2 g = uv / _CellGrid;
                    float2 toLine = abs(frac(g + 0.5) - 0.5) * _CellGrid;
                    gridLine = Stripe(min(toLine.x, toLine.y), _CellLine, px) * glass;
                }
                albedo = lerp(albedo, albedo * (1.0 + rim * _Sheen * 3.0), glass);
                albedo = lerp(albedo, half3(0.3, 0.32, 0.35), gridLine * 0.8);
                metallic = lerp(metallic, lerp(0.25, 0.9, gridLine), glass);
                smoothness = lerp(smoothness, _GlassSmooth * (1.0 - 0.3 * gridLine), glass);

                half3 emission = base * (warm * _WindowGlow);

                half3 colour = SpleefLit(input, n, v, albedo, metallic, saturate(smoothness), 1.0, emission);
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
