// the race tracks' kerbs: painted blocks (filtered, even tone far off), paint chipped to concrete where wheels run,
// black rubber streaks on the road half, earth thrown up on the outer edge.
// UV0 is the track's metres (y along); UV1.x is beyond 0..1 out here, which gives the distance from the road's edge
Shader "CarParty/Race Kerb"
{
    Properties
    {
        _ColorA ("Paint A", Color) = (0.72, 0.08, 0.06, 1)
        _ColorB ("Paint B", Color) = (0.85, 0.85, 0.82, 1)
        _Concrete ("Concrete under", Color) = (0.48, 0.47, 0.44, 1)
        _DirtColor ("Earth on the outer edge", Color) = (0.33, 0.27, 0.19, 1)
        _StripeLength ("Block length (m)", Float) = 1.5
        _Wear ("Chipped paint", Range(0, 1)) = 0.35
        _Rubber ("Rubber", Range(0, 1)) = 0.5
        _Dirt ("Earth", Range(0, 1)) = 0.4
        _KerbWidth ("Kerb width (m)", Float) = 1.2
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.42
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB, _Concrete, _DirtColor;
            float _StripeLength, _Wear, _Rubber, _Dirt, _KerbWidth, _Smoothness, _DetailFar;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float along = input.uv.y;

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.08) * near;
                float small = RaceKeep(fp, 0.3) * near;
                float mid = RaceKeep(fp, 1.2);

                // 0 at the kerb's road side, 1 at its outer edge
                float width = RaceRoadWidth(input.uv, 12.0);
                float t = saturate((RaceBeyondEdge(input.uv, width) - 0.2) / max(_KerbWidth, 0.2));

                float period = 2.0 * max(_StripeLength, 0.1);
                float stripe = RaceStripe(along / period, max(fwidth(along), 1e-4) / period);
                float block = floor(along / period * 2.0);
                float3 paint = lerp(_ColorA.rgb, _ColorB.rgb, stripe);
                // each block repainted at its own time: a touch brighter or duller
                paint *= 0.93 + 0.14 * lerp(0.5, MapHash21(float2(block, 5.3)), mid);
                float mottle = lerp(0.5, MapNoise(w * 1.7 + 4.0), mid);
                float grain = lerp(0.5, MapNoise(w * 13.0), fine);
                paint *= (0.92 + 0.16 * mottle) * (0.94 + 0.12 * grain);

                // paint rubbed dull by tyres: fine lines that run along the kerb, bunched into the lanes wheels take
                float across = RaceBeyondEdge(input.uv, width);
                float lane = across + (MapNoise(float2(along * 0.35 + 3.0, 8.0)) - 0.5) * 0.25;
                float lines = MapNoise(float2(lane * 26.0 + 2.0, along * 0.45 + 2.0)) * 0.6 + MapNoise(float2(lane * 61.0 + 7.0, along * 0.9 + 5.0)) * 0.4;
                lines = lerp(0.5, lines, RaceKeep(fp, 0.035) * near);
                float worn = _Wear * (1.1 - 0.65 * t) * (0.6 + 0.7 * MapFbm(w * 0.2));
                float lanes = 0.45 + 0.55 * smoothstep(0.3, 0.7, MapNoise(float2(lane * 4.5 + 1.0, along * 0.12 + 4.0)));
                float rubbed = 0.92 * (1.0 - exp(-worn * 4.2 * lanes * (0.1 + 2.5 * lines * sqrt(lines))));
                float3 albedo = lerp(paint, paint * 0.45 + float3(0.048, 0.046, 0.042), rubbed);

                // chips down to the concrete, dark and small, only where a wheel strikes an edge: the road side and the blocks' joints
                float2 r = float2(0.8 * w.x + 0.6 * w.y, -0.6 * w.x + 0.8 * w.y);
                float nibble = lerp(0.5, MapNoise(r * 31.0 + 9.0), RaceKeep(fp, 0.035));
                float joint = abs(frac(along / period * 2.0 + 0.5) - 0.5) * _StripeLength;
                float edge = min(joint * 1.3 + 0.12 * t, across + 0.015);
                float bite = (MapNoise(r * 11.0 + 5.0) * 0.65 + nibble * 0.35 - 0.36) * 0.42 * saturate(_Wear * 2.6) - edge;
                float soft = max(0.006, fwidth(bite) * 0.75); // never thinner than the pixel
                float chip = smoothstep(-soft, soft, bite) * RaceKeep(fp, 0.07) * near * 0.9;
                albedo = lerp(albedo, _Concrete.rgb * 0.55 * (0.75 + 0.5 * nibble), chip);

                // rubber in streaks, heaviest at the road side
                float streak = MapNoise(float2(t * 9.0 + w.x * 0.01, along * 0.08)) * MapNoise(float2(t * 3.0 + 7.0, along * 0.21 + w.y * 0.01));
                streak = lerp(0.2, smoothstep(0.2, 0.55, streak), small);
                float rubber = streak * (1.0 - smoothstep(0.3, 0.8, t)) * _Rubber * (0.5 + 0.7 * MapFbm(float2(along * 0.03, 2.0)));
                albedo *= 1.0 - 0.7 * saturate(rubber);

                float dirt = smoothstep(0.65, 1.0, t + (MapNoise(w * 2.2) - 0.5) * 0.35) * _Dirt;
                albedo = lerp(albedo, _DirtColor.rgb * (0.85 + 0.3 * mottle), dirt * 0.75);

                float smoothness = lerp(lerp(_Smoothness, 0.26, rubbed), 0.18, chip);
                smoothness = lerp(smoothness, 0.32, saturate(rubber));
                smoothness = lerp(smoothness, 0.08, dirt);

                float3 tu, tv;
                RaceTangents(n, tu, tv);
                const float stride = 0.03;
                float h0 = MapNoise(w * 6.0 + 2.0);
                float hu = MapNoise((w + tu.xz * stride) * 6.0 + 2.0);
                float hv = MapNoise((w + tv.xz * stride) * 6.0 + 2.0);
                n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.04 * _Wear * small);

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)saturate(smoothness), 1);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
