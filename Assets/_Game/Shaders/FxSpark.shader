// A hot dot (FxLibrary's sparks, embers, tracers, fireworks): drawn, not a picture, so it stays sharp at any size and stretch.
// A white-hot heart in a sheath of the particle's colour; the heart shrinks as the spark ages (it cools from the middle out),
// and every spark flickers at its own pace. Reads FxLibrary's spark vertex streams: TEXCOORD0.z age, .w the particle's
// random number; a trail (no such streams) draws as a steady streak.
Shader "CarParty/Fx Spark"
{
    Properties
    {
        [HDR] _BaseColor ("Tint", Color) = (4, 4, 4, 1)
        _Core ("White heart", Range(0, 3)) = 1.1
        _Flicker ("Flicker", Range(0, 1)) = 0.35
        _Sharp ("Sharpness", Range(2, 12)) = 5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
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
                half _Core, _Flicker, _Sharp;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvAgeSeed : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uvAgeSeed = input.uvAgeSeed;
                o.color = input.color;
                // each spark flickers at its own pace (done here: one value a spark, not a pixel)
                float seed = input.uvAgeSeed.w;
                half flick = 1.0 - _Flicker * (0.5 + 0.5 * sin(_Time.y * (23.0 + seed * 31.0) + seed * 97.0)) * saturate(input.uvAgeSeed.z * 4.0);
                o.color.rgb *= flick;
                o.fog = saturate(ComputeFogIntensity(ComputeFogFactor(o.positionCS.z)));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uvAgeSeed.xy * 2.0 - 1.0;
                float d2 = dot(c, c);
                // falls to nothing at the quad's edge: no square shows however far it is stretched
                half glow = saturate(exp(-d2 * _Sharp) - exp(-_Sharp)) / (1.0 - exp(-_Sharp));
                half age = saturate(i.uvAgeSeed.z);
                half heart = exp(-d2 * _Sharp * (4.0 + 10.0 * age)) * (1.0 - 0.7 * age);

                half3 tint = i.color.rgb * _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb = tint * glow + half3(1.0, 0.97, 0.9) * peak * heart * _Core;
                return half4(rgb * i.fog, i.color.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
