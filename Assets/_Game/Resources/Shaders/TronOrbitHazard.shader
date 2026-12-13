// the Orbit arena's deadly circles (TronMode.Map.Orbit.cs, the TronOrbitHazard model: a flat ring laid on the deck round a pylon
// or under an asteroid). One glowing colour that beats, with runners of light going round it, white-hot at their heads.
// Round the ring is measured in the world from the model's own middle, so its size and how it was turned do not matter
Shader "CarParty/Tron Orbit Hazard"
{
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (2.4, 1, 0.3, 1)
        _Pulse ("Beat (x: a second, y: how deep 0..1)", Vector) = (1.1, 0.35, 0, 0)
        _Chase ("Runners (x: how many, y: turns a second, z: how bright)", Vector) = (3, 0.3, 1.1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Pulse, _Chase;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 around : TEXCOORD0; };   // xy: from the ring's middle (world x, z), z: fog

            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                float3 fromMiddle = p.positionWS - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                o.around = float3(fromMiddle.xz, ComputeFogFactor(p.positionCS.z));
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float t = _Time.y;
                float turn = atan2(i.around.y, i.around.x) / 6.2831853;
                float run = frac(turn * max(round(_Chase.x), 1.0) - t * _Chase.y);
                float head = run * run * run;
                float beat = 1.0 - _Pulse.y * (0.5 - 0.5 * sin(t * _Pulse.x * 6.2831853));

                half3 tint = _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 color = tint * (beat * (0.7 + head * _Chase.z)) + half3(1.0, 1.0, 1.0) * (peak * head * head * head * 0.35);
                color = MixFog(color, i.around.z);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV NormalsVert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                DV o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 NormalsFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
