// Drawn over a menu garage hotspot (the race board, the monitor, the roller door...) on a copy of its mesh: a warm rim
// where the surface turns away from the camera and a slight lift over the whole of it, both scaled by _Glow, which
// GameUI eases up while the hotspot has the focus. Additive, so at _Glow 0 it adds nothing (and its renderer is off).
Shader "CarParty/Garage Hotspot"
{
    Properties
    {
        [HDR] _Color ("Rim", Color) = (1, 0.78, 0.17, 1)
        _Glow ("Glow", Range(0, 1)) = 0
        _Power ("Rim power", Float) = 2.2
        _Lift ("Body lift", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Glow, _Power, _Lift;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1.0 - saturate(dot(n, v)), _Power);
                float breathe = 0.88 + 0.12 * sin(_Time.y * 3.0);
                half3 colour = _Color.rgb * (rim * 0.9 + _Lift) * _Glow * breathe;
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
}
