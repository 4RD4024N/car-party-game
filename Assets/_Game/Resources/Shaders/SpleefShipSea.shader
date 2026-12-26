// open sea round the Korsan Gemisi (map's Sea sheet): own blue lit by the low sun, long swells with ripples, mirrored sky
// sun glitter path, a few whitecaps on the crests; opaque, no textures
// ripples flatten far off so 3 km of water does not shimmer; _BaseColor, _SkyColor are the map's
Shader "CarParty/Spleef Ship Sea"
{
    Properties
    {
        [MainColor] _BaseColor ("Sea", Color) = (0.07, 0.26, 0.42, 1)
        _CrestColor ("Swell crest (lit through)", Color) = (0.12, 0.62, 0.64, 1)
        _SkyColor ("Sky (mirrored)", Color) = (0.3, 0.42, 0.68, 1)
        _Reflection ("Sky reflection", Range(0, 1)) = 0.7
        _FoamColor ("Whitecaps", Color) = (0.95, 0.95, 0.93, 1)
        _Whitecaps ("Whitecaps", Range(0, 1)) = 0.35
        _WaveSize ("Swell length (m)", Float) = 38
        _WaveStrength ("Swell slope", Range(0, 1)) = 0.28
        _RippleSize ("Ripple length (m)", Float) = 4
        _RippleStrength ("Ripple slope", Range(0, 1)) = 0.22
        _WaveSpeed ("Wave speed", Float) = 1
        _WindAngle ("Wind direction (deg)", Float) = 200
        _Gloss ("Sun glint sharpness", Float) = 400
        _Glint ("Sun glint", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _CrestColor, _SkyColor, _FoamColor;
            float _Reflection, _Whitecaps, _WaveSize, _WaveStrength, _RippleSize, _RippleStrength, _WaveSpeed, _WindAngle, _Gloss, _Glint;
        CBUFFER_END

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile_fog

            // four long swells fanned round the wind: summed height (about -2.4..2.4) and slope
            float2 Swell(float2 xz, float t, out float height)
            {
                float2 slope = 0;
                height = 0;
                // the swells' fronts wander and come in sets, so they never lie in rows
                xz += (float2(MapNoise(xz * 0.021 + 7.0), MapNoise(xz * 0.019 + 31.0)) - 0.5) * 34.0;
                float sets = 0.35 + 1.1 * MapNoise(xz * 0.011 - t * 0.02);
                float wind = radians(_WindAngle);
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float angle = wind + (i - 1.5) * 0.8;
                    float2 d = float2(cos(angle), sin(angle));
                    float k = 6.2831853 / max(_WaveSize * (1.0 - 0.18 * i), 1.0);
                    float phase = dot(d, xz) * k - sqrt(9.81 * k) * _WaveSpeed * t + i * 1.7;
                    float amp = sets / (1.0 + i * 0.6);
                    height += amp * sin(phase);
                    slope += d * (amp * cos(phase));
                }
                return slope;
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float t = _Time.y;
                float far = saturate(distance(_WorldSpaceCameraPos, p) / 350.0);
                float wind = radians(_WindAngle);
                float2 drift = float2(cos(wind), sin(wind));

                float height;
                float2 swell = Swell(p.xz, t, height);
                // ripples (six noise taps) only where they still show; past 350 m their weight is zero anyway
                float a0 = 0.5;
                float2 ripple = 0;
                [branch] if (far < 0.999)
                {
                    float size = max(_RippleSize, 0.1);
                    float2 a = p.xz / size + drift * (t * 0.15);
                    float2 b = p.xz / (size * 0.47) - drift.yx * (t * 0.2) + 5.3;
                    a0 = MapNoise(a);
                    float b0 = MapNoise(b);
                    ripple = float2(MapNoise(a + float2(0.15, 0.0)) - a0, MapNoise(a + float2(0.0, 0.15)) - a0)
                        + float2(MapNoise(b + float2(0.15, 0.0)) - b0, MapNoise(b + float2(0.0, 0.15)) - b0) * 0.6;
                    ripple /= 0.15;
                }
                float2 slope = swell * (_WaveStrength * lerp(1.0, 0.12, sqrt(far))) + ripple * (_RippleStrength * (1.0 - far) * (1.0 - far));
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));

                Light sun = GetMainLight();
                float nl = saturate(dot(n, sun.direction));
                float crest = lerp(saturate(height / 2.4 * 0.5 + 0.5), 0.5, far * 0.85);
                // troughs keep the deep sea colour, swell tops turn toward the lighter crest colour
                float3 body = lerp(_BaseColor.rgb * 0.85, _BaseColor.rgb * 1.1, crest);
                body = lerp(body, _CrestColor.rgb, smoothstep(0.55, 1.0, crest) * 0.55);
                float3 colour = body * (0.78 + 0.32 * nl);

                float nv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                float3 r = reflect(-v, n);
                float3 sky = lerp(unity_FogColor.rgb, _SkyColor.rgb, saturate(r.y * 2.5));
                colour = lerp(colour, sky, saturate(fresnel * _Reflection));
                float3 h = normalize(sun.direction + v);
                colour += sun.color * (pow(saturate(dot(n, h)), _Gloss) * _Glint);

                float caps = smoothstep(0.8, 0.86, crest + (a0 - 0.5) * 0.5) * _Whitecaps * (1.0 - far);
                float3 foam = _FoamColor.rgb * (sun.color * (0.3 + 0.3 * nl) + SampleSH(float3(0.0, 1.0, 0.0)));
                colour = lerp(colour, foam, caps);

                colour = MixFog(colour, input.uvFog.z);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
