// the shadow gathering under something about to land (rising lava's climb): a dark disc or a car's oblong on the road, about 1 across each way
// _Dark: how black, _Soft: how much of it is soft edge. An ember rim, brighter the sooner it lands, shows it on road that lies in shade itself
Shader "CarParty/Fall Shadow"
{
    Properties
    {
        _Dark ("How black", Range(0, 1)) = 0.6
        _Soft ("Soft edge", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                float _Dark, _Soft;
            CBUFFER_END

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
                // between a disc and a box, so that it does for a rock and a car
                float2 p = i.place * i.place;
                float r = pow(p.x * abs(i.place.x) + p.y * abs(i.place.y), 1.0 / 3.0);
                float cover = 1.0 - smoothstep(1.0 - max(_Soft, 0.04), 1.0, r);
                float at = (r - 0.91) / 0.075;
                float rim = exp(-at * at) * saturate(_Dark * 1.5 - 0.4);
                return half4(lerp(half3(0.012, 0.008, 0.014), half3(1.7, 0.33, 0.035), rim), max(cover * _Dark, rim * 0.95));
            }
            ENDHLSL
        }
    }
}
