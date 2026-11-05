Shader "CarParty/Mine Tyre Trace"
{
    Properties { _TraceColor("Compressed sand", Color) = (0.22,0.14,0.08,0.48) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _TraceColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float intensity : TEXCOORD1; float fog : TEXCOORD2; };
            V Vert(A v)
            {
                V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv;
                o.intensity = v.color.a; o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float edge = smoothstep(0.0, 0.16, min(v.uv.x, 1.0-v.uv.x));
                float ribs = 0.7 + 0.3 * smoothstep(0.25, 0.42, abs(frac(v.uv.x * 5.0) - 0.5));
                float tread = 0.78 + 0.22 * smoothstep(0.1, 0.3, abs(frac(v.uv.y * 3.5 + v.uv.x * 0.35) - 0.5));
                half4 color = half4(_TraceColor.rgb, _TraceColor.a * edge * ribs * tread * v.intensity);
                color.rgb = MixFog(color.rgb, v.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
