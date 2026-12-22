// whole-screen feel, drawn by Fx.ScreenFeel before post: speed streaks at the edges (_Speed), colours pull apart while boosting (_Boost)
// light motion blur of the world past a moving camera (_Blur: x how much, y longest smear in screen heights); cars stay sharp
// crash ring bends what it passes (_Waves)
// smoke bomb cloud (_Smoke 0..1): grey smoke rolls over the whole picture
// oil on the glass (_Oil: x left 1 -> 0, y which splash): dark blots running down
// EMP jam (_Jam 0..1): torn rows, rolling bar, grain, colour drained
// _Waves[i]: xy ring middle on screen (0..1), z radius, w push, both in screen heights; w 0 no ring
Shader "Hidden/CarParty/Screen Feel"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "ScreenFeel"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define WAVES 4
            #define TAPS 10
            float4 _Waves[WAVES];
            float _Speed, _Boost, _Smoke, _Jam;
            float4 _Oil;
            #define CARS 8
            #define BLUR_TAPS 7
            float4 _Blur;
            // about the camera, not the world's origin
            float4x4 _FromScreen, _ToLastScreen, _SharpCars[CARS];
            int _SharpCarCount;

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), f.x),
                    lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), f.x), f.y);
            }

            half3 Picture(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

            // how far this point ran over the screen while the shutter was open
            float2 Smear(float2 uv, float raw)
            {
                float4 p = mul(_FromScreen, float4(uv * 2.0 - 1.0, raw, 1.0));
                // the far plane's w runs out: a point a long way down the same line does
                p.xyz /= max(abs(p.w), 1e-6) * (p.w < 0.0 ? -1.0 : 1.0);
                float sharp = 0.0;
                for (int i = 0; i < _SharpCarCount; i++)
                {
                    float3 q = abs(mul(_SharpCars[i], float4(p.xyz, 1.0)).xyz);
                    sharp = max(sharp, 1.0 - smoothstep(1.0, 1.12, max(q.x, max(q.y, q.z))));
                }
                float4 before = mul(_ToLastScreen, float4(p.xyz, 1.0));
                if (before.w <= 0.05) return 0.0;
                float2 run = (uv - (before.xy / before.w * 0.5 + 0.5)) * (_Blur.x * (1.0 - sharp));
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float far = length(run * float2(aspect, 1.0));
                return run * min(1.0, _Blur.y / max(far, 1e-5));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;

                if (_Jam > 0.001)
                {
                    float row = floor(uv.y * 110.0);
                    float tick = floor(_Time.y * 24.0);
                    float torn = step(0.84, Hash(float2(row * 0.37, tick)));
                    uv.x += (Hash(float2(row, tick + 3.0)) - 0.5) * 0.07 * _Jam * torn;
                    float bar = exp(-pow((frac(uv.y - _Time.y * 0.55) - 0.5) * 9.0, 2.0));
                    uv.x += bar * 0.014 * _Jam * sin(_Time.y * 83.0);
                }

                float split = 0.0;
                for (int i = 0; i < WAVES; i++)
                {
                    float4 wave = _Waves[i];
                    if (wave.w <= 0.0) continue;
                    float2 from = (uv - wave.xy) * float2(aspect, 1.0);
                    float away = length(from);
                    float width = max(0.02, wave.z * 0.3);
                    float on = (away - wave.z) / width;
                    float ring = exp(-on * on);
                    float2 push = from / max(away, 1e-4) * (wave.w * ring);
                    uv -= push / float2(aspect, 1.0);
                    split += wave.w * ring;
                }

                float2 out2 = uv - 0.5;
                float radius = length(out2 * 2.0);
                float edge = smoothstep(0.22, 0.95, radius);
                // the car sits in the middle and stays sharp; the road under it and the sides run, most at the corners
                float blurEdge = smoothstep(0.4, 1.1, radius);
                // boost adds a little run of its own, so the press is felt even below top speed
                float streak = (_Speed + _Boost * 0.3) * blurEdge * 0.032;

                half3 colour;
                if (streak > 0.0005)
                {
                    // row start shifted per pixel so the steps do not show
                    float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                    colour = 0;
                    for (int k = 0; k < TAPS; k++)
                        colour += Picture(uv - out2 * (streak * (k + jitter) / TAPS));
                    colour /= TAPS;
                }
                else colour = Picture(uv);

                if (_Blur.x > 0.01 && _Jam <= 0.001)
                {
                    float raw = SampleSceneDepth(uv);
                    float2 run = Smear(uv, raw);
                    if (length(run * _ScreenParams.xy) > 0.7)
                    {
                        float own = LinearEyeDepth(raw, _ZBufferParams);
                        float shift = InterleavedGradientNoise(input.positionCS.xy, 1) - 0.5;
                        half3 sum = colour;
                        half weight = 1.0;
                        for (int s = 0; s < BLUR_TAPS; s++)
                        {
                            float2 at = uv + run * ((s + 0.5 + shift) / BLUR_TAPS - 0.5);
                            // what stands nearer (a car, a post) does not bleed into the ground behind it
                            half on = LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams) > own * 0.85 - 0.3 ? 1.0 : 0.0;
                            sum += Picture(at) * on;
                            weight += on;
                        }
                        // the edge streak has already run the corners: there the two mix
                        colour = lerp(sum / weight, colour, saturate(streak * 60.0) * 0.5);
                    }
                }

                float apart = _Boost * edge * 0.006 + split * 0.25;
                if (apart > 0.0002)
                {
                    half red = Picture(uv - out2 * apart).r;
                    half blue = Picture(uv + out2 * apart).b;
                    colour.rb = lerp(colour.rb, half2(red, blue), 0.75);
                }
                colour *= 1.0 - _Speed * blurEdge * 0.05;

                if (_Smoke > 0.001)
                {
                    float2 p = (input.texcoord - 0.5) * float2(aspect, 1.0);
                    float t = _Time.y;
                    float big = Noise(p * 2.1 + float2(t * 0.13, -t * 0.07));
                    float mid = Noise(p * 4.6 + float2(-t * 0.21, t * 0.1) + big * 1.3);
                    float small = Noise(p * 9.5 + float2(t * 0.3, t * 0.17) + mid * 1.1);
                    float billow = big * 0.5 + mid * 0.32 + small * 0.18;
                    float cover = min(_Smoke * (0.8 + 0.26 * billow + 0.1 * length(p)), 0.97);
                    half3 grey = lerp(half3(0.15, 0.155, 0.17), half3(0.33, 0.335, 0.35), billow);
                    colour = lerp(colour, grey, cover);
                }
                if (_Jam > 0.001)
                {
                    float grain = Hash(input.positionCS.xy + floor(_Time.y * 30.0) * 17.0) - 0.5;
                    half grey = dot(colour, half3(0.3, 0.59, 0.11));
                    colour = lerp(colour, grey * half3(0.72, 0.92, 1.2), 0.5 * _Jam);
                    colour += grain * 0.2 * _Jam;
                    colour *= 1.0 - 0.14 * _Jam * (0.5 + 0.5 * sin(input.texcoord.y * _ScreenParams.y * 1.6));
                }

                if (_Oil.x > 0.001)
                {
                    float2 p = (input.texcoord - 0.5) * float2(aspect, 1.0);
                    float run = 1.0 - _Oil.x;
                    float2 q = float2(p.x * 2.6, p.y * 1.4 + run * 0.6) + _Oil.y;
                    float n = Noise(q) * 0.6 + Noise(q * 2.3 + 7.0) * 0.3 + Noise(q * 5.1 + 3.0) * 0.1;
                    float thick = smoothstep(0.5 + run * 0.45, 0.56 + run * 0.45, n + 0.16 * length(p));
                    float lip = smoothstep(0.46 + run * 0.45, 0.5 + run * 0.45, n + 0.16 * length(p)) - thick;
                    half3 film = 0.5 + 0.5 * cos(6.2832 * (n * 4.0 + half3(0.0, 0.33, 0.67)));
                    half3 oil = half3(0.03, 0.026, 0.02) + film * 0.035;
                    float shown = min(1.0, _Oil.x * 5.0);
                    colour = lerp(colour, oil, thick * 0.95 * shown);
                    colour += film * lip * 0.12 * shown;
                }
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
