// the countryside race tracks' road (Map_Race_Meadow, Valley, Summit): aggregate grain, old and newer asphalt in big drifts,
// a rubbered racing line wandering across the road with tyre streaks along it, dust and loose bits off line at the edges,
// rectangular repair patches with sealed seams, and tar-sealed cracks. With Paint on it is the paint laid on that asphalt
// (edge lines, painted run-off): the same road showing through where it has chipped, rubbered where cars cross it.
// UV0 is the track's metres (x across from the middle, y along); UV1.x runs 0..1 across the road. Everything finer than
// a pixel fades to its average, so the road does not shimmer far off.
Shader "CarParty/Race Asphalt"
{
    Properties
    {
        _Color ("Asphalt", Color) = (0.13, 0.13, 0.135, 1)
        _ColorAged ("Asphalt aged", Color) = (0.25, 0.245, 0.24, 1)
        _Aged ("Aged drifts", Range(0, 1)) = 0.5
        _Grain ("Aggregate grain", Range(0, 1)) = 0.6
        _Rubber ("Racing line rubber", Range(0, 1)) = 0.6
        _Streaks ("Tyre streaks", Range(0, 1)) = 0.6
        _Dust ("Dust off line", Range(0, 1)) = 0.4
        _DustColor ("Dust", Color) = (0.42, 0.38, 0.32, 1)
        _Patches ("Repair patches", Range(0, 1)) = 0.3
        _PatchColor ("Patch asphalt", Color) = (0.085, 0.085, 0.09, 1)
        _Cracks ("Sealed cracks", Range(0, 1)) = 0.4
        _Smoothness ("Smoothness", Range(0, 1)) = 0.22
        [ToggleUI] _Paint ("Paint (lines, run-off)", Float) = 0
        _PaintColor ("Paint", Color) = (0.86, 0.86, 0.84, 1)
        _Chips ("Paint chipped", Range(0, 1)) = 0.3
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color, _ColorAged, _DustColor, _PatchColor, _PaintColor;
            float _Aged, _Grain, _Rubber, _Streaks, _Dust, _Patches, _Cracks, _Smoothness, _Paint, _Chips, _DetailFar;
        CBUFFER_END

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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog

            float AggregateHeight(float2 w, float fine)
            {
                return lerp(0.5, MapNoise(w * 15.0), fine) * 0.7 + MapNoise(w * 3.1 + 7.7) * 0.3;
            }

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float across = input.uv.x;          // metres from the middle
                float along = input.uv.y;           // metres along the lap
                float side = input.uv.z;            // 0..1 across the road (beyond it on painted bands outside)

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.07) * near;     // stones
                float small = RaceKeep(fp, 0.3) * near;     // streaks, seams, cracks
                float mid = RaceKeep(fp, 1.5);              // patch edges, mottling

                // asphalt: newer and older laid in long drifts, mottled, the stones in it
                float drift = MapFbm(float2(along * 0.012, across * 0.05) + w * 0.01 + 3.1);
                float3 albedo = lerp(_Color.rgb, _ColorAged.rgb, saturate(drift * 1.4 - 0.35) * _Aged);
                float mottle = lerp(0.5, MapNoise(w * 0.9 + 2.3), mid);
                float stone = lerp(0.5, MapNoise(w * 15.0), fine);
                float pale = smoothstep(0.7, 0.85, MapNoise(w * 15.0 + 31.0)) * fine;
                albedo *= (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.4 * _Grain);
                albedo = lerp(albedo, _ColorAged.rgb * 1.5, pale * 0.35 * _Grain);

                // repair patches: one chance in every 16 m, a box across part of the road, a darker sealed seam round it
                float cellLen = 16.0;
                float cell = floor(along / cellLen);
                float2 h = MapHash22(float2(cell, 3.7));
                float h2 = MapHash21(float2(cell, 9.1));
                float has = step(h2, _Patches * 0.6);
                float lo = h.x * 0.6, hi = lo + 0.2 + h.y * 0.35;
                float start = cell * cellLen + 2.0 + h.y * 5.0, stop = start + 2.5 + h.x * 7.0;
                float sideW = max(fwidth(side), 1e-5);
                float alongW = max(fwidth(along), 1e-4);
                float repair = has * RaceBox(side, lo, hi, sideW) * RaceBox(along, start, stop, alongW);
                float inner = has * RaceBox(side, lo + 0.006, hi - 0.006, sideW) * RaceBox(along, start + 0.06, stop - 0.06, alongW);
                float seam = saturate(repair - inner) * small;
                albedo = lerp(albedo, _PatchColor.rgb * (0.9 + 0.2 * mottle) * (1.0 + (stone - 0.5) * 0.25), inner);

                // cracks, sealed with tar where the road is oldest
                float crackZone = smoothstep(0.5, 0.7, MapFbm(w * 0.03 + 17.0)) * _Cracks * (1.0 - inner);
                float crack = (1.0 - smoothstep(0.0, 0.035, MapCrack(w * 0.4 + 5.0))) * crackZone * small;

                // the racing line wanders across the road lo corner to corner; rubber on it, two wheel tracks darker
                float lineAt = 0.5 + (MapNoise(float2(along * 0.012, 1.7)) - 0.5) * 0.75 + (MapNoise(float2(along * 0.045, 4.3)) - 0.5) * 0.12;
                float d = side - lineAt;
                float onLine = exp(-d * d * 30.0);
                float wk = (abs(d) - 0.085) * 26.0;
                float wheels = exp(-wk * wk);
                float brake = 0.6 + 0.8 * MapFbm(float2(along * 0.02, 8.0));
                float rubber = saturate((onLine * 0.55 + wheels * 0.45) * brake) * _Rubber;
                float streak = MapNoise(float2(across * 7.0, along * 0.05)) * MapNoise(float2(across * 2.3 + 4.0, along * 0.11));
                streak = lerp(0.22, smoothstep(0.25, 0.6, streak), small) * _Streaks * (0.4 + 0.6 * onLine);
                albedo *= 1.0 - 0.45 * rubber - 0.25 * streak;

                // off the line: dust towards the edges, and loose rubber bits (marbles) just outside the line
                float edge = min(side, 1.0 - side);
                float dusty = smoothstep(0.14, 0.0, edge) * (0.5 + 0.5 * MapNoise(w * 0.5)) * (1.0 - onLine) * _Dust;
                albedo = lerp(albedo, _DustColor.rgb, dusty * 0.6);
                float mk = (abs(d) - 0.2) * 9.0;
                float marbleZone = exp(-mk * mk) * (1.0 - _Paint);
                float marble = lerp(0.12, step(0.8, MapNoise(w * 22.0)), fine) * marbleZone * _Rubber;
                albedo *= 1.0 - 0.5 * marble;

                float smoothness = _Smoothness * (0.85 + 0.3 * mottle) + 0.1 * rubber - 0.12 * dusty;

                // paint on top: chipped to the asphalt in flakes, scuffed by tyres, dirtied at its edges
                if (_Paint > 0.5)
                {
                    float flake = MapNoise(w * 5.0 + 11.0) * 0.6 + MapNoise(w * 17.0) * 0.4;
                    float worn = _Chips * (0.6 + 0.8 * MapFbm(w * 0.12 + 2.0));
                    float chip = smoothstep(worn - 0.04, worn + 0.04, 1.0 - flake);
                    chip = lerp(1.0 - saturate(worn * 0.45), chip, small);
                    float3 paint = _PaintColor.rgb * (0.92 + 0.16 * mottle) * (1.0 + (stone - 0.5) * 0.15);
                    paint *= 1.0 - 0.35 * rubber - 0.2 * streak;
                    paint = lerp(paint, _DustColor.rgb * 1.2, dusty * 0.3);
                    albedo = lerp(albedo, paint, chip);
                    smoothness = lerp(smoothness, 0.42 - 0.1 * rubber, chip);
                    crack *= 0.5;
                }

                albedo = lerp(albedo, _PatchColor.rgb * 0.55, max(seam, crack));
                smoothness = lerp(smoothness, 0.55, max(seam, crack));

                // stones stand proud of the binder a little
                float3 tu, tv;
                RaceTangents(n, tu, tv);
                const float stride = 0.02;
                float h0 = AggregateHeight(w, fine);
                float hu = AggregateHeight(w + tu.xz * stride, fine);
                float hv = AggregateHeight(w + tv.xz * stride, fine);
                n = RaceBend(n, tu, tv, h0, hu, hv, stride, 0.02 * _Grain * fine);

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)saturate(smoothness), 1);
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

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
