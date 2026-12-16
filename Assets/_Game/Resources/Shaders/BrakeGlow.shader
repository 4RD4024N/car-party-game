// hot brake disc (Cars.BrakeGlow): an additive ring on the wheel's own disc, or a stand-in behind the spokes; dark red when warm, orange to yellow when hot
Shader "Hidden/CarParty/Brake Glow"
{
    Properties
    {
        _Heat ("Heat", Float) = 0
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
            // drawn on the wheel's own disc faces: pulled a hair forward so it wins over the surface it lies on
            Offset -1, -1
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv * 2.0 - 1.0;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.uv);
                // the swept face of the disc: not the hat in the middle, fading at the edge
                float ring = smoothstep(0.38, 0.55, r) * (1.0 - smoothstep(0.82, 1.0, r));
                float h = saturate(_Heat);
                half3 hot = lerp(half3(0.55, 0.03, 0.0), half3(1.0, 0.32, 0.04), smoothstep(0.2, 0.7, h));
                hot = lerp(hot, half3(1.0, 0.7, 0.25), smoothstep(0.75, 1.0, h));
                half3 colour = hot * ring * smoothstep(0.04, 0.35, h) * 3.0;
                // fog takes the glow away with distance, it does not paint it the fog's colour
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
