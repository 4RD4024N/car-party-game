// The hard plume of a nitro jet (FxEmitters.Jet draws it on a cone: V runs 0 at the nozzle to 1 at the tip, the flame
// particles go on round it). Adds light. A white-hot spike at the nozzle in a sheath of the gas colour, shock diamonds
// standing in it (bright knots that shiver but do not travel), streaks racing down its skin, and no outline: it fades where
// the cone turns edge-on. _Strength 0..1: how hard it burns.
Shader "CarParty/Fx Jet"
{
    Properties
    {
        [HDR] _Color ("Gas colour", Color) = (0.5, 0.8, 2.4, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _Diamonds ("Shock diamonds", Float) = 4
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength, _Diamonds;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uvFog = float3(input.uv, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = p.positionWS;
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
                float along = saturate(i.uvFog.y);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = abs(dot(normalize(i.normalWS), view));
                half body = facing * sqrt(facing);
                half left = pow(1.0 - along, 1.3);

                // u wraps round the cone: the streaks are laid on a circle so there is no seam
                float turn = i.uvFog.x * 6.2832;
                half streak = Noise(float2(cos(turn), sin(turn)) * 2.2 + float2(0.0, along * 5.0 - _Time.y * 16.0));
                half shiver = 0.86 + 0.14 * Noise(float2(_Time.y * 37.0, 3.0));

                half knot = pow(0.5 + 0.5 * cos((along * _Diamonds + 0.12 * sin(_Time.y * 23.0)) * 6.2832), 5.0);
                half heart = facing * facing * facing;
                half3 rgb = _Color.rgb * body * left * (0.45 + 0.75 * streak)
                    + half3(1.0, 0.98, 0.95) * heart * (knot * left * 1.1 + pow(1.0 - along, 4.0) * 0.9);
                rgb *= _Strength * shiver * saturate(ComputeFogIntensity(i.uvFog.z));
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
