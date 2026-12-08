// A ball on fire: a shell of flame round it, drawn out behind into a comet tail that tears into tongues.
// On a sphere of diameter 1 that does not turn with the ball. _Tail: which way the flames trail (xyz, the shell's own
// space) and how far (w, in ball diameters). _Burn: 0 out, 1 full. Additive, so the ball inside still shows.
Shader "CarParty/Fx Fireball"
{
    Properties
    {
        [HDR] _Color ("Flame", Color) = (1, 0.42, 0.06, 1)
        [HDR] _HotColor ("Heart", Color) = (1, 0.92, 0.6, 1)
        _Tail ("Tail way (xyz), length (w)", Vector) = (0, 1, 0, 1)
        _Burn ("Burn", Range(0, 1)) = 1
        _Scale ("Tongue Size", Float) = 2.6
        _Flow ("Flow", Float) = 3.2
        _Lick ("Lick", Range(0, 0.5)) = 0.16
        _Brightness ("Brightness", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HotColor;
                float4 _Tail;
                half _Burn, _Scale, _Flow, _Lick, _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;      // out from the middle, before the pull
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

                // tongues: the shell breathes, more toward the tail
                float t = _Time.y;
                float lick = sin(dot(way, float3(7.1, 5.3, 6.7)) + t * 11.0) * 0.5 + sin(dot(way, float3(-4.9, 8.3, 3.1)) - t * 7.0) * 0.5;
                float3 p = way * (0.56 + _Lick * lick * (0.25 + back));
                // the pull: back along the tail, and narrowing to a point
                float axial = dot(p, tail);
                float3 across = p - tail * axial;
                p = tail * (axial + along * _Tail.w * _Burn) + across * lerp(1.0, 0.18, along);

                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.way = way;
                // the stretched part faces more to the side than a ball's back does
                o.normalWS = TransformObjectToWorldNormal(normalize(way - tail * dot(way, tail) * along * 0.85));
                o.viewWS = float4(GetWorldSpaceViewDir(v.positionWS), along);
                o.fog = saturate(ComputeFogIntensity(ComputeFogFactor(v.positionCS.z)));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 tail = normalize(_Tail.xyz);
                float along = i.viewWS.w;
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS.xyz)));

                // the fire runs down the tail
                float3 q = i.way * _Scale - tail * (_Time.y * _Flow);
                float n = Noise(q) * 0.62 + Noise(q * 2.3 + 11.7) * 0.38;

                // solid round the ball, torn to tongues by the tip
                float cut = along * 0.95 - 0.12;
                float flame = smoothstep(cut, cut + 0.3, n + (1.0 - along) * 0.3);
                // no hard outline: the edge of the shell thins out, and face on the ball shows through
                float rim = 1.0 - facing;
                float body = flame * smoothstep(0.0, 0.3, facing) * lerp(0.35 + rim * rim * 1.3, 1.0, saturate(along * 3.0));

                float heat = saturate(n * 0.9 + 0.55 - along * 1.1) * flame;
                half3 c = lerp(_Color.rgb * half3(0.75, 0.35, 0.3), _Color.rgb, saturate(heat * 2.2));
                c = lerp(c, _HotColor.rgb, saturate(heat * 2.2 - 1.0));
                c *= body * _Brightness * _Burn;
                // additive: fog only takes it away
                c *= i.fog;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
