// A spinning rim's blur (WheelBlur.cs): a see-through disc over the wheel's outer face, its rings from _BaseMap tinted
// by _BaseColor (alpha: how much it shows). Lit simply - the main light on the face it falls on and the ambient - so it sits in
// the scene's light by day and at night; no shadows of its own.
Shader "CarParty/Wheel Blur"
{
    Properties
    {
        _BaseColor("Color", Color) = (0.6,0.6,0.62,0)
        _BaseMap("Rings", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _BaseMap_ST;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv);
                float3 n = normalize(v.normalWS);
                Light light = GetMainLight();
                // Lit as the rim under it is (diffuse, the sun only on the side it falls on): a disc lit brighter than its
                // wheel - the old floor and both-sided light - laid a grey veil over the rims on the shaded side.
                half3 lit = SampleSH(n) + light.color * saturate(dot(n, light.direction));
                half3 color = tex.rgb * _BaseColor.rgb * lit;
                color = MixFog(color, v.fog);
                return half4(color, tex.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
