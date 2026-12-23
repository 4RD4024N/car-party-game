// lava falls of the Volcano Caldera tron map (TronCalderaLava model): melt running down from the rim with crust plates on it, unlit
// UV1 from the model (TronCaldera.py): x across the fall -1..1, y metres run from its top
Shader "CarParty/Tron Caldera Lava"
{
    Properties
    {
        [HDR] _Hot ("Melt", Color) = (1, 0.5, 0.1, 1)
        _Crust ("Crust", Color) = (0.05, 0.022, 0.02, 1)
        _Glow ("Glow", Float) = 2.2
        _Scale ("Plate size (m)", Float) = 2.4
        _Width ("Half a fall across (m)", Float) = 2.6
        _Flow ("Flow (m / s)", Float) = 3
        _Open ("Open melt down the middle", Range(0, 1)) = 0.9
        _OpenBank ("Open melt at the banks", Range(0, 1)) = 0.3
        _Cool ("Crusts over down the fall (m)", Float) = 180
        _Threads ("Bright threads in the melt", Range(0, 1)) = 0.3
        [HDR] _Edge ("Crust edge", Color) = (1.6, 0.42, 0.04, 1)
        _EdgeBand ("Crust edge band", Range(0, 1)) = 0.6
        _FogBlend ("Fog over the glow", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Hot, _Crust, _Edge;
            float _Glow, _Scale, _Width, _Flow, _Open, _OpenBank, _Cool, _Threads, _EdgeBand, _FogBlend;
        CBUFFER_END

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 run : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 runFog : TEXCOORD0;      // xy: across and metres down the fall, z: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.runFog = float3(input.run, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float across = input.runFog.x, down = input.runFog.y;
                float size = max(_Scale, 0.1);
                float2 still = float2(across * _Width, down) / size;
                float2 p = still - float2(0.0, CalderaLoop(t * _Flow / size));

                half bank = saturate(abs(across));
                bank *= bank;
                half open = lerp(_Open, _OpenBank, bank) * (1.0 - 0.4 * saturate(down / max(_Cool, 1.0)));
                half grain;
                half heat = CalderaLava(p, still, t, open, grain);

                // bright threads: skipped where the bank or crust hides them, and far off where a thread is under a pixel
                float2 fast = float2(still.x * 2.5, still.y * 0.25 - CalderaLoop(t * _Flow * 0.5 / size));
                float2 pixel = fwidth(fast);
                half sharp = saturate(1.5 - 2.0 * max(pixel.x, pixel.y));
                half weight = _Threads * (1.0 - bank) * smoothstep(0.4, 0.7, heat) * sharp;
                [branch] if (weight > 0.004)
                {
                    half thread = CalderaNoise(fast) - 0.5;
                    heat = saturate(heat + thread * weight);
                }

                half3 color = CalderaLavaColor(heat, grain, _Hot.rgb, _Crust.rgb, _Glow);
                // a saturated orange rim where the melt meets the crust
                half rim = smoothstep(0.5, 0.55, heat) * (1.0 - smoothstep(0.62, 0.68, heat));
                color = lerp(color, _Edge.rgb, rim * _EdgeBand);
                // keep the hottest joints under about 3 so bloom does not wash them white; hue is kept
                half peak = max(color.r, max(color.g, color.b));
                color *= min(1.0, 3.0 / max(peak, 1e-3));
                color = lerp(color, MixFog(color, input.runFog.z), _FogBlend);
                return half4(color, 1);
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
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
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
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
