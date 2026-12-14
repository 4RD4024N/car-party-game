// A floor cell about to go: a crack network that spreads from a struck point. Five zigzag cracks run out to the edges, a
// short branch off each, then a ring between them that cuts the cell into plates; past halfway the cracks glow hot from
// inside. Lines are the game's navy (never black), edges are hard, the cell keeps its own colour under a light tint.
// _Seed: the cell's number, so no two neighbours crack alike. _Preview: the next ring to close, a dashed border only.
Shader "CarParty/SpleefWarning"
{
    Properties
    {
        _Color ("Warning color", Color) = (1, 0.65, 0.08, 1)
        _Progress ("Damage", Range(0,1)) = 0
        _Pulse ("Pulse", Range(0,1)) = 0
        _Seed ("Cell", Float) = 0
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

            #define CRACKS 5
            static const half3 Navy = half3(0.086, 0.118, 0.18);
            static const half3 HotYellow = half3(0.96, 0.73, 0.15);
            static const half3 HotRed = half3(1.0, 0.3, 0.08);

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // plain arithmetic, no sin: the CPU gets the same numbers (SpleefFloorView breaks the cell along these cracks)
            float Hash(float n)
            {
                n = frac(n * 0.1031);
                n *= n + 33.33;
                n *= n + n;
                return frac(n);
            }

            // distance to the part of a..b grown so far (grow 0..1); far away while it has not started
            float Grown(float2 p, float2 a, float2 b, float grow)
            {
                if (grow <= 0.0) return 1.0;
                float2 ab = (b - a) * saturate(grow);
                float h = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-5));
                return length(p - a - ab * h);
            }

            float Cover(float d, float width)
            {
                float aa = max(fwidth(d), 0.0015);
                return 1.0 - smoothstep(width, width + aa, d);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float edge = min(min(p.x, 1 - p.x), min(p.y, 1 - p.y));
                float border = 1 - smoothstep(0.03, 0.04, edge);
                float rim = 1 - smoothstep(0.007, 0.012, edge);

                if (_Preview > 0.5)
                {
                    float along = min(p.x, 1 - p.x) < min(p.y, 1 - p.y) ? p.y : p.x;
                    float dashes = step(0.3, frac(along * 5));
                    return half4(lerp(_Color.rgb, Navy, rim), border * dashes * 0.95);
                }

                float k = _Progress;
                float s = _Seed * 7.31;
                float2 c = float2(0.38, 0.38) + float2(Hash(s), Hash(s + 1.7)) * 0.24;
                float turn = Hash(s + 3.1) * 6.2832;

                float dMain = 1.0, dMinor = 1.0;
                float2 first[CRACKS];
                [unroll]
                for (int i = 0; i < CRACKS; i++)
                {
                    float fi = i;
                    float angle = turn + fi * 6.2832 / CRACKS + (Hash(s + fi * 5.3) - 0.5) * 0.8;
                    float2 dir = float2(cos(angle), sin(angle));
                    float2 side = float2(-dir.y, dir.x);
                    // three zigzag legs out past the edge
                    float2 v1 = c + dir * 0.2 + side * (Hash(s + fi * 9.1) - 0.5) * 0.12;
                    float2 v2 = c + dir * 0.42 + side * (Hash(s + fi * 11.7) - 0.5) * 0.16;
                    float2 v3 = c + dir * 0.75 + side * (Hash(s + fi * 13.9) - 0.5) * 0.2;
                    first[i] = v1;
                    // each crack starts a little after the last and runs out leg by leg
                    float run = saturate(k * 1.7 - fi * 0.1) * 3.0;
                    dMain = min(dMain, Grown(p, c, v1, run));
                    dMain = min(dMain, Grown(p, v1, v2, run - 1.0));
                    dMain = min(dMain, Grown(p, v2, v3, run - 2.0));
                    // a short branch off the middle leg
                    float bend = (Hash(s + fi * 17.3) > 0.5 ? 1.0 : -1.0) * 0.75;
                    float2 bdir = dir * cos(bend) + side * sin(bend);
                    dMinor = min(dMinor, Grown(p, v1, v1 + bdir * 0.2, k * 2.2 - 0.55 - fi * 0.08));
                }
                // the ring that cuts the middle into plates
                float ring = (k - 0.5) * 3.0;
                [unroll]
                for (int j = 0; j < CRACKS; j++)
                    dMinor = min(dMinor, Grown(p, first[j], first[(j + 1) % CRACKS], ring - j * 0.15));

                // the struck point: a chipped spot from the start
                float spot = Cover(length(p - c), 0.018 + 0.02 * k);

                float width = lerp(0.007, 0.02, k);
                float ink = max(max(Cover(dMain, width), Cover(dMinor, width * 0.7)), spot);
                // past halfway the cracks open on heat
                float open = smoothstep(0.35, 0.65, k);
                float hot = max(Cover(dMain, width * 0.45), Cover(dMinor, width * 0.3)) * open;
                hot = max(hot, Cover(length(p - c), 0.01 + 0.012 * k) * open);

                half3 glow = lerp(HotYellow, HotRed, k) * (1.15 + 0.35 * _Pulse);
                half3 color = lerp(_Color.rgb, Navy, max(rim, ink));
                color = lerp(color, glow, hot);
                float tint = 0.12 + 0.16 * k;
                float alpha = max(tint, max(border * (0.85 + 0.15 * _Pulse), ink));
                return half4(color, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
