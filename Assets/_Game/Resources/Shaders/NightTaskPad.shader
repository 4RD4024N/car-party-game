// where a hider works in the night hunt and round a bag a robber can take (LootPad, its dial empty): chalked and lit rings on the ground, a dial that fills round as the work goes (_Progress), notches
// that light one after another. A flat square laid on the ground, uv 0..1 across; world-lit by nothing: it is light
Shader "CarParty/Night Task Pad"
{
    Properties
    {
        _Color ("Light", Color) = (0.3, 1, 0.45, 1)
        _Progress ("Done", Range(0, 1)) = 0
        _Strength ("Strength", Float) = 1.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Progress, _Strength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 at : TEXCOORD0; float2 world : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.at = input.uv * 2.0 - 1.0;
                o.world = p.xz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Ring(float r, float middle, float half_, float soft) { return 1.0 - smoothstep(half_ - soft, half_ + soft, abs(r - middle)); }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.at), soft = max(fwidth(r), 0.003);
                float turn = frac(atan2(input.at.x, input.at.y) / 6.2831853 + 1.0);
                float worn = 0.62 + 0.55 * MapNoise(input.world * 2.6) * (0.6 + 0.4 * MapNoise(input.world * 9.0));
                bool open = _Progress < 0.995;
                // outer line with gaps, a thin one inside it, the dial between them in 24 notches
                float dash = smoothstep(0.03, 0.05, abs(frac(turn * 8.0 + _Time.y * 0.03) - 0.5));
                float outer = Ring(r, 0.95, 0.022, soft) * lerp(1.0, dash, open ? 1.0 : 0.0);
                float inner = Ring(r, 0.7, 0.008, soft);
                float slot = abs(frac(turn * 24.0) - 0.5) * 2.0;
                float notch = Ring(r, 0.82, 0.07, soft) * (1.0 - smoothstep(0.62, 0.7, slot));
                float lit = step((floor(turn * 24.0) + 0.5) / 24.0, _Progress);
                // a tool cross in the middle, chalk thin
                float2 a = abs(input.at);
                float cross_ = (1.0 - smoothstep(0.008, 0.008 + soft * 2.0, min(a.x, a.y))) * smoothstep(0.7, 0.66, max(a.x, a.y)) * smoothstep(0.3, 0.34, max(a.x, a.y));
                // a slow sweep of light outward while it waits
                float sweep = open ? pow(saturate(1.0 - abs(r - frac(_Time.y * 0.35) * 1.1) * 7.0), 2.0) * 0.16 * step(r, 0.95) : 0.0;
                float pool = saturate(1.0 - r) * 0.09;
                float light = (outer * 0.9 + inner * 0.55 + cross_ * 0.4) * worn + notch * lerp(0.1, 1.25, lit) + sweep + pool;
                float cover = saturate(outer + inner + notch * 0.7) * 0.45;
                // 0 for any distance means a scene without fog, not a thick one
                half fogKept = max(ComputeFogIntensity((half)0), ComputeFogIntensity((half)1)) > 0.0 ? ComputeFogIntensity(input.fog) : 1.0;
                return half4(_Color.rgb * light * _Strength * fogKept, cover * _Color.a * fogKept);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
