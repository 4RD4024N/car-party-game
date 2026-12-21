// smoke puffs lit as soft balls by sun, sky and lamps; tear into wisps with age
// _Heat above 0 is the explosion fireball; needs FxLibrary smoke streams (older systems draw untorn)
Shader "CarParty/Fx Smoke"
{
    Properties
    {
        _BaseMap ("Flipbook", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Tiles ("Flipbook tiles (x, y)", Vector) = (4, 4, 0, 0)
        _LightInfluence ("Light influence", Range(0, 1)) = 0.75
        _Brightness ("Brightness", Range(0, 2)) = 1.15
        _Wrap ("Light wrap", Range(0, 1)) = 0.7
        _Bump ("Billow relief", Range(0, 2)) = 0.6
        _Scatter ("Back light glow", Range(0, 3)) = 1.1
        _Heat ("Flame glow (0: plain smoke)", Range(0, 6)) = 0
        _Erosion ("Tearing with age", Range(0, 1)) = 0.8
        _ErosionSoft ("Tearing softness", Range(0.02, 1)) = 0.28
        _Warp ("Swirl", Range(0, 0.2)) = 0.05
        _NoiseScale ("Noise scale", Float) = 3.2
        _NoiseScroll ("Noise scroll", Float) = 0.12
        _SoftDistance ("Soft particle distance", Float) = 1.2
        _CameraFade ("Camera fade (near, far)", Vector) = (0.4, 1.6, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            // shadow from the shadow map, never the screen-space one
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Tiles, _CameraFade;
                half4 _BaseColor;
                half _LightInfluence, _Brightness, _Wrap, _Bump, _Scatter, _Heat, _Erosion, _ErosionSoft, _Warp;
                float _NoiseScale, _NoiseScroll, _SoftDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;          // xy: this frame, zw: the next
                float4 blendCentre : TEXCOORD1; // x: blend to the next frame, yzw: the particle's centre
                float2 ageRandom : TEXCOORD2;   // x: age 0..1, y: a number kept for the particle's life
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 positionWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half4 params : TEXCOORD3;       // x: frame blend, y: age, z: random, w: sun shadow
                half3 skyLight : TEXCOORD4;
                half3 lamps : TEXCOORD5;        // street lamps and headlights on this corner
                half3 lampGlow : TEXCOORD6;     // the same seen through the puff (back light)
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.uv = input.uv;
                o.color = input.color * _BaseColor;

                float3 centreOS = input.blendCentre.yzw;
                float3 centreWS = dot(centreOS, centreOS) > 1e-10 ? TransformObjectToWorld(centreOS) : p.positionWS;
                half shadow = 1.0;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    // shadow taken halfway to each corner so its edge slides across the puff
                    // never below the centre: the card's lower half is in the ground
                    float3 at = lerp(centreWS, p.positionWS, 0.5);
                    at.y = max(at.y, centreWS.y);
                    at += _MainLightPosition.xyz * 0.3;
                    shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
                    shadow = lerp(shadow, half(1.0), GetMainLightShadowFade(at));
                #endif
                o.params = half4(input.blendCentre.x, input.ageRandom.x, input.ageRandom.y, shadow);
                o.skyLight = max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0);

                // lamps are soft on smoke: summed at the card's corners and blended across instead of looped for every pixel
                // of every overlapping card (the same as the tyre smoke)
                half3 lamps = half3(0.0, 0.0, 0.0), lampGlow = half3(0.0, 0.0, 0.0);
                #if defined(_ADDITIONAL_LIGHTS)
                    float3 lampAt = lerp(centreWS, p.positionWS, 0.6);
                    float4 atCS = TransformWorldToHClip(lampAt);
                    if (atCS.w > 0.01)
                    {
                        float2 ndc = atCS.xy / atCS.w;
                        #if UNITY_UV_STARTS_AT_TOP
                            ndc.y = -ndc.y;
                        #endif
                        float2 pixel = clamp(ndc * 0.5 + 0.5, 0.0, 0.999) * GetScaledScreenParams().xy;
                        float3 viewV = GetWorldSpaceNormalizeViewDir(lampAt);
                        float3 out3 = p.positionWS - centreWS;
                        half3 nv = normalize(viewV + out3 * rsqrt(max(dot(out3, out3), 1e-6)));
                        InputData inputData = (InputData)0;
                        inputData.positionWS = lampAt;
                        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(pixel);
                        uint lightCount = GetAdditionalLightsCount();
                        LIGHT_LOOP_BEGIN(lightCount)
                            Light lamp = GetAdditionalLight(lightIndex, lampAt);
                            half3 lampColor = lamp.color * lamp.distanceAttenuation;
                            half lampInto = saturate(dot(-viewV, lamp.direction));
                            lamps += lampColor * saturate((dot(nv, lamp.direction) + _Wrap) / (1.0 + _Wrap));
                            lampGlow += lampColor * lampInto * lampInto;
                        LIGHT_LOOP_END
                    }
                #endif
                o.lamps = lamps;
                o.lampGlow = lampGlow;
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

            half WrapLight(float3 n, float3 l)
            {
                return saturate((dot(n, l) + _Wrap) / (1.0 + _Wrap));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                half blend = i.params.x, age = saturate(i.params.y), shadow = i.params.w;

                // what can show at most, from the cheap parts first: puffs behind a wall, at the lens or faded out are thrown
                // away before the picture and the noise
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = unity_OrthoParams.w == 0.0 ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(positionWS, GetWorldToViewMatrix());
                float soft = saturate((sceneZ - thisZ) / max(_SoftDistance, 0.001));
                soft = soft * soft * (3.0 - 2.0 * soft);
                float near = saturate((thisZ - _CameraFade.x) / max(_CameraFade.y - _CameraFade.x, 0.001));
                float most = i.color.a * soft * near;
                clip(most - 0.004);

                float2 tiles = max(_Tiles.xy, 1.0);
                float2 uvDx = ddx(i.uv.xy), uvDy = ddy(i.uv.xy);
                float2 cellA = i.uv.xy * tiles, cellB = i.uv.zw * tiles;
                float2 local = frac(cellA);

                float2 q = local * _NoiseScale + i.params.z * 37.0 + float2(0.0, -_Time.y * _NoiseScroll);
                float2 swirl = (Noise2(q) + 0.5 * Noise2(q * 2.1 + 7.3)) / 1.5 - 0.5;
                float tear = Noise2(q * 1.7 + 11.0).x * 0.65 + Noise2(q * 3.9 + 3.1).y * 0.35;

                // kept inside the tile, no pull from the next frame
                float2 warped = clamp(local + swirl * _Warp * (0.3 + age), 0.004, 0.996);
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellA) + warped) / tiles, uvDx, uvDy);
                half4 next = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellB) + warped) / tiles, uvDx, uvDy);
                tex = lerp(tex, next, blend);

                half erode = _Erosion * smoothstep(0.1, 1.0, age);
                half density = tex.a * saturate((tex.a - tear * erode) / _ErosionSoft + (1.0 - erode));

                // world card axes from how the picture lies on screen
                float3 posDx = ddx(positionWS), posDy = ddy(positionWS);
                float det = uvDx.x * uvDy.y - uvDx.y * uvDy.x;
                float side = det < 0.0 ? -1.0 : 1.0;
                float3 tangentRaw = (posDx * uvDy.y - posDy * uvDx.y) * side;
                float3 bitangentRaw = (posDy * uvDx.x - posDx * uvDy.x) * side;
                float3 tangent = tangentRaw * rsqrt(max(dot(tangentRaw, tangentRaw), 1e-30));
                float3 bitangent = bitangentRaw * rsqrt(max(dot(bitangentRaw, bitangentRaw), 1e-30));
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);

                float2 c = local * 2.0 - 1.0;
                float dome = sqrt(saturate(1.0 - dot(c, c))) + 0.4;
                float width = length(tangentRaw) / max(abs(det), 1e-30) / tiles.x;
                float3 slope = posDx * (ddx(density) / max(dot(posDx, posDx), 1e-12)) + posDy * (ddy(density) / max(dot(posDy, posDy), 1e-12));
                float3 relief = slope * width * 0.25 * _Bump;
                relief /= max(1.0, length(relief));
                float3 n = normalize(tangent * c.x + bitangent * c.y + view * dome - relief);

                Light sun = GetMainLight();
                // no two puffs quite the same shade, and old smoke thins and pales as it spreads
                half3 tint = i.color.rgb * (0.92 + 0.16 * frac(i.params.z * 13.7)) * (1.0 + 0.1 * age);
                half into = saturate(dot(-view, sun.direction));
                into = into * into * into;
                half thin = (1.0 - density) * (1.0 - density);
                half3 light = max(SampleSH(n), 0.0) + sun.color * shadow * (WrapLight(n, sun.direction) + into * 0.25);
                half3 glow = sun.color * shadow * into * thin * _Scatter;

                light += i.lamps;
                glow += i.lampGlow * thin * _Scatter * 0.5;

                // a puff is thicker in the middle: the sun gets less far in there, unless it shines through from behind
                light *= 1.0 - 0.22 * density * density * (1.0 - into);

                // full-sun puff keeps its colour; shade and night only darken
                half3 full = sun.color + i.skyLight;
                half scale = 1.0 / max(1.0, max(full.r, max(full.g, full.b)));
                half3 lit = lerp(half3(1.0, 1.0, 1.0), min(light * scale * _Brightness, 2.5), _LightInfluence);
                half3 rgb = tex.rgb * tint * lit + tint * glow * scale * _LightInfluence;
                // capped so close lamps don't flare the smoke white
                half peak = max(rgb.r, max(rgb.g, rgb.b));
                rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

                // warm parts shine by themselves, grey soot stays lit
                half hot = saturate((tex.r - tex.b) * 3.0) * saturate(_Heat * 100.0);
                rgb = lerp(rgb, tex.rgb * tint * (1.0 + _Heat), hot);

                half alpha = saturate(density * most);
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
