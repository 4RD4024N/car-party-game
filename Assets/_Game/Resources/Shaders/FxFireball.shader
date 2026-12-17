// ball on fire in flat hard-edged colour bands, no haze: flame shell open toward the camera, comet tail of tongues
// on a sphere of diameter 1 that does not turn with the ball
// _Tail: flame trail direction (xyz, shell space) and length (w, ball diameters)
// _Burn 0 out, 1 full; flames shrink away, never fade
Shader "CarParty/Fx Fireball"
{
    Properties
    {
        _Edge ("Edge", Color) = (0.86, 0.13, 0.09, 1)
        _Color ("Flame", Color) = (0.98, 0.45, 0.09, 1)
        _Yellow ("Yellow", Color) = (0.96, 0.73, 0.15, 1)
        _HotColor ("Heart", Color) = (1, 0.95, 0.72, 1)
        _Tail ("Tail way (xyz), length (w)", Vector) = (0, 1, 0, 1)
        _Burn ("Burn", Range(0, 1)) = 1
        _Scale ("Tongue Size", Float) = 2.2
        _Flow ("Flow", Float) = 2.6
        _Lick ("Lick", Range(0, 0.5)) = 0.2
        _Glow ("Glow", Float) = 1.35
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Edge, _Color, _Yellow, _HotColor;
                float4 _Tail;
                half _Burn, _Scale, _Flow, _Lick, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 viewWS : TEXCOORD2;   // w: how far down the tail (0 nose, 1 tip)
                float fog : TEXCOORD3;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 way = normalize(input.positionOS.xyz);
                float3 tail = normalize(_Tail.xyz);
                float back = saturate(dot(way, tail) * 0.5 + 0.5);
                float along = back * back * back;

                float t = _Time.y;
                float lobe = Noise(way * 1.7 - tail * t * 1.6) * 2.0 - 1.0;
                float3 p = way * (0.6 + _Lick * lobe * (0.3 + back));
                float axial = dot(p, tail);
                float3 across = p - tail * axial;
                p = tail * (axial + along * _Tail.w * _Burn) + across * lerp(1.0, 0.15, along);

                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.way = way;
                o.normalWS = TransformObjectToWorldNormal(normalize(way - tail * dot(way, tail) * along * 0.85));
                o.viewWS = float4(GetWorldSpaceViewDir(v.positionWS), along);
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 tail = normalize(_Tail.xyz);
                float along = i.viewWS.w;
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS.xyz)));

                float3 q = i.way * _Scale - tail * (_Time.y * _Flow);
                float n = Noise(q) * 0.72 + Noise(q * 2.2 + 11.7) * 0.28;

                float shape = n + (1.0 - along) * 0.55 - along * 0.3;
                shape -= smoothstep(0.5, 0.85, facing) * (1.0 - along) * 0.95;
                float edge = 0.35 + (1.0 - _Burn) * 1.3;
                float heat = shape - edge;
                // a pixel's worth of heat: band edges are blended over it so they stay hard but do not crawl when moving
                float aa = max(fwidth(heat), 1e-4);
                clip(heat);

                // thin darker rim on the flame's outline, at least a pixel wide
                half rim = lerp(0.6, 1.0, smoothstep(0.0, max(0.025, aa * 1.5), heat));
                heat -= along * 0.12;
                half3 c = _Edge.rgb;
                c = lerp(c, _Color.rgb, smoothstep(0.07 - aa, 0.07 + aa, heat));
                c = lerp(c, _Yellow.rgb, smoothstep(0.2 - aa, 0.2 + aa, heat));
                c = lerp(c, _HotColor.rgb, smoothstep(0.36 - aa, 0.36 + aa, heat));
                c *= _Glow * rim;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
