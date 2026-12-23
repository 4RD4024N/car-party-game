// the map's air, drawn by Fx.MapLook before post: mist that lies low in the valleys (thick at _HazeBase, thinning
// upward over 1/_HazeFalloff metres) and a band of haze where the sky meets the land, warmed towards the sun, with a
// tighter, brighter glow right round it. Dithered by a step of 1/255 so the long gradients don't band.
// _HazeParams: x density, y falloff, z base height, w most it may cover; _HazeSky: x sky band strength, y its height
Shader "Hidden/CarParty/Map Haze"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "MapHaze"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HazeParams, _HazeSky, _HazeColour, _HazeSunColour, _HazeSunDir;
            // a pit that is to stay black: xyz its middle at the brim, w its radius (0, as in every map without one: none)
            float4 _HazeAbyss;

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
                float3 ray = world - _WorldSpaceCameraPos;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-4);

                // towards the sun the air glows in its colour, and brighter in a tight core right round it
                float cosSun = saturate(dot(dir, _HazeSunDir.xyz));
                float toSun = pow(cosSun, 6.0);
                float core = pow(cosSun, 64.0);
                half3 air = lerp(_HazeColour.rgb, _HazeSunColour.rgb, toSun * _HazeSunDir.w);
                air += _HazeSunColour.rgb * (core * 0.5 * _HazeSunDir.w);

                float cover;
                if (sky)
                {
                    // the horizon band: thick at the land's edge, gone a little way up
                    float up = max(dir.y, 0.0);
                    cover = exp(-up / max(_HazeSky.y, 1e-3)) * _HazeSky.x;
                }
                else
                {
                    // exponential height fog integrated along the ray
                    float falloff = max(_HazeParams.y, 1e-4);
                    float camAbove = _WorldSpaceCameraPos.y - _HazeParams.z;
                    float rise = ray.y * falloff;
                    float along = abs(rise) > 1e-3 ? (1.0 - exp(-rise)) / rise : 1.0;
                    float depth = _HazeParams.x * exp(-camAbove * falloff) * along * dist;
                    cover = 1.0 - exp(-max(depth, 0.0));
                }
                cover = min(cover, _HazeParams.w);
                if (_HazeAbyss.w > 0.0 && !sky && distance(world.xz, _HazeAbyss.xz) < _HazeAbyss.w)
                    cover *= smoothstep(-7.0, -1.0, world.y - _HazeAbyss.y);
                // interleaved gradient noise, ±half a step of 8 bits
                float ign = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                half3 colour = lerp(scene, air, cover) + (ign - 0.5) * (1.0 / 255.0);
                return half4(max(colour, 0.0), 1);
            }
            ENDHLSL
        }
    }
}
