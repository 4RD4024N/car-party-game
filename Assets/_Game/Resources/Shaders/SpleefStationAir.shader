// the air round the Space Station's planet: a bigger ball cap that adds a soft band of light just past the limb
// the band is measured from the eye's ray to the planet's middle, so its edge is as round as the planet, not as the mesh
Shader "CarParty/Spleef Station Air"
{
    Properties
    {
        [HDR] _Inner ("At the limb", Color) = (0.55, 0.85, 1.3, 1)
        [HDR] _Outer ("Farther out", Color) = (0.12, 0.3, 0.95, 1)
        _Radius ("Planet radius over this ball's", Range(0.8, 1)) = 0.94
        _Fall ("How fast it thins", Float) = 5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-390" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Inner, _Outer;
                float _Radius, _Fall;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            V Vert(A v)
            {
                V o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float3 way = normalize(i.positionWS - eye);
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float ball = length(GetObjectToWorldMatrix()._m00_m10_m20);
                float3 to = middle - eye;
                float3 nearest = way * dot(to, way) - to;
                float off = length(nearest) / ball;
                // 0 at the limb, 1 where the air ends
                float up = (off - _Radius) / max(1.0 - _Radius, 1e-3);
                float outside = exp(-max(up, 0.0) * _Fall) * saturate(1.0 - up) * smoothstep(-0.02, 0.02, up);
                float lit = 0.45 + 0.55 * saturate(dot(nearest / max(length(nearest), 1e-3), GetMainLight().direction) * 0.6 + 0.5);
                half3 colour = lerp(_Outer.rgb, _Inner.rgb, exp(-max(up, 0.0) * _Fall * 1.6)) * (outside * lit);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
