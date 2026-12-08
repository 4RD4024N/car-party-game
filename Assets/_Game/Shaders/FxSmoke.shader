// Smoke puffs (FxKind.Smoke: tyre and engine smoke, dust, mist). The flipbook card is lit as a soft ball of smoke:
// sun and sky shade it by a normal built from the puff's roundness and the billows in the picture, it darkens in shadow,
// its thin edges glow when the sun is behind it, and lamps near it (headlights, fire) light it.
// With age it swirls and tears into wisps instead of only fading. The explosion's fireball uses it too (_Heat above 0):
// the picture's flame colours glow by themselves, past white so they bloom, and only the soot around them takes the light.
// Needs FxLibrary's smoke vertex streams; without the
// extra ones (older saved systems) it still draws, only without tearing and with the shadow taken at the card's corners.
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

            // transparent: the shadow comes from the shadow map, never the screen-space one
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
                float4 positionWS : TEXCOORD1;  // w: fog
                half4 color : TEXCOORD2;
                half4 params : TEXCOORD3;       // x: frame blend, y: age, z: random, w: sun shadow
                half3 skyLight : TEXCOORD4;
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
                    // halfway out to each corner, so the shadow's edge slides across a puff instead of switching it.
                    // never below the centre: the card's lower half is in the ground, which would always be dark
                    float3 at = lerp(centreWS, p.positionWS, 0.5);
                    at.y = max(at.y, centreWS.y);
                    at += _MainLightPosition.xyz * 0.3;
                    shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
                    shadow = lerp(shadow, half(1.0), GetMainLightShadowFade(at));
                #endif
                o.params = half4(input.blendCentre.x, input.ageRandom.x, input.ageRandom.y, shadow);
                o.skyLight = max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0);
                return o;
            }

            float2 Hash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            // two unrelated value noises, 0..1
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

                // place in the puff's own picture (0..1), whichever frame is showing
                float2 tiles = max(_Tiles.xy, 1.0);
                float2 uvDx = ddx(i.uv.xy), uvDy = ddy(i.uv.xy);
                float2 cellA = i.uv.xy * tiles, cellB = i.uv.zw * tiles;
                float2 local = frac(cellA);

                // the noise rides with the puff and drifts up through it; every puff has its own
                float2 q = local * _NoiseScale + i.params.z * 37.0 + float2(0.0, -_Time.y * _NoiseScroll);
                float2 swirl = (Noise2(q) + 0.5 * Noise2(q * 2.1 + 7.3)) / 1.5 - 0.5;
                float tear = Noise2(q * 1.7 + 11.0).x * 0.65 + Noise2(q * 3.9 + 3.1).y * 0.35;

                // kept inside the tile, so the swirl never pulls in the neighbouring frame
                float2 warped = clamp(local + swirl * _Warp * (0.3 + age), 0.004, 0.996);
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellA) + warped) / tiles, uvDx, uvDy);
                half4 next = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, (floor(cellB) + warped) / tiles, uvDx, uvDy);
                tex = lerp(tex, next, blend);

                // tearing: thin smoke goes first, the dense core holds, so an old puff breaks into wisps
                half erode = _Erosion * smoothstep(0.1, 1.0, age);
                half density = tex.a * saturate((tex.a - tear * erode) / _ErosionSoft + (1.0 - erode));

                // the card's own axes in the world, from how the picture lies on screen: right for any render mode, spin or flip
                float3 posDx = ddx(positionWS), posDy = ddy(positionWS);
                float det = uvDx.x * uvDy.y - uvDx.y * uvDy.x;
                float side = det < 0.0 ? -1.0 : 1.0;
                float3 tangentRaw = (posDx * uvDy.y - posDy * uvDx.y) * side;
                float3 bitangentRaw = (posDy * uvDx.x - posDx * uvDy.x) * side;
                float3 tangent = tangentRaw * rsqrt(max(dot(tangentRaw, tangentRaw), 1e-30));
                float3 bitangent = bitangentRaw * rsqrt(max(dot(bitangentRaw, bitangentRaw), 1e-30));
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);

                // a ball's normal, pushed about by the billows: the density's slope across the screen, in puff widths
                float2 c = local * 2.0 - 1.0;
                float dome = sqrt(saturate(1.0 - dot(c, c))) + 0.4;
                float width = length(tangentRaw) / max(abs(det), 1e-30) / tiles.x;
                float3 slope = posDx * (ddx(density) / max(dot(posDx, posDx), 1e-12)) + posDy * (ddy(density) / max(dot(posDy, posDy), 1e-12));
                float3 relief = slope * width * 0.25 * _Bump;
                relief /= max(1.0, length(relief));
                float3 n = normalize(tangent * c.x + bitangent * c.y + view * dome - relief);

                Light sun = GetMainLight();
                half3 tint = i.color.rgb;
                // looking into the sun: light comes through the puff, most through its thin edges
                half into = saturate(dot(-view, sun.direction));
                into = into * into * into;
                half thin = (1.0 - density) * (1.0 - density);
                half3 light = max(SampleSH(n), 0.0) + sun.color * shadow * (WrapLight(n, sun.direction) + into * 0.25);
                half3 glow = sun.color * shadow * into * thin * _Scatter;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, positionWS);
                        half3 lampColor = lamp.color * lamp.distanceAttenuation;
                        half lampInto = saturate(dot(-view, lamp.direction));
                        light += lampColor * WrapLight(n, lamp.direction);
                        glow += lampColor * lampInto * lampInto * thin * _Scatter * 0.5;
                    LIGHT_LOOP_END
                #endif

                // a puff in full sun keeps the colour it was given, however bright the map's sun is; shade and night only darken it
                half3 full = sun.color + i.skyLight;
                half scale = 1.0 / max(1.0, max(full.r, max(full.g, full.b)));
                half3 lit = lerp(half3(1.0, 1.0, 1.0), min(light * scale * _Brightness, 2.5), _LightInfluence);
                half3 rgb = tex.rgb * tint * lit + tint * glow * scale * _LightInfluence;
                // nothing brighter than a bright wall: lamps close by must not flare the smoke white
                half peak = max(rgb.r, max(rgb.g, rgb.b));
                rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

                // flame: where the picture is warm (red well over blue) it shines by itself; grey soot stays lit smoke
                half hot = saturate((tex.r - tex.b) * 3.0) * saturate(_Heat * 100.0);
                rgb = lerp(rgb, tex.rgb * tint * (1.0 + _Heat), hot);

                // melts into what it touches, and thins out right in front of the camera
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = unity_OrthoParams.w == 0.0 ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(positionWS, GetWorldToViewMatrix());
                float soft = saturate((sceneZ - thisZ) / max(_SoftDistance, 0.001));
                soft = soft * soft * (3.0 - 2.0 * soft);
                float near = saturate((thisZ - _CameraFade.x) / max(_CameraFade.y - _CameraFade.x, 0.001));

                half alpha = saturate(density * i.color.a * soft * near);
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
