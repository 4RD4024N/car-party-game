// underglow pool on the ground (Cars.NeonUnderglow): an additive rounded rectangle, full under the car, fading out past its edge
Shader "Hidden/CarParty/Neon Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.2, 0.6, 1)
        _Fade ("Fade", Float) = 1
        _Size ("Size (m)", Vector) = (2.6, 5, 0, 0)
        _Spread ("Spread (m)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            // lies on the ground: pulled forward so it wins over it
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Fade;
                float4 _Size;
                float _Spread;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - 0.5) * _Size.xy;
                float2 inner = max(_Size.xy * 0.5 - _Spread, 0.01);
                float d = length(max(abs(p) - inner, 0.0)) / max(_Spread, 0.01);
                float a = saturate(1.0 - d);
                a = a * a * (3.0 - 2.0 * a);
                half3 colour = _Color.rgb * a * saturate(_Fade);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
