// loading screen cars: flat faces lit by a fixed light, ignoring scene lights and fog; single variant
Shader "CarParty/Loading Facet"
{
    Properties
    {
        _BaseMap("Texture", 2D) = "white" {}
        _BaseColor("Colour", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off // flipped faces still show
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(cross(ddy(v.positionWS), ddx(v.positionWS)));
                if (dot(n, -GetViewForwardDir()) < 0.0) n = -n;
                float lit = saturate(dot(n, normalize(float3(0.35, 0.85, 0.4))));
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb * _BaseColor.rgb;
                return half4(albedo * (0.42 + 0.68 * lit), 1.0);
            }
            ENDHLSL
        }
    }
}
