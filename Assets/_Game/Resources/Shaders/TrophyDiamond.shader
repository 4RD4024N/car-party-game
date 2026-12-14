// the cut crystal of the garage's diamond trophies (Trophies.fbx, M_Diamond: flat facets, one normal each). Opaque: what shows
// in a stone is the room's reflection probe, seen three ways. Off the facet itself (Fresnel, tinted along the spectrum at a
// slant); through it, where the ray bends in, bounces off an unseen back facet and leaves again, once for red, green and blue
// with their own refraction (the fire); and as pinpoint glints of the lamps off small facets inside.
// The inner facets are a triangle lattice laid on each facet in the model's own space, so they stay put as the camera moves and
// only their brightness changes, smoothly; they fade out before they get smaller than a few pixels (far away a facet is one
// tone). _Sparkle (0..1, MenuGarage sets it on the trophy under the spotlight or being looked at) adds a slow twinkle.
Shader "CarParty/Trophy Diamond"
{
    Properties
    {
        [MainColor] _BaseColor ("Body tint", Color) = (0.84, 0.92, 1, 1)
        _Ior ("Refraction index", Range(1.3, 2.6)) = 2.1
        _Dispersion ("Dispersion", Range(0, 0.3)) = 0.12
        _FacetScale ("Inner facets per metre", Float) = 95
        _Inner ("Inner light", Range(0, 4)) = 1.7
        _Reflect ("Surface reflection", Range(0, 2)) = 1
        _Fire ("Spectral tint", Range(0, 1)) = 0.45
        _Glint ("Lamp glints", Range(0, 8)) = 2.2
        _Body ("Body glow", Range(0, 1)) = 0.16
        _Sparkle ("Sparkle", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Ior, _Dispersion, _FacetScale, _Inner, _Reflect, _Fire, _Glint, _Body, _Sparkle;
        CBUFFER_END

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "Assets/_Game/Shaders/MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half3 Spectrum(float x)
            {
                return 0.5 + 0.5 * cos(6.28318 * (x + float3(0.0, 0.33, 0.67)));
            }

            // the room along a direction, sharp
            half3 Room(float3 dir, float3 positionWS, float2 screenUV)
            {
                return GlossyEnvironmentReflection(dir, positionWS, 0.02h, 1.0h, screenUV);
            }

            // one colour's way through the stone: in through the facet, off a back facet, out again
            float3 Through(float3 v, float3 n, float3 back, float ior)
            {
                float3 inside = refract(-v, n, 1.0 / ior);
                float3 bounced = reflect(inside, back);
                float3 leaving = refract(bounced, -n, ior);
                // past the critical angle it would bounce on: the room that way round instead
                return dot(leaving, leaving) > 1e-4 ? leaving : normalize(bounced + n * 0.6);
            }

            half3 Lamp(Light light, float3 n, float3 inner, float3 v, half3 tint, float fresnel, float glint)
            {
                half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                float3 h = normalize(light.direction + v);
                // the lamp itself on the facet, a pinpoint off the small facet inside, and a little of it held in the stone
                float facet = pow(saturate(dot(n, h)), 700.0) * 14.0 * fresnel;
                float spark = pow(saturate(dot(inner, h)), 420.0) * glint;
                float body = saturate(dot(n, light.direction) * 0.6 + 0.4) * _Body * 0.5;
                return radiance * (facet + spark * tint + body * tint);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 tint = _BaseColor.rgb;
                float nv = saturate(dot(n, v));
                float fresnel = 0.13 + 0.87 * pow(1.0 - nv, 5.0);

                // a triangle lattice on the facet, in the model's space: each cell is a small facet inside the stone
                float3 nOS = normalize(input.normalOS);
                float3 up = abs(nOS.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 tu = normalize(cross(up, nOS));
                float3 tv = cross(nOS, tu);
                float2 q = float2(dot(input.positionOS, tu), dot(input.positionOS, tv)) * _FacetScale;
                float2 sk = float2(q.x + q.y * 0.57735, q.y * 1.1547);
                float2 cell = floor(sk), f = frac(sk);
                float half_ = step(f.x + f.y, 1.0);
                float seed = dot(nOS, float3(31.7, 57.3, 93.1));
                float3 own = Hash33(float3(seed, seed * 0.37 + 4.1, 11.3));           // the facet's own
                float3 rnd = Hash33(float3(cell + seed, half_ * 7.0 + seed * 0.61));  // the cell's
                // cells smaller than a few pixels are left out: the facet shows one tone
                float detail = saturate((0.5 - length(fwidth(sk))) / 0.32);
                float2 tilt = (own.xy * 2.0 - 1.0) * 0.45 + (rnd.xy * 2.0 - 1.0) * 0.6 * detail;
                float3 tuWS = TransformObjectToWorldDir(tu), tvWS = TransformObjectToWorldDir(tv);
                float3 slope = tuWS * tilt.x + tvWS * tilt.y;
                float3 back = normalize(-n + slope);
                float3 inner = normalize(n + slope * 0.55);

                // the fire: three colours, three ways through
                float3 through;
                through.r = Room(Through(v, n, back, _Ior - _Dispersion), p, screenUV).r;
                through.g = Room(Through(v, n, back, _Ior), p, screenUV).g;
                through.b = Room(Through(v, n, back, _Ior + _Dispersion), p, screenUV).b;
                float shade = lerp(0.75, 1.15, rnd.z * detail + own.z * (1.0 - detail));
                half3 colour = pow(max(through, 0.0), 1.25) * tint * (_Inner * shade * (1.0 - fresnel));

                // the room on the facet, a touch of spectrum at a slant
                half3 mirror = Room(reflect(-v, n), p, screenUV);
                half3 edge = lerp(half3(1, 1, 1), Spectrum(nv * 1.6 + own.x), _Fire * (1.0 - nv));
                colour += mirror * edge * (fresnel * _Reflect);

                // lamps
                float glint = _Glint * detail * (0.5 + 1.5 * _Sparkle) * step(0.45, rnd.z);
                float4 shadowCoord = TransformWorldToShadowCoord(p);
                half4 shadowMask = half4(1, 1, 1, 1);
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = screenUV;
                colour += Lamp(GetMainLight(shadowCoord, p, shadowMask), n, inner, v, tint, fresnel, glint);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lampCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lampCount)
                        colour += Lamp(GetAdditionalLight(lightIndex, p, shadowMask), n, inner, v, tint, fresnel, glint);
                    LIGHT_LOOP_END
                #endif
                colour += SampleSH(n) * tint * _Body;

                // under the spotlight: a few cells brighten and fade in turn
                if (_Sparkle > 0.001)
                {
                    float beat = 0.5 + 0.5 * sin(_Time.y * (1.6 + 2.4 * rnd.x) + rnd.y * 6.28318);
                    float pick = smoothstep(0.72, 0.95, rnd.z);
                    colour += tint * (_Sparkle * detail * pick * pow(beat, 6.0) * 1.4) * lerp(half3(1, 1, 1), Spectrum(rnd.x), 0.35);
                }

                // nothing brighter than a lamp: no flare that comes and goes with a pixel
                colour = min(colour, 6.0);
                colour = MixFog(colour, input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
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
    }
    FallBack Off
}
