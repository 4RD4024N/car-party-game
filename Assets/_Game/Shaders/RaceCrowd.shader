// the grandstands' fans (TrackGen's CurvedStandBuilder): one card a fan, turned to the camera about the upright, drawn from one
// sheet of modelled people (ArtSource/TrackKit/make_crowd.py). Every fan has a person, a shirt, a skin and a hair colour and a
// beat of their own; now and then one jumps to the cheering picture of the same person. UV0: metres from the fan's middle and up
// from the feet; UV1.x: which of the five shirts, UV1.y: whole part 0 sits, 1 stands, fraction the fan's own number
Shader "CarParty/Race Crowd"
{
    Properties
    {
        _ColorA ("Clothes A", Color) = (0.8, 0.12, 0.12, 1)
        _ColorB ("Clothes B", Color) = (0.92, 0.92, 0.92, 1)
        _ColorC ("Clothes C", Color) = (0.12, 0.25, 0.65, 1)
        _ColorD ("Clothes D", Color) = (0.95, 0.72, 0.1, 1)
        _ColorE ("Clothes E", Color) = (0.12, 0.12, 0.13, 1)
        _Skin ("Skin", Color) = (0.78, 0.58, 0.44, 1)
        [NoScaleOffset] _People ("People (R shade, G skin, B hair and trousers, GB white)", 2D) = "white" {}
        _Cheer ("Share of them cheering", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB, _ColorC, _ColorD, _ColorE, _Skin;
            float _Cheer;
        CBUFFER_END
        TEXTURE2D(_People); SAMPLER(sampler_People);

        #define RACE_HARD
        #include "RaceShared.hlsl"

        struct Fan
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float3 uvFog : TEXCOORD2;
            nointerpolation half3 shirt : TEXCOORD3;
            nointerpolation half3 skin : TEXCOORD4;
            nointerpolation half3 second : TEXCOORD5;
        };

        float _CrowdRoused;     // set by Modes.PitchCrowd: 1 as a goal goes in, 0 wherever nobody is playing football

        Fan CrowdVert(RaceAttributes input)
        {
            Fan o;
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
            float3 n = TransformObjectToWorldNormal(input.normalOS);
            float3 level = normalize(float3(n.x, 0.0, n.z) + float3(1e-5, 0.0, 0.0));
            float3 middle = p - cross(float3(0, 1, 0), level) * input.uv.x;
            float key = frac(input.uv2.y), stands = floor(input.uv2.y + 1e-3);

            // each has a beat; a wave of cheering wanders along the stand, some never stop
            float beat = _Time.y * lerp(1.6, 2.6, frac(key * 7.1)) + key * 40.0;
            float mood = MapNoise(float2(dot(middle.xz, float2(0.043, 0.057)) + _Time.y * 0.22, key * 3.0));
            float cheer = step(1.0 - lerp(_Cheer, 1.0, _CrowdRoused * 0.75), mood * 0.7 + frac(key * 13.7) * 0.45);
            middle.y += cheer * (0.04 + 0.05 * stands) * (1.0 + 2.6 * _CrowdRoused) * abs(sin(beat * 3.0));

            // who keeps still needs less of the card: arms, flags and foam hands only come with the cheering
            float2 at = input.uv.xy;
            float foot = middle.y - at.y;
            at *= lerp(stands > 0.5 ? float2(0.92, 0.94) : float2(0.75, 0.86), 1.0, cheer);
            middle.y = foot + at.y;

            float3 to = _WorldSpaceCameraPos - middle;
            to = normalize(float3(to.x, 0.0, to.z) + level * 1e-3);
            // nobody looks away over the wall behind them: at most square to the row
            float3 side = cross(float3(0, 1, 0), to);
            float mirror = frac(key * 29.3) > 0.5 ? 1.0 : -1.0;
            float sway = sin(beat) * lerp(0.01, 0.05, cheer) * at.y;
            o.positionWS = middle + side * (at.x + sway);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = normalize(lerp(to, level, 0.5) + float3(0, 0.55, 0) + side * at.x * 0.5);

            float who = floor(frac(key * 53.9) * 8.0);
            float row = stands * 2.0 + cheer;
            // a hair inside the cell, so no mip shows the neighbour
            float2 cell = float2(clamp(at.x * mirror / 1.1, -0.485, 0.485) + 0.5, at.y / 2.2);
            o.uvFog = float3((who + cell.x) / 8.0, (3.0 - row + cell.y) / 4.0, ComputeFogFactor(o.positionCS.z));

            float pick = round(input.uv2.x);
            half3 shirt = pick < 0.5 ? _ColorA.rgb : pick < 1.5 ? _ColorB.rgb : pick < 2.5 ? _ColorC.rgb : pick < 3.5 ? _ColorD.rgb : _ColorE.rgb;
            o.shirt = shirt * lerp(0.82, 1.12, frac(key * 17.3));
            float tan = frac(key * 23.1);
            o.skin = lerp(_Skin.rgb * 1.18, _Skin.rgb * half3(0.42, 0.34, 0.3), tan * tan);
            float hue = frac(key * 37.7);
            o.second = hue < 0.45 ? half3(0.045, 0.04, 0.05) : hue < 0.7 ? half3(0.07, 0.1, 0.19) : hue < 0.88 ? half3(0.16, 0.085, 0.045) : half3(0.4, 0.27, 0.1);
            return o;
        }

        half4 CrowdCut(Fan input)
        {
            half4 t = SAMPLE_TEXTURE2D(_People, sampler_People, input.uvFog.xy);
            // sharpened to a pixel's width, so arms neither thin out nor sparkle far off
            clip((t.a - 0.45) / max(fwidth(t.a), 0.001) + 0.5);
            return t;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CrowdVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(Fan input) : SV_Target
            {
                half4 t = CrowdCut(input);
                half3 albedo = input.shirt * (1 - t.g) * (1 - t.b) + input.skin * t.g * (1 - t.b) + input.second * t.b * (1 - t.g) + 0.78 * t.g * t.b;
                albedo *= 0.38 + 0.72 * t.r;
                return half4(RaceLit(input.positionWS, input.positionCS, input.uvFog.z, normalize(input.normalWS), albedo, 0, 0.1, 1), 1);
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
            #pragma target 3.5
            #pragma vertex CrowdVert
            #pragma fragment Frag

            half Frag(Fan input) : SV_Target
            {
                CrowdCut(input);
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
            #pragma target 3.5
            #pragma vertex CrowdVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(Fan input) : SV_Target
            {
                CrowdCut(input);
                float3 n = normalize(input.normalWS);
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
