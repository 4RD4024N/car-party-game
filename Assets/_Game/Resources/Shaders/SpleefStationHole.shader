// the black hole under the crumble space station, drawn whole on a ball round it: each ray is bent step by step, takes the light of the
// glowing disc wherever it goes through its plane (so the far side shows over and under the shadow), and is black where it falls in.
// Distances in units of the hole's own radius; the ball's object space has the disc in its xz plane, the ball's edge at _Reach
Shader "CarParty/Spleef Station Hole"
{
    Properties
    {
        _Reach ("Ball's edge (hole radii)", Float) = 9
        _Inner ("Disc from", Float) = 2.5
        _Outer ("Disc to", Float) = 8.4
        _Hot ("Inner light", Color) = (1, 0.86, 0.64, 1)
        _Cool ("Outer light", Color) = (1, 0.36, 0.1, 1)
        _Brightness ("Brightness", Float) = 1.35
        _Turn ("Turning speed", Float) = 0.5
        _Lean ("One side brighter", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-390" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // light laid over what shows through
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Cool;
                float _Reach, _Inner, _Outer, _Brightness, _Turn, _Lean;
            CBUFFER_END

            #define STEPS 56

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 eye : TEXCOORD0; float3 way : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                // always behind everything that stands anywhere
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 1e-6;
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1e-6);
                #endif
                // the mesh is a ball half a unit in radius
                float3 eye = TransformWorldToObject(GetCameraPositionWS()) * 2.0 * _Reach;
                o.eye = eye;
                o.way = input.positionOS.xyz * 2.0 * _Reach - eye;
                return o;
            }

            // streaks drawn out along the orbit; the inside laps the outside, so two copies wind up and are faded into each other
            float Streaks(float r, float angle, float age)
            {
                float speed = _Turn * 9.0 * pow(max(r, 1.0), -1.5);
                float a = angle - age * speed;
                float2 round_ = float2(cos(a), sin(a));
                float fine = MapNoise(float2(r * 7.5, 4.0) + round_ * 2.2), broad = MapNoise(float2(r * 2.1, 9.0) + round_ * 1.7), hair = MapNoise(float2(r * 21.0, 1.0) + round_ * 3.0);
                return fine * 0.45 + broad * 0.35 + hair * 0.2;
            }

            half4 Disc(float3 at, float3 way)
            {
                float r = length(at.xz);
                if (r < _Inner || r > _Outer) return 0;
                float t = (r - _Inner) / (_Outer - _Inner), angle = atan2(at.z, at.x);
                const float Lap = 14.0;
                float p = _Time.y / Lap, a = frac(p), b = frac(p + 0.5);
                float streak = lerp(Streaks(r, angle, b * Lap), Streaks(r, angle, a * Lap), 1.0 - abs(2.0 * a - 1.0));
                float body = smoothstep(0.0, 0.05, t) * smoothstep(1.0, 0.45, t);
                float cover = saturate(body * (0.35 + 1.5 * streak) * (1.15 - 0.55 * t));
                // coming at us it is brighter
                float2 along = float2(-at.z, at.x) / r;
                float lean = 1.0 - _Lean * dot(along, normalize(way.xz + 1e-5)) * saturate(1.3 - t);
                half3 light = lerp(_Hot.rgb, _Cool.rgb, smoothstep(0.02, 0.75, t)) * (0.25 + 1.5 * streak * streak * 1.6) * exp(-1.7 * t) * _Brightness * lean * lean;
                return half4(light * cover, cover);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 way = normalize(input.way), at = input.eye;
                // to where the ray meets the ball
                float b = dot(at, way), c = dot(at, at) - _Reach * _Reach, d = b * b - c;
                if (d <= 0.0) return 0;
                float enter = max(0.0, -b - sqrt(d));
                at += way * enter;
                float3 v = way;
                float3 h = cross(at, v);
                float h2 = dot(h, h);
                float closest = 1e5;
                half4 sum = 0;
                bool fell = false;
                // the first step differs from pixel to pixel: no rings from the step length
                float jitter = 0.6 + 0.4 * MapHash21(input.positionCS.xy);
                [loop]
                for (int i = 0; i < STEPS; i++)
                {
                    float r2 = dot(at, at), r = sqrt(r2);
                    closest = min(closest, r);
                    if (r < 1.0) { fell = true; break; }
                    if (r > _Reach * 1.02 && dot(at, v) > 0.0) break;
                    float step_ = clamp((r - 0.7) * 0.16, 0.05, 0.9) * (i == 0 ? jitter : 1.0);
                    v += -1.5 * h2 * at / (r2 * r2 * r) * step_;
                    float3 next = at + v * step_;
                    if (at.y * next.y < 0.0)
                    {
                        half4 hit = Disc(lerp(at, next, at.y / (at.y - next.y)), v);
                        sum += hit * (1.0 - sum.a);
                        if (sum.a > 0.985) break;
                    }
                    at = next;
                }
                if (fell) sum.a = 1.0;
                // the thin ring of light at the shadow's edge, and a haze round the whole
                float ring = exp(-pow((closest - 1.55) * 7.0, 2.0)) * (fell ? 0.0 : 1.0);
                sum.rgb += _Hot.rgb * ring * 0.9 * (1.0 - sum.a);
                float miss = sqrt(h2);
                float edge = saturate(1.0 - miss / _Reach);
                sum.rgb += _Cool.rgb * edge * edge * 0.12 * (1.0 - sum.a);
                // stars near the shadow are swallowed
                sum.a = max(sum.a, smoothstep(3.6, 2.4, miss));
                return sum;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
