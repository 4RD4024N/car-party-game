// Soft shaft of light under a floodlight: additive sheets that fade when seen edge-on.
Shader "CarParty/Football Beam"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Falloff", 2D) = "white" {}
        [HDR] _Color ("Colour", Color) = (1, 0.95, 0.85, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half facing : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = input.uv;
                o.facing = abs(dot(TransformObjectToWorldNormal(input.normalOS), normalize(GetCameraPositionWS() - positionWS)));
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r * saturate(input.facing * 2.5 - 0.1);
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
