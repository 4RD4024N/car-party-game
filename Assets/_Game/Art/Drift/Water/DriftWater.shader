// The drift port's sea: cheap, opaque, one pass. Four Gerstner waves around the wind (the vertices move), two
// scrolling ripple normals for the small detail, the sky mirrored by Fresnel (its horizon is the fog's colour, so the
// sea melts into the distance), the sun's glint, and foam: along the quay walls from the mesh's vertex colour (red:
// how near a wall, in bands running in to it) and on the crests. Vertex blue: how much of the waves a vertex gets (0
// on the flat far sea).
Shader "CarParty/Drift Water"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.016, 0.12, 0.2, 1)
        _ShallowColor ("Lit wave", Color) = (0.05, 0.36, 0.42, 1)
        _SkyZenith ("Sky overhead (mirrored)", Color) = (0.33, 0.56, 0.86, 1)
        _FoamColor ("Foam", Color) = (0.93, 0.97, 1, 1)
        [NoScaleOffset] _RippleNormal ("Ripples (normal map)", 2D) = "bump" {}
        [NoScaleOffset] _FoamNoise ("Foam noise", 2D) = "gray" {}
        _RippleSize ("Ripple tile (m)", Float) = 11
        _RippleStrength ("Ripple strength", Range(0, 1.5)) = 0.5
        _WaveHeight ("Wave height (m)", Float) = 0.32
        _WaveLength ("Longest wave (m)", Float) = 26
        _WaveSpeed ("Wave speed", Float) = 1
        _WindAngle ("Wind direction (deg)", Float) = 35
        _Gloss ("Sun glint sharpness", Float) = 900
        _Glint ("Sun glint", Float) = 4
        _Reflection ("Sky reflection", Range(0, 1)) = 0.8
        _ShoreFoam ("Shore foam", Range(0, 2)) = 1
        _CrestFoam ("Crest foam", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor, _ShallowColor, _SkyZenith, _FoamColor;
            float _RippleSize, _RippleStrength, _WaveHeight, _WaveLength, _WaveSpeed, _WindAngle;
            float _Gloss, _Glint, _Reflection, _ShoreFoam, _CrestFoam;
        CBUFFER_END

        TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
        TEXTURE2D(_FoamNoise); SAMPLER(sampler_FoamNoise);

        // Per wave: direction off the wind (rad), length (of the longest), steepness.
        static const float3 WaveShape[4] =
        {
            float3(0.0, 1.0, 0.55), float3(0.55, 0.61, 0.5), float3(-0.7, 0.4, 0.45), float3(1.25, 0.26, 0.4)
        };

        float2 WindDirection()
        {
            float a = radians(_WindAngle);
            return float2(cos(a), sin(a));
        }

        // The waves at a point of the still surface: how it moves, its normal, and how high it is (-1 trough, 1 crest).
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
                float q = shape.z / (k * a * 4 + 1e-4); // never folds over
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
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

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
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 shoreCrest : TEXCOORD2; // x: near a wall, y: crest
                float fogFactor : TEXCOORD3;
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
                o.shoreCrest = float2(input.color.r, crest);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 wind = WindDirection();
                float2 uv = input.positionWS.xz / _RippleSize;
                half3 r1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, uv + wind * t * 0.045));
                half3 r2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, uv * 0.37 + float2(-wind.y, wind.x) * t * 0.028));
                float3 n = normalize(input.normalWS + float3(r1.x + r2.x, 0, r1.y + r2.y) * _RippleStrength);

                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float nv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1 - nv, 5);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = sun.shadowAttenuation;
                float crest = input.shoreCrest.y;

                // The water itself: deep, greener where a wave stands up toward the light, lit by the sun and the sky.
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(crest * 0.45 + 0.35) * (0.6 + 0.4 * (1 - nv)));
                body *= sun.color * (0.45 + 0.55 * saturate(dot(n, sun.direction))) * lerp(0.55, 1, shadow) + SampleSH(n) * 0.35;

                // The sky in it: its horizon the fog's colour, deeper blue overhead.
                float3 r = reflect(-v, n);
                half3 sky = lerp(unity_FogColor.rgb, _SkyZenith.rgb, saturate(abs(r.y) * 1.8));
                half3 color = lerp(body, sky, saturate(fresnel * _Reflection + 0.06));

                float3 h = normalize(sun.direction + v);
                color += sun.color * pow(saturate(dot(n, h)), _Gloss) * _Glint * shadow;

                // Foam: in bands running in to the quay walls, broken up by the noise; and on the highest crests.
                half noise = SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, input.positionWS.xz / 9 + wind * t * 0.035).r * 0.6
                           + SAMPLE_TEXTURE2D(_FoamNoise, sampler_FoamNoise, input.positionWS.xz / 3.3 - wind * t * 0.06).r * 0.4;
                float shore = input.shoreCrest.x;
                float bands = sin(shore * 15 + t * 2.4) * 0.5 + 0.5;
                float foam = saturate((shore * shore * (0.6 + 0.5 * bands) + noise * 0.55 - 0.82) * 7) * _ShoreFoam;
                foam += saturate((crest - 0.55) * 3) * saturate((noise - 0.42) * 4) * _CrestFoam;
                color = lerp(color, _FoamColor.rgb * (0.6 + 0.4 * lerp(0.6, 1, shadow)), saturate(foam) * 0.85);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // The depth and the normals the screen-space effects (SSAO) read, from the same moving surface.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normal;
                float crest;
                Waves(positionWS, input.color.b, offset, normal, crest);
                return TransformWorldToHClip(positionWS + offset);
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

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normal;
                float crest;
                Waves(positionWS, input.color.b, offset, normal, crest);
                o.positionCS = TransformWorldToHClip(positionWS + offset);
                o.normalWS = normal;
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
