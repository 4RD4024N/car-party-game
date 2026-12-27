// drift smoke without a picture: ball of own churning noise plus billows shared by all puffs (_Shared)
// streams: TEXCOORD0.z age, .w random, TEXCOORD1.xyz centre
Shader "CarParty/Fx Tyre Smoke"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _NoiseScale ("Billows across a puff", Float) = 1.7
        _Grow ("Finer as it spreads", Range(0, 2)) = 0.7
        _Warp ("Swirl", Range(0, 1)) = 0.32
        _Churn ("Churn speed", Range(0, 2)) = 0.22
        _Puff ("Cauliflower when young", Range(0, 1)) = 0.2
        _Shared ("Billows shared by the whole trail", Range(0, 1)) = 0.8
        _WorldScale ("Shared billows a metre", Float) = 0.95
        _Ball ("Each puff lit as a ball", Range(0, 1)) = 0.3
        _Erosion ("Thinning (young, old)", Vector) = (0.1, 0.82, 0, 0)
        _Softness ("Edge softness (young, old)", Vector) = (0.5, 0.7, 0, 0)
        _Tear ("Tearing (young, old)", Vector) = (0.55, 1.5, 0, 0)
        _Bump ("Billow relief", Range(0, 3)) = 0.9
        _Wrap ("Light wrap", Range(0, 1)) = 0.55
        _Leak ("Light through the dark side", Range(0, 1)) = 0.25
        _Shade ("Dark in the folds", Range(0, 1)) = 0.32
        _Scatter ("Back light glow", Range(0, 3)) = 1
        _LightInfluence ("Light influence", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1.12
        _SoftDistance ("Soft particle distance", Float) = 0.9
        _CameraFade ("Camera fade (near, far)", Vector) = (1.2, 5, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // colour comes out already multiplied by alpha
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Erosion, _Softness, _Tear, _CameraFade;
                half4 _BaseColor;
                float _NoiseScale, _Grow, _Warp, _Churn, _Puff, _SoftDistance, _Shared, _WorldScale, _Ball;
                half _Bump, _Wrap, _Leak, _Shade, _Scatter, _LightInfluence, _Brightness;
            CBUFFER_END

            // the cars round here (SmokeFlow): a rounded box each, xyz its half size, w how much lower its ends are than its roof
            #define SMOKE_CARS 16
            int _SmokeCarCount;
            float4x4 _SmokeCarToLocal[SMOKE_CARS];
            float4 _SmokeCarHalf[SMOKE_CARS];

            // SmokeFlow.Distance
            float CarDistance(float3 p, float4 car)
            {
                float3 size = car.xyz;
                float lower = car.w * smoothstep(0.4, 0.8, abs(p.z) / size.z) * 0.5;
                size.y -= lower;
                p.y += lower;
                float curve = min(size.x, min(size.y, size.z)) * 0.6;
                float3 q = abs(p) - size + curve;
                return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0) - curve;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;   // xy: across the card, z: age 0..1, w: a number kept for the particle's life
                float3 centre : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvAgeSeed : TEXCOORD0;
                float4 positionWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half4 sun : TEXCOORD3;          // rgb: sunlight reaching the puff, a: what full daylight is scaled by
                half3 skyAbove : TEXCOORD4;
                half3 skyBelow : TEXCOORD5;
                half3 lamps : TEXCOORD6;        // street lamps and headlights on this corner, already scaled like the sun
                float3 carSpace : TEXCOORD7;    // this corner in the nearest car's space
                nointerpolation float4 car : TEXCOORD8; // that car's box; x 0: none near
            };

            // the lamps are soft on smoke: summed at the card's four corners and blended across, not looped for every pixel
            // (the night port's many lamps times a screen of overlapping cards was most of a dense drift's cost)
            half3 CornerLamps(float3 centreWS, float3 cornerWS)
            {
                half3 lamps = half3(0.0, 0.0, 0.0);
                #if defined(_ADDITIONAL_LIGHTS)
                    float3 at = lerp(centreWS, cornerWS, 0.6);
                    float4 atCS = TransformWorldToHClip(at);
                    if (atCS.w <= 0.01) return lamps;
                    // where the rasterizer would put this point, so the cluster lookup lands in the same tile as a pixel would
                    float2 ndc = atCS.xy / atCS.w;
                    #if UNITY_UV_STARTS_AT_TOP
                        ndc.y = -ndc.y;
                    #endif
                    float2 pixel = clamp(ndc * 0.5 + 0.5, 0.0, 0.999) * GetScaledScreenParams().xy;
                    float3 out3 = cornerWS - centreWS;
                    half3 n = normalize(GetWorldSpaceNormalizeViewDir(at) + out3 * (_Ball * 1.4 * rsqrt(max(dot(out3, out3), 1e-6))));
                    InputData inputData = (InputData)0;
                    inputData.positionWS = at;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(pixel);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex, at);
                        lamps += lamp.color * (lamp.distanceAttenuation * saturate((dot(n, lamp.direction) + _Wrap) / (1.0 + _Wrap)));
                    LIGHT_LOOP_END
                #endif
                return lamps;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.uvAgeSeed = input.uvAgeSeed;
                o.color = input.color * _BaseColor;

                float3 centreOS = input.centre;
                float3 centreWS = dot(centreOS, centreOS) > 1e-10 ? TransformObjectToWorld(centreOS) : p.positionWS;
                // a puff closer than the near fade is drawn fully clear: send its card off screen instead of shading every
                // pixel of a screen-filling quad for nothing (the orbit camera inside a cloud was most of the cost)
                bool hidden = distance(centreWS, _WorldSpaceCameraPos) < _CameraFade.x;
                if (hidden) o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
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

                // the car this puff lies on, the same for all four corners
                o.carSpace = float3(0.0, 0.0, 0.0);
                o.car = float4(0.0, 0.0, 0.0, 0.0);
                float nearest = distance(centreWS, p.positionWS) + 0.4;
                for (int k = 0; k < min(_SmokeCarCount, SMOKE_CARS); k++)
                {
                    float d = CarDistance(mul(_SmokeCarToLocal[k], float4(centreWS, 1.0)).xyz, _SmokeCarHalf[k]);
                    if (d >= nearest) continue;
                    nearest = d;
                    o.car = _SmokeCarHalf[k];
                    o.carSpace = mul(_SmokeCarToLocal[k], float4(p.positionWS, 1.0)).xyz;
                }

                half3 above = max(SampleSH(half3(0.0, 1.0, 0.0)), 0.0);
                half3 below = max(SampleSH(half3(0.0, -1.0, 0.0)), 0.0);
                half3 full = _MainLightColor.rgb + above;
                half scale = 1.0 / max(1.0, max(full.r, max(full.g, full.b)));
                o.sun = half4(_MainLightColor.rgb * shadow * scale, scale);
                o.skyAbove = above * scale;
                o.skyBelow = below * scale;
                o.lamps = hidden ? half3(0.0, 0.0, 0.0) : CornerLamps(centreWS, p.positionWS) * scale;
                return o;
            }

            float SmokeHash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float SmokeNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = SmokeHash(cell);
                float b = SmokeHash(cell + float2(1.0, 0.0));
                float c = SmokeHash(cell + float2(0.0, 1.0));
                float d = SmokeHash(cell + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // smoother variant: value in x, slope along p in yz
            float3 SmokeNoiseD(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
                float a = SmokeHash(cell);
                float b = SmokeHash(cell + float2(1.0, 0.0));
                float c = SmokeHash(cell + float2(0.0, 1.0));
                float d = SmokeHash(cell + float2(1.0, 1.0));
                float k1 = b - a, k2 = c - a, k4 = a - b - c + d;
                float2 climb = du * (float2(k1, k2) + k4 * u.yx);
                return float3(a + k1 * u.x + k2 * u.y + k4 * u.x * u.y, climb.x, climb.y);
            }

            float SmokeHash3(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float SmokeNoise3(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float2 e = float2(0.0, 1.0);
                return lerp(
                    lerp(lerp(SmokeHash3(cell), SmokeHash3(cell + e.yxx), f.x), lerp(SmokeHash3(cell + e.xyx), SmokeHash3(cell + e.yyx), f.x), f.y),
                    lerp(lerp(SmokeHash3(cell + e.xxy), SmokeHash3(cell + e.yxy), f.x), lerp(SmokeHash3(cell + e.xyy), SmokeHash3(cell + e.yyy), f.x), f.y),
                    f.z);
            }

            // next octave: twice as fine, turned so no grid shows
            float2 Finer(float2 p) { return float2(1.6 * p.x + 1.2 * p.y, 1.6 * p.y - 1.2 * p.x); }
            float2 Coarser(float2 g) { return float2(1.6 * g.x - 1.2 * g.y, 1.2 * g.x + 1.6 * g.y); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                float2 uv = i.uvAgeSeed.xy;
                float age = saturate(i.uvAgeSeed.z);
                float seed = i.uvAgeSeed.w;
                float2 c = uv * 2.0 - 1.0;
                float disc = saturate(1.0 - dot(c, c));

                // what can show at most, from the cheap parts: the card's corners, puffs behind a wall or at the lens are
                // thrown away before any noise (a block of pixels all thrown away is skipped by the GPU)
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = unity_OrthoParams.w == 0.0 ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(positionWS, GetWorldToViewMatrix());
                float soft = saturate((sceneZ - thisZ) / max(_SoftDistance, 0.001));
                soft = soft * soft * (3.0 - 2.0 * soft);
                float near = saturate((thisZ - _CameraFade.x) / max(_CameraFade.y - _CameraFade.x, 0.001));
                near = near * near * (3.0 - 2.0 * near);
                // none of it inside a car, and thin against its skin: it goes round
                float clear = i.car.x > 0.0 ? smoothstep(-0.08, 0.3, CarDistance(i.carSpace, i.car)) : 1.0;
                float most = i.color.a * soft * near * clear;
                clip((disc > 0.0 ? most : 0.0) - 0.004);

                // world card axes from how it lies on screen
                float2 uvDx = ddx(uv), uvDy = ddy(uv);
                float3 posDx = ddx(positionWS), posDy = ddy(positionWS);
                float det = uvDx.x * uvDy.y - uvDx.y * uvDy.x;
                float side = det < 0.0 ? -1.0 : 1.0;
                float3 tangentRaw = (posDx * uvDy.y - posDy * uvDx.y) * side;
                float3 bitangentRaw = (posDy * uvDx.x - posDx * uvDy.x) * side;
                float3 tangent = tangentRaw * rsqrt(max(dot(tangentRaw, tangentRaw), 1e-30));
                float3 bitangent = bitangentRaw * rsqrt(max(dot(bitangentRaw, bitangentRaw), 1e-30));
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);

                // per-puff noise patch, finer as it spreads; swirl turns it in place
                float t = _Time.y * _Churn + seed * 9.0;
                float2 p = c * (_NoiseScale * (1.0 + _Grow * age)) + float2(seed * 61.7, seed * 113.3);
                float angle = 6.2832 * (SmokeNoise(p * 0.55 + 3.7) + t);
                p += float2(cos(angle), sin(angle)) * (_Warp * (0.45 + 0.55 * age));

                // finer billows only where pixels can show them
                float cells = (abs(uvDx.x) + abs(uvDx.y) + abs(uvDy.x) + abs(uvDy.y)) * _NoiseScale;
                // a third octave was here: under the shared billows (_Shared) it was 3% of the shape and a quarter of the cost
                float fine1 = saturate(1.5 - cells * 8.0);

                float3 n0 = SmokeNoiseD(p);
                float3 n1 = float3(0.5, 0.0, 0.0);
                UNITY_BRANCH
                if (fine1 > 0.0) n1 = SmokeNoiseD(Finer(p) + float2(t * 0.6, 7.1));

                float puff = _Puff * (1.0 - age);
                float fold = n0.x < 0.5 ? -1.0 : 1.0;
                float h0 = lerp(n0.x, abs(2.0 * n0.x - 1.0), puff);
                float2 g0 = n0.yz * lerp(1.0, 2.0 * fold, puff);
                float h = (h0 + 0.5 * lerp(0.5, n1.x, fine1)) / 1.5;
                float2 slope = g0 + Coarser(n1.yz) * (0.3 * fine1);

                // shared billows stand in the air and rise slowly
                float3 q = positionWS * _WorldScale;
                q.y -= _Time.y * _Churn * 0.5;
                float billow = (SmokeNoise3(q) + 0.5 * SmokeNoise3(q * 2.07 + float3(5.2, _Time.y * _Churn, 1.3))) / 1.5;
                float2 sharedD = float2(ddx(billow), ddy(billow));
                float2 sharedSlope = float2(sharedD.x * uvDy.y - sharedD.y * uvDx.y, sharedD.y * uvDx.x - sharedD.x * uvDy.x)
                    / (abs(det) > 1e-12 ? det : 1e-12);
                sharedSlope = clamp(sharedSlope * 0.3, -2.5, 2.5);
                h = lerp(h, billow, _Shared);
                slope = lerp(slope, sharedSlope, _Shared);

                float core = saturate(disc * (1.0 + 1.2 * age));
                float body = (core + (h - 0.5) * lerp(_Tear.x, _Tear.y, age)) * saturate(disc * 5.0);
                float wear = lerp(_Erosion.x, _Erosion.y, age) * (0.9 + 0.2 * frac(seed * 7.31));
                float feather = max(lerp(_Softness.x, _Softness.y, age), 0.02);
                float dens = smoothstep(wear, wear + feather, body);

                float2 lean = c * _Ball - slope * _Bump;
                float3 n = normalize(tangent * lean.x + bitangent * lean.y + view * (sqrt(disc) + 0.35));

                float3 sunDir = _MainLightPosition.xyz;
                half wrap = saturate((dot(n, sunDir) + _Wrap) / (1.0 + _Wrap));
                half into = saturate(dot(-view, sunDir));
                into = into * into * into;
                half thin = 1.0 - dens;
                half3 light = lerp(i.skyBelow, i.skyAbove, n.y * 0.5 + 0.5)
                    + i.sun.rgb * (lerp(_Leak, half(1.0), wrap) + into * (0.2 + thin * _Scatter));

                // the folds still darken the lamplight below (hollow), so it isn't flat
                light += i.lamps;

                half hollow = 1.0 - _Shade * saturate(1.2 - 2.0 * h);
                half3 shade = lerp(half3(1.0, 1.0, 1.0), min(light * (hollow * _Brightness), 2.5), _LightInfluence);
                // straight off the hot tread it is a touch darker and warmer (burnt rubber), whitening within the first second
                half3 soot = lerp(half3(0.84, 0.82, 0.8), half3(1.0, 1.0, 1.0), saturate(age * 3.5));
                half3 rgb = i.color.rgb * shade * soot;
                // capped so close lamps don't flare the smoke white
                half peak = max(rgb.r, max(rgb.g, rgb.b));
                rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

                half alpha = saturate(dens * most);
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
