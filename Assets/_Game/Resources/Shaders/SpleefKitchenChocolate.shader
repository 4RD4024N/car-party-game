// chocolate of Spleef map Giant Kitchen (GiantKitchenMap): the bar's squares, and the melted pool under them (_Pool 1)
// a groove and a cocoa bean are pressed into each square's top, drawn here in the square's own frame so they shake, sink and fall with it
// _Heat (each frame, SpleefKitchenRig): the oven's side softens and shines
Shader "CarParty/Spleef Kitchen Chocolate"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Dark ("Dark chocolate", Color) = (0.33, 0.17, 0.1, 1)
        _Milk ("Milk chocolate", Color) = (0.47, 0.27, 0.155, 1)
        _Gloss ("Smoothness", Range(0, 1)) = 0.58
        _Pressed ("Groove and stamp", Range(0, 1)) = 1
        _Pool ("Melted pool", Range(0, 1)) = 0
        _Grid ("Grid (origin x, origin z, cell size)", Vector) = (0, 0, 8, 0)
        _MeltZ ("Oven side edge (world z)", Float) = 100000
        _MeltReach ("Softened reach (m)", Float) = 24
        _Heat ("Oven heat", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Dark, _Milk;
            float4 _Grid;
            float _Gloss, _Pressed, _Pool, _MeltZ, _MeltReach, _Heat;
        CBUFFER_END

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_local _ SPLEEF_FLOOR
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // height of the pressed top at a point of the square (m from its middle)
            float Pressed(float2 p, float bean_)
            {
                float2 b = abs(p) - 2.05;
                float edge = length(max(b, 0.0)) + min(max(b.x, b.y), 0.0) - 0.4;
                float h = -smoothstep(0.17, 0.0, abs(edge));
                // a cocoa bean lying across the middle, ribbed along
                float2 q = float2(p.x + p.y, p.y - p.x) * 0.70711;
                float bean = 1.0 - length(q / float2(1.25, 0.72));
                float rib = 0.5 + 0.5 * cos(q.y / max(sqrt(saturate(1.0 - q.x * q.x / 1.56)), 0.25) * 13.0);
                h += bean_ * smoothstep(0.0, 0.3, bean) * (0.65 + 0.35 * rib);
            #ifdef SPLEEF_FLOOR
                // the big square's rim rolls over into the gap to the next
                float rim = 0.5 * _Grid.z - max(abs(p.x), abs(p.y)), low = saturate(1.0 - rim / 0.34);
                h -= 3.4 * low * low;
            #endif
                return h;
            }

            // slow folds of the pool
            float2 Folds(float2 q)
            {
                float2 bend = float2(MapNoise(q * 0.045 + _Time.y * 0.02), MapNoise(q * 0.045 + 5.3 - _Time.y * 0.024)) * 2.6;
                return float2(MapNoise(q * 0.09 + bend), MapNoise(q * 0.17 + bend * 1.7 + 9.0));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
            #ifdef SPLEEF_FLOOR
                SpleefSettle(input);
            #endif
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float top = smoothstep(0.7, 0.95, _Pool > 0.5 ? n.y : n.y);
                half3 albedo;
                float smoothness = _Gloss, shade = 1.0;
                if (_Pool > 0.5)
                {
                    float2 f = Folds(p.xz);
                    float2 fx = Folds(p.xz + float2(0.6, 0.0)), fz = Folds(p.xz + float2(0.0, 0.6));
                    float line_ = abs(frac(f.x * 5.0) - 0.5) * 2.0, w = max(fwidth(f.x * 5.0) * 2.0, 0.08);
                    albedo = lerp(_Dark.rgb, _Milk.rgb, smoothstep(0.62 - w, 0.62 + w, line_) * smoothstep(0.35, 0.6, f.y));
                    n = SpleefBend(n, float3(1, 0, 0), float3(0, 0, 1), f.x, fx.x, fz.x, 0.6, 1.6);
                    smoothness = 0.84;
                }
                else
                {
                    float3 lp = SpleefLocal(input);
                    float2 slot = floor((input.pivotWS.xz - _Grid.xy) / max(_Grid.z, 0.01));
                    float checker = frac((slot.x + slot.y) * 0.5) * 2.0;
                    float2 q = lp.xz + MapHash22(slot + 0.37) * 41.0;
                    albedo = lerp(_Dark.rgb, _Milk.rgb, checker * 0.55 + 0.12 * MapHash21(slot + 3.1)) * lerp(0.93, 1.07, MapFbm(q * 0.5));
                    float seen = saturate(1.6 - length(fwidth(lp.xz)) * 7.0) * top * _Pressed;
                    const float e = 0.03;
                    // a bean on one square in five, the rest plain
                    float bean = step(MapHash21(slot + 7.9), 0.2);
                    float h0 = Pressed(lp.xz, bean), hx = Pressed(lp.xz + float2(e, 0.0), bean), hz = Pressed(lp.xz + float2(0.0, e), bean);
                    float3 ax = SPLEEF_AX, az = SPLEEF_AZ;
                    n = SpleefBend(n, ax, az, h0, hx, hz, e, 0.085 * seen);
                    shade = 1.0 - 0.45 * saturate(-h0) * top * _Pressed;
                    albedo *= shade * lerp(0.6, 1.0, saturate(input.uv2.y));
                    // soft waves left by the mould
                    n = SpleefBend(n, ax, az, MapNoise(q * 0.45), MapNoise((q + float2(0.3, 0.0)) * 0.45), MapNoise((q + float2(0.0, 0.3)) * 0.45), 0.3, 0.05 * top);
                }
                albedo *= _BaseColor.rgb;
                float melt = _Heat * saturate(1.0 - (_MeltZ - input.pivotWS.z) / max(_MeltReach, 0.01)) * (1.0 - _Pool);
                smoothness = lerp(smoothness, 0.86, melt);

                // the room mirrored in it would grey it: half of that is given back as the chocolate's own warm light
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                half3 emission = albedo * SampleSH(n) * 0.5 + _Milk.rgb * half3(1.0, 0.75, 0.55) * sun.color * (rim * 0.06 * sun.shadowAttenuation);
                float glint = smoothstep(0.94, 0.985, saturate(dot(n, normalize(sun.direction + v)))) * sun.shadowAttenuation;
                emission += half3(1.0, 0.86, 0.72) * glint * lerp(0.16, 0.3, _Pool);
                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, 0.5, emission);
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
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
            #pragma multi_compile_local _ SPLEEF_FLOOR
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
