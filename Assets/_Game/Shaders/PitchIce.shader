// clear lake ice over deep water (the Lofoten rink). The eye's way bends down through it: scratches and frost on top, cracks as white walls at two
// depths, bubbles frozen in under each other, and far below the dark water with shafts of light, where a shoal goes by now and then
// and, seldom, something larger. Nothing under the ice takes a car's shadow. UV0: the whole pitch
Shader "CarParty/Pitch Ice"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Frost on it (bright: more)", 2D) = "white" {}
        [NoScaleOffset] _SetColour ("Ice set, colour", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _SetNormal ("Ice set, normal", 2D) = "bump" {}
        _Middle ("The rink's middle (world)", Vector) = (0, 0, 0, 0)
        _SetTile ("Set, one tile (m)", Float) = 6
        _Deep ("Water, far down", Color) = (0.008, 0.05, 0.085, 1)
        _Water ("Water under the ice", Color) = (0.03, 0.2, 0.27, 1)
        _Body ("Ice's own colour", Color) = (0.2, 0.47, 0.56, 1)
        _Frost ("Frost, cracks, bubbles", Color) = (0.82, 0.91, 0.96, 1)
        _Cover ("How much frost covers", Range(0, 1)) = 0.35
        _Fish ("Fish", Range(0, 1)) = 1
        _DetailFar ("Scratches and bubbles gone by (m)", Float) = 34
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Water, _Body, _Frost;
            float4 _Middle;
            float _SetTile, _Cover, _Fish, _DetailFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SetColour); SAMPLER(sampler_SetColour);
        TEXTURE2D(_SetNormal);

        #define CARPARTY_RACE_DEPTH_PASSES
        #define RACE_HARD
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // a broken net of cracks, 1 on a line w wide (m)
            float Net(float2 q, float size, float w, float aa)
            {
                float d = MapCrack(q / size + (float2(MapNoise(q * 0.35), MapNoise(q * 0.35 + 9.0)) - 0.5) * 0.7) * size;
                return smoothstep(w + aa, w * 0.25, d) * smoothstep(0.38, 0.62, MapNoise(q * 0.17 + 3.0));
            }

            // a fish from above, its nose along +x, one long: x how much of it is there, y across it -1..1, z along 0 tail .. 1 nose
            float3 Fish(float2 at, float beat, float soft)
            {
                at.y += 0.075 * sin(at.x * 5.0 + beat) * saturate(0.45 - at.x);
                float x = saturate(at.x + 0.5);
                float half_ = 0.115 * pow(saturate(x - 0.12), 0.42) * pow(saturate(1.0 - x), 0.5) * 1.9;
                float body = half_ - abs(at.y);
                float tail = x < 0.17 ? min(0.02 + (0.17 - x) * 0.55 - abs(at.y), abs(at.y) + 0.02 - max(0.05 - x, 0.0) * 1.6) : -1.0;
                float2 fin = float2(at.x - 0.16 + abs(at.y) * 0.9, abs(at.y) - 0.13);
                float fins = 0.035 - length(fin * float2(1.0, 0.45));
                float there = smoothstep(-soft, soft, max(max(body, tail), fins * step(0.02, x)));
                return float3(there, clamp(at.y / max(half_, 0.02), -1.0, 1.0), x);
            }

            // what swims by: a shoal crosses the rink every half minute, on another line each time; a seal now and then
            void Life(float2 q, float2 low, float px, inout half3 colour)
            {
                const float every = 24.0;
                [loop] for (int s = 0; s < 2; s++)
                {
                    float t = _Time.y + s * every * 0.5, turn = floor(t / every), u = frac(t / every);
                    float2 r = MapHash22(float2(turn, s * 7.0 + 1.0));
                    float yaw = r.x * 6.2832, c, sn;
                    sincos(yaw, sn, c);
                    float2 way = float2(c, sn), side = float2(-sn, c);
                    float2 middle = way * (u - 0.5) * 130.0 + side * ((r.y - 0.5) * 34.0 + 5.0 * sin(t * 0.35)) + _Middle.xz;
                    float2 at = q - middle;
                    float2 local = float2(dot(at, way), dot(at, side));
                    [branch] if (abs(local.x) < 9.0 && abs(local.y) < 6.5)
                    {
                        [loop] for (int i = 0; i < 9; i++)
                        {
                            float2 h = MapHash22(float2(i * 3.1 + 1.0, turn + s * 31.0));
                            float2 spot = float2((h.x - 0.5) * 13.0 + 0.6 * sin(t * 0.7 + i), (h.y - 0.5) * 8.5 + 0.5 * sin(t * 0.9 + i * 2.0));
                            float size = lerp(1.1, 1.9, MapHash21(float2(i, 4.0)));
                            float2 f = (local - spot) / size;
                            [branch] if (abs(f.x) < 0.62 && abs(f.y) < 0.3)
                            {
                                float3 fish = Fish(f, t * 9.0 + i * 2.1, max(px / size, 0.03));
                                // cod: olive back, a pale line down each side, lighter flanks
                                half3 back = lerp(half3(0.035, 0.06, 0.045), half3(0.11, 0.13, 0.085), MapNoise(f * 26.0 + i));
                                half3 skin = lerp(back, half3(0.3, 0.38, 0.36), smoothstep(0.55, 1.0, abs(fish.y)));
                                skin = lerp(skin, half3(0.42, 0.5, 0.46), smoothstep(0.14, 0.05, abs(abs(fish.y) - 0.5)) * 0.5 * step(0.2, fish.z));
                                colour = lerp(colour, lerp(skin, _Water.rgb, 0.3), fish.x * 0.94);
                            }
                        }
                    }
                }
                // the seal: larger, lower, every minute and a half
                const float rare = 88.0;
                float t2 = _Time.y + 30.0, turn2 = floor(t2 / rare), u2 = frac(t2 / rare) * 5.0;
                [branch] if (u2 < 1.0)
                {
                    float yaw = MapHash21(float2(turn2, 5.0)) * 6.2832, c, sn;
                    sincos(yaw, sn, c);
                    float2 way = float2(c, sn), side = float2(-sn, c);
                    float2 at = low - _Middle.xz - way * (u2 - 0.5) * 120.0 - side * 7.0 * sin(t2 * 0.5);
                    float2 f = float2(dot(at, way), dot(at, side)) / 4.6;
                    [branch] if (abs(f.x) < 0.62 && abs(f.y) < 0.3)
                        colour = lerp(colour, _Deep.rgb * 0.35, Fish(f, t2 * 3.5, max(px / 4.6, 0.05)).x * 0.85);
                }
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float aa = RaceFootprint(p), near = RaceNear(p, _DetailFar), fine = RaceKeep(aa, 0.03) * near;
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                // bent toward straight down by the ice
                float3 down = refract(-v, float3(0, 1, 0), 0.763);
                float2 aside = down.xz / max(-down.y, 0.3);

                half3 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy).rgb;
                float swept = saturate((picture.r - 0.55) * 2.9);
                half3 set = SAMPLE_TEXTURE2D(_SetColour, sampler_SetColour, w / _SetTile).rgb;
                float3 set_n = UnpackNormal(SAMPLE_TEXTURE2D(_SetNormal, sampler_SetColour, w / _SetTile));

                // under the ice: light from above fading with depth, slow shafts, dim shapes of the bed
                float2 under = w + aside * 2.4, low = w + aside * 5.5;
                float shafts = MapNoise(float2(dot(low, float2(0.8, 0.6)) * 0.16 + _Time.y * 0.05, dot(low, float2(-0.6, 0.8)) * 0.5));
                float bed = MapFbm(low * 0.13 + 7.0);
                half3 seen = lerp(_Deep.rgb, _Water.rgb, saturate(0.15 + 0.75 * bed + 0.35 * (shafts - 0.5)));
                float2 stone = MapVoronoi(low * 0.45);
                seen = lerp(seen, _Water.rgb * 1.25, smoothstep(0.15, 0.4, stone.y) * step(0.6, stone.x) * smoothstep(0.5, 0.75, bed) * 0.5 * RaceKeep(aa, 1.2));
                if (_Fish > 0.5) Life(under, low, aa, seen);

                // in it: cracks standing down through it, seen along their walls, and strings of bubbles
                float top = Net(w, 3.4, 0.022, aa), mid = Net(w + aside * 0.16, 3.4, 0.05, aa), deep = Net(w + aside * 0.34, 3.4, 0.08, aa), other = Net(w + aside * 0.5 + 23.0, 5.2, 0.06, aa);
                float wall = saturate(top * 0.75 + mid * 0.4 + deep * 0.25 + other * 0.22);
                float bubbles = 0.0;
                [branch] if (near > 0.01)
                {
                    [loop] for (int i = 0; i < 3; i++)
                    {
                        float2 bq = (w + aside * (0.08 + 0.13 * i)) * 1.9, id = floor(bq), r = MapHash22(id + 5.0);
                        float size = (0.07 + 0.17 * r.y) * (1.0 - 0.24 * i), d = length(frac(bq) - 0.5 - (r - 0.5) * 0.45), da = max(fwidth(d), 1e-3);
                        bubbles = max(bubbles, step(r.x, 0.3) * smoothstep(size + da, size - da, d) * lerp(0.55, 1.0, smoothstep(0.0, size, d)) * (1.0 - 0.25 * i));
                    }
                    bubbles *= smoothstep(0.52, 0.66, MapNoise(w * 0.22 + 9.0)) * near;
                }
                float veil = smoothstep(0.52, 0.86, MapFbm((w + aside * 0.3) * 0.4));

                // on it: frost where it is swept to, blades' and tyres' scores
                float score = smoothstep(0.8, 0.96, MapNoise(float2(dot(w, float2(0.8, 0.6)) * 0.13, dot(w, float2(-0.6, 0.8)) * 9.0)))
                    + smoothstep(0.82, 0.96, MapNoise(float2(dot(w, float2(-0.3, 0.95)) * 0.11, dot(w, float2(0.95, 0.3)) * 8.0)));
                float rime = smoothstep(0.45, 0.8, MapFbm(w * 0.5 + 13.0) * 0.6 + MapNoise(w * 4.0) * 0.2 + swept * 0.45);
                float cover = saturate(rime * _Cover * (0.45 + 0.9 * swept) + saturate(score) * 0.16 * RaceKeep(aa, 0.1));
                float milk = saturate(cover + veil * 0.13 + wall * 0.62 + bubbles * 0.6);

                half3 albedo = lerp(_Body.rgb * 0.22, _Frost.rgb * (0.75 + 0.5 * (set.g - 0.5)), milk);
                n = normalize(n + float3(set_n.x, 0.0, set_n.y) * 0.22 * near + float3(MapNoise(w * 7.0) - 0.5, 0.0, MapNoise(w * 7.0 + 5.0) - 0.5) * 0.1 * cover * fine);
                float smoothness = lerp(0.93, 0.32, saturate(cover * 1.6));
                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, albedo, 0, (half)smoothness, 1);
                // what comes up through it: lit by the whole sky, so no car's shadow lies on it
                half3 sky = max(SampleSH(half3(0, 1, 0)), 0.0) + GetMainLight().color * saturate(_MainLightPosition.y) * 0.5;
                float fresnel = pow(1.0 - saturate(dot(n, v)), 5.0);
                half3 up = (seen + _Body.rgb * 0.06) * sky * 1.5 * (1.0 - milk) * (1.0 - fresnel);
                return half4(colour + up * ComputeFogIntensity(input.pivotFog.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
