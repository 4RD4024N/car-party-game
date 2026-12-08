// A ring of force (the combat race's shock wave, EMP, swap gate: the ShockRing model, scaled up as it spreads). Adds light.
// Its edge trembles (the hoop itself is pushed in and out, differently all the way round and never the same twice), knots of
// light crawl round it with a white-hot heart, and it is brightest seen edge-on. _BaseColor is set per ring and already carries
// its dimming.
Shader "CarParty/Fx Energy Ring"
{
    Properties
    {
        [HDR] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Tremble ("Edge tremble", Range(0, 0.2)) = 0.035
        _Knots ("Knots round it", Float) = 7
        _Crawl ("Knot crawl speed", Float) = 2.2
        _Boost ("Brightness", Range(0, 4)) = 1.2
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
                float _Tremble, _Knots, _Crawl, _Boost;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 around : TEXCOORD0;      // xyz: which way out from the middle (the ring's own space), w: fog
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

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

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 at = input.positionOS.xyz;
                float3 out3 = at / max(length(at), 1e-4);
                // the hoop shivers: pushed out and in along its own radius
                float shake = Noise3(out3 * 5.0 + _Time.y * float3(13.0, 9.0, 11.0)) - 0.5;
                shake += (Noise3(out3 * 17.0 - _Time.y * float3(31.0, 27.0, 23.0)) - 0.5) * 0.5;
                at += out3 * length(at) * shake * _Tremble * 2.0;
                VertexPositionInputs p = GetVertexPositionInputs(at);
                o.positionCS = p.positionCS;
                o.around = float4(out3, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = p.positionWS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.around.xyz);
                // knots of light crawling round, a faster shimmer under them
                float knot = Noise3(dir * _Knots + float3(_Time.y * _Crawl, 0.0, -_Time.y * _Crawl * 0.7));
                knot = smoothstep(0.45, 0.85, knot);
                float shimmer = Noise3(dir * 31.0 + _Time.y * 19.0);

                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half edge = 1.0 - abs(dot(normalize(i.normalWS), view));

                half3 tint = _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb = tint * (0.55 + 0.5 * shimmer + 1.4 * knot + 0.5 * edge) + half3(1.0, 1.0, 1.0) * peak * knot * knot * 0.8;
                rgb *= _Boost * saturate(ComputeFogIntensity(i.around.w));
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
