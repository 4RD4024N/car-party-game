// lit windows, lamps, embers and flames of the modelled maps: the palette's colour lit as ever, plus its own light, strong enough to bloom.
// The glow owes nothing to a material keyword (URP Lit's _EMISSION is dropped from a material whose GI flags say "none"), grows a little with distance so a far
// window still reads, comes through the map's haze, and can flicker (fires, candle-lit panes): lamps close together flicker together.
Shader "CarParty/Map Glow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Float) = 2
        _Rich ("Colour deepening", Range(0, 1)) = 0.3
        _Flicker ("Flicker", Range(0, 1)) = 0
        _FlickerSpeed ("Flicker speed", Float) = 7
        _FarBoost ("Brighter far off", Range(0, 3)) = 0.8
        _FarDistance ("Far (m)", Float) = 90
        _FogPierce ("Comes through the haze", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Glow, _Rich, _Flicker, _FlickerSpeed, _FarBoost, _FarDistance, _FogPierce;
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
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half3 lit = albedo * (sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation) + SampleSH(n));

                // lamps within a few metres share a phase
                float phase = MapHash21(floor(p.xz / 3.5) + floor(p.y / 4) * 7.3) * 40;
                float t = _Time.y * _FlickerSpeed;
                float flicker = 1 + _Flicker * (0.5 * sin(t + phase) + 0.3 * sin(t * 1.83 + phase * 1.7) + 0.2 * sin(t * 3.17 + phase * 2.3));
                float far = 1 + _FarBoost * saturate(distance(p, _WorldSpaceCameraPos) / max(_FarDistance, 1));
                half3 own = lerp(albedo, albedo * albedo * 1.35, _Rich) * (_Glow * flicker * far);

                half3 colour = lit + own;
                float clear = lerp(ComputeFogIntensity(input.uvFog.z), 1, _FogPierce);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    colour = lerp(unity_FogColor.rgb, colour, clear);
                #endif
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
