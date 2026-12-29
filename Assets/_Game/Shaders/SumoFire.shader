// fire standing up out of a grating, on a cone (u round it, v from its foot to its tip): torn by rising noise, white only at its heart.
// _Strength: how hard it burns, 0..1 (SumoJets)
Shader "CarParty/Sumo Fire"
{
    Properties
    {
        [HDR] _Heart ("Heart", Color) = (1.7, 1.05, 0.3, 1)
        [HDR] _Body ("Body", Color) = (1.5, 0.42, 0.04, 1)
        [HDR] _Skin ("Tongues", Color) = (0.8, 0.09, 0.01, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _Speed ("Climb", Float) = 3.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Heart, _Body, _Skin;
                float _Strength, _Speed;
            CBUFFER_END
            #include "MapShared.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // the tip wanders
                float sway = input.uv.y * input.uv.y;
                o.positionWS.xz += sway * 0.7 * float2(sin(_Time.y * 6.1 + o.positionWS.x), cos(_Time.y * 5.3 + o.positionWS.z));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float v = i.uv.y / max(_Strength, 0.05);
                float turn = i.uv.x * 6.2832, t = _Time.y * _Speed;
                float2 round = float2(cos(turn), sin(turn)) * 1.3 + i.positionWS.xz * 0.11;
                float n = MapFbm(float2(round.x + round.y * 0.6, v * 3.2 - t + round.y)) * 0.65 + MapFbm(float2(round.x * 2.3 - 4.0, v * 7.0 - t * 1.7)) * 0.35;
                float facing = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                float body = facing * 1.05 + (n - 0.5) * (1.9 + 1.9 * v) - v * v * 0.95 - 0.12;
                float cover = smoothstep(0.02, 0.30, body) * step(v, 1.0) * saturate(i.uv.y * 14.0 + 0.3);
                float heat = saturate(body * 1.25 - v * 0.55 + (n - 0.5) * 0.7);
                half3 colour = lerp(_Skin.rgb, _Body.rgb, smoothstep(0.08, 0.42, heat));
                colour = lerp(colour, _Heart.rgb, smoothstep(0.68, 1.0, heat));
                return half4(colour * cover, cover * 0.8);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
