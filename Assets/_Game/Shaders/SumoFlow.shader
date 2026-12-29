// water running over concrete and falling off it (the dam's gates, its spillways, a canyon's falls). UV0: metres across and metres run.
// Seen from _Tail to _Front metres of its run: SumoJets sends a flood down it by moving those
Shader "CarParty/Sumo Flow"
{
    Properties
    {
        [MainColor] _BaseColor ("Water", Color) = (0.25, 0.5, 0.52, 1)
        _Foam ("Foam", Color) = (0.93, 0.97, 0.98, 1)
        [NoScaleOffset] _FoamNoise ("Foam noise", 2D) = "gray" {}
        _White ("How white it runs", Range(0, 1)) = 0.55
        _Speed ("Speed (m/s)", Float) = 14
        _Front ("Run to (m)", Float) = 100000
        _Tail ("Run from (m)", Float) = -1
        _Width ("Frays at both sides of (m, 0: not)", Float) = 0
        _Fade ("Thins out by (m, 0: never)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-30" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Foam;
                float _White, _Speed, _Front, _Tail, _Fade, _Width;
            CBUFFER_END
            TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvFog : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float Noise(float2 uv) { return SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, uv).r; }

            half4 Frag(Varyings i) : SV_Target
            {
                float x = i.uvFog.x, run = i.uvFog.y, moved = run - _Time.y * _Speed;
                // long streaks, two speeds, and lumps that ride on them
                float a = Noise(float2(x * 0.055, moved * 0.0085)), b = Noise(float2(x * 0.13 + 0.37, (run - _Time.y * _Speed * 1.35) * 0.019));
                float lumps = Noise(float2(x * 0.034 + 0.2, moved * 0.024));
                float streak = a * 0.5 + b * 0.3 + lumps * 0.3;
                float ragged = (Noise(float2(x * 0.12, _Time.y * 0.7)) - 0.5) * 5.0;
                float ahead = _Front + ragged - run, behind = run - _Tail - ragged;
                clip(min(ahead, behind));
                float lip = 1.0 - smoothstep(0.0, 3.5, ahead);
                float white = smoothstep(0.78 - _White * 0.55, 1.02 - _White * 0.3, streak + lip * 0.6);

                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS), n = normalize(i.normalWS);
                n *= dot(n, v) < 0.0 ? -1.0 : 1.0;
                n = normalize(n + float3(a - 0.5, 0.0, b - 0.5) * 0.5);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half lit = saturate(dot(n, sun.direction) * 0.6 + 0.4) * lerp(0.35, 1.0, sun.shadowAttenuation);
                half3 colour = lerp(_BaseColor.rgb, _Foam.rgb, white) * (SampleSH(n) + sun.color * lit);
                half fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                colour += (1.0 - white) * (SampleSH(reflect(-v, n)) * fresnel * 0.6 + sun.color * sun.shadowAttenuation * pow(saturate(dot(n, normalize(v + sun.direction))), 90.0) * 0.8);
                half alpha = lerp(_BaseColor.a * 0.86, 0.97, white) * saturate(min(ahead * 1.5, behind * 0.5));
                if (_Width > 0.0) alpha *= smoothstep(0.1, 0.75, streak + 0.9 * (1.0 - pow(abs(x / _Width * 2.0 - 1.0), 1.5)) - 0.45);
                if (_Fade > 0.0) alpha *= saturate(1.0 - run / _Fade + (streak - 0.5) * 0.8);
                return half4(MixFog(colour, i.uvFog.z), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
