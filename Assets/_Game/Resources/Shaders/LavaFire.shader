// flames out of the burning city's windows (Lava_Flame): cut out of the sheets by rising noise, blown about more the higher they reach. Unlit, no blending,
// so hundreds of them need no sorting
// UV1: x across -1..1, y 0 at the foot .. 1 at the tip
Shader "CarParty/Lava Fire"
{
    Properties
    {
        [HDR] _Heart ("Heart", Color) = (1.75, 0.82, 0.13, 1)
        [HDR] _Body ("Body", Color) = (1.25, 0.26, 0.012, 1)
        [HDR] _Tip ("Tongues", Color) = (0.8, 0.075, 0.006, 1)
        _Climb ("Climb (flames / s)", Float) = 1.1
        _Sway ("Sway (m)", Float) = 0.5
        _FogBlend ("Fog over the glow", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Heart, _Body, _Tip;
            float _Climb, _Sway, _FogBlend;
        CBUFFER_END

        #include "TronCalderaShared.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 run : TEXCOORD1;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 run : TEXCOORD0;         // xy: the sheet, z: fog, w: which flame, roughly
            float3 normalWS : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
            float wind = _Time.y * 2.1 + p.x * 0.31 + p.z * 0.27;
            float high = input.run.y * input.run.y * _Sway;
            p.xz += float2(sin(wind) + 0.5 * sin(wind * 2.7), cos(wind * 0.8) + 0.5 * sin(wind * 2.3 + 1.0)) * high * 0.6;
            p.y += sin(wind * 3.1) * high * 0.4;
            o.positionCS = TransformWorldToHClip(p);
            o.run = float4(input.run, ComputeFogFactor(o.positionCS.z), (p.x + p.z) * 0.125);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return o;
        }

        // how hot it is here; below 0 there is no flame
        half Heat(Varyings input)
        {
            float x = input.run.x, up = input.run.y, climb = CalderaLoop(_Time.y * _Climb * 2.0);
            half broad = CalderaNoise(float2(x * 1.4 + input.run.w * 3.0, up * 2.0 - climb));
            half small = CalderaNoise(float2(x * 3.2 + input.run.w * 5.0 + 17.0, up * 4.0 - climb * 1.5));
            half lick = broad * 0.62 + small * 0.38;
            // narrows upward, its middle blown to and fro
            half wide = (1.0 - 0.72 * up) * (0.6 + 0.55 * lick);
            half body = 1.0 - abs(x + (broad - 0.5) * up * 1.1) / max(wide, 0.05);
            return min(body, (0.62 + 0.75 * lick - up) * 1.6);
        }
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

            half4 Frag(Varyings input) : SV_Target
            {
                half heat = Heat(input);
                clip(heat);
                heat *= 1.25 - 0.75 * input.run.y;
                half3 colour = lerp(_Tip.rgb, _Body.rgb, smoothstep(0.08, 0.3, heat));
                colour = lerp(colour, _Heart.rgb, smoothstep(0.42, 0.72, heat));
                colour = lerp(colour, MixFog(colour, input.run.z), _FogBlend);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target
            {
                clip(Heat(input));
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings input) : SV_Target
            {
                clip(Heat(input));
                float3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
