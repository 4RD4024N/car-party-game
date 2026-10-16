// Stylized procedural skybox for Car Party: vibrant zenith-to-horizon gradient, glowing sun disc + warm corona
// tracking the main directional light, and gently drifting fluffy stylized clouds.
// Loaded from Resources (Shaders/PartySkybox) by PartyAtmosphere.
Shader "CarParty/PartySkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.14, 0.48, 0.96, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.36, 0.74, 1.0, 1)
        _HorizonColor ("Horizon Color", Color) = (0.98, 0.88, 0.74, 1)
        _GroundColor ("Ground Color", Color) = (0.34, 0.42, 0.56, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.78, 1)
        _SunSize ("Sun Disc Size", Range(0.01, 0.15)) = 0.045
        _SunGlow ("Sun Corona Intensity", Range(0.0, 2.0)) = 0.65
        _CloudColor ("Cloud Lit Color", Color) = (1.0, 0.99, 0.96, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.68, 0.78, 0.95, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.46
        _CloudSpeed ("Cloud Speed", Float) = 0.018
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float _SunSize;
                float _SunGlow;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float CloudFbm(float2 uv)
            {
                float v = 0.0;
                float amp = 0.55;
                float2 shift = float2(37.2, 19.8);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(uv);
                    uv = uv * 2.03 + shift;
                    amp *= 0.48;
                }
                return v;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                float y = dir.y;

                // 1. Multi-band stylized sky gradient
                float upT = saturate(y);
                float midBand = smoothstep(0.0, 0.38, upT);
                float highBand = smoothstep(0.25, 0.92, upT);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midBand);
                sky = lerp(sky, _ZenithColor.rgb, highBand);

                // Warm horizon rim glow
                float horizonGlow = pow(1.0 - abs(y), 5.0);
                sky = lerp(sky, _HorizonColor.rgb * 1.08, horizonGlow * 0.55);

                // Ground hemisphere bounce
                if (y < 0.0)
                {
                    float groundT = smoothstep(0.0, -0.35, y);
                    sky = lerp(_HorizonColor.rgb * 0.92, _GroundColor.rgb, groundT);
                }

                // 2. Sun disc + warm atmospheric corona
                float3 sunDir = normalize(_MainLightPosition.xyz);
                if (dot(sunDir, sunDir) < 0.001)
                    sunDir = normalize(float3(0.45, 0.65, 0.60));

                float sunDot = saturate(dot(dir, sunDir));
                float sunInner = smoothstep(1.0 - _SunSize * 0.14, 1.0 - _SunSize * 0.06, sunDot);
                float sunHalo = pow(sunDot, 10.0) * 0.45 + pow(sunDot, 64.0) * 0.65;
                sky += _SunColor.rgb * (sunHalo * _SunGlow);

                // 3. Stylized fluffy clouds in the upper hemisphere
                if (y > 0.03)
                {
                    float heightMask = smoothstep(0.03, 0.18, y) * (1.0 - smoothstep(0.62, 0.92, y));
                    float2 cloudUv = dir.xz / (y + 0.28) * 1.45;
                    float t = _Time.y * _CloudSpeed;

                    float nBase = CloudFbm(cloudUv + float2(t, t * 0.45));
                    float nTop = CloudFbm(cloudUv + float2(t + 0.09, t * 0.45 + 0.14));

                    float threshold = 1.0 - _CloudCoverage;
                    float cloudDensity = smoothstep(threshold, threshold + 0.22, nBase) * heightMask;

                    if (cloudDensity > 0.001)
                    {
                        float cloudHighlight = saturate((nTop - nBase) * 3.2 + 0.55);
                        float sunFacing = pow(sunDot, 4.0) * 0.45;
                        half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb * 1.12, cloudHighlight);
                        cloudCol += _SunColor.rgb * (sunFacing * 0.45);
                        sky = lerp(sky, cloudCol, cloudDensity * 0.88);
                    }
                }

                // Draw crisp HDR sun disc on top (softly occluded by thick clouds)
                sky += _SunColor.rgb * (sunInner * 2.4);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
