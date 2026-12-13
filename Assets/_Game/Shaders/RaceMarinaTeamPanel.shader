// Marina Gecesi's team panels (each pit bay's livery colour, on its garage front and its painted box): glossy painted
// composite panels with fine dark seams on the upright faces, each panel a shade apart and bowed a little so they catch the
// floodlights one by one, orange-peel in the clear coat, grime and dull patches. Laid by the world, so it holds on the
// static-batched garages. One shader for all the team colours: only _BaseColor differs.
Shader "CarParty/Race Marina Team Panel"
{
    Properties
    {
        [MainColor] _BaseColor ("Team colour", Color) = (0.1, 0.2, 0.6, 1)
        _Smoothness ("Clear coat smoothness", Range(0, 1)) = 0.78
        _Metallic ("Metallic", Range(0, 1)) = 0.2
        _PanelSize ("Panel (m, across and up)", Vector) = (1.5, 1.2, 0, 0)
        _Seams ("Seams", Range(0, 1)) = 1
        _Bow ("Panel bow", Range(0, 0.2)) = 0.05
        _Dirt ("Grime", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _PanelSize;
            float _Smoothness, _Metallic, _Seams, _Bow, _Dirt;
        CBUFFER_END

        #include "RaceMarinaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(MarinaVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 flat = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float fp = MarinaFootprint(p);

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float upright = saturate(1.0 - abs(flat.y) * 1.6);
                // across the face and up it on a wall; on the ground the two level directions
                float2 q = float2(dot(p, tu), dot(p, tv));
                float2 size = max(_PanelSize.xy, 0.1);
                float2 cell = q / size;
                float2 toSeam = (0.5 - abs(frac(cell) - 0.5)) * size;
                float seam = max(MarinaLine(toSeam.x, 0.008, fp), MarinaLine(toSeam.y, 0.008, fp)) * upright * _Seams;

                float2 id = floor(cell);
                float3 albedo = _BaseColor.rgb * (1.0 + (MapHash21(id + 3.7) - 0.5) * 0.1 * upright);
                float smoothness = _Smoothness;

                // each panel bowed a little, orange peel in the coat
                float2 bow = (frac(cell) - 0.5) * 2.0 * _Bow * upright * MarinaKeep(fp, min(size.x, size.y) * 0.5);
                float2 peelAt = q * 40.0;
                float p0 = MapNoise(peelAt);
                float2 peel = float2(MapNoise(peelAt + float2(0.2, 0.0)) - p0, MapNoise(peelAt + float2(0.0, 0.2)) - p0) * 0.08 * MarinaKeep(fp, 0.02);
                float3 n = MarinaTilt(flat, tu, tv, bow + peel);

                // grime: fingerprints and road dust, dulling the coat; heavier on the ground and low down
                float dirt = smoothstep(0.5, 0.85, MapFbm(p.xz * 0.45 + p.y * 0.35 + 5.1)) * _Dirt;
                dirt = saturate(dirt + (1.0 - upright) * _Dirt * 0.4 * MapFbm(p.xz * 1.3));
                albedo *= 1.0 - 0.3 * dirt;
                smoothness = lerp(smoothness, 0.3, dirt);

                albedo *= 1.0 - 0.7 * seam;
                smoothness = lerp(smoothness, 0.2, seam);

                half3 colour = MarinaLit(input, n, v, (half3)albedo, (half)_Metallic, (half)saturate(smoothness), (half)(1.0 - 0.5 * seam), (half3)0);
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
