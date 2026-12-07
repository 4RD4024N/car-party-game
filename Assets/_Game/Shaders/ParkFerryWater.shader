// the ferry terminal's harbour water (Map_Park_Ferry): Map Water's sea kept to what a calm basin at dusk needs (depth colour, sky mirrored, the low sun's
// path, foam where it meets the quay and the hulls), plus what Map Water has none of: the harbour's lamps glinting on the ripples, each in its own colour.
// One pass after the opaque things; needs the pipeline's depth and opaque textures (PC_RPAsset has both).
Shader "CarParty/ParkFerry Water"
{
    Properties
    {
        _ShallowColor ("Shallows", Color) = (0.1, 0.3, 0.34, 1)
        _DeepColor ("Deep water", Color) = (0.02, 0.07, 0.13, 1)
        _DepthFade ("Depth of the deep colour (m)", Float) = 1.6
        _Clarity ("How far the bed shows (m)", Float) = 1.2
        _SkyZenith ("Sky overhead (mirrored)", Color) = (0.1, 0.14, 0.36, 1)
        _Reflection ("Sky reflection", Range(0, 1)) = 0.75
        _FoamColor ("Foam", Color) = (0.8, 0.84, 0.9, 1)
        _FoamWidth ("Edge foam (m of depth)", Float) = 0.3
        _FoamStrength ("Edge foam", Range(0, 2)) = 0.8
        [NoScaleOffset] _RippleNormal ("Ripples (normal map)", 2D) = "bump" {}
        [NoScaleOffset] _FoamNoise ("Foam noise", 2D) = "gray" {}
        _RippleSize ("Ripple tile (m)", Float) = 7
        _RippleStrength ("Ripple strength", Range(0, 1.5)) = 0.4
        _RippleSpeed ("Ripple drift (m/s)", Float) = 0.3
        _WindAngle ("Wind direction (deg)", Float) = 35
        _Refraction ("Bed bend", Range(0, 0.2)) = 0.03
        _Gloss ("Sun glint sharpness", Float) = 260
        _Glint ("Sun glint", Float) = 2
        _LampGloss ("Lamp glint sharpness", Float) = 70
        _LampGlint ("Lamp glint", Float) = 3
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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _SkyZenith, _FoamColor;
                float _DepthFade, _Clarity, _Reflection, _FoamWidth, _FoamStrength;
                float _RippleSize, _RippleStrength, _RippleSpeed, _WindAngle, _Refraction, _Gloss, _Glint, _LampGloss, _LampGlint;
            CBUFFER_END

            TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
            TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 BedAt(float2 screenUV, float rawDepth)
            {
                #if !UNITY_REVERSED_Z
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                return ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y;
                float windAngle = radians(_WindAngle);
                float2 wind = float2(cos(windAngle), sin(windAngle));
                float3 positionWS = input.positionWS;
                float3 v = GetWorldSpaceNormalizeViewDir(positionWS);

                // ripples: two layers drifting over the world's plan
                float2 plan = positionWS.xz / _RippleSize;
                float2 drift = wind * (time * _RippleSpeed / _RippleSize);
                half3 r1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, plan + drift));
                half3 r2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, plan * 0.43 - drift.yx * 0.7 + 0.37));
                float2 slope = r1.xy + r2.xy;
                float foamNoise = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, positionWS.xz * 0.17 + wind * (time * 0.03)).r;
                // far off the ripples flatten: they would only glitter there
                float far = saturate(distance(positionWS, _WorldSpaceCameraPos) / 130);
                float3 n = normalize(float3(0, 1, 0) + float3(slope.x, 0, slope.y) * (_RippleStrength * lerp(1, 0.3, far)));
                float3 glitter = normalize(float3(0, 1, 0) + float3(slope.x, 0, slope.y) * _RippleStrength);

                // what is behind the surface: straight through for the foam's line, bent by the ripples for what shows through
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

                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half3 sunColour = min(sun.color, half3(1.2, 1.16, 1.08));
                half shadow = sun.shadowAttenuation;
                half3 ambient = SampleSH(n);
                half3 light = sunColour * (0.5 + 0.5 * saturate(dot(n, sun.direction))) * lerp(0.58, 1, shadow) + ambient * 0.5;

                float deep = 1 - exp(-depth / max(_DepthFade, 0.01));
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep) * light;
                float murk = 1 - exp(-thickness / max(_Clarity, 0.01));
                half3 color = lerp(scene, water, murk);

                float nv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1 - nv, 5);
                float3 r = reflect(-v, n);
                half3 sky = lerp(lerp(unity_FogColor.rgb, _SkyZenith.rgb, 0.35), _SkyZenith.rgb, saturate(abs(r.y) * 1.7));
                color = lerp(color, sky, saturate(fresnel * _Reflection));

                // the sun's path keeps its sparkle far off
                float3 h = normalize(sun.direction + v);
                float spec = pow(saturate(dot(glitter, h)), _Gloss);
                color += sunColour * (smoothstep(0.25, 0.7, spec) * _Glint * shadow * lerp(1, 0.6, far));

                // the harbour's lamps on the ripples
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = positionWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    half3 lamps = 0;
                    uint lampCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lampCount)
                        Light lamp = GetAdditionalLight(lightIndex, positionWS);
                        float3 lh = normalize(lamp.direction + v);
                        float ls = pow(saturate(dot(glitter, lh)), _LampGloss);
                        lamps += lamp.color * (lamp.distanceAttenuation * (ls * _LampGlint + 0.04 * saturate(dot(n, lamp.direction))));
                    LIGHT_LOOP_END
                    color += min(lamps, half3(4, 4, 4));
                #endif

                // foam: lapping bands and a line where the water meets the quay, the piles, the hulls
                float shore = saturate(1 - depthStraight / max(_FoamWidth, 0.01));
                float lap = sin(depthStraight / max(_FoamWidth, 0.01) * 7 - time * 2.4 + foamNoise * 5) * 0.5 + 0.5;
                float edge = smoothstep(0.5, 0.62, shore * (0.6 + 0.4 * lap) + foamNoise * 0.36 - 0.16);
                float contact = smoothstep(0.72, 0.9, shore + foamNoise * 0.14);
                float foam = max(edge * 0.85, contact) * _FoamStrength;
                half3 foamLit = _FoamColor.rgb * (sunColour * (0.8 * lerp(0.62, 1, shadow)) + ambient * 0.5);
                color = lerp(color, foamLit, saturate(foam));

                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
