// Her eyes: dull stone while she looks away, a slit in a burning iris when she doesn't. UV0: where on the eye, -1..1.
Shader "CarParty/Medusa Eye"
{
    Properties
    {
        [MainColor] _BaseColor ("Dull", Color) = (0.42, 0.40, 0.36, 1)
        [HDR] _GazeColor ("Alight", Color) = (1.6, 0.35, 3, 1)
        _Gaze ("Eyes alight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _GazeColor;
                float _Gaze;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings Vert(float4 p : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.n = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n);
                float r = length(i.uv), turn = atan2(i.uv.y, i.uv.x);
                float slit = smoothstep(0.02, 0.10, abs(i.uv.x) - 0.11 * sqrt(saturate(1.0 - i.uv.y * i.uv.y * 2.2)));
                float iris = 1.0 - smoothstep(0.60, 0.68, r);
                float rays = 0.72 + 0.28 * sin(turn * 23.0 + sin(turn * 7.0) * 2.0);
                Light sun = GetMainLight();
                half3 dull = _BaseColor.rgb * (1.0 - 0.45 * iris * slit) * (SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.5);
                half3 alight = _GazeColor.rgb * (lerp(0.35, 1.0, iris) * lerp(1.0, rays, iris)) + half3(1.1, 0.9, 1.3) * iris * smoothstep(0.55, 0.15, r);
                alight *= lerp(0.06, 1.0, slit);
                half3 colour = MixFog(lerp(dull, 0.0, _Gaze), i.fog * 0.5 + 0.5) + alight * _Gaze * _Gaze;
                return half4(colour, 1);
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
