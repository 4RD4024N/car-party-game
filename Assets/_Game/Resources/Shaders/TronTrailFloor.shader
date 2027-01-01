// what a light trail (TronTrail.shader, the same mesh) does to the floor of its arena: its mirror image in it, and the light it spills to both
// sides. Both only where TronGround.shader marked the picture as floor, so no car or pillar gets them.
// UV1 yz: the way out from the trail on its side faces, 0 on the top and the ends
Shader "CarParty/Tron Trail Floor"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0, 1, 1, 1)
        _Mirrored ("Mirror image", Range(0, 2)) = 0.8
        _Spill ("Light on the floor", Range(0, 2)) = 0.5
        _SpillWide ("Its reach (m)", Float) = 3.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Blend One One, Zero One
        ZWrite Off
        Cull Off
        Stencil { Ref 64 ReadMask 64 Comp Equal }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Mirrored, _Spill, _SpillWide;
        CBUFFER_END
        float4 _TronMiddle;

        struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float3 face : TEXCOORD1; float4 color : COLOR; };
        struct V { float4 positionCS : SV_POSITION; float4 place : TEXCOORD0; float3 more : TEXCOORD1; };
        ENDHLSL

        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            V Vert(A v)
            {
                V o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float up = p.y - _TronMiddle.y;
                p.y = _TronMiddle.y - up;
                o.positionCS = TransformWorldToHClip(p);
                o.place = float4(p, ComputeFogFactor(o.positionCS.z));
                o.more = float3(v.uv.x, v.face.x > 0.5 ? 1.0 : v.uv.y, v.color.a);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.place.xyz);
                half low = pow(1.0 - saturate(view.y), 3.0);
                half h = saturate(i.more.y);
                half body = 0.35 + 0.65 * (1.0 - smoothstep(0.0, 0.14, h)) + 0.5 * smoothstep(0.9, 1.0, h);
                half3 c = _Color.rgb * (body * (1.0 - 0.45 * h) * (0.1 + 0.9 * low) * _Mirrored * i.more.z);
                return half4(MixFogColor(c, half3(0, 0, 0), i.place.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Spill"
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            V Vert(A v)
            {
                V o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p.xz += v.face.yz * (v.uv.y * _SpillWide);
                p.y = _TronMiddle.y + 0.05;
                o.positionCS = any(v.face.yz) ? TransformWorldToHClip(p) : float4(2, 2, 2, 1);
                o.place = float4(p, ComputeFogFactor(o.positionCS.z));
                o.more = float3(0, v.uv.y, v.color.a);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half out_ = 1.0 - saturate(i.more.y);
                half3 c = _Color.rgb * (out_ * out_ * out_ * _Spill * i.more.z);
                return half4(MixFogColor(c, half3(0, 0, 0), i.place.w), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
