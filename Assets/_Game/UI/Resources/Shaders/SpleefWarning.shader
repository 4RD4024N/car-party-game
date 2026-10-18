Shader "CarParty/SpleefWarning"
{
    Properties
    {
        _Color ("Warning color", Color) = (1, 0.65, 0.08, 1)
        _Progress ("Damage", Range(0,1)) = 0
        _Pulse ("Pulse", Range(0,1)) = 0
        _Seed ("Orientation", Float) = 0
        _Preview ("Preview dashed border", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Progress, _Pulse, _Seed, _Preview;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            float crack(float2 p, float2 a, float2 b, float amount, float stroke)
            {
                float2 ab = (b - a) * saturate(amount);
                float h = saturate(dot(p - a, ab) / max(dot(ab, ab), 0.00001));
                float d = length(p - a - ab * h);
                float width = max(fwidth(d), 0.0015);
                return (1 - smoothstep(stroke, stroke + width, d)) * step(0.01, amount);
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                if (_Seed > 1.5) p = 1 - p;
                if (fmod(_Seed, 2) > 0.5) p = p.yx;
                float edge = min(min(p.x, 1 - p.x), min(p.y, 1 - p.y));
                float border = 1 - smoothstep(0.03, 0.04, edge);
                float damage = 0, outline = 0;
                for (int layer = 0; layer < 2; layer++)
                {
                    float stroke = layer == 0 ? 0.022 : 0.014;
                    float lines = crack(p, float2(0,0.43), float2(0.44,0.53), _Progress * 2, stroke);
                    lines = max(lines, crack(p, float2(0.44,0.53), float2(1,0.68), _Progress * 2 - 0.5, stroke));
                    lines = max(lines, crack(p, float2(0.44,0.53), float2(0.62,0.12), _Progress * 2 - 0.7, stroke));
                    lines = max(lines, crack(p, float2(0.44,0.53), float2(0.23,0.87), _Progress * 2 - 1, stroke));
                    if (layer == 0) outline = lines; else damage = lines;
                }
                if (_Preview > 0.5)
                {
                    float along = min(p.x, 1 - p.x) < min(p.y, 1 - p.y) ? p.y : p.x;
                    float dashes = step(0.3, frac(along * 5));
                    float rim = 1 - smoothstep(0.007, 0.012, edge);
                    return half4(lerp(_Color.rgb, half3(0.12, 0.05, 0.01), rim), border * dashes * 0.95);
                }
                float rim = 1 - smoothstep(0.007, 0.012, edge);
                float ink = max(rim, outline * (1 - damage));
                half3 color = lerp(_Color.rgb, half3(0.12, 0.025, 0.01), ink);
                float alpha = max(0.16 + 0.14 * _Progress, max(border * (0.85 + 0.15 * _Pulse), outline));
                return half4(color, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
