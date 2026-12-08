// A lightning bolt (FxBolt's line renderers; EMP, zaps, the crackle over a stunned car), added over the picture.
// Across the line: a thin white-hot wire in a soft sheath of the bolt's colour. Along it: the light jumps in lumps that
// change many times a second, so the bolt seems to carry current rather than glow evenly. u runs along the line, v across.
Shader "CarParty/Fx Bolt"
{
    Properties
    {
        _Core ("White-hot wire", Range(0, 12)) = 5
        _Glow ("Sheath", Range(0, 6)) = 2
        _Lumps ("Lumps along it", Float) = 22
        _Rate ("Changes per second", Float) = 32
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Core, _Glow;
                float _Lumps, _Rate;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float across = abs(i.uv.y * 2.0 - 1.0);
                half wire = 1.0 - smoothstep(0.0, 0.2, across);
                half sheath = pow(saturate(1.0 - across), 3.0);

                // lumps of light along the line, new ones every step of time, blended from one lump to the next
                float along = i.uv.x * _Lumps;
                float tick = floor(_Time.y * _Rate);
                float lump = lerp(Hash(float2(floor(along), tick)), Hash(float2(floor(along) + 1.0, tick)), smoothstep(0.0, 1.0, frac(along)));

                half3 rgb = i.color.rgb * sheath * _Glow * (0.55 + 0.9 * lump);
                rgb += lerp(i.color.rgb, half3(1.0, 1.0, 1.0), 0.75) * wire * _Core * (0.7 + 0.6 * lump);
                return half4(rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
