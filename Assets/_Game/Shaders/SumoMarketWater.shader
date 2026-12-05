Shader "CarParty/Sumo Market Water"
{
    Properties
    {
        _DeepColor ("Deep Lagoon Color", Color) = (0.015, 0.16, 0.28, 1)
        _MidColor ("Mid Lagoon Color", Color) = (0.03, 0.34, 0.42, 1)
        _ShallowColor ("Shallow Turquoise", Color) = (0.07, 0.56, 0.54, 1)
        _SubsurfaceColor ("Subsurface Glow", Color) = (0.08, 0.62, 0.56, 1)
        _FoamColor ("Foam Color", Color) = (0.90, 0.96, 0.98, 1)
        _SkyZenith ("Sky Zenith", Color) = (0.20, 0.48, 0.82, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.42, 0.68, 0.86, 1)

        _WaveHeight ("Wave Height (m)", Range(0, 0.6)) = 0.14
        _WaveLength ("Wave Length (m)", Float) = 16.0
        _WaveSpeed ("Wave Speed", Float) = 1.05
        _WindAngle ("Wind Angle (deg)", Float) = 32.0

        _RippleScale ("Ripple Scale", Float) = 0.24
        _RippleStrength ("Ripple Strength", Range(0, 1.5)) = 0.52
        _CausticsStrength ("Caustics Strength", Range(0, 1.5)) = 0.28
        _CausticsScale ("Caustics Scale", Float) = 0.28

        _DepthFade ("Depth Fade (m)", Float) = 5.5
        _FoamDepth ("Shore/Barge Foam Width (m)", Float) = 0.85
        _FoamStrength ("Foam Strength", Range(0, 2)) = 0.85
        _CrestFoam ("Crest Foam", Range(0, 1)) = 0.14

        _Reflection ("Fresnel Reflection", Range(0, 1)) = 0.36
        _Gloss ("Sun Sparkle Sharpness", Float) = 580.0
        _Glint ("Sun Glint Intensity", Float) = 1.65
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "DisableBatching" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _MidColor;
            half4 _ShallowColor;
            half4 _SubsurfaceColor;
            half4 _FoamColor;
            half4 _SkyZenith;
            half4 _SkyHorizon;
            float _WaveHeight;
            float _WaveLength;
            float _WaveSpeed;
            float _WindAngle;
            float _RippleScale;
            float _RippleStrength;
            float _CausticsStrength;
            float _CausticsScale;
            float _DepthFade;
            float _FoamDepth;
            float _FoamStrength;
            float _CrestFoam;
            float _Reflection;
            float _Gloss;
            float _Glint;
        CBUFFER_END

        static const float3 kWaves[4] =
        {
            float3(0.00, 1.00, 0.42),
            float3(0.68, 0.62, 0.38),
            float3(-0.82, 0.41, 0.34),
            float3(1.45, 0.27, 0.30)
        };

        void ComputeWaves(float3 posWS, out float3 offset, out float3 normalWS, out float crest)
        {
            float t = _Time.y * _WaveSpeed;
            float windRad = radians(_WindAngle);
            offset = 0.0;
            float3 n = float3(0.0, 1.0, 0.0);
            float hSum = 0.0;
            float aSum = 0.0;

            [unroll] for (int i = 0; i < 4; i++)
            {
                float3 w = kWaves[i];
                float2 dir = float2(cos(windRad + w.x), sin(windRad + w.x));
                float k = 6.2831853 / max(_WaveLength * w.y, 1.0);
                float speed = sqrt(9.8 / k);
                float a = _WaveHeight * w.y;
                float q = w.z / (k * a * 4.0 + 1e-4);
                float phase = k * (dot(dir, posWS.xz) - speed * t);
                float s = sin(phase);
                float c = cos(phase);

                offset += float3(q * a * dir.x * c, a * s, q * a * dir.y * c);
                n -= float3(dir.x * k * a * c, q * k * a * s, dir.y * k * a * c);
                hSum += a * s;
                aSum += a;
            }

            normalWS = normalize(n);
            crest = aSum > 1e-4 ? saturate(hSum / aSum * 0.5 + 0.5) : 0.5;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  crest      : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                float2x2 rot = float2x2(0.8, 0.6, -0.6, 0.8);
                [unroll] for (int i = 0; i < 3; i++)
                {
                    v += a * ValueNoise(p);
                    p = mul(rot, p) * 2.04 + float2(17.1, 31.7);
                    a *= 0.5;
                }
                return v;
            }

            float CausticsLayer(float2 p, float t)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float minDist = 1.0;
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 nb = float2(x, y);
                        float h = Hash21(i + nb);
                        float2 pt = 0.5 + 0.42 * sin(t + 6.2831 * float2(h, frac(h * 17.3)));
                        float d = length(nb + pt - f);
                        minDist = min(minDist, d);
                    }
                }
                return pow(saturate(minDist), 2.8);
            }

            float2 RippleGradient(float2 xz, float t, float2 wind)
            {
                float2 uv1 = xz * _RippleScale + wind * (t * 0.40);
                float2 uv2 = xz * (_RippleScale * 1.73) + float2(-wind.y, wind.x) * (t * 0.32);
                const float eps = 0.08;
                float h0 = Fbm(uv1) * 0.62 + Fbm(uv2) * 0.38;
                float hx = Fbm(uv1 + float2(eps, 0)) * 0.62 + Fbm(uv2 + float2(eps, 0)) * 0.38;
                float hz = Fbm(uv1 + float2(0, eps)) * 0.62 + Fbm(uv2 + float2(0, eps)) * 0.38;
                return float2(h0 - hx, h0 - hz) / eps;
            }

            // Analytical distance to the 4 barges, center shrine, and outer lagoon shoreline
            float LagoonEdgeDistance(float2 localXZ)
            {
                const float rc = 25.79;
                float dBarge = 1e5;
                dBarge = min(dBarge, length(localXZ - float2( rc, 0.0)) - 11.7);
                dBarge = min(dBarge, length(localXZ - float2(-rc, 0.0)) - 11.7);
                dBarge = min(dBarge, length(localXZ - float2(0.0,  rc)) - 11.7);
                dBarge = min(dBarge, length(localXZ - float2(0.0, -rc)) - 11.7);
                float dShrine = length(localXZ) - 3.65;

                float ang = atan2(localXZ.y, localXZ.x);
                float shoreR = 92.0 + 7.0 * sin(ang * 3.0 + 1.0);
                float dShore = shoreR - length(localXZ);

                return max(min(min(dBarge, dShrine), dShore), 0.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normalWS;
                float crest;
                ComputeWaves(posWS, offset, normalWS, crest);
                posWS += offset;

                o.positionWS = posWS;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = normalWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.crest = crest;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float windRad = radians(_WindAngle);
                float2 wind = float2(cos(windRad), sin(windRad));

                // Procedural animated ripples
                float2 grad = RippleGradient(input.positionWS.xz, t, wind);
                float3 n = normalize(input.normalWS + float3(grad.x, 0.0, grad.y) * _RippleStrength);

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float nv = saturate(dot(n, viewDir));
                float fresnel = 0.02 + 0.98 * pow(1.0 - nv, 4.5);

                // Lagoon color gradient: deep sapphire-teal outside, rich emerald-turquoise near barges/shrine/shore
                float edgeDist = LagoonEdgeDistance(input.positionOS.xz);
                float radialCenter = 1.0 - saturate(length(input.positionOS.xz) / 96.0);
                float shallowT = saturate(1.0 - edgeDist / max(_DepthFade, 0.5));

                half3 waterCol = lerp(_DeepColor.rgb, _MidColor.rgb, saturate(radialCenter * 0.7 + input.crest * 0.25));
                waterCol = lerp(waterCol, _ShallowColor.rgb, pow(shallowT, 0.85));

                // Main directional light (clamped so DriftAtmosphere's bright sun never blows out to white)
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 clampedSun = min(sun.color, half3(1.15, 1.12, 1.05));
                half shadow = sun.shadowAttenuation;
                float ndotl = saturate(dot(n, sun.direction));

                half3 ambient = min(SampleSH(n), half3(0.45, 0.55, 0.62));
                half3 litWater = waterCol * (clampedSun * (0.45 + 0.55 * ndotl) * lerp(0.58, 1.0, shadow) + ambient * 0.42);

                // Subtle turquoise subsurface glow on sunlit wave crests
                float sss = pow(saturate(dot(viewDir, -sun.direction + n * 0.5)), 3.2) * (0.35 + 0.65 * input.crest);
                litWater += _SubsurfaceColor.rgb * clampedSun * sss * 0.22 * lerp(0.5, 1.0, shadow);

                // Subtle underwater caustics in shallow & mid lagoon
                float2 cUV = input.positionWS.xz * _CausticsScale + n.xz * 0.4;
                float caustics = CausticsLayer(cUV + wind * (t * 0.25), t * 1.4) * 0.6
                               + CausticsLayer(cUV * 1.45 - wind * (t * 0.2), t * 1.1) * 0.4;
                float causticsMask = saturate(shallowT * 0.75 + radialCenter * 0.35) * lerp(0.35, 1.0, shadow);
                litWater += _ShallowColor.rgb * clampedSun * caustics * _CausticsStrength * causticsMask;

                // Controlled sky reflection via Fresnel (rich azure, never white washout)
                float3 refl = reflect(-viewDir, n);
                half3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, saturate(refl.y * 1.8 + 0.1));
                half3 color = lerp(litWater, sky, saturate(fresnel * _Reflection));

                // Crisp sun sparkle (tight highlight so it sparkles without blooming the whole surface white)
                float3 halfVec = normalize(sun.direction + viewDir);
                float nh = saturate(dot(n, halfVec));
                float tightGlint = pow(nh, _Gloss) * _Glint;
                float broadShimmer = pow(nh, 90.0) * 0.16;
                color += clampedSun * (tightGlint + broadShimmer) * shadow;

                // Crisp animated lacy foam right along barges, shrine, and shoreline
                float foamNoise = Fbm(input.positionWS.xz * 0.55 + wind * (t * 0.32));
                float foamDetail = Fbm(input.positionWS.xz * 1.45 - wind * (t * 0.45));
                float lacy = foamNoise * 0.65 + foamDetail * 0.35;
                float depthFoamT = saturate(1.0 - edgeDist / max(_FoamDepth, 0.15));
                float ripples = sin(edgeDist * 5.5 - t * 2.8 + foamNoise * 3.8) * 0.5 + 0.5;
                float edgeFoam = smoothstep(0.48, 0.78, depthFoamT * (0.62 + 0.48 * ripples) + lacy * 0.40 - 0.18);
                float contactLine = smoothstep(0.78, 0.95, depthFoamT + lacy * 0.15);
                float crestFoam = smoothstep(0.78, 0.96, input.crest + lacy * 0.20) * _CrestFoam;
                float totalFoam = saturate((max(edgeFoam * 0.80, contactLine) + crestFoam) * _FoamStrength);

                half3 litFoam = _FoamColor.rgb * (0.72 + 0.28 * lerp(0.65, 1.0, shadow));
                color = lerp(color, litFoam, totalFoam * 0.85);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normalWS;
                float crest;
                ComputeWaves(posWS, offset, normalWS, crest);
                return TransformWorldToHClip(posWS + offset);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normalWS;
                float crest;
                ComputeWaves(posWS, offset, normalWS, crest);
                o.positionCS = TransformWorldToHClip(posWS + offset);
                o.normalWS = normalWS;
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
