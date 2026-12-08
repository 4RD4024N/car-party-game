// Air bending the picture behind it (Fx.FxHeat): a blast's pressure ring racing over the ground (_Ring 1: a band near the
// card's edge that pulls what lies behind it outwards) and the shimmer of hot air over flames (_Ring 0: a soft patch that
// wobbles it). The particle's alpha is how hard it bends; the pull shrinks with distance so a far blast does not smear the
// screen. Draws the opaque picture again, shifted: needs the pipeline's Opaque Texture, and anything see-through behind it
// is not in that picture, so it draws before the other particles and they draw over it.
Shader "CarParty/Fx Heat"
{
    Properties
    {
        _Ring ("Ring (1) or shimmer (0)", Range(0, 1)) = 1
        _Strength ("Bend (screen heights at 1 m)", Float) = 0.5
        _Scale ("Shimmer scale", Float) = 5
        _Speed ("Shimmer speed", Float) = 2.5
        _Lift ("Ring brightening", Range(0, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Ring, _Strength, _Scale, _Speed, _Lift;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvDepth : TEXCOORD0; // xy: across the card, z: distance from the camera
                half4 color : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uvDepth = float3(input.uv, -p.positionVS.z);
                o.color = input.color;
                return o;
            }

            float2 Hash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float2 Noise2(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float2 a = lerp(Hash2(cell), Hash2(cell + float2(1.0, 0.0)), f.x);
                float2 b = lerp(Hash2(cell + float2(0.0, 1.0)), Hash2(cell + float2(1.0, 1.0)), f.x);
                return lerp(a, b, f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 c = i.uvDepth.xy * 2.0 - 1.0;
                float r = length(c);
                float aspect = _ScreenParams.x / _ScreenParams.y;

                // ring: which way is "out from the middle" on screen, from how r changes from pixel to pixel
                float2 outPixels = float2(ddx(r), ddy(r));
                float2 outUV = ddx(screenUV) * outPixels.x + ddy(screenUV) * outPixels.y;
                outUV *= float2(aspect, 1.0);
                outUV *= rsqrt(max(dot(outUV, outUV), 1e-20));
                float on = (r - 0.78) / 0.13;
                float band = exp(-on * on);

                // shimmer: a wobble rising through a soft round patch
                float2 wobble = Noise2(c * _Scale + float2(0.0, -_Time.y * _Speed)) + 0.5 * Noise2(c * _Scale * 2.3 + float2(3.1, -_Time.y * _Speed * 1.7)) - 0.75;
                float pool = saturate(1.0 - r);
                pool *= pool;

                float mask = lerp(pool, band, _Ring) * i.color.a;
                float2 dir = lerp(wobble * 1.4, -outUV, _Ring);
                float2 shift = dir * mask * _Strength / max(i.uvDepth.z, 1.0);
                shift.x /= aspect;

                // what stands in front of the air is not bent: without this a car in the foreground would smear into the ring
                float2 uv = screenUV + shift;
                float raw = SampleSceneDepth(uv);
                float there = unity_OrthoParams.w == 0.0 ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                if (there < i.uvDepth.z - 0.05) uv = screenUV;

                half3 rgb = SampleSceneColor(uv);
                rgb += band * _Ring * _Lift * i.color.a * i.color.rgb;
                // covers the picture fully wherever it bends it at all, and not at all where it does not
                half alpha = saturate(mask * 12.0);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
