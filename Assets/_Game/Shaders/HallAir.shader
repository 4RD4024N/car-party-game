// what hangs in the air of a dyno hall, added over the picture on flat sheets (UV0 in metres): falling rain in streaks, or the sun in
// the dust under a skylight, soft at its sides and where it meets something
Shader "CarParty/Hall Air"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 2)) = 0.3
        [Toggle] _Rain ("Rain", Float) = 0
        _Wide ("Sheet width (m)", Float) = 4.6
        _Long ("Sheet length (m)", Float) = 9
        _Soft ("Soft meeting (m)", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Air"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength, _Rain, _Wide, _Long, _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            float Streaks(float2 uv, float cell, float speed, float seed)
            {
                uv.x += uv.y * 0.06;
                float c = floor(uv.x / cell);
                float2 h = MapHash22(float2(c, seed));
                float fall = uv.y / 2.6 + _Time.y * speed * (0.8 + 0.4 * h.x) + h.y * 7.0;
                float on = step(0.45, MapHash21(float2(c, floor(fall) + seed)));
                float f = frac(fall), x = abs(frac(uv.x / cell) - 0.5) * cell;
                float w = max(fwidth(uv.x), 0.004);
                return on * smoothstep(0.0, 0.1, f) * (1.0 - smoothstep(0.1, 0.34, f)) * (1.0 - smoothstep(0.0, w * 1.2, x)) * min(1.0, 0.008 / w);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float lit;
                if (_Rain > 0.5)
                    lit = Streaks(i.uv, 0.11, 4.2, 1.0) + Streaks(i.uv + 0.37, 0.19, 3.7, 5.0) * 0.8;
                else
                {
                    float u = i.uv.x / _Wide, v = i.uv.y / _Long;
                    float motes = MapFbm(i.positionWS.xz * 0.5 + i.positionWS.y * 0.35 + float2(_Time.y * 0.03, 0)) * 0.7 + 0.5 * MapNoise(i.positionWS.xy * 1.3 - _Time.y * 0.05);
                    lit = smoothstep(0.0, 0.12, u) * (1.0 - smoothstep(0.88, 1.0, u)) * smoothstep(0.0, 0.06, v) * (1.0 - smoothstep(0.35, 1.0, v)) * motes;
                }
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                lit *= saturate((scene - i.positionCS.w) / _Soft) * saturate((i.positionCS.w - 0.4) / 2.0);
                return half4(_Color.rgb * lit * _Strength, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
