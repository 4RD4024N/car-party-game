// the sun's shadow where things touch, drawn by Fx.ContactShadows over URP's screen space shadows: a short walk from each
// point towards the sun through the depth picture. The shadow map's texels are too big for a tyre's edge, a kerb, a door gap
Shader "Hidden/CarParty/Contact Shadow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "ContactShadow"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define STEPS 12
            TEXTURE2D_X(_ScreenSpaceShadowmapTexture);
            // about the camera, not the world's origin: maps lie kilometres from it
            float4x4 _FromScreen, _ToScreen;
            float4 _ContactSun;   // xyz towards the sun, w how dark
            float4 _ContactReach; // x length (m), y how thick what stands in the way is taken to be (m), z gone by (m), w frame for the noise

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half lit = SAMPLE_TEXTURE2D_X_LOD(_ScreenSpaceShadowmapTexture, sampler_PointClamp, uv, 0).r;
                float raw = SampleSceneDepth(uv);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float near = 1.0 - smoothstep(_ContactReach.z * 0.6, _ContactReach.z, eye);
                if (lit < 0.02 || near <= 0.0) return lit;

                float4 p = mul(_FromScreen, float4(uv * 2.0 - 1.0, raw, 1.0));
                // a hair towards the camera, off its own surface
                float3 from = p.xyz / p.w * 0.9985;
                // further off a pixel covers more ground: the walk grows so it still crosses a few
                float reach = _ContactReach.x * max(1.0, eye * 0.08);
                float gap = 0.006 + eye * 0.0016;
                float jitter = InterleavedGradientNoise(input.positionCS.xy, (int)_ContactReach.w);
                float dark = 0.0;
                [loop] for (int i = 0; i < STEPS; i++)
                {
                    float t = (i + 0.3 + 0.7 * jitter) / STEPS;
                    float4 at = mul(_ToScreen, float4(from + _ContactSun.xyz * (t * t * reach), 1.0));
                    float2 there = at.xy / at.w * 0.5 + 0.5;
                    if (at.w <= 0.05 || any(there != saturate(there))) break;
                    float behind = at.w - LinearEyeDepth(SampleSceneDepth(there), _ZBufferParams);
                    if (behind > gap && behind < _ContactReach.y + gap)
                    {
                        dark = 1.0 - t * t * 0.6;
                        break;
                    }
                }
                return lit * (1.0 - dark * near * _ContactSun.w);
            }
            ENDHLSL
        }
    }
}
