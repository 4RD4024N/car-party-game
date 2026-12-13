// the counter and the wall tiles of the Spleef map Giant Kitchen, read from the palette colour: pale grey is polished quartz with
// dark and bright flecks and a soft cloud (the counter) or matte grout (tiles, _Fleck 0), white and coloured glaze is glossy with the
// hand-made wobble of a tile (_Wave), cabinet paint is satin, near black is the dull kick board. Static scenery: patterns in the world.
Shader "CarParty/Spleef Kitchen Counter"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Fleck ("Stone flecks", Range(0, 1)) = 1
        _FleckScale ("Fleck grid (1/m)", Float) = 0.8
        _Polish ("Grey smoothness", Range(0, 1)) = 0.72
        _Glaze ("White smoothness", Range(0, 1)) = 0.85
        _Paint ("Colour smoothness", Range(0, 1)) = 0.45
        _Dark ("Dark smoothness", Range(0, 1)) = 0.25
        _Wave ("Glaze wobble", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Fleck, _FleckScale, _Polish, _Glaze, _Paint, _Dark, _Wave;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // round spots on a jittered grid, 1 inside one (share: how many cells hold one)
            float Specks(float2 uv, float share, float size, float salt)
            {
                float2 rnd = MapHash22(floor(uv) + salt);
                float2 to = frac(uv) - 0.5 - (rnd - 0.5) * 0.5;
                float r = size * lerp(0.6, 1.0, rnd.y);
                return step(rnd.x, share) * (1.0 - smoothstep(r * 0.6, r, length(to)));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                float hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                float sat = (hi - lo) / max(hi, 1e-3);
                float lum = dot(albedo, float3(0.2126, 0.7152, 0.0722));
                float neutral = 1.0 - smoothstep(0.1, 0.18, sat);
                float dark = 1.0 - smoothstep(0.05, 0.09, lum);
                float white = neutral * smoothstep(0.74, 0.8, lum);
                float grey = neutral * (1.0 - white) * (1.0 - dark);
                float colourful = saturate(1.0 - neutral - dark);

                // the face's plane in the world
                float3 tu, tv;
                SpleefTangents(n, tu, tv);
                float2 uv = float2(dot(p, tu), dot(p, tv));
                float detail = saturate(1.5 - length(fwidth(uv * _FleckScale)) * 3.0);

                // quartz: a soft cloud, dark grains and a few bright ones that catch the light
                float flecks = _Fleck * grey;
                float2 fq = uv * _FleckScale;
                float darkSpeck = Specks(fq, 0.45, 0.16, 3.1) * detail;
                float brightSpeck = Specks(fq * 0.7 + 11.0, 0.25, 0.13, 8.7) * detail;
                float cloud = MapFbm(uv * 0.015);
                albedo *= lerp(1.0, lerp(0.93, 1.05, cloud) * (1.0 - darkSpeck * 0.45) * (1.0 + brightSpeck * 0.3), flecks);

                // glaze wobble: the tile's reflections waver
                const float e = 0.6;
                float2 wq = uv * 0.07;
                float h0 = MapNoise(wq), hu = MapNoise(wq + float2(e * 0.07, 0.0)), hv = MapNoise(wq + float2(0.0, e * 0.07));
                n = SpleefBend(n, tu, tv, h0, hu, hv, e, _Wave * (white + colourful) * 3.0);

                float smoothness = grey * (_Polish + (cloud - 0.5) * 0.1 * _Fleck + brightSpeck * 0.15 * _Fleck)
                    + white * _Glaze + colourful * _Paint + dark * _Dark;
                half3 colour = SpleefLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), 1, 0);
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
