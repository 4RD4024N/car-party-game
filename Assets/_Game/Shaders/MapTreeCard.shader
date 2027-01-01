// a tree from afar: one picture of it (TrackGen's TreeLook) on a card that turns to the camera about the trunk's foot, so a
// leaning trunk stays one trunk from every side. In the shadow pass it turns to the sun instead. Lit as a crown is: from
// above and from where it is looked at, not in its own shade
Shader "CarParty/Map Tree Card"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.4
        _Backlight ("Light through the leaves", Range(0, 1)) = 0.3
        _Depth ("Crown's reach towards the sun (m)", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Cutoff, _Backlight, _Depth;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        #define RACE_HARD
        #include "RaceShared.hlsl"

        struct CardAttributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct CardVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 facing : TEXCOORD1;
            float3 uvFog : TEXCOORD2;
        };

        CardVaryings Turned(CardAttributes input, float3 towards)
        {
            CardVaryings o;
            float4x4 m = GetObjectToWorldMatrix();
            float3 foot = m._m03_m13_m23;
            float3 to = normalize(float3(towards.x, 0.0, towards.z) + float3(1e-4, 0.0, 0.0));
            // every other tree mirrored, or a grove would lean one way
            float3 across = cross(float3(0, 1, 0), to) * (MapHash21(floor(foot.xz * 3.0)) < 0.5 ? -1.0 : 1.0);
            o.positionWS = foot + across * input.positionOS.x * length(m._m00_m10_m20) + float3(0, 1, 0) * input.positionOS.y * length(m._m01_m11_m21);
            o.facing = to;
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
            return o;
        }

        CardVaryings CardVert(CardAttributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            return Turned(input, _WorldSpaceCameraPos - GetObjectToWorldMatrix()._m03_m13_m23);
        }

        half4 Picture(float2 uv)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
            clip(c.a - _Cutoff);
            return c;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CardVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            half4 Frag(CardVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                half3 albedo = Picture(input.uvFog.xy).rgb * _BaseColor.rgb;
                float3 sun = _MainLightPosition.xyz;
                float3 n = normalize(float3(0, 1, 0) + input.facing * 1.7);
                // shaded by what stands between it and the sun, not by its own card
                float3 p = input.positionWS + sun * _Depth;
                half3 colour = RaceLit(p, input.positionCS, 0, n, albedo, 0, 0.1, 1);
                half through = saturate(dot(-input.facing, sun)) * MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                colour += albedo * _MainLightColor.rgb * through * _Backlight;
                return half4(MixFog(colour, input.uvFog.z), 1);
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            float3 _LightDirection;

            CardVaryings Vert(CardAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                CardVaryings o = Turned(input, _LightDirection);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.facing, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }

            half4 Frag(CardVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                Picture(input.uvFog.xy);
                return 0;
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
            #pragma vertex CardVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half Frag(CardVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                Picture(input.uvFog.xy);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CardVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(CardVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                Picture(input.uvFog.xy);
                float3 n = input.facing;
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
