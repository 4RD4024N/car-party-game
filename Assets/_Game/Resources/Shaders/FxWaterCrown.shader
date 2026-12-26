// the wall of water thrown up round something that falls in: rises, leans out into fingers, tears open and drops back
// One ring mesh (Fx.WaterCrown), moved here: uv.x round it, uv.y from the water to the rim
Shader "CarParty/Fx Water Crown"
{
    Properties
    {
        _Tint ("Water", Color) = (0.42, 0.66, 0.76, 1)
        _Foam ("Whitewater", Color) = (0.95, 0.98, 1, 1)
        _Age ("Age 0..1", Float) = 0.4
        _Seed ("Seed", Float) = 0
        _Size ("Radius and height (m)", Vector) = (2, 2, 0, 0)
        _Lean ("Carried along (m)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Foam;
                float4 _Size, _Lean;
                float _Age, _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 at : TEXCOORD1;      // round (0..1), up (0..1), finger, how long this row has been up
                half3 light : TEXCOORD2;
                float2 outward : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            // whole waves only: it closes on itself
            float Finger(float a)
            {
                float s = _Seed;
                return 0.5 + 0.22 * sin(a * 5.0 + s) + 0.17 * sin(a * 11.0 - s * 2.3) + 0.13 * sin(a * 19.0 + s * 4.1);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float a = input.uv.x * 6.2831853, h = input.uv.y;
                float f = Finger(a);
                // the rim leaves first, what is under it follows
                float up = saturate((_Age - (1.0 - h) * 0.2) / 0.8);
                float height = _Size.y * 4.0 * up * (1.0 - up) * (0.3 + 0.7 * h) * lerp(1.0, 0.55 + 1.1 * f, h * h);
                float radius = _Size.x * (0.4 + (0.75 + 0.4 * f * h) * pow(up, 0.6));
                float2 outward = float2(cos(a), sin(a));
                float3 local = float3(outward.x * radius, height - 0.06, outward.y * radius) + _Lean.xyz * up * h;
                o.positionWS = TransformObjectToWorld(float3(0, 0, 0)) + local;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.at = float4(input.uv.x, h, f, up);
                o.outward = outward;
                Light sun = GetMainLight();
                o.light = min(sun.color, half3(1.1, 1.08, 1.02)) * 0.6 + SampleSH(half3(0, 1, 0)) * 0.75;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // repeats every `round` cells along x
            float Noise(float2 p, float round)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float x0 = fmod(i.x + round, round), x1 = fmod(i.x + 1 + round, round);
                return lerp(lerp(Hash(float2(x0, i.y)), Hash(float2(x1, i.y)), f.x), lerp(Hash(float2(x0, i.y + 1)), Hash(float2(x1, i.y + 1)), f.x), f.y);
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float round = input.at.x, h = input.at.y, f = input.at.z, up = input.at.w;
                // drawn out along the way it was thrown: long ligaments, not dots
                float2 q = float2(round * 34.0, h * 2.6 - up * 1.1 + _Seed);
                float strands = Noise(q, 34.0) * 0.6 + Noise(float2(round * 81.0, h * 5.2 - up * 1.8 + _Seed * 3.0), 81.0) * 0.4;
                float hold = lerp(-0.15, 1.05, pow(_Age, 1.4)) + h * h * (0.42 - 0.35 * f);
                float body = smoothstep(hold - 0.05, hold + 0.07, strands + 0.1);
                // beads come loose off the ends of the strands
                float edge = body * (1.0 - smoothstep(hold + 0.07, hold + 0.24, strands + 0.1));
                if (body < 0.01) discard;

                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 n = normalize(float3(input.outward.x, 0.35 - h * 0.8, input.outward.y));
                float bump = (Noise(q + float2(0.35, 0.0), 34.0) - Noise(q, 34.0)) * 2.2;
                n = normalize(n + float3(-input.outward.y, 0.0, input.outward.x) * bump);
                n = dot(n, view) < 0.0 ? -n : n;
                float rim = pow(1.0 - saturate(dot(n, view)), 3.0);
                Light sun = GetMainLight();
                float glint = pow(saturate(dot(n, normalize(sun.direction + view))), 70.0);

                float white = saturate(edge * 0.9 + smoothstep(0.55, 1.0, h) * 0.55 + (1.0 - smoothstep(0.0, 0.18, h)) * 0.7 + _Age * 0.35);
                half3 colour = lerp(_Tint.rgb, _Foam.rgb, white) * input.light * (0.82 + 0.3 * strands);
                colour += SampleSH(reflect(-view, n)) * rim * 0.45 + min(sun.color, 1.5) * glint * 0.5;
                half alpha = body * lerp(0.42, 0.92, saturate(white + rim)) * (1.0 - smoothstep(0.78, 1.0, _Age)) * smoothstep(0.0, 0.08, up);
                return half4(MixFog(colour, input.fog), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
