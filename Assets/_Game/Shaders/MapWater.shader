// water of the modelled maps (burns, rivers, ponds, sea): reads the scene behind for depth colour, bed, caustics and foam
// needs the pipeline's depth and opaque textures; vertex colour r: foam, g: flow, b: swell share; with _FLOW UV1 is metres across / along
Shader "CarParty/Map Water"
{
    Properties
    {
        _ShallowColor ("Shallows", Color) = (0.25, 0.75, 0.72, 1)
        _DeepColor ("Deep water", Color) = (0.03, 0.22, 0.36, 1)
        _DepthFade ("Depth of the deep colour (m)", Float) = 1.2
        _Clarity ("How far the bed shows (m)", Float) = 1.5
        _BedTint ("Bed tint", Range(0, 1)) = 0.5
        _SkyZenith ("Sky overhead (mirrored)", Color) = (0.33, 0.56, 0.86, 1)
        _Reflection ("Sky reflection", Range(0, 1)) = 0.6
        _FoamColor ("Foam", Color) = (0.95, 0.98, 1, 1)
        _FoamWidth ("Shore foam (m of depth)", Float) = 0.25
        _FoamStrength ("Shore foam", Range(0, 2)) = 1
        _VertexFoam ("Foam from vertex red", Range(0, 2)) = 1
        _CrestFoam ("Crest foam", Range(0, 1)) = 0
        _ShoreLines ("Foam lines running in to the shore", Range(0, 1)) = 0
        _ShoreReach ("Shore lines reach (m of depth)", Float) = 0.6
        [NoScaleOffset] _RippleNormal ("Ripples (normal map)", 2D) = "bump" {}
        [NoScaleOffset] _FoamNoise ("Foam noise", 2D) = "gray" {}
        _RippleSize ("Ripple tile (m)", Float) = 6
        _RippleStrength ("Ripple strength", Range(0, 1.5)) = 0.35
        _RippleSpeed ("Ripple drift (m/s)", Float) = 0.25
        _Refraction ("Bed bend", Range(0, 0.2)) = 0.04
        _Caustics ("Caustics", Range(0, 3)) = 0.5
        _Gloss ("Sun glint sharpness", Float) = 400
        _Glint ("Sun glint", Float) = 2
        _WaveHeight ("Swell height (m)", Float) = 0
        _WaveLength ("Longest swell (m)", Float) = 26
        _WaveSpeed ("Swell speed", Float) = 1
        _WindAngle ("Wind direction (deg)", Float) = 35
        _FlowSpeed ("Flow speed (m/s)", Float) = 1.2
        _FlowFoam ("Flow streaks", Range(0, 2)) = 0.6
        [Toggle(_FLOW)] _Flow ("Flows along the second UV set", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _FLOW
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "WaterWake.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _SkyZenith, _FoamColor;
                float _DepthFade, _Clarity, _BedTint, _Reflection, _FoamWidth, _FoamStrength, _VertexFoam, _CrestFoam;
                float _ShoreLines, _ShoreReach;
                float _RippleSize, _RippleStrength, _RippleSpeed, _Refraction, _Caustics, _Gloss, _Glint;
                float _WaveHeight, _WaveLength, _WaveSpeed, _WindAngle, _FlowSpeed, _FlowFoam, _Flow;
            CBUFFER_END

            TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
            TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);

            // per wave: direction off the wind (rad), length, steepness
            static const float3 WaveShape[4] =
            {
                float3(0.0, 1.0, 0.55), float3(0.55, 0.61, 0.5), float3(-0.7, 0.4, 0.45), float3(1.25, 0.26, 0.4)
            };

            void Waves(float3 positionWS, float amount, out float3 offset, out float3 normal, out float crest)
            {
                float t = _Time.y * _WaveSpeed;
                float wind = radians(_WindAngle);
                offset = 0;
                float3 n = float3(0, 1, 0);
                float height = 0, total = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float3 shape = WaveShape[i];
                    float2 d = float2(cos(wind + shape.x), sin(wind + shape.x));
                    float k = 6.2831853 / max(_WaveLength * shape.y, 0.5);
                    float speed = sqrt(9.8 / k);
                    float a = _WaveHeight * shape.y;
                    float q = shape.z / (k * a * 4 + 1e-4);
                    a *= amount;
                    float f = k * (dot(d, positionWS.xz) - speed * t);
                    float s = sin(f), c = cos(f);
                    offset += float3(q * a * d.x * c, a * s, q * a * d.y * c);
                    n -= float3(d.x * k * a * c, q * k * a * s, d.y * k * a * c);
                    height += a * s;
                    total += a;
                }
                normal = normalize(n);
                crest = total > 1e-4 ? height / total : 0;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 flowUV : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 tint : TEXCOORD2;        // vertex colour; a: the swell's crest
                float3 flowFog : TEXCOORD3;    // flow UV, fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normal;
                float crest;
                Waves(positionWS, input.color.b, offset, normal, crest);
                positionWS += offset;
                o.positionWS = positionWS;
                o.normalWS = normal;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.tint = half4(input.color.rgb, crest);
                o.flowFog = float3(input.flowUV, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            float3 BedAt(float2 screenUV, float rawDepth)
            {
                #if !UNITY_REVERSED_Z
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                return ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
            }

            // foam from the noise's peaks: none at 0, nearly a sheet at 1
            float Lace(float amount, float noise)
            {
                return smoothstep(0.02, 0.2, amount - (1 - noise));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float windAngle = radians(_WindAngle);
                float2 wind = float2(cos(windAngle), sin(windAngle));
                float3 positionWS = input.positionWS;
                float3 v = GetWorldSpaceNormalizeViewDir(positionWS);

                float2 plan = positionWS.xz / _RippleSize;
                float2 drift = wind * (time * _RippleSpeed / _RippleSize);
                half3 r1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, plan + drift));
                half3 r2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, plan * 0.43 - drift.yx * 0.7 + 0.37));
                float2 slope = r1.xy + r2.xy;
                float foamNoise = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, positionWS.xz * 0.17 + wind * (time * 0.03)).r;
                float streaks = 0;

                #if defined(_FLOW)
                    float flow = input.tint.g;
                    float2 fuv = input.flowFog.xy;
                    float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
                    float2 dux = ddx(fuv), duy = ddy(fuv);
                    float det = dux.x * duy.y - dux.y * duy.x;
                    float2 across = float2(1, 0), along = float2(0, 1);
                    if (abs(det) > 1e-9)
                    {
                        float2 a = (dpx.xz * duy.y - dpy.xz * dux.y) / det, b = (dpy.xz * dux.x - dpx.xz * duy.x) / det;
                        if (dot(a, a) > 1e-6 && dot(b, b) > 1e-6)
                        {
                            across = normalize(a);
                            along = normalize(b);
                        }
                    }
                    float run = fuv.y - time * _FlowSpeed;
                    half3 f1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, float2(fuv.x, run * 0.42) / _RippleSize));
                    half3 f2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, float2(fuv.x * 0.6 + 0.31, (fuv.y - time * _FlowSpeed * 0.62) * 0.21) / _RippleSize));
                    float2 flowSlope = (f1.x + f2.x) * across + (f1.y + f2.y) * 0.6 * along;
                    slope = lerp(slope, flowSlope, flow);
                    float s1 = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, float2(fuv.x * 0.21, run * 0.034)).r;
                    float s2 = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, float2(fuv.x * 0.47 + 0.4, (fuv.y - time * _FlowSpeed * 1.3) * 0.071)).r;
                    streaks = smoothstep(0.6, 0.74, s1 * 0.58 + s2 * 0.5) * flow * _FlowFoam;
                    foamNoise = lerp(foamNoise, SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, float2(fuv.x * 0.3, run * 0.1)).r, flow);
                #endif
                // cars stirring it: rings going out and foam behind them
                float wakeFoam;
                float2 wakeSlope;
                WaterWake(positionWS.xz, wakeFoam, wakeSlope);
                slope += wakeSlope / max(_RippleStrength, 0.2);
                // far off the ripples flatten, they would only glitter
                float far = saturate(distance(positionWS, _WorldSpaceCameraPos) / 130);
                float3 n = normalize(input.normalWS + float3(slope.x, 0, slope.y) * (_RippleStrength * lerp(1, 0.3, far)));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float surfaceEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float rawStraight = SampleSceneDepth(screenUV);
                float depthStraight = max(positionWS.y - BedAt(screenUV, rawStraight).y, 0);
                float2 bentUV = screenUV + n.xz * (_Refraction * saturate(depthStraight * 3) / max(surfaceEye * 0.12, 1));
                float rawBent = SampleSceneDepth(bentUV);
                bool bent = LinearEyeDepth(rawBent, _ZBufferParams) > surfaceEye + 0.02;
                float2 bedUV = bent ? bentUV : screenUV;
                float rawBed = bent ? rawBent : rawStraight;
                float3 bed = BedAt(bedUV, rawBed);
                float depth = max(positionWS.y - bed.y, 0);
                float thickness = max(LinearEyeDepth(rawBed, _ZBufferParams) - surfaceEye, 0);
                half3 scene = SampleSceneColor(bedUV);

                // sun kept under white: the maps' suns are bright
                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half3 sunColour = min(sun.color, half3(1.2, 1.16, 1.08));
                half shadow = sun.shadowAttenuation;
                half3 ambient = SampleSH(n);
                half3 light = sunColour * (0.5 + 0.5 * saturate(dot(n, sun.direction))) * lerp(0.58, 1, shadow) + ambient * 0.4;

                float deep = 1 - exp(-depth / max(_DepthFade, 0.01));
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep) * light;
                float murk = 1 - exp(-thickness / max(_Clarity, 0.01));
                float2 cuv = bed.xz * 0.31;
                float c1 = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, cuv + wind * (time * 0.045)).r;
                float c2 = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, cuv * 1.27 - wind.yx * (time * 0.052) + 0.5).r;
                float caustic = pow(saturate(1 - abs(c1 - c2) * 3.4), 7);
                half3 under = scene * lerp(half3(1, 1, 1), _ShallowColor.rgb * 1.7, _BedTint * saturate(depth * 5));
                under += scene * sunColour * (caustic * _Caustics * shadow * saturate(depth * 6) * (1 - deep));
                half3 color = lerp(under, water, murk);

                float nv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1 - nv, 5);
                float3 r = reflect(-v, n);
                half3 sky = lerp(lerp(unity_FogColor.rgb, _SkyZenith.rgb, 0.35), _SkyZenith.rgb, saturate(abs(r.y) * 1.7));
                color = lerp(color, sky, saturate(fresnel * _Reflection));

                float3 h = normalize(sun.direction + v);
                float3 glitter = normalize(input.normalWS + float3(slope.x, 0, slope.y) * _RippleStrength);
                float spec = pow(saturate(dot(glitter, h)), _Gloss);
                color += sunColour * (smoothstep(0.25, 0.7, spec) * _Glint * shadow * lerp(1, 0.6, far));

                float shore = saturate(1 - depthStraight / max(_FoamWidth, 0.01));
                float lap = sin(depthStraight / max(_FoamWidth, 0.01) * 7 - time * 2.4 + foamNoise * 5) * 0.5 + 0.5;
                float edge = smoothstep(0.5, 0.62, shore * (0.6 + 0.4 * lap) + foamNoise * 0.36 - 0.16);
                float contact = smoothstep(0.72, 0.9, shore + foamNoise * 0.14);
                float foam = max(edge * 0.85, contact) * _FoamStrength;
                foam += Lace(input.tint.r * _VertexFoam, foamNoise);
                foam += streaks * (0.45 + 0.55 * foamNoise);
                foam += WakeLace(wakeFoam, foamNoise, positionWS.xz);
                foam += smoothstep(0.72, 0.95, input.tint.a + foamNoise * 0.25) * _CrestFoam * input.tint.b;
                // thin crisp lines that keep running in to the shore and fade out further off it
                float offshore = depthStraight / max(_ShoreReach, 0.01);
                float lineAt = frac(offshore * 2 + time * 0.22 + foamNoise * 0.25);
                float shoreLine = smoothstep(0, 0.05, lineAt) * (1 - smoothstep(0.1, 0.16, lineAt));
                foam += shoreLine * saturate(1 - offshore) * step(0.001, depthStraight) * (1 - shore * 0.5) * 0.75 * _ShoreLines;
                half3 foamLit = _FoamColor.rgb * (sunColour * (0.8 * lerp(0.62, 1, shadow)) + ambient * 0.3);
                color = lerp(color, foamLit, saturate(foam));

                color = MixFog(color, input.flowFog.z);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
