// procedural sky driven per map by PartyAtmosphere (loaded from Resources)
Shader "CarParty/PartySkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.24, 0.46, 0.80, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.46, 0.66, 0.90, 1)
        _HorizonColor ("Horizon Color", Color) = (0.82, 0.86, 0.90, 1)
        _GroundColor ("Ground Color", Color) = (0.34, 0.38, 0.44, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.82, 1)
        _SunSize ("Sun Disc Size", Range(0.01, 0.15)) = 0.045
        _SunGlow ("Sun Corona Intensity", Range(0.0, 2.0)) = 0.5
        _SunDisc ("Sun Disc Brightness", Range(0.0, 4.0)) = 2.2
        _HorizonGlow ("Horizon Haze", Range(0.0, 1.0)) = 0.45
        _CloudColor ("Cloud Lit Color", Color) = (1.0, 0.99, 0.96, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.66, 0.72, 0.82, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.42
        _CloudSpeed ("Cloud Speed", Float) = 0.012
        _CloudEdge ("Cloud Edge (0 soft, 1 crisp two-tone)", Range(0.0, 1.0)) = 0
        _Stars ("Stars", Range(0.0, 1.0)) = 0
        [NoScaleOffset] _Photo ("Photographed Sky, upper half, sun in the middle", 2D) = "black" {}
        _PhotoMix ("Photographed Sky", Range(0.0, 1.0)) = 0
        _PhotoShape ("Level, its sun's height, most", Vector) = (0.3, 0.8, 20, 0)
        _PhotoTint ("Tint", Vector) = (1, 1, 1, 1)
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
                float _SunDisc;
                float _HorizonGlow;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
                float _CloudEdge;
                float _Stars;
                float _PhotoMix;
                float4 _PhotoShape;
                float4 _PhotoTint;
            CBUFFER_END
            TEXTURE2D(_Photo);
            SAMPLER(sampler_Photo);
            float4 _Photo_TexelSize;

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

            float Hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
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

            // the first octaves alone: the big shapes, for crisp clouds that are not frayed at the edge
            float CloudFbm(float2 uv, out float coarse)
            {
                float v = 0.0;
                float amp = 0.55;
                float2 shift = float2(37.2, 19.8);
                coarse = 0.0;
                [unroll] for (int i = 0; i < 5; i++)
                {
                    v += amp * ValueNoise(uv);
                    if (i == 2) coarse = v / 0.93;
                    uv = uv * 2.07 + shift;
                    amp *= 0.47;
                }
                return v;
            }

            float CloudFbm(float2 uv)
            {
                float coarse;
                return CloudFbm(uv, coarse);
            }

            // 3D cell grid so there are no seams
            half3 StarField(float3 dir)
            {
                float3 p = dir * 210.0;
                float3 cell = floor(p);
                float h = Hash31(cell);
                if (h < 0.972) return 0;
                float3 centre = float3(Hash31(cell + 11.7), Hash31(cell + 23.1), Hash31(cell + 37.9)) * 0.6 + 0.2;
                float d = length(frac(p) - centre);
                float size = lerp(0.05, 0.14, frac(h * 97.0));
                float star = smoothstep(size, 0.0, d) * lerp(0.25, 1.0, pow(frac(h * 53.0), 3.0));
                half3 tint = lerp(half3(0.75, 0.85, 1.0), half3(1.0, 0.88, 0.72), frac(h * 211.0));
                return tint * star * 1.6;
            }

            // the photograph (see Fx.PhotoSky): turned to the map's sun, and stretched in height by a smooth curve that brings
            // its sun nearer to the map's; the horizon itself is the map's own colour, which its fog ends in
            half3 Photo(float3 dir, float3 sunDir)
            {
                float up = asin(clamp(dir.y, 0.0, 1.0)) / HALF_PI;
                float stands = clamp(asin(clamp(sunDir.y, 0.03, 0.99)) / HALF_PI, 0.02, 0.98);
                float curve = clamp(log(_PhotoShape.y / HALF_PI) / log(stands), 0.8, 1.25);
                float height = pow(max(up, 1e-5), curve);
                float turn = (atan2(dir.x, dir.z) - atan2(sunDir.x, sunDir.z)) / TWO_PI + 0.5;
                // by hand: across the seam behind the sun the turn jumps, and the card would take the smallest mip there
                float lod = max(0.0, log2(max(length(fwidth(dir)) / TWO_PI * _Photo_TexelSize.z, 1e-4)));
                float2 uv = float2(turn, min(height, 1.0 - _Photo_TexelSize.y));
                half3 sky = SAMPLE_TEXTURE2D_LOD(_Photo, sampler_Photo, uv, lod).rgb;
                // the sky takes the tint, what shines in it (moon, stars) keeps its own light
                sky *= lerp(_PhotoTint.rgb, 1.0, smoothstep(2.0, 12.0, dot(sky, half3(0.2126, 0.7152, 0.0722)))) * _PhotoShape.x;
                sky *= min(1.0, _PhotoShape.z / max(max(sky.r, max(sky.g, sky.b)), 1e-4));
                float low = exp(-max(dir.y, 0.0) * 14.0);
                sky = lerp(sky, _HorizonColor.rgb, low * 0.85);
                return dir.y < 0.0 ? lerp(sky, _GroundColor.rgb, smoothstep(0.0, -0.3, dir.y)) : sky;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                half3 photo = 0;
                [branch] if (_PhotoMix > 0.0)
                {
                    float3 sun = _MainLightPosition.xyz;
                    if (dot(sun, sun) < 0.001) sun = float3(0.45, 0.65, 0.60);
                    photo = Photo(dir, normalize(sun));
                    if (_PhotoMix >= 1.0) return half4(photo, 1.0);
                }
                float y = dir.y;

                float upT = saturate(y);
                float midBand = smoothstep(0.0, 0.32, upT);
                float highBand = smoothstep(0.2, 0.9, upT);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midBand);
                sky = lerp(sky, _ZenithColor.rgb, highBand);

                float horizonGlow = pow(1.0 - abs(y), 6.0);
                sky = lerp(sky, _HorizonColor.rgb, horizonGlow * _HorizonGlow);

                if (y < 0.0)
                {
                    float groundT = smoothstep(0.0, -0.3, y);
                    sky = lerp(_HorizonColor.rgb, _GroundColor.rgb, groundT);
                }

                // a low sun also warms a wide arc of the horizon
                float3 sunDir = _MainLightPosition.xyz;
                if (dot(sunDir, sunDir) < 0.001) sunDir = float3(0.45, 0.65, 0.60);
                sunDir = normalize(sunDir);
                float sunDot = saturate(dot(dir, sunDir));
                float sunInner = smoothstep(1.0 - _SunSize * 0.14, 1.0 - _SunSize * 0.06, sunDot);
                float sunHalo = pow(sunDot, 8.0) * 0.35 + pow(sunDot, 48.0) * 0.55;
                float lowSun = 1.0 - saturate(sunDir.y * 3.0);
                float2 flatDir = normalize(dir.xz + 1e-4);
                float2 flatSun = normalize(sunDir.xz + 1e-4);
                float arc = pow(saturate(dot(flatDir, flatSun)), 3.0);
                sky += _SunColor.rgb * (sunHalo * _SunGlow + arc * horizonGlow * lowSun * _SunGlow * 0.35) * step(0.0, y + 0.02);

                float starMask = smoothstep(0.02, 0.3, y) * _Stars;
                half3 stars = 0;
                if (starMask > 0.001) stars = StarField(dir) * starMask;

                float cloudDensity = 0.0;
                if (y > 0.02 && _CloudCoverage > 0.001)
                {
                    float heightMask = smoothstep(0.02, 0.16, y) * (1.0 - smoothstep(0.7, 0.98, y) * 0.6);
                    float2 cloudUv = dir.xz / (y + 0.24) * 1.3;
                    float t = _Time.y * _CloudSpeed;

                    float coarse;
                    float nBase = CloudFbm(cloudUv + float2(t, t * 0.41), coarse);
                    float nTop = CloudFbm(cloudUv * 1.03 + float2(t + 0.07, t * 0.41 + 0.11));
                    float edge = _CloudEdge;
                    // crisp: mostly the big shapes, a hard rim and two tones of light, like the world's bold forms
                    float shape = lerp(nBase, lerp(nBase, coarse, 0.65), edge);

                    // a crisp cloud is whole where a soft one was half see-through: its edge sits there
                    float threshold = 1.0 - _CloudCoverage + 0.08 * edge;
                    cloudDensity = smoothstep(threshold - 0.04 * (1.0 - edge), threshold + lerp(0.3, 0.035, edge), shape) * heightMask;

                    if (cloudDensity > 0.001)
                    {
                        float cloudHighlight = saturate((nTop - nBase) * 2.8 + 0.5);
                        cloudHighlight = lerp(cloudHighlight, smoothstep(0.4, 0.56, cloudHighlight), edge);
                        float sunFacing = pow(sunDot, 5.0) * 0.4;
                        half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, cloudHighlight);
                        cloudCol += _SunColor.rgb * (sunFacing * _SunGlow * 0.5);
                        cloudCol = lerp(sky, cloudCol, saturate(cloudDensity * 1.4));
                        sky = lerp(sky, cloudCol, cloudDensity * lerp(0.9, 0.97, edge));
                    }
                }
                sky += stars * (1.0 - saturate(cloudDensity * 1.6));

                // disc dims behind thick cloud
                sky += _SunColor.rgb * (sunInner * _SunDisc * (1.0 - cloudDensity * 0.85));

                return half4(lerp(sky, photo, _PhotoMix), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
