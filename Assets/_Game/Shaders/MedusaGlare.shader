// The glare round her eyes, a plain sheet before each: seen from ahead of her at any distance, never from behind. UV0: -1..1 from the eye's middle.
Shader "CarParty/Medusa Glare"
{
    Properties
    {
        [HDR] _GazeColor ("Alight", Color) = (1.6, 0.35, 3, 1)
        _Gaze ("Eyes alight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _GazeColor;
                float _Gaze;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float far : TEXCOORD1; };
            Varyings Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.uv = uv;
                // a signal from far; near, her eyes are seen in it
                o.far = lerp(0.16, 1.0, smoothstep(50.0, 210.0, distance(TransformObjectToWorld(p.xyz), GetCameraPositionWS())));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                float soft = saturate(1.0 - r);
                float glare = soft * soft * soft * 0.9 + pow(saturate(1.0 - abs(i.uv.x)), 2.0) * exp(-abs(i.uv.y) * 26.0) * 0.55;
                return half4(_GazeColor.rgb * glare * i.far * _Gaze * _Gaze, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
