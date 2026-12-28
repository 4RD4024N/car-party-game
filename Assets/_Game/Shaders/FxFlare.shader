// flash of light: a small white heart in a soft glow of the particle colour; _Glow 0 draws the older hard star
// _Plus 1 draws the repair kit's cross; streams: TEXCOORD0.z age, .w random
Shader "CarParty/Fx Flare"
{
    Properties
    {
        [HDR] _BaseColor ("Tint", Color) = (2.6, 2.6, 2.6, 1)
        _Rays ("Rays", Range(0, 16)) = 7
        _RayStrength ("Ray strength", Range(0, 2)) = 0.55
        _Plus ("A cross, not a flash", Range(0, 1)) = 0
        _Glow ("A soft glow, not a star", Range(0, 1)) = 1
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
                float _Rays, _RayStrength, _Plus, _Glow, _SoftDistance;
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
                    float2 a = abs(c);
                    float d = min(max(a.x - 0.8, a.y - 0.24), max(a.x - 0.24, a.y - 0.8));
                    half arm = d <= 0.0 ? 1.0 : saturate(1.0 - d / 0.14) * 0.45;
                    half heart = exp(-r * r * 3.0);
                    rgb = tint * arm * (0.75 + 0.5 * heart) + half3(1.0, 1.0, 1.0) * peak * heart * step(d, 0.0) * 0.35;
                }
                else if (_Glow > 0.5)
                {
                    half rim = saturate(1.0 - r);
                    half halo = exp(-r * r * 5.5) * rim * 0.6;
                    half heart = exp(-r * r * 60.0);
                    rgb = tint * halo + half3(1.0, 0.95, 0.86) * peak * heart * 0.9;
                }
                else
                {
                    // uneven points per flash, no soft halo (ART_DIRECTION)
                    float n = max(3.0, round(_Rays));
                    float seed = i.uvAgeSeed.w;
                    float turn = (atan2(c.y, c.x) / 6.2832 + 0.5) * n;
                    float which = floor(turn);
                    float reach = 0.55 + 0.45 * Hash1(fmod(which, n) + seed * 91.0) * saturate(_RayStrength * 1.8);
                    float tip = 1.0 - abs(frac(turn) - 0.5) * 2.0;
                    float edge = (_Rays < 0.5 ? 0.5 : lerp(0.42, reach, tip * tip)) - r;      // no rays: a flat disc
                    float aa = max(fwidth(r), 1e-4);
                    half star = saturate(edge / aa + 0.5);
                    half core = saturate((0.26 - r) / aa + 0.5);
                    rgb = tint * star + half3(1.0, 0.98, 0.94) * peak * core * 0.6;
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
