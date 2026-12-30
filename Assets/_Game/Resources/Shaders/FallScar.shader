// what a thing leaves on the road where it came down (rising lava's climb): the ground charred to a ragged edge and split, embers in the splits while _Heat lasts
// the mesh runs -1..1 both ways
Shader "CarParty/Fall Scar"
{
    Properties
    {
        _Heat ("Still hot", Range(0, 1)) = 1
        _Seed ("Its own shape", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat, _Seed;
            CBUFFER_END

            #include "Assets/_Game/Shaders/MapShared.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 place : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.place = input.positionOS.xz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.place, own = p + _Seed;
                float r = length(p) + (MapNoise(own * 3.1) - 0.5) * 0.34 + (MapNoise(own * 9.0) - 0.5) * 0.12;
                half burnt = 1.0 - smoothstep(0.45, 0.92, r);
                // splits running out from the middle and across it
                float gap = MapCrack(own * 2.6 + (MapNoise(own * 5.0) - 0.5) * 0.5);
                float pixel = max(fwidth(own.x), fwidth(own.y)) * 2.6;
                half split = 1.0 - smoothstep(0.02, 0.09 + pixel, gap);
                half inner = 1.0 - smoothstep(0.2, 0.8, r);
                half ember = saturate(split * inner * 1.3 + inner * inner * 0.12) * _Heat;
                half3 colour = half3(0.022, 0.018, 0.02) * (1.0 - 0.6 * split);
                colour += lerp(half3(0.9, 0.09, 0.01), half3(1.8, 0.48, 0.06), ember * _Heat) * ember;
                return half4(colour, saturate(max(burnt * 0.82, ember)));
            }
            ENDHLSL
        }
    }
}
