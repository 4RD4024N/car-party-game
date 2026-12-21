// a lamp smeared into light behind a boosting car (BoostTrails, on a TrailRenderer: v across it; how far along it from
// the lamp comes in the colour's alpha, which the trail's gradient runs from 1 at the lamp to 0 at the tail):
// a white-hot thread in the middle, the lamp's colour glowing round it, brightest at the lamp and thinning to nothing at
// the tail, with light running back along it in uneven pulses. Additive, HDR, so the bloom takes it
Shader "CarParty/Fx Lamp Streak"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Range(0, 6)) = 1.8
        _Core ("White-hot thread", Range(0, 8)) = 2.6
        _Spread ("Glow width (lower is wider)", Range(1, 20)) = 5
        _Thread ("Thread width (lower is wider)", Range(10, 200)) = 55
        _Flow ("Pulses running back (per second)", Range(0, 20)) = 7
        _Pulse ("Pulse depth", Range(0, 1)) = 0.35
        _Tail ("Fade along (higher is shorter)", Range(0.3, 4)) = 1.4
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
                half _Glow, _Core, _Spread, _Thread, _Flow, _Pulse, _Tail;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float fog : TEXCOORD2;
                float seed : TEXCOORD3;
                float along : TEXCOORD4;        // 0 at the lamp, 1 at the tail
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
                // each streak pulses on its own: its world origin, which is the lamp it trails from
                float3 origin = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                o.seed = frac(dot(origin, float3(0.173, 0.311, 0.257)));
                return o;
            }

            float Hash1(float n)
            {
                n = frac(n * 0.1031);
                n *= n + 33.33;
                return frac(n * (n + n));
            }

            float Noise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash1(i), Hash1(i + 1.0), f);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float along = saturate(i.along);
                float across = i.uv.y * 2.0 - 1.0;

                // narrower toward the tail, as the width curve already is, so the thread stays inside the glow
                float pinch = lerp(1.0, 1.8, along);
                float glow = exp(-across * across * _Spread * pinch);
                float thread = exp(-across * across * _Thread * pinch);

                // brightest at the lamp, gone at the tail; a quick fade-in so it starts at the lens, not before it
                float fade = pow(1.0 - along, _Tail) * smoothstep(0.0, 0.025, along);
                float hot = exp(-along * 5.0);

                // light runs back along the streak in uneven pulses, stronger away from the lamp
                float run = along * 14.0 - _Time.y * _Flow + i.seed * 31.0;
                float pulse = Noise1(run) * 0.65 + Noise1(run * 2.3 + 7.1) * 0.35;
                float beat = lerp(1.0, 0.55 + 0.9 * pulse, _Pulse * smoothstep(0.02, 0.35, along));

                half3 colour = i.color.rgb;
                half3 white = lerp(colour, half3(1.0, 1.0, 1.0), 0.7);
                half3 rgb = colour * glow * _Glow * beat + white * thread * _Core * (0.35 + 0.65 * hot) * lerp(1.0, beat, 0.5);
                rgb *= fade * i.color.a;
                // fog swallows it with distance, to black: it only ever adds light
                rgb = MixFogColor(rgb, half3(0.0, 0.0, 0.0), i.fog);
                return half4(rgb, 0.0);
            }
            ENDHLSL
        }
    }
}
