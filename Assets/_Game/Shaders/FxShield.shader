// A force field: see-through, bright at its rim (fresnel), a faint honeycomb over it, a scan band running up it, and
// a flash over the whole of it while _Hit is up. Added over the scene (it only ever lightens), so the car inside
// stays in plain view.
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

            // Distance to the nearest edge of a hexagonal cell (0 on the edge).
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

                // The honeycomb, wrapped round the bubble (longitude, height).
                float2 uv = float2(atan2(i.positionOS.z, i.positionOS.x) * 1.2, i.positionOS.y * 2.0) * _CellScale;
                float edge = 1.0 - smoothstep(0.0, 0.06, HexEdge(uv));

                // A band of light running up the bubble.
                float band = frac(i.positionOS.y * 0.9 - _Time.y * 0.45);
                band = smoothstep(0.9, 1.0, band) * 0.6;

                float shimmer = 0.85 + 0.15 * sin(_Time.y * 7.0 + i.positionOS.y * 9.0);
                float a = _Fill + rim * 1.25 + edge * _CellStrength * (0.35 + rim) + band * (0.25 + rim) + _Hit * (0.5 + edge * 0.5);
                a = saturate(a * shimmer) * _Fade;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
