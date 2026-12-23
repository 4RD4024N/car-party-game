// flowing lava from one tiling texture: R plates, G grain, B heat noise
// world space; _UseUV 1 follows mesh UVs (falls)
Shader "CarParty/Football Lava"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Plates R, grain G, heat B", 2D) = "white" {}
        _Tile ("Tile (m)", Float) = 16
        _Flow ("Flow (tiles / s)", Vector) = (0.012, 0.006, 0, 0)
        _Hot ("Melt", Color) = (1, 0.42, 0.06, 1)
        _Crust ("Crust", Color) = (0.035, 0.02, 0.02, 1)
        _Glow ("Glow", Float) = 5
        _Heat ("Open melt", Range(0, 1)) = 0.5
        _UseUV ("Mesh UVs", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Flow;
            half4 _Hot, _Crust;
            float _Tile, _Glow, _Heat, _UseUV;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = lerp(positionWS.xz / _Tile, input.uv, _UseUV);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 flow = _Flow.xy * t;
                half3 slow = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv * 0.23 + flow * 0.35).rgb;
                float2 warp = (slow.gb - 0.5) * 0.16;
                half3 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + warp + flow).rgb;
                half3 b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv * 0.47 - warp + flow * 0.6 + 0.37).rgb;
                half plate = min(a.r, b.r * 1.2);
                half heat = saturate(_Heat * 2.0 - plate * 1.6 + (slow.b - 0.5) * 1.2);
                heat *= 0.86 + 0.14 * sin(t * 1.4 + slow.b * 14.0);
                half3 color = _Crust.rgb * (0.5 + a.g) + _Hot.rgb * (_Glow * heat * heat) + half3(1.0, 0.85, 0.45) * (_Glow * 0.7 * pow(heat, 6.0));
                color = lerp(color, MixFog(color, input.fogFactor), 0.6);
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
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
}
