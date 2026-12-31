// light standing in the air, drawn by Fx.AirLight: the sun's shadow map walked along each pixel's ray, and the lamps nearest the
// camera, at half size; evened out with the depth kept in alpha, then added to the picture
Shader "Hidden/CarParty/Air Light"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        // always on, not as variants: what is missing comes in as numbers (_AirSun.w, _AirShape.w, a lamp's slice)
        #define _MAIN_LIGHT_SHADOWS_CASCADE
        #define _ADDITIONAL_LIGHT_SHADOWS
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float4 _AirTexel; // the half size picture: 1/w, 1/h, w, h

        float SceneEye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

        // across a step in depth nothing is shared
        half Alike(float a, float b) { return exp(-abs(a - b) / (0.05 * min(a, b) + 0.05)); }

        half4 Even(float2 uv, float2 along)
        {
            half4 middle = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
            half3 sum = middle.rgb * 0.2;
            half total = 0.2;
            const half weights[4] = { 0.17, 0.12, 0.07, 0.04 };
            [unroll] for (int i = 0; i < 4; i++)
                [unroll] for (int s = -1; s <= 1; s += 2)
                {
                    half4 there = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv + along * ((i + 1) * s), 0);
                    half w = weights[i] * Alike(there.a, middle.a);
                    sum += there.rgb * w;
                    total += w;
                }
            return half4(sum / total, middle.a);
        }
        ENDHLSL

        Pass
        {
            Name "AirLightMarch"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #define LAMPS 8
            float4 _AirSun;    // rgb the sun's colour times how much the air scatters a metre, w 0: none
            float4 _AirSunDir; // xyz towards it, w how far forward the light keeps going (g)
            float4 _AirShape;  // x reach (m), y the height the air is thickest at, z how fast it thins upwards, w the sun's shadow slices
            float4 _AirWalk;   // x steps, y a lamp's steps, z frame for the noise, w lamps
            float4 _AirLampAt[LAMPS];     // xyz, w 1 / range squared
            float4 _AirLampOn[LAMPS];     // xyz the way it shines, w its shadow's index, -1 none
            float4 _AirLampColour[LAMPS]; // rgb times scattering
            float4 _AirLampCone[LAMPS];   // x scale, y offset of the cone's edge (0, 1: every way)

            float Phase(float cosine, float g)
            {
                float d = 1.0 + g * g - 2.0 * g * cosine;
                return (1.0 - g * g) / (4.0 * PI * d * sqrt(d));
            }

            float Sunlit(float3 at)
            {
                int slice = 0;
                if (_AirShape.w > 1.5)
                {
                    slice = (int)ComputeCascadeIndex(at);
                    if (slice > 3) return 1.0;
                }
                float3 c = mul(_MainLightWorldToShadow[slice], float4(at, 1.0)).xyz;
                if (c.z <= 0.0 || c.z >= 1.0) return 1.0;
                float lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c);
                return lerp(lit, 1.0, GetMainLightShadowFade(at));
            }

            float LampLit(int index, float3 at)
            {
                if (index < 0) return 1.0;
                half4 how = GetAdditionalLightShadowParams(index);
                // a lamp that shines every way has six of them: left unshadowed
                if (how.w < 0.0 || how.z > 0.5) return 1.0;
                #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                    float4 c = mul(_AdditionalLightsWorldToShadow_SSBO[(int)how.w], float4(at, 1.0));
                #else
                    float4 c = mul(_AdditionalLightsWorldToShadow[(int)how.w], float4(at, 1.0));
                #endif
                c.xyz /= c.w;
                if (c.z <= 0.0 || c.z >= 1.0) return 1.0;
                return SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, c.xyz);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                float3 from = _WorldSpaceCameraPos;
                // the sky's own depth is no point in the world
                #if UNITY_REVERSED_Z
                    float solid = max(raw, 1e-6);
                #else
                    float solid = min(raw, 1.0 - 1e-6);
                #endif
                float3 ray = ComputeWorldSpacePosition(uv, solid, UNITY_MATRIX_I_VP) - from;
                float far = length(ray);
                ray /= max(far, 1e-4);
                float reach = min(far, _AirShape.x);
                float jitter = InterleavedGradientNoise(input.positionCS.xy, (int)_AirWalk.z);
                float3 sum = 0.0;

                if (_AirSun.w > 0.0)
                {
                    int steps = (int)_AirWalk.x;
                    float lit = 0.0, before = 0.0;
                    [loop] for (int i = 0; i < steps; i++)
                    {
                        // short steps near the camera, where a shadow's edge is seen best
                        float next = (i + 1.0) / steps;
                        next = next * sqrt(next) * reach;
                        float3 at = from + ray * lerp(before, next, jitter);
                        float thick = exp(-max(at.y - _AirShape.y, 0.0) * _AirShape.z);
                        lit += Sunlit(at) * thick * (next - before);
                        before = next;
                    }
                    sum += _AirSun.rgb * (lit * Phase(dot(ray, _AirSunDir.xyz), _AirSunDir.w));
                }

                int lamps = (int)_AirWalk.w, walk = (int)_AirWalk.y;
                [loop] for (int k = 0; k < lamps; k++)
                {
                    float3 to = _AirLampAt[k].xyz - from;
                    float middle = dot(to, ray);
                    float off2 = max(dot(to, to) - middle * middle, 1e-4);
                    float half2 = 1.0 / _AirLampAt[k].w - off2;
                    if (half2 <= 0.0) continue;
                    float halfway = sqrt(half2);
                    float start = max(middle - halfway, 0.0), end = min(middle + halfway, reach);
                    if (end <= start) continue;
                    // steps of equal angle seen from the lamp: close together where it is near, and its 1/d² falls out
                    float off = max(sqrt(off2), 0.35);
                    float a = atan((start - middle) / off), b = atan((end - middle) / off);
                    float lit = 0.0;
                    [loop] for (int j = 0; j < walk; j++)
                    {
                        float t = middle + off * tan(lerp(a, b, (j + jitter) / walk));
                        float3 at = from + ray * t;
                        float3 away = at - _AirLampAt[k].xyz;
                        float d2 = max(dot(away, away), 1e-4);
                        away *= rsqrt(d2);
                        float cone = saturate(dot(away, _AirLampOn[k].xyz) * _AirLampCone[k].x + _AirLampCone[k].y);
                        if (cone <= 0.0) continue;
                        float edge = saturate(1.0 - Sq(d2 * _AirLampAt[k].w));
                        lit += cone * cone * edge * edge * LampLit((int)_AirLampOn[k].w, at) * Phase(dot(-away, ray), 0.35);
                    }
                    sum += _AirLampColour[k].rgb * (lit * (b - a) / (off * walk));
                }
                return half4(min(sum, 8.0), eye);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AirLightAcross"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return Even(input.texcoord, float2(_AirTexel.x, 0.0));
            }
            ENDHLSL
        }

        Pass
        {
            Name "AirLightDown"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return Even(input.texcoord, float2(0.0, _AirTexel.y));
            }
            ENDHLSL
        }

        Pass
        {
            Name "AirLightAdd"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float eye = SceneEye(uv);
                // the four half size pixels round this one, each by how near its depth is
                float2 grid = uv * _AirTexel.zw - 0.5;
                float2 corner = floor(grid), part = grid - corner;
                half3 sum = 0.0;
                float total = 0.0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 o = float2(i & 1, i >> 1);
                    half4 there = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, (corner + o + 0.5) * _AirTexel.xy, 0);
                    float2 near = lerp(1.0 - part, part, o);
                    float w = (near.x * near.y + 0.01) * (Alike(there.a, eye) + 1e-3);
                    sum += there.rgb * w;
                    total += w;
                }
                float grain = InterleavedGradientNoise(input.positionCS.xy, 0) - 0.5;
                return half4(max(sum / total + grain / 255.0, 0.0), 0.0);
            }
            ENDHLSL
        }
    }
}
