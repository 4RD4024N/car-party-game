// the grandstands' fans from afar (TrackGen's CurvedStandBuilder): one card a fan, standing where the modelled one sat, in
// the same clothes; the benches come along in the same draw. UV0: metres from the fan's middle and up from the seat;
// UV1.x: which clothes (0..4), -1: a bench; UV1.y: shoulder height (m)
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
        _Seat ("Benches", Color) = (0.05, 0.48, 0.55, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB, _ColorC, _ColorD, _ColorE, _Skin, _Seat;
        CBUFFER_END

        #include "RaceShared.hlsl"

        // turned about the upright to the camera: coming up to a corner a stand is seen from its side, where a fixed card is
        // a line. As wide as the near model's box looks from there. Benches stay put
        RaceVaryings CrowdVert(RaceAttributes input)
        {
            RaceVaryings o = RaceVert(input);
            if (input.uv2.x < -0.5) return o;
            float3 level = normalize(float3(o.normalWS.x, 0.0, o.normalWS.z));
            float3 middle = o.positionWS - cross(float3(0, 1, 0), level) * input.uv.x;
            float3 to = _WorldSpaceCameraPos - middle;
            to = normalize(float3(to.x, 0.0, to.z) + level * 1e-3);
            float square = abs(dot(to, level)), aside = sqrt(saturate(1.0 - square * square));
            // forward by what it swung back, so the bench does not cut it
            o.positionWS = middle + cross(float3(0, 1, 0), to) * input.uv.x * (square + aside * 0.68) + to * 0.12 * aside;
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.pivotFog.w = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // a box of a body and a box of a head: what the near model is. 1: head
        float CrowdCut(float4 uv, float3 positionWS)
        {
            if (uv.z < -0.5) return 0.0;
            float head = step(uv.w + 0.01, uv.y);
            // narrower than a pixel the gap beside the head only sparkles
            clip(0.1 - abs(uv.x) * head + step(0.12, RaceFootprint(positionWS)));
            return head;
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                float head = CrowdCut(input.uv, input.positionWS);
                float pick = round(input.uv.z);
                half3 albedo = pick < -0.5 ? _Seat.rgb : pick < 0.5 ? _ColorA.rgb : pick < 1.5 ? _ColorB.rgb : pick < 2.5 ? _ColorC.rgb
                    : pick < 3.5 ? _ColorD.rgb : _ColorE.rgb;
                albedo = lerp(albedo, _Skin.rgb, head);
                float3 n = normalize(input.normalWS);
                return half4(RaceLit(input.positionWS, input.positionCS, input.pivotFog.w, n, albedo, 0, 0.15, 1), 1);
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            half Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                CrowdCut(input.uv, input.positionWS);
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 Frag(RaceVaryings input) : SV_Target
            {
                RACE_LOD_FADE(input.positionCS);
                CrowdCut(input.uv, input.positionWS);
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
