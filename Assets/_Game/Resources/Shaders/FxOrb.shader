// A ball of stolen charge (the boost thief's orbs running down its hose: a sphere). Adds light. Bright through its middle
// and gone at its outline, so it reads as a glow and not a ball; skeins of brighter charge turning in it; a white heart.
Shader "CarParty/Fx Orb"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (0.4, 0.9, 2, 1)
        _Swirl ("Swirl speed", Float) = 2.6
        _BaseMap ("Unused", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float _Swirl;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 localFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.localFog = float4(input.normalOS, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = p.positionWS;
                return o;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash3(cell), Hash3(cell + float3(1, 0, 0)), f.x), lerp(Hash3(cell + float3(0, 1, 0)), Hash3(cell + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash3(cell + float3(0, 0, 1)), Hash3(cell + float3(1, 0, 1)), f.x), lerp(Hash3(cell + float3(0, 1, 1)), Hash3(cell + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = saturate(dot(normalize(i.normalWS), view));
                half body = facing * facing;
                float3 q = normalize(i.localFog.xyz) * 2.4 + float3(0.0, _Time.y * _Swirl, _Time.y * _Swirl * 0.6) + i.positionWS * 0.7;
                half skein = abs(Noise3(q) * 2.0 - 1.0);
                skein = 1.0 - smoothstep(0.0, 0.3, skein);
                half heart = body * body * body;

                half3 tint = _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb = tint * body * (0.7 + 1.3 * skein) + half3(1.0, 1.0, 1.0) * peak * heart * 0.9;
                return half4(rgb * saturate(ComputeFogIntensity(i.localFog.w)), 1);
            }
            ENDHLSL
        }
    }
}
