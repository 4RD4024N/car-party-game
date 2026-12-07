// apron, taxiways and runway beyond the airport car park's fence, seen from far and low on a hot day: the palette's colour in poured slabs
// (joints, each slab a little its own tone, sun-bleached patches, rubber and oil in long smears), and over the far ground at a glancing look the
// heat's mirage: the surface gives way to the sky's light in bands that shimmer. Nobody drives on it. Built like Map Glow (same includes, same depth passes).
Shader "CarParty/Park Airport Tarmac"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _SlabSize ("Slab (m)", Float) = 7.5
        _JointWidth ("Joint (m)", Float) = 0.12
        _JointDark ("Joint darkness", Range(0, 1)) = 0.45
        _JointFade ("Joints gone by (m)", Float) = 260
        _SlabTone ("Tone from slab to slab", Range(0, 0.5)) = 0.14
        _Bleach ("Sun-bleached patches", Range(0, 1)) = 0.3
        _BleachColor ("Bleached", Color) = (0.8, 0.78, 0.72, 1)
        _Smear ("Rubber and oil smears", Range(0, 1)) = 0.3
        _MirageColor ("Mirage (the low sky)", Color) = (0.84, 0.9, 0.96, 1)
        _Mirage ("Mirage", Range(0, 1)) = 0.7
        _MirageStart ("Mirage from (m)", Float) = 110
        _MirageRange ("Full over (m)", Float) = 260
        _MirageGraze ("Glancing look it needs", Range(0.8, 1)) = 0.955
        _ShimmerSpeed ("Shimmer speed", Float) = 1.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _BleachColor, _MirageColor;
            float _SlabSize, _JointWidth, _JointDark, _JointFade, _SlabTone, _Bleach, _Smear;
            float _Mirage, _MirageStart, _MirageRange, _MirageGraze, _ShimmerSpeed;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 toEye = _WorldSpaceCameraPos - p;
                float far = length(toEye);
                float3 v = toEye / max(far, 1e-3);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                // slabs: a tone each, bleached patches over many of them, smears along one way, the joints between (gone far off, where they would crawl)
                float2 g = p.xz / max(_SlabSize, 0.5);
                albedo *= 1 + (MapHash21(floor(g)) - 0.5) * _SlabTone;
                albedo = lerp(albedo, _BleachColor.rgb, smoothstep(0.45, 0.85, MapFbm(p.xz * 0.021 + 7.3)) * _Bleach);
                albedo *= 1 - _Smear * smoothstep(0.55, 0.9, MapFbm(float2(p.x * 0.012, p.z * 0.16) + 2.9));
                float2 toJoint = (0.5 - abs(frac(g) - 0.5)) * _SlabSize;
                float joint = 1 - smoothstep(_JointWidth * 0.5, _JointWidth, min(toJoint.x, toJoint.y));
                albedo *= 1 - joint * _JointDark * saturate(1 - far / max(_JointFade, 1));

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half3 colour = albedo * (sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation) + SampleSH(n));

                // the mirage: far off and nearly edge on, in bands across the look that come and go
                float graze = 1 - saturate(dot(n, v));
                float3 across = normalize(cross(float3(0, 1, 0), v) + float3(1e-4, 0, 0));
                float shimmer = MapNoise(float2(dot(p, across) * 0.07, far * 0.035 - _Time.y * _ShimmerSpeed));
                float mirage = saturate((far - _MirageStart) / max(_MirageRange, 1)) * smoothstep(_MirageGraze, 1, graze + (shimmer - 0.5) * 0.02);
                colour = lerp(colour, _MirageColor.rgb, saturate(mirage * _Mirage * (0.65 + 0.35 * shimmer)));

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
    }
    FallBack Off
}
