// A lamp's glare (the police light bar's two lamps: a flat card turned to the camera, _BaseColor set per lamp and already
// carrying how lit it is: black is no light at all). Adds light. A hard white-hot point, a halo of the lamp's colour and
// the long thin streak a bright lamp throws sideways through a lens, with a shorter one upright.
Shader "CarParty/Fx Beacon"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 0.1, 0.1, 1)
        _Streak ("Streak", Range(0, 2)) = 0.9
        [HideInInspector] _BaseMap ("Unused", 2D) = "white" {}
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
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float _Streak;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uvFog : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uvFog.xy * 2.0 - 1.0;
                float r2 = dot(c, c);
                half point01 = exp(-r2 * 26.0);
                half halo = exp(-r2 * 3.6) * 0.38;
                half across = exp(-pow(c.y / 0.035, 2.0)) * exp(-pow(c.x * 1.25, 2.0));
                half upright = exp(-pow(c.x / 0.03, 2.0)) * exp(-pow(c.y * 2.6, 2.0)) * 0.45;
                half rim = saturate((1.0 - sqrt(r2)) * 5.0);

                half3 tint = _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb = tint * (halo + point01 + (across + upright) * _Streak) * rim + half3(1.0, 1.0, 1.0) * peak * point01 * point01 * 0.7;
                return half4(rgb * saturate(ComputeFogIntensity(i.uvFog.z)), 1);
            }
            ENDHLSL
        }
    }
}
