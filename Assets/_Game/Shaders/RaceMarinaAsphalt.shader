// Marina Gecesi's road and pit lane after an evening shower, under the floodlights: dark asphalt with pale stones, laid in
// sections with sealed joints, repair patches with tar rims, tar-sealed cracks, the racing line rubbered in and darker where
// cars brake, and pools of standing water (more at the crowned road's edges, fewer on the line) that mirror the floodlights.
// UV0 is the road's (metres across from the centre, metres along), UV1.x 0..1 across the asphalt. Fine detail settles to its
// average as it gets smaller than a few pixels, so the long straights do not shimmer.
Shader "CarParty/Race Marina Asphalt"
{
    Properties
    {
        [MainColor] _BaseColor ("Asphalt", Color) = (0.27, 0.27, 0.28, 1)
        _Smoothness ("Dry smoothness", Range(0, 1)) = 0.3
        _Stones ("Pale stones", Range(0, 1)) = 0.6
        _Bump ("Grain relief", Range(0, 1)) = 0.5
        _SectionLength ("Resurfaced section (m)", Float) = 120
        _SectionTone ("Tone from section to section", Range(0, 0.3)) = 0.1
        _Patches ("Repair patches", Range(0, 1)) = 0.3
        _PatchTone ("Patch darkness", Range(0.4, 1.2)) = 0.72
        _Cracks ("Sealed cracks", Range(0, 1)) = 0.6
        _TarColor ("Tar seal", Color) = (0.08, 0.08, 0.085, 1)
        _RubberColor ("Rubber", Color) = (0.1, 0.1, 0.105, 1)
        _Rubber ("Rubbered-in line", Range(0, 1)) = 0.6
        _RubberWidth ("Line width (of the road)", Range(0.05, 0.6)) = 0.2
        _Wet ("Standing water", Range(0, 1)) = 0.5
        _PuddleSize ("Pool size (m)", Float) = 7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _TarColor, _RubberColor;
            float _Smoothness, _Stones, _Bump, _SectionLength, _SectionTone, _Patches, _PatchTone, _Cracks;
            float _Rubber, _RubberWidth, _Wet, _PuddleSize;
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
                float2 m = input.uv.xy;
                float across = input.uv.z;
                float fp = MarinaFootprint(p);

                float2 grain;
                float3 albedo = MarinaAsphalt(m, _BaseColor.rgb, fp, _Stones, grain);
                float smoothness = _Smoothness;

                // laid in sections across the whole width, each a little darker or paler, the joints skewed and sealed
                float section = (m.y + m.x * 0.18) / max(_SectionLength, 1.0);
                albedo *= 1.0 + (MapHash21(float2(floor(section), 5.3)) - 0.5) * 2.0 * _SectionTone;
                float tar = MarinaLine((0.5 - abs(frac(section) - 0.5)) * _SectionLength, 0.05, fp);

                // a repair patch in some 16 m cells: a darker rectangle of newer asphalt with a sealed rim
                const float cellLength = 16.0;
                float cell = floor(m.y / cellLength);
                float2 h = MapHash22(float2(cell, 17.7));
                float on = step(MapHash21(float2(cell, 41.2)), _Patches);
                float from = (cell + 0.08 + h.x * 0.4) * cellLength, span = (0.18 + 0.32 * h.y) * cellLength;
                float2 box = abs(float2(m.x - (h.y - 0.5) * 8.0, m.y - from - span * 0.5)) - float2(0.9 + h.x * 1.8, span * 0.5);
                float sd = length(max(box, 0.0)) + min(max(box.x, box.y), 0.0);
                float patch = on * (1.0 - smoothstep(-fp * 0.5, fp * 0.5, sd));
                tar = max(tar, on * MarinaLine(sd, 0.045, fp));
                albedo = lerp(albedo, albedo * _PatchTone * (1.0 - 0.25 * _Stones), patch);
                smoothness += 0.05 * patch;

                // tar-sealed cracks wandering over the older stretches
                float zone = smoothstep(0.52, 0.66, MapFbm(float2(m.x * 0.05, m.y * 0.012) + 2.0)) * _Cracks;
                [branch] if (zone > 0.001)
                {
                    float2 q = float2(m.x * 0.4, m.y * 0.15) + (float2(MapNoise(m * 0.7), MapNoise(m * 0.7 + 9.2)) - 0.5) * 0.35;
                    tar = max(tar, zone * MarinaLine(MapCrack(q + 7.0) * 3.5, 0.03, fp) * (1.0 - patch));
                }
                albedo = lerp(albedo, _TarColor.rgb, tar * 0.85);
                smoothness = lerp(smoothness, 0.72, tar);

                // the line rubbered in: wandering across the road, streaked along it, heavier in the braking zones
                float lineAt = 0.5 + (MapNoise(float2(m.y / 70.0, 3.3)) - 0.5) * 0.75;
                float offLine = (across - lineAt) / max(_RubberWidth, 0.02);
                float onLine = exp(-offLine * offLine);
                float streak = lerp(0.5, MapNoise(float2(m.x * 2.2, m.y * 0.05)), MarinaKeep(fp, 0.45));
                float braking = smoothstep(0.5, 0.8, MapNoise(float2(m.y / 45.0, 9.1))) * smoothstep(0.05, 0.25, min(across, 1.0 - across));
                float rubber = saturate(onLine * (0.5 + 0.7 * streak) + braking * streak * 0.6) * _Rubber;
                albedo = lerp(albedo, _RubberColor.rgb * (0.8 + 0.4 * streak), rubber * 0.7);
                smoothness = lerp(smoothness, smoothness + 0.12, rubber);

                float3 tu, tv;
                MarinaTangents(flat, tu, tv);
                float3 n = MarinaTilt(flat, tu, tv, grain * _Bump * (1.0 - 0.6 * rubber));

                // standing water: the crowned road drains to its edges, the cars have dried the line, an old patch has sunk a little
                float drains = smoothstep(0.3, 0.5, abs(across - 0.5));
                float damp;
                float pool = MarinaPuddle(p.xz, saturate(_Wet + drains * 0.25 - rubber * 0.35), _PuddleSize, fp, damp);
                pool = max(pool, patch * smoothstep(0.6, 0.66, MapNoise(m * 0.45 + h * 17.0)) * _Wet);
                MarinaWetten(albedo, smoothness, n, flat, pool, damp, 1.0);

                half3 colour = MarinaLit(input, n, v, (half3)albedo, 0, (half)saturate(smoothness), 1, (half3)0);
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
