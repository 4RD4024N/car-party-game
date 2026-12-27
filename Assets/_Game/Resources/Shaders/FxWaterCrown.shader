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
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FxWaterLook.hlsl"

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
                half3 sun : TEXCOORD2;
                half3 sky : TEXCOORD5;
                half3 ground : TEXCOORD6;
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
                o.sun = min(GetMainLight().color, half3(1.15, 1.12, 1.05));
                o.sky = SampleSH(half3(0, 1, 0));
                o.ground = SampleSH(half3(0, -1, 0));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // how much water stands here: round 0..1 (closes on itself), h from the surface to the rim. Drawn out along the way it was thrown
            float Water(float round, float h, float up)
            {
                float a = round * 6.2831853;
                // on a circle in the noise, so it closes without a seam
                float2 c = float2(cos(a), sin(a));
                float slide = h - up * 0.55;
                return WaterNoise(c * 2.6 + float2(slide * 2.2, _Seed)) * 0.44 + WaterNoise(c * 5.5 + float2(_Seed * 2.0, slide * 5.0)) * 0.32
                    + WaterNoise(c * 12.0 + float2(slide * 11.0, _Seed * 3.0 + slide * 7.0)) * 0.24;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float round = input.at.x, h = input.at.y, f = input.at.z, up = input.at.w;
                float w0 = Water(round, h, up);
                // whole at first, open into fingers at the rim, threads and beads at the end
                float hold = lerp(0.0, 0.8, pow(_Age, 1.4)) + h * h * (0.62 - 0.5 * f);
                float body = w0 + 0.12 - hold;
                float soft = max(fwidth(body), 0.012);
                float cover = smoothstep(-soft, soft, body);
                // drops thrown clear of the tears
                float2 q = float2(round * 90.0, h * 9.0 - up * 2.0 + _Seed);
                float2 cell = float2(fmod(floor(q.x), 90.0), floor(q.y));
                float2 r2 = float2(WaterHash(cell + _Seed), WaterHash(cell + _Seed + 17.0));
                float r = (0.12 + 0.24 * r2.x * r2.x) * step(0.55, r2.y) * smoothstep(-0.42, -0.05, body) * smoothstep(0.1, 0.35, h);
                float l = length(frac(q) - 0.5 - (r2.yx - 0.5) * 0.4), ds = max(fwidth(q.y), 0.04);
                float drops = step(0.02, r) * (1.0 - smoothstep(r - ds, r + ds, l));
                float shown = max(cover, drops);
                if (shown < 0.01) discard;

                const float e = 0.004;
                float across = (Water(round + e, h, up) - w0) / e, along = (Water(round, h + 0.03, up) - w0) / 0.03;
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 n = normalize(float3(input.outward.x, 0.3 - h * 0.7, input.outward.y));
                n = dot(n, view) < 0.0 ? -n : n;
                n = normalize(n - float3(-input.outward.y, 0.0, input.outward.x) * across * 0.03 - float3(0, 1, 0) * along * 0.16);

                // clear where it stands thick; white at the tears, the rim and the foot
                float torn = 1.0 - smoothstep(0.0, 0.17, body);
                float lace = smoothstep(0.42, 0.68, WaterFbm(float2(cos(round * 6.2831853), sin(round * 6.2831853)) * 9.0 + float2(h * 9.0 - up * 4.0, h * 6.0) + _Seed));
                float foam = saturate(0.25 + torn * 0.8 + smoothstep(0.45, 1.0, h) * 0.5 + (1.0 - smoothstep(0.0, 0.22, h)) * 0.75 + lace * 0.55 + _Age * 0.25);
                foam = lerp(0.3, foam, cover);
                float fade = (1.0 - smoothstep(0.8, 1.0, _Age)) * smoothstep(0.0, 0.08, up) * smoothstep(0.0, 0.06, h);
                float4 water = WaterLit(n, view, GetMainLight().direction, float3(0, 1, 0), input.sun, input.sky, input.ground, _Tint.rgb, _Foam.rgb,
                    saturate(body * 3.0), foam, shown * fade);
                water.rgb = MixFogColor(water.rgb, unity_FogColor.rgb * water.a, input.fog);
                return half4(water);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
