// A beam of light along a line (FxLibrary's beam, for LineRenderers: U along it, V across), drawn: a white wire down the
// middle in a soft sheath of the line's colour, the sheath alive, swelling and thinning as charge runs down it. Adds light.
Shader "CarParty/Fx Beam"
{
    Properties
    {
        [HDR] _BaseColor ("Tint", Color) = (3, 3, 3, 1)
        _Flow ("Flow speed", Float) = 5
        _Rough ("Unevenness", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Flow, _Rough;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                o.fog = saturate(ComputeFogIntensity(ComputeFogFactor(o.positionCS.z)));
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
                float across = i.uv.y * 2.0 - 1.0;
                float side = abs(across);
                float charge = Noise(float2(i.uv.x * 7.0 - _Time.y * _Flow, _Time.y * 2.3));
                float wide = 0.55 * lerp(1.0, 0.55 + 0.9 * charge, _Rough);
                half sheath = exp(-pow(side / wide, 2.0) * 2.2) * (1.0 - smoothstep(0.78, 1.0, side));
                half wire = exp(-pow(side / 0.14, 2.0));

                half3 tint = i.color.rgb * _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb = tint * (sheath * 0.42 + wire * 0.3) + half3(1.0, 1.0, 1.0) * peak * wire * 0.3;
                return half4(rgb * i.fog, i.color.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
