// water flung off by wheels and splashes: strands drawn out along their way that thin, neck and break into drops with age,
// lit by the sun and sky. Stretched billboards: uv.x along the way it flies. Streams: TEXCOORD0.xy uv, .z age (0..1), .w random
Shader "CarParty/Fx Water Spray"
{
    Properties
    {
        _Tint ("Water", Color) = (0.55, 0.74, 0.82, 1)
        _Foam ("Whitewater", Color) = (0.95, 0.98, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Foam;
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
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                half3 light : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = input.color;
                o.uvAgeSeed = input.uvAgeSeed;
                Light sun = GetMainLight();
                // the maps' suns are bright: kept under white so the spray never glows
                o.light = min(sun.color, half3(1.1, 1.08, 1.02)) * 0.62 + SampleSH(half3(0, 1, 0)) * 0.75;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = saturate(input.uvAgeSeed.z), seed = input.uvAgeSeed.w * 37.0;
                float2 p = input.uvAgeSeed.xy * 2 - 1;
                float ends = saturate(1 - p.x * p.x);

                float cover = 0, thick = 0, shine = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 h = float2(Hash(float2(seed + i, 1.7)), Hash(float2(seed - i, 4.3)));
                    // each wanders a little across the way, and they fan out behind
                    float middle = (h.x - 0.5) * 1.15 * (0.55 + 0.45 * age) + (Noise(float2(p.x * 1.7 + h.y * 19, seed + i)) - 0.5) * 0.34;
                    // necks where it is about to break; past that only the thick places are left, as drops
                    float bead = Noise(float2(p.x * (3.2 + 2.0 * h.y) + h.x * 31, seed * 1.3 + i));
                    float wide = lerp(0.2, 0.09, h.y) * sqrt(ends) * saturate(0.35 + bead * 1.1 - age * (0.75 + 0.5 * h.x));
                    float d = abs(p.y - middle);
                    float soft = max(fwidth(p.y) * 1.2, 0.012);
                    float in_ = 1 - smoothstep(wide - soft, wide + soft, d);
                    in_ *= step(0.004, wide);
                    cover = max(cover, in_);
                    float round_ = sqrt(saturate(1 - d * d / max(wide * wide, 1e-5)));
                    thick = max(thick, in_ * round_);
                    shine = max(shine, in_ * smoothstep(0.75, 0.98, 1 - abs((p.y - middle) / max(wide, 1e-3) - 0.4)));
                }
                // a breath of mist between them, gone early
                float mist = ends * ends * (1 - p.y * p.y) * Noise(p * float2(1.6, 3.1) + seed) * (1 - age) * (1 - age) * 0.3;
                half alpha = saturate(cover * lerp(0.6, 0.95, 1 - thick) + mist) * input.color.a;
                if (alpha < 0.01) discard;
                // clear and darker in the round of a strand, white along its edges and where it is thin
                half3 colour = lerp(_Foam.rgb, _Tint.rgb, thick * 0.75) * input.light + input.light * shine * 0.35;
                return half4(MixFog(colour, input.fog), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
