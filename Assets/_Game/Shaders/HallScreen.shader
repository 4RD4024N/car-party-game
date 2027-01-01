// a dyno operator's monitor (UV0 0..1 over the glass): the power and the torque curve drawn again and again, a grid, bars of readings.
// Nothing written on it
Shader "CarParty/Hall Screen"
{
    Properties
    {
        _Back ("Background", Color) = (0.02, 0.035, 0.06, 1)
        _Power ("Power curve", Color) = (1, 0.45, 0.1, 1)
        _Torque ("Torque curve", Color) = (0.2, 0.8, 1, 1)
        _Brightness ("Brightness", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Back, _Power, _Torque;
            float _Brightness;
        CBUFFER_END
        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            float PowerAt(float x, float k) { return (0.12 + 0.62 * smoothstep(0.0, 0.85, x)) * (1.0 - 0.35 * smoothstep(0.82, 1.0, x)) + 0.02 * sin(x * 31.0 + k); }
            float TorqueAt(float x, float k) { return 0.2 + 0.36 * smoothstep(0.0, 0.35, x) * (1.0 - 0.55 * smoothstep(0.5, 1.0, x)) + 0.015 * sin(x * 23.0 + k); }

            half4 Frag(RaceVaryings i) : SV_Target
            {
                float2 q = i.uv.xy;
                float2 px = max(fwidth(q), 1e-4);
                half3 c = _Back.rgb;
                float k = floor(_Time.y / 7.0), at = frac(_Time.y / 7.0) * 1.25;
                float2 g = (q - float2(0.06, 0.1)) / float2(0.62, 0.8);
                if (all(g > 0.0) && all(g < 1.0))
                {
                    float2 cell = abs(frac(g * float2(8.0, 6.0)) - 0.5);
                    c += 0.05 * step(0.47, max(cell.x, cell.y));
                    float2 w = px / float2(0.62, 0.8) * 1.5 + 0.008;
                    float drawn = step(g.x, at);
                    c = lerp(c, _Torque.rgb, drawn * (1.0 - smoothstep(w.y, w.y * 2.0, abs(g.y - TorqueAt(g.x, k)))));
                    c = lerp(c, _Power.rgb, drawn * (1.0 - smoothstep(w.y, w.y * 2.0, abs(g.y - PowerAt(g.x, k)))));
                    c += _Power.rgb * 0.06 * drawn * step(g.y, PowerAt(g.x, k));
                }
                // readings down the right side
                float2 b = (q - float2(0.73, 0.1)) / float2(0.22, 0.8);
                if (all(b > 0.0) && all(b < 1.0))
                {
                    float row = floor(b.y * 6.0), f = frac(b.y * 6.0);
                    float level = 0.3 + 0.6 * MapNoise(float2(row * 7.3, _Time.y * 1.4));
                    half3 tone = row < 1.5 ? _Power.rgb : row < 3.5 ? _Torque.rgb : half3(0.35, 0.9, 0.45);
                    c += (f > 0.25 && f < 0.7) ? (b.x < level ? tone * 0.8 : 0.05) : 0.0;
                }
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half sheen = pow(1.0 - saturate(dot(normalize(i.normalWS), v)), 4.0) * 0.2;
                return half4(MixFog(c * _Brightness + SampleSH(half3(0, 1, 0)) * sheen, i.pivotFog.w), 1);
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
