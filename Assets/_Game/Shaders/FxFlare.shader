// A flash of light (FxLibrary's flare: blasts, hits, muzzles, the glowing heart of a jet), drawn: a white-hot middle in a
// halo of the particle's colour, and a few thin rays, no two flashes with the same ones (how many reach how far comes from
// the particle's random number). Melts into what it touches (_SoftDistance). _Plus 1: the repair kit's cross in place of it.
// Reads FxLibrary's aged vertex streams: TEXCOORD0.z age, .w the particle's random number.
Shader "CarParty/Fx Flare"
{
    Properties
    {
        [HDR] _BaseColor ("Tint", Color) = (2.6, 2.6, 2.6, 1)
        _Rays ("Rays", Range(0, 16)) = 7
        _RayStrength ("Ray strength", Range(0, 2)) = 0.55
        _Plus ("A cross, not a flash", Range(0, 1)) = 0
        _SoftDistance ("Soft distance (0: off)", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Rays, _RayStrength, _Plus, _SoftDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvAgeSeed : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uvAgeSeed = input.uvAgeSeed;
                o.color = input.color;
                o.fog = saturate(ComputeFogIntensity(ComputeFogFactor(o.positionCS.z)));
                return o;
            }

            float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 c = i.uvAgeSeed.xy * 2.0 - 1.0;
                float r = length(c);
                half3 tint = i.color.rgb * _BaseColor.rgb;
                half peak = max(tint.r, max(tint.g, tint.b));
                half3 rgb;

                if (_Plus > 0.5)
                {
                    // the cross: solid arms, a soft glow round them, brighter towards the middle
                    float2 a = abs(c);
                    float d = min(max(a.x - 0.8, a.y - 0.24), max(a.x - 0.24, a.y - 0.8));
                    half arm = d <= 0.0 ? 1.0 : saturate(1.0 - d / 0.14) * 0.45;
                    half heart = exp(-r * r * 3.0);
                    rgb = tint * arm * (0.75 + 0.5 * heart) + half3(1.0, 1.0, 1.0) * peak * heart * step(d, 0.0) * 0.35;
                }
                else
                {
                    half core = exp(-r * r * 11.0);
                    half halo = exp(-r * r * 3.2) * 0.4;
                    // rays: each its own length, thin as a needle at the tip
                    float n = max(1.0, round(_Rays));
                    float seed = i.uvAgeSeed.w;
                    float turn = (atan2(c.y, c.x) / 6.2832 + 0.5) * n;
                    float which = floor(turn);
                    float off = (frac(turn) - 0.5) / n * 6.2832 * r;
                    float reach = 0.4 + 0.6 * Hash1(fmod(which, n) + seed * 91.0);
                    half ray = exp(-pow(off / 0.022, 2.0)) * pow(saturate(1.0 - r / reach), 1.6) * step(0.5, _Rays);
                    half rim = saturate((1.0 - r) * 5.0);
                    rgb = tint * (halo + core + ray * _RayStrength) * rim + half3(1.0, 0.98, 0.94) * peak * core * core * 0.6;
                }

                half soft = 1.0;
                if (_SoftDistance > 0.001)
                {
                    float sceneZ = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                    soft = saturate((sceneZ - i.positionCS.w) / _SoftDistance);
                }
                return half4(rgb * i.fog, i.color.a * _BaseColor.a * soft);
            }
            ENDHLSL
        }
    }
}
