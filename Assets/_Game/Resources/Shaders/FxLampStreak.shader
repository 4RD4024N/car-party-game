// a lamp smeared into light behind a boosting car (BoostTrails, on a TrailRenderer: v across it; how far along it from
// the lamp comes in the colour's alpha, which the trail's gradient runs from 1 at the lamp to 0 at the tail):
// the lamp's own colour, even across the lamp's width with soft edges, brightest at the lamp and gone well before the tail.
// Additive
Shader "CarParty/Fx Lamp Streak"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Range(0, 6)) = 0.9
        _Edge ("Soft edge (share of the half width)", Range(0.05, 1)) = 0.6
        _Tail ("Fade along (higher is shorter)", Range(0.3, 4)) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Glow, _Edge, _Tail;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float fog : TEXCOORD2;
                float along : TEXCOORD3;        // 0 at the lamp, 1 at the tail
            };

            // m from the camera: a streak right at the lens fades instead of laying a bar over the view
            static const float NearFadeStart = 0.4, NearFadeEnd = 2.0;

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.along = 1.0 - input.color.a;
                o.color = half4(input.color.rgb * _BaseColor.rgb, _BaseColor.a * smoothstep(NearFadeStart, NearFadeEnd, o.positionCS.w));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float along = saturate(i.along);
                float across = abs(i.uv.y * 2.0 - 1.0);
                float band = smoothstep(1.0, 1.0 - _Edge, across);
                // a quick fade-in, so it starts at the lens and not before it
                float fade = pow(1.0 - along, _Tail) * smoothstep(0.0, 0.025, along);
                half3 rgb = i.color.rgb * (band * fade * _Glow * i.color.a);
                // fog swallows it with distance, to black: it only ever adds light
                rgb = MixFogColor(rgb, half3(0.0, 0.0, 0.0), i.fog);
                return half4(rgb, 0.0);
            }
            ENDHLSL
        }
    }
}
