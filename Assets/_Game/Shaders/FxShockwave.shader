// A shock wave over the ground (FxLibrary's ring: blasts, landings, foam on water), drawn: a thin hard front, uneven all the
// way round and different every time, and behind it a wake of streaks thinning towards the middle. Adds light.
// _BaseMap is not drawn: the old ring picture is kept on the material for the modes that borrow it.
// Reads FxLibrary's aged vertex streams: TEXCOORD0.z age, .w the particle's random number.
Shader "CarParty/Fx Shockwave"
{
    Properties
    {
        [HDR] _BaseColor ("Tint", Color) = (1.6, 1.6, 1.6, 1)
        _Front ("Front sharpness", Range(8, 60)) = 26
        _Wake ("Wake", Range(0, 1)) = 0.4
        [HideInInspector] _BaseMap ("Ring picture (not drawn)", 2D) = "white" {}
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
                float4 _BaseMap_ST;
                float _Front, _Wake;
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
                o.fog = saturate(ComputeFogIntensity(ComputeFogFactor(o.positionCS.z)));
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), f.x),
                    lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uvAgeSeed.xy * 2.0 - 1.0;
                float r = length(c);
                float2 dir = c / max(r, 1e-4);
                float seed = i.uvAgeSeed.w * 37.0;

                // the front: where it is, and how strong, wander a little round the ring
                float at = 0.86 + 0.04 * (Noise(dir * 3.0 + seed) - 0.5);
                float on = (r - at) * _Front;
                half front = exp(-on * on) * (0.55 + 0.9 * Noise(dir * 7.0 + seed + 5.0));
                // the wake: streaks dragged out behind it
                half streak = Noise(dir * 16.0 + seed + 11.0);
                half wake = smoothstep(0.25, at, r) * step(r, at) * streak * streak * _Wake;

                half3 rgb = i.color.rgb * _BaseColor.rgb * (front + wake);
                return half4(rgb * i.fog, i.color.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
