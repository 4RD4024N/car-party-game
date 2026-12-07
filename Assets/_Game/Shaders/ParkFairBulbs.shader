// the fairground's bulbs (Map_Park_Fair): Map Glow's palette colour with its own light, the light running in a wave by time alone, so every machine
// sees a chase without anything sent. The wave goes out from _Centre (strings off the mast, a wheel's spokes) and round _Axis (a wheel's rim, a canopy's edge,
// the fence): _Radial waves a metre, _Swirl waves a turn. Bulbs out of the wave keep _Dim of their light; each twinkles a little on its own.
Shader "CarParty/ParkFair Bulbs"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Float) = 3
        _Rich ("Colour deepening", Range(0, 1)) = 0.3
        _Dim ("Light left out of the wave", Range(0, 1)) = 0.14
        _Centre ("Wave's middle (world)", Vector) = (0, 0, 0, 0)
        _Axis ("Turn axis (world)", Vector) = (0, 1, 0, 0)
        _Radial ("Waves a metre out", Float) = 0.12
        _Swirl ("Waves a turn round", Float) = 0
        _Speed ("Waves a second", Float) = 0.5
        _Duty ("Lit share of a wave", Range(0.05, 0.9)) = 0.5
        _Twinkle ("Twinkle", Range(0, 1)) = 0.2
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
            float4 _Centre, _Axis;
            float _Glow, _Rich, _Dim, _Radial, _Swirl, _Speed, _Duty, _Twinkle, _FarBoost, _FarDistance, _FogPierce;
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

                // where the bulb is in the wave: metres out from the middle, and how far round the axis
                float3 rel = p - _Centre.xyz;
                float3 axis = normalize(_Axis.xyz + float3(0, 1e-5, 0));
                float3 across = abs(axis.y) < 0.9 ? normalize(cross(axis, float3(0, 1, 0))) : float3(1, 0, 0);
                float3 other = cross(axis, across);
                float turn = atan2(dot(rel, other), dot(rel, across) + 1e-5) / 6.2831853;
                float wave = frac(length(rel) * _Radial + turn * _Swirl - _Time.y * _Speed);
                float on = smoothstep(0.0, 0.08, wave) * (1.0 - smoothstep(_Duty, _Duty + 0.08, wave));

                // bulbs half a metre apart twinkle apart
                float phase = MapHash21(floor(p.xz * 1.5) + floor(p.y * 1.5) * 7.3) * 40;
                float twinkle = 1 + _Twinkle * sin(_Time.y * 5 + phase);
                float far = 1 + _FarBoost * saturate(distance(p, _WorldSpaceCameraPos) / max(_FarDistance, 1));
                half3 own = lerp(albedo, albedo * albedo * 1.35, _Rich) * (_Glow * lerp(_Dim, 1.0, on) * twinkle * far);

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
