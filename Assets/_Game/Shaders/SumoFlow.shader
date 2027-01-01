// water running over concrete and falling off it (the dam's gates, its spillways, a canyon's falls). UV0: metres across and metres run.
// Seen from _Tail to _Front metres of its run: SumoJets sends a flood down it by moving those
// _Deep: a flood with a body. The sheet swells up from its line: a breaking head, a deep race behind it with standing waves, thin at its sides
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
        _Deep ("Flood, deep (m, 0: a flat sheet)", Float) = 0
        _Half ("Flood, middle to side (m)", Float) = 8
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
                float _White, _Speed, _Front, _Tail, _Fade, _Width, _Deep, _Half;
            CBUFFER_END
            TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvFog : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 body : TEXCOORD3;    // the flood's depth here (m), how much it breaks
            };

            float Lump(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_FoamNoise, sampler_FoamNoise, uv, 1.5).r - 0.5; }

            // depth of the flood at x across and run along: m
            float Flood(float x, float run, out float breaks)
            {
                float side = saturate(abs(x) / _Half);
                // the head is a tongue, ahead in the middle, thrown forward in lobes
                float lobes = Lump(float2(x * 0.045, _Time.y * 0.35)) * 4.5 + Lump(float2(x * 0.16, _Time.y * 0.8)) * 1.6;
                float ahead = _Front - 2.6 * side * side + lobes - run, behind = run - _Tail;
                float head = smoothstep(0.0, 2.4, ahead), crest = exp(-pow((ahead - 2.8) / 2.1, 2.0));
                float body = lerp(0.62, 1.0, exp(-max(ahead, 0.0) * 0.05)) + crest * 0.55;
                float moved = run - _Time.y * _Speed;
                float waves = Lump(float2(x * 0.035, moved * 0.016)) * 0.75 + Lump(float2(x * 0.09 + 0.3, moved * 0.041)) * 0.42
                    + Lump(float2(x * 0.021 + 0.6, run * 0.03)) * 0.5;
                // off the lip it falls as a curtain: thinner, torn
                float fallen = smoothstep(37.0, 46.0, run);
                float deep = head * (body + waves * 0.9) * lerp(1.0, 0.42, fallen) * sqrt(saturate(1.0 - pow(side, 3.0))) * saturate(behind * 0.16);
                breaks = saturate(crest * 1.2 + waves * 1.1 + fallen * 0.45 + smoothstep(0.7, 1.0, side) * 0.7);
                return max(deep, 0.0) * _Deep;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.body = 0;
                if (_Deep > 0.0)
                {
                    float3 across = normalize(TransformObjectToWorldDir(input.tangentOS.xyz)), along = cross(o.normalWS, across) * input.tangentOS.w * GetOddNegativeScale();
                    float breaks, no;
                    const float e = 0.7;
                    float h = Flood(input.uv.x, input.uv.y, breaks);
                    float hx = Flood(input.uv.x + e, input.uv.y, no), hr = Flood(input.uv.x, input.uv.y + e, no);
                    o.positionWS += o.normalWS * h;
                    o.normalWS = normalize(o.normalWS - across * clamp((hx - h) / e, -1.6, 1.6) - along * clamp((hr - h) / e, -1.6, 1.6));
                    o.body = float2(h, breaks);
                }
                o.positionCS = TransformWorldToHClip(o.positionWS);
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
                float lip = 1.0 - smoothstep(0.0, 3.5, ahead);
                if (_Deep > 0.0)
                {
                    // its own outline: where the body has run thin, torn by the streaks
                    ahead = behind = i.body.x * 3.0 - 0.1 - (1.0 - streak) * 0.45;
                    lip = i.body.y;
                }
                clip(min(ahead, behind));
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
                if (_Deep > 0.0)
                {
                    // light goes through the thin of a wave and leaves the deep dark; spray hangs as a bright grain on what breaks
                    float thin = exp(-i.body.x * 1.1);
                    colour += (1.0 - white) * _BaseColor.rgb * sun.color * thin * saturate(dot(-v, sun.direction) * 0.5 + 0.6) * 0.9;
                    colour *= lerp(1.0, 0.72, (1.0 - white) * (1.0 - thin));
                    float grain = Noise(float2(x * 0.5, moved * 0.11));
                    colour *= 1.0 + white * (grain - 0.5) * 0.5;
                    alpha = saturate(ahead * 2.2) * lerp(0.9, 1.0, max(white, 1.0 - thin));
                }
                if (_Width > 0.0) alpha *= smoothstep(0.1, 0.75, streak + 0.9 * (1.0 - pow(abs(x / _Width * 2.0 - 1.0), 1.5)) - 0.45);
                if (_Fade > 0.0) alpha *= saturate(1.0 - run / _Fade + (streak - 0.5) * 0.8);
                return half4(MixFog(colour, i.uvFog.z), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
