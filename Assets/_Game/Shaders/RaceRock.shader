// scattered rocks of the track generator (Biomes/Rocks, instanced as terrain trees): own colour and normal maps,
// a shade per stone, moss on upward faces and lichen from world position so neighbours agree; detail fades far off
Shader "CarParty/Race Rock"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Variation ("Stone to stone shade", Range(0, 1)) = 0.35
        _Moss ("Moss on top", Range(0, 1)) = 0.35
        _MossColor ("Moss", Color) = (0.2, 0.28, 0.09, 1)
        _Lichen ("Lichen", Range(0, 1)) = 0.35
        _LichenColor ("Lichen colour", Color) = (0.62, 0.6, 0.44, 1)
        _DetailFar ("Fine detail gone by (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BumpMap_ST;
            half4 _BaseColor, _MossColor, _LichenColor;
            float _BumpScale, _Smoothness, _Variation, _Moss, _Lichen, _DetailFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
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
                float3 p = input.positionWS;
                float2 uv = input.uv.xy * _BaseMap_ST.xy + _BaseMap_ST.zw;
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;

                float3 geo = normalize(input.normalWS);
                float3 t = normalize(input.tangentWS.xyz - geo * dot(input.tangentWS.xyz, geo) + 1e-5);
                float3 b = cross(geo, t) * (input.tangentWS.w >= 0.0 ? 1.0 : -1.0);
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 n = normalize(TransformTangentToWorld(nTS, half3x3(t, b, geo)));

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float small = RaceKeep(fp, 0.2) * near;
                float mid = RaceKeep(fp, 1.0);

                float key = MapHash21(input.pivotFog.xz * 0.37 + input.pivotFog.y);
                albedo *= 1.0 + (key - 0.5) * _Variation;
                albedo = lerp(albedo, albedo * float3(1.04, 1.0, 0.94), step(0.6, MapHash21(input.pivotFog.zx + 3.1)) * _Variation);

                float3 bw = n * n;
                bw /= max(bw.x + bw.y + bw.z, 1e-4);
                float blot = MapNoise(p.zy * 2.3) * bw.x + MapNoise(p.xz * 2.3) * bw.y + MapNoise(p.xy * 2.3) * bw.z;
                float fineBlot = MapNoise(p.zy * 9.0) * bw.x + MapNoise(p.xz * 9.0) * bw.y + MapNoise(p.xy * 9.0) * bw.z;
                blot = blot * 0.75 + lerp(0.5, fineBlot, small) * 0.25;
                float moss = smoothstep(0.35, 0.75, n.y + (blot - 0.5) * 0.7) * _Moss;
                moss = lerp(moss * 0.8, smoothstep(0.3, 0.6, moss), mid);
                albedo = lerp(albedo, _MossColor.rgb * (0.75 + 0.5 * blot), moss);

                float spots = MapNoise(p.zy * 3.1 + 7.0) * bw.x + MapNoise(p.xz * 3.1 + 7.0) * bw.y + MapNoise(p.xy * 3.1 + 7.0) * bw.z;
                // a tint with no edge: sharp spots read as camouflage
                float lichen = smoothstep(0.5, 0.95, spots + (fineBlot - 0.5) * 0.25 * small) * (1.0 - moss) * _Lichen;
                lichen = lerp(lichen * 0.6, lichen, mid);
                albedo = lerp(albedo, lerp(albedo, _LichenColor.rgb, 0.45), lichen);

                float smoothness = _Smoothness * (1.0 - 0.6 * moss) * (1.0 - 0.3 * lichen);
                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)smoothness, (half)(1.0 - 0.15 * moss));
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
