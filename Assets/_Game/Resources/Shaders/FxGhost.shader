// A car made of light (Fx.CarShell draws a car's own meshes with it): a pale see-through body, bright where it turns away
// from the eye, fine scan lines running up it and a broad band of light climbing it now and then.
// The ghost power-up wears it in place of its paint (_Fade dips as its time runs out). A swapped car comes out of the gate
// in it, laid over the real paint (_DstBlend One, _ZWrite 0, _Offset -1) and burnt away from the ground up (_Dissolve 0 -> 1),
// a hot edge where it goes. _Span: the car's lowest and highest point (world y), for the band and the burn.
// A mended car is swept by it (_Scan 0 -> 1, the same overlay): one bright line climbing from the wheels to the roof, the
// body lit just under it and going back to paint behind. _Scan under 0: no sweep, the looks above.
Shader "CarParty/Fx Ghost"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.55, 0.85, 1.25, 1)
        _Fill ("Fill", Range(0, 1)) = 0.14
        _RimPower ("Rim Power", Float) = 2.2
        _Lines ("Scan lines per metre", Float) = 26
        _Fade ("Fade", Range(0, 1)) = 1
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Scan ("Sweep line 0..1 up the car (under 0: none)", Float) = -1
        _Span ("Lowest, highest point (world y)", Vector) = (0, 1.5, 0, 0)
        [HideInInspector] _DstBlend ("Dst blend", Float) = 10
        [HideInInspector] _ZWrite ("Z write", Float) = 1
        [HideInInspector] _Offset ("Depth offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_DstBlend], One OneMinusSrcAlpha
            // writes depth: of a see-through car only the nearest skin shows, not its seats through its doors
            ZWrite [_ZWrite]
            Cull Back
            Offset [_Offset], [_Offset]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Span;
                half _Fill, _RimPower, _Fade, _Dissolve;
                float _Scan;
                float _Lines, _DstBlend, _ZWrite, _Offset;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;  // w: fog
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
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
                float3 positionWS = i.positionWS.xyz;
                float up = saturate((positionWS.y - _Span.x) / max(_Span.y - _Span.x, 0.01));

                // burnt away from the ground up, ragged; a hot line where it goes
                half edge = 0.0;
                if (_Dissolve > 0.001)
                {
                    float left = Noise3(positionWS * 5.0) * 0.35 + up * 0.65 - _Dissolve * 1.08;
                    clip(left);
                    edge = 1.0 - smoothstep(0.0, 0.07, left);
                }

                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                half rim = pow(1.0 - saturate(dot(n, view)), _RimPower);

                half lines = 0.5 + 0.5 * sin(positionWS.y * _Lines * 6.2832 - _Time.y * 9.0);
                lines *= lines * lines;
                // the band: once up the car every second and a half
                float at = frac(_Time.y * 0.66) * 1.4 - 0.2;
                half band = exp(-pow((up - at) * 9.0, 2.0));
                half flicker = 0.92 + 0.08 * sin(_Time.y * 41.0);

                if (_Scan > -0.5)
                {
                    // the sweep: a thin hot line, a short wake of scan-lit body under it
                    float line01 = _Scan * 1.15 - 0.05;
                    half sweep = exp(-pow((up - line01) * 22.0, 2.0));
                    half wake = saturate(1.0 - (line01 - up) * 3.5) * step(up, line01);
                    half lit = saturate(sweep + wake * (_Fill + rim * 0.7 + lines * 0.35));
                    half3 swept = _Color.rgb * (0.5 + rim * 1.2 + sweep * 3.0 + lines * 0.3 * wake);
                    return half4(MixFog(swept, i.positionWS.w), lit * _Fade * flicker);
                }

                half alpha = saturate(_Fill + rim * 0.85 + lines * 0.12 + band * 0.4 + edge) * _Fade * flicker;
                half3 rgb = _Color.rgb * (0.55 + rim * 1.3 + band * 0.9 + lines * 0.25 + edge * 3.0);
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
