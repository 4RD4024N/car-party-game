// FxLibrary blob particles (paint, oil, water, lava, snow flakes; particle colour paints it): wet and glossy, lit by sun, sky and lamps; _Crust cools it, _HotColor glows it early
// reads blob vertex streams: TEXCOORD0.z age, .w the particle's random number
Shader "CarParty/Fx Drop"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Gloss ("Glint sharpness", Range(0, 1)) = 0.85
        _Glint ("Glint strength", Range(0, 8)) = 2.5
        _Reflect ("Sky reflection", Range(0, 1)) = 0.7
        _Wrap ("Light wrap", Range(0, 1)) = 0.35
        _Emission ("Own light", Range(0, 8)) = 0
        _Crust ("Cooling crust", Range(0, 1)) = 0
        [HDR] _HotColor ("Glow it starts with", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _HotColor;
                half _Gloss, _Glint, _Reflect, _Wrap, _Emission, _Crust;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half4 shAge : TEXCOORD3;        // rgb: sky light, a: age
                float seed : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.shAge = half4(max(SampleSH(o.normalWS), 0.0), saturate(input.uvAgeSeed.z));
                o.seed = input.uvAgeSeed.w;
                return o;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash3(cell), Hash3(cell + float3(1, 0, 0)), f.x), lerp(Hash3(cell + float3(0, 1, 0)), Hash3(cell + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash3(cell + float3(0, 0, 1)), Hash3(cell + float3(1, 0, 1)), f.x), lerp(Hash3(cell + float3(0, 1, 1)), Hash3(cell + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                half3 albedo = i.color.rgb * _BaseColor.rgb;

                half skin = 0.0;
                if (_Crust > 0.001)
                {
                    float plates = Noise3(n * 3.1 + i.seed * 17.0) * 0.65 + Noise3(n * 7.3 + i.seed * 5.0) * 0.35;
                    skin = smoothstep(0.0, 0.18, i.shAge.a * 1.35 * _Crust + 0.12 - plates * 0.9);
                }

                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half3 sunLight = sun.color * sun.shadowAttenuation;
                half lambert = saturate((dot(n, sun.direction) + _Wrap) / (1.0 + _Wrap));
                half3 light = i.shAge.rgb + sunLight * lambert;

                half gloss = _Gloss * (1.0 - skin);
                float3 halfway = normalize(sun.direction + view);
                half3 spec = sunLight * pow(saturate(dot(n, halfway)), lerp(8.0, 260.0, gloss)) * _Glint * gloss;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lamps = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lamps)
                        Light lamp = GetAdditionalLight(lightIndex, positionWS);
                        light += lamp.color * (lamp.distanceAttenuation * saturate((dot(n, lamp.direction) + _Wrap) / (1.0 + _Wrap)));
                    LIGHT_LOOP_END
                #endif

                half3 crusted = lerp(albedo, half3(0.045, 0.035, 0.03), skin);
                half3 rgb = crusted * light + spec;

                half fresnel = pow(1.0 - saturate(dot(n, view)), 4.0);
                half mirror = lerp(0.04, 1.0, fresnel) * _Reflect * (1.0 - skin);
                half3 sky = GlossyEnvironmentReflection(reflect(-view, n), positionWS, half(1.0 - gloss), half(1.0), GetNormalizedScreenSpaceUV(i.positionCS));
                rgb = rgb * (1.0 - mirror * 0.6) + sky * mirror;

                // brightest face-on, gone under the crust
                rgb += albedo * _Emission * (1.0 - skin) * (0.55 + 0.45 * saturate(dot(n, view)));

                half cooling = 1.0 - i.shAge.a;
                cooling *= cooling;
                rgb += _HotColor.rgb * cooling * cooling * (0.3 + 0.7 * fresnel);

                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // same material buffer as the forward pass, so the SRP Batcher takes every pass
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _HotColor;
                half _Gloss, _Glint, _Reflect, _Wrap, _Emission, _Crust;
            CBUFFER_END
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // same material buffer as the forward pass, so the SRP Batcher takes every pass
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _HotColor;
                half _Gloss, _Glint, _Reflect, _Wrap, _Emission, _Crust;
            CBUFFER_END
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
