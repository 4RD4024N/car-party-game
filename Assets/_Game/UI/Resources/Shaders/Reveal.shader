// glowing car outline drawn through walls, used by NightHuntMode
Shader "CarParty/Reveal"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.15, 0.1, 0.6)
        _Outline ("Outline width", Float) = 0.06
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Reveal"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Outline;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 normal = input.normalOS;
                float length2 = dot(normal, normal);
                float3 pushed = input.positionOS.xyz + (length2 > 1e-8 ? normal * rsqrt(length2) : 0) * _Outline;
                output.positionCS = TransformObjectToHClip(pushed);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
