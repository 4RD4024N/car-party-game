// the race's signs and road paint (checkpoint arches, the start's chequers and grid boxes; RaceGateKit builds the meshes): clean
// paint in the vertex colours, tinted by the material (the arch's lit face changes with whose turn it is). Vertex alpha is how
// much the face shines by itself, so a sign reads at night without a lamp or a haze round it.
Shader "CarParty/Race Gate"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Glow ("Own light (by vertex alpha)", Range(0, 3)) = 0.7
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Worn ("Worn away (lime strewn on earth)", Range(0, 1)) = 0
        _Lift ("Drawn over what lies under (depth offset)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Glow, _Smoothness, _Worn, _Lift;
        CBUFFER_END

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Offset [_Lift], [_Lift]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionFog : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 colour : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionFog.xyz = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionFog.xyz);
                o.positionFog.w = ComputeFogFactor(o.positionCS.z);
                o.colour = input.colour;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 w = input.positionFog.xz;
                if (_Worn > 0.001)
                {
                    // gone in patches where wheels crossed it, crumbling at what is left: soft specks, fewer towards the bare spots
                    float bare = MapFbm(w * 0.7 + 3.0), crumb = MapNoise(w * 11.0) * 0.6 + MapNoise(w * 27.0 + 5.0) * 0.4;
                    clip(crumb - _Worn * smoothstep(0.3, 0.75, bare) - _Worn * 0.28);
                }
                half3 albedo = input.colour.rgb * _BaseColor.rgb;
                half3 colour = RaceLit(input.positionFog.xyz, input.positionCS, input.positionFog.w, normalize(input.normalWS), albedo, 0, (half)_Smoothness, 1);
                colour += MixFog(albedo * input.colour.a * _Glow, input.positionFog.w) * step(0.01, input.colour.a);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Offset [_Lift], [_Lift]

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Offset [_Lift], [_Lift]

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
