// whole-screen feel, drawn by Fx.ScreenFeel before the post effects: the picture streaks outwards at the edges with speed (_Speed),
// its colours pull apart there while boosting (_Boost), and a crash sends a ring through it that bends what it passes (_Waves)
// _Waves[i]: xy the ring's middle on screen (0..1), z its radius and w how far it pushes, both in screen heights; w 0 is no ring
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
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define WAVES 4
            #define TAPS 8
            float4 _Waves[WAVES];
            float _Speed, _Boost;

            half3 Picture(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;

                // crash rings: what lies on the ring is pulled towards its middle, as through a lens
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

                // 0 across the middle of the screen, 1 in the corners
                float2 out2 = uv - 0.5;
                float edge = smoothstep(0.22, 0.95, length(out2 * 2.0));
                float streak = _Speed * edge * 0.05;

                half3 colour;
                if (streak > 0.0005)
                {
                    // taps drawn back towards the middle; the start of the row is shifted per pixel so the steps do not show
                    float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                    colour = 0;
                    for (int k = 0; k < TAPS; k++)
                        colour += Picture(uv - out2 * (streak * (k + jitter) / TAPS));
                    colour /= TAPS;
                }
                else colour = Picture(uv);

                float apart = _Boost * edge * 0.006 + split * 0.25;
                if (apart > 0.0002)
                {
                    half red = Picture(uv - out2 * apart).r;
                    half blue = Picture(uv + out2 * apart).b;
                    colour.rb = lerp(colour.rb, half2(red, blue), 0.75);
                }
                // the edges dim a little at speed: the eye is drawn down the road
                colour *= 1.0 - _Speed * edge * 0.1;
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
