// The mark a blast leaves on the ground (FxBursts' scorch particles, lying flat): a flat dark navy blot with a crisp, gently lobed
// rim whose middle glows for a moment. Every mark is its own shape (the particle's random number). Reads FxLibrary's smoke vertex
// streams for the particle's age and random number; without them it is the same mark with no glow.
Shader "CarParty/Fx Scorch"
{
    Properties
    {
        [HDR] _Ember ("Ember glow", Color) = (3.2, 0.85, 0.12, 1)
        _EmberTime ("Glow lasts (share of life)", Range(0.01, 1)) = 0.2
        _Cracks ("Unused", Float) = 6
    }
    SubShader
    {
        // under the oil and every particle
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-25" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Ember;
                float _EmberTime, _Cracks;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 ageRandom : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvAgeSeed : TEXCOORD0;
                half4 color : TEXCOORD1;
                half4 lightFog : TEXCOORD2; // rgb: daylight on the ground (never over 1), a: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uvAgeSeed = float4(input.uv.xy, input.ageRandom);
                o.color = input.color;
                half3 light = max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0) + _MainLightColor.rgb * saturate(_MainLightPosition.y);
                o.lightFog = half4(light / max(1.0, max(light.r, max(light.g, light.b))), ComputeFogFactor(p.positionCS.z));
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
                float seed = i.uvAgeSeed.w * 53.0;

                // one bold blot with a gently lobed, crisp rim: no cracks, soot streaks or char grain (ART_DIRECTION)
                float rim = 0.66 + 0.12 * Noise(dir * 1.6 + seed);
                float aa = max(fwidth(r), 1e-4);
                float body = saturate((rim - r) / aa + 0.5);
                half3 rgb = i.color.rgb * i.lightFog.rgb;

                // the middle glows for a moment while the mark is new
                float hot = saturate(1.0 - saturate(i.uvAgeSeed.z) / _EmberTime);
                float middle = saturate((rim * 0.45 - r) / aa + 0.5);
                rgb += _Ember.rgb * middle * hot * hot * 0.35;

                half alpha = body * i.color.a;
                rgb = MixFog(rgb, i.lightFog.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
