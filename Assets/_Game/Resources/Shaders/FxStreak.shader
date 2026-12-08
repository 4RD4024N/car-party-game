// A streak of rushing air (the slipstream's lines past the camera, a gust's across the arena: a particle stretched along
// its flight). See-through white. Works out which way it has been stretched, then draws a hair of light down that length:
// soft-sided, pointed at both ends, broken a little along the way so no two are the same line.
Shader "CarParty/Fx Streak"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Color ("Unused (set with BaseColor)", Color) = (1, 1, 1, 1)
        _Thin ("Thinness", Range(1, 12)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Color;
                float _Thin;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color * _BaseColor;
                return o;
            }

            float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uv * 2.0 - 1.0;
                // the stretched way is the one the picture changes slowest along on the screen
                float alongU = length(float2(ddx(i.uv.x), ddy(i.uv.x)));
                float alongV = length(float2(ddx(i.uv.y), ddy(i.uv.y)));
                bool uLong = alongU < alongV;
                float along = uLong ? c.x : c.y;
                float across = uLong ? c.y : c.x;

                half taper = pow(saturate(1.0 - along * along), 1.5);
                half hair = exp(-pow(across * _Thin / max(taper, 0.05), 2.0));
                // broken along its length
                float piece = along * 3.0 + 10.0;
                half gap = lerp(Hash1(floor(piece)), Hash1(floor(piece) + 1.0), smoothstep(0.0, 1.0, frac(piece)));
                half alpha = hair * taper * (0.55 + 0.45 * gap) * i.color.a;
                return half4(i.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
