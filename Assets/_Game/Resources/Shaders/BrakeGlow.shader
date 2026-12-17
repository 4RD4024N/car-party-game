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
                float2 uv = input.uv;
                float r = length(uv);
                // the swept face of the disc: not the hat in the middle, fading at the edge
                float ring = smoothstep(0.38, 0.55, r) * (1.0 - smoothstep(0.82, 1.0, r));
                float h = saturate(_Heat);
                // hottest at the inner edge of the swept face, deep red toward the rim; the inner edge goes yellow-white as it heats
                half3 inner = lerp(half3(0.8, 0.1, 0.01), half3(1.0, 0.42, 0.06), smoothstep(0.2, 0.7, h));
                inner = lerp(inner, half3(1.0, 0.88, 0.6), smoothstep(0.75, 1.0, h));
                half3 outer = lerp(half3(0.4, 0.015, 0.0), half3(0.75, 0.08, 0.01), smoothstep(0.5, 1.0, h));
                half3 hot = lerp(inner, outer, smoothstep(0.45, 0.95, r));
                // hot spots round the disc that waver a little
                float a = atan2(uv.y, uv.x + 1e-5);
                float t = _Time.y;
                half flicker = 1.0 + 0.12 * sin(a * 5.0 + t * 11.0) * sin(a * 3.0 - t * 7.0);
                // soft glow spilling over the ring, kept inside the disc
                half halo = exp(-abs(r - 0.68) * 7.0) * 0.3 * (1.0 - smoothstep(0.88, 1.0, r));
                half3 colour = hot * (ring * flicker + halo) * smoothstep(0.04, 0.35, h) * 3.2;
                // soft cap: bright spots stay bright without burning to a flat wall
                colour = colour / (1.0 + colour * 0.15);
                // fog takes the glow away with distance, it does not paint it the fog's colour
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
