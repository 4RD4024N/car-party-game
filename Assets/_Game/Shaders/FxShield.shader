// Force field: fresnel rim with soap-film thickness drift, faint hex cells near the rim, flash while _Hit is up.
// Additive (only lightens), so the car inside stays visible.
// What strikes it sends a ring round the bubble from where it struck (_HitAt: xyz that way out from the middle in the
// bubble's own space, w seconds since; w under 0: nothing), the cells lighting as it passes.
Shader "CarParty/Fx Shield"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.4, 0.8, 1, 1)
        _RimPower ("Rim Power", Float) = 2.6
        _Fill ("Fill", Range(0, 1)) = 0.06
        _CellScale ("Cell Scale", Float) = 3.2
        _CellStrength ("Cell Strength", Range(0, 1)) = 0.35
        _Hit ("Hit", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
        _HitAt ("Struck at (xyz), seconds since (w)", Vector) = (0, 1, 0, -1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _HitAt;
                half _RimPower, _Fill, _CellScale, _CellStrength, _Hit, _Fade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.positionOS = input.positionOS.xyz;
                return o;
            }

            // distance to the nearest hex cell edge, 0 on the edge
            float HexEdge(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                float2 q = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? h.xy : h.zw;
                q = abs(q);
                return 0.5 - max(dot(q, s * 0.5), q.x);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewWS);
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower);

                float2 uv = float2(atan2(i.positionOS.z, i.positionOS.x) * 1.2, i.positionOS.y * 2.0) * _CellScale;
                float edge = 1.0 - smoothstep(0.0, 0.06, HexEdge(uv));

                // slow low-frequency waves so the rim is never an even line
                float3 q = i.positionOS * 3.1;
                float film = 0.5 + 0.25 * sin(q.x * 1.7 + q.y * 0.9 + _Time.y * 0.35) + 0.25 * sin(q.z * 1.3 - q.y * 1.6 - _Time.y * 0.27);
                float rimMod = lerp(0.6, 1.25, film);

                // cells only near the rim, face on is clear
                float cells = edge * _CellStrength * 0.5 * rim;
                float a = _Fill + rim * 1.15 * rimMod + cells + _Hit * (0.25 + rim * 0.9 + edge * 0.25);
                if (_HitAt.w >= 0.0)
                {
                    // the ring: round the ball from the struck point to the far side in two thirds of a second
                    float angle = acos(clamp(dot(normalize(i.positionOS), normalize(_HitAt.xyz)), -1.0, 1.0));
                    float on = (angle - _HitAt.w * 4.8) * 7.0;
                    float ripple = exp(-on * on) * saturate(1.0 - _HitAt.w / 0.66);
                    float struck = exp(-angle * angle * 14.0) * saturate(1.0 - _HitAt.w * 5.0);
                    a += ripple * (0.3 + edge * 0.7 + rim * 0.4) + struck * 0.8;
                }
                a = saturate(a) * _Fade;
                half3 c = lerp(_Color.rgb, max(_Color.rgb, (half3)dot(_Color.rgb, half3(0.33, 0.33, 0.33)) * 1.4), saturate(rim * film * 0.6));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
