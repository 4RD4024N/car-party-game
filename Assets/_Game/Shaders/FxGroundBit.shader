// A bit of ground a tyre throws up (stones, clods, blades of grass, grains: a picture out of the debris atlas on a card
// facing the camera, the particle's colour painting it). Cut out, solid. Lit as the ground it came off is: by the sky and
// the sun, dark where the ground is in shadow, never by which way the card happens to face. Each bit is rounded a little:
// its sunward side lighter, the other darker, whichever way the card has spun.
Shader "CarParty/Fx Ground Bit"
{
    Properties
    {
        _BaseMap ("Atlas", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.5
        _Tiles ("Atlas tiles", Vector) = (4, 4, 0, 0)
        _Round ("Roundness", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog

            // sampled per corner from the shadow map, not the screen-space one
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Tiles;
                half4 _BaseColor;
                float _Cutoff, _Round;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half4 skyFog : TEXCOORD2;   // rgb: sky light, a: fog
                half4 sun : TEXCOORD3;      // rgb: sun light (shadowed), a: unused
                float2 sunOnScreen : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = input.uv;
                o.color = input.color;
                o.skyFog = half4(max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0), ComputeFogFactor(p.positionCS.z));
                Light sun = GetMainLight(TransformWorldToShadowCoord(p.positionWS));
                o.sun = half4(sun.color * sun.shadowAttenuation * saturate(sun.direction.y * 0.8 + 0.3), 0.0);
                o.sunOnScreen = mul((float3x3)UNITY_MATRIX_V, sun.direction).xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);

                // where in its own picture, and which way that picture lies on the screen (it spins)
                float2 tiled = i.uv * _Tiles.xy;
                float2 cell = frac(tiled) * 2.0 - 1.0;
                float2 dx = ddx(tiled), dy = ddy(tiled);
                float2 onScreen = float2(dot(cell, dx), dot(cell, dy)) / max(length(dx), 1e-6);
                #if UNITY_UV_STARTS_AT_TOP
                    onScreen.y = -onScreen.y;
                #endif
                half round01 = 1.0 + _Round * clamp(dot(onScreen, i.sunOnScreen), -1.0, 1.0);

                half3 albedo = tex.rgb * i.color.rgb * _BaseColor.rgb;
                half3 rgb = albedo * (i.skyFog.rgb + i.sun.rgb * round01);
                rgb = MixFog(rgb, i.skyFog.a);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
