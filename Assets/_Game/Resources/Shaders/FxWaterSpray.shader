// water thrown up by wheels: a ragged sheet that tears into holes and droplets as it ages, lit by the sun and sky
// (not a white disc). Particle streams: TEXCOORD0.xy uv, .z age (0..1), .w random
Shader "CarParty/Fx Water Spray"
{
    Properties
    {
        _Tint ("Water", Color) = (0.8, 0.88, 0.93, 1)
        _Foam ("Whitewater", Color) = (0.95, 0.97, 1, 1)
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
                float age = saturate(input.uvAgeSeed.z);
                float seed = input.uvAgeSeed.w;
                float2 p = input.uvAgeSeed.xy * 2 - 1;
                float turn = seed * 6.2831853;
                float s = sin(turn), c = cos(turn);
                p = float2(c * p.x - s * p.y, s * p.x + c * p.y);

                // the sheet: a lumpy outline, never round, torn open by holes that grow with age
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float edge = 0.5 + 0.14 * sin(angle * 3 + seed * 23) + 0.09 * sin(angle * 5 - seed * 41) + 0.05 * sin(angle * 9 + seed * 7);
                edge *= lerp(1, 0.7, age);
                float sheet = 1 - smoothstep(edge - 0.06, edge, r);
                float tear = Noise(p * 3.2 + seed * 19) * 0.65 + Noise(p * 7.1 - seed * 13) * 0.35;
                sheet *= smoothstep(age * 0.85 - 0.04, age * 0.85 + 0.06, tear);

                // droplets flung round it, drifting out as it ages
                float drops = 0;
                [unroll] for (int i = 0; i < 6; i++)
                {
                    float2 h = float2(Hash(float2(seed * 31 + i, 1.7)), Hash(float2(seed * 17 + i, 4.3)));
                    float a = h.x * 6.2831853;
                    float2 at = float2(cos(a), sin(a)) * lerp(0.35, 0.85, h.y) * lerp(0.75, 1.1, age);
                    float size = lerp(0.05, 0.11, Hash(float2(i, seed * 7))) * (1 - age * 0.4);
                    drops = max(drops, 1 - smoothstep(size * 0.6, size, length(p - at)));
                }

                float body = max(sheet, drops);
                if (body < 0.01) discard;

                // whitewater in the thick of the sheet, clear grey-blue water at its thin edges and in the drops
                float thick = sheet * smoothstep(0.1, 0.7, tear) * saturate(1 - r / max(edge, 0.05));
                half3 colour = lerp(_Tint.rgb, _Foam.rgb, saturate(thick * 1.4 * (1 - age * 0.6)));
                colour *= input.light * lerp(0.85, 1.05, Noise(p * 4 + seed * 5));
                // a glint on the top of each drop
                colour += input.light * drops * smoothstep(0.5, 1, 1 - length(frac(p * 3 + seed) - 0.35) * 3) * 0.25;
                half alpha = body * input.color.a * lerp(0.75, 0.95, sheet);
                colour = MixFog(colour, input.fog);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
