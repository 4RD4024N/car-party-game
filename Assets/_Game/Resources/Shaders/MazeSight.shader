// how far anyone sees in the labyrinth (Fx.MazeSight): a circle on the ground round the car; past it the look's own mist, the
// sky too. Measured from the car, not the camera, so every view, screen shape and graphics setting shows the same ground.
// _Sight: xy the car (world x, z), z where the mist begins, w where nothing is seen any more
Shader "Hidden/CarParty/Maze Sight"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "MazeSight"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Sight, _SightColour;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half3 scene = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-5;
                #else
                    bool sky = raw >= 1.0 - 1e-5;
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float cover = 1.0;
                if (!sky)
                {
                    float2 from = world.xz - _Sight.xy;
                    // the mist's edge billows a little inwards, never further out than the circle
                    float a = atan2(from.y, from.x);
                    float billow = 0.5 + 0.25 * sin(a * 3.0 + _Time.y * 0.35) + 0.25 * sin(a * 5.0 - _Time.y * 0.5 + 1.7);
                    float d = length(from) + billow * 0.7;
                    cover = smoothstep(_Sight.z, _Sight.w, d);
                }
                // a lamp far brighter than the mist would still shine through it
                scene = lerp(scene, min(scene, 1.0), saturate(cover * 2.0));
                float3 dir = normalize(world - _WorldSpaceCameraPos);
                half3 mist = _SightColour.rgb * (1.0 + 0.18 * saturate(dir.y));
                float ign = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                return half4(max(lerp(scene, mist, cover) + (ign - 0.5) * (1.0 / 255.0), 0.0), 1);
            }
            ENDHLSL
        }
    }
}
