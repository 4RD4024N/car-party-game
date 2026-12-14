// the Space Station's deck cells (SpleefStationCell) and the bits laid on them (hazard strip, hatch, deck light): palette colour under
// URP lighting, the plates brushed along their grain (each plate its own way, each cell its own tone), polished where tyres run,
// rubber scuffs and grime between, edges worn bright. Painted bits chip down to the steel. Light comes up through the slots between
// the plates (the frame's top under them) and spills a little onto the plate edges, brighter round the cell's rim than across its
// middle, flowing slowly; a cell that sinks goes dark. All of it in the model's own frame, so it shakes and falls with the cell.
// The polish, grime, scuff, edge wear and chip knobs stay at 0 and the plates are not metallic (ART_DIRECTION: clean, metallic 0).
// _Half, _Pitch, _RecessBelow, _RestY and _LineColor are set by the map (SpleefMode.Map.SpaceStation.cs).
Shader "CarParty/Spleef Station Deck"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Metallic ("Plate metallic", Range(0, 1)) = 0
        _Smoothness ("Plate smoothness", Range(0, 1)) = 0.3
        _Brush ("Brushing", Range(0, 1)) = 0.6
        _Tone ("Tone from cell to cell", Range(0, 0.3)) = 0.07
        _Wear ("Tyre polish", Range(0, 1)) = 0
        _Grime ("Grime", Range(0, 1)) = 0
        _Scuff ("Rubber scuffs", Range(0, 1)) = 0
        _EdgeWear ("Worn plate edges", Range(0, 1)) = 0
        _Plates ("Cell plates (0 on the laid bits)", Range(0, 1)) = 1
        _Paint ("All paint (1 on the hazard strip)", Range(0, 1)) = 0
        _Chips ("Paint chipped off", Range(0, 1)) = 0
        _BareColor ("Steel under the paint", Color) = (0.56, 0.59, 0.62, 1)
        _Half ("Cell half width (m)", Float) = 3.96
        _Pitch ("Cell pitch (m)", Float) = 8
        _RecessBelow ("Slot floor below (m from middle)", Float) = 0.464
        _RestY ("Cell middle at rest (world y)", Float) = 0
        [HDR] _LineColor ("Under-floor light", Color) = (0.2, 0.95, 1, 1)
        _LineGlow ("Light in the slots", Float) = 0.9
        _Spill ("Spill onto the plates", Float) = 0.22
        _CrossGlow ("Middle cross vs rim", Range(0, 1)) = 0.45
        _Flow ("Flow (cycles/s)", Float) = 0.25
        _LensGlow ("Deck lamp lens glow", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _BareColor, _LineColor;
            float _Metallic, _Smoothness, _Brush, _Tone, _Wear, _Grime, _Scuff, _EdgeWear, _Plates, _Paint, _Chips;
            float _Half, _Pitch, _RecessBelow, _RestY, _LineGlow, _Spill, _CrossGlow, _Flow, _LensGlow;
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

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 l = SpleefLocal(input);
                float2 q = l.xz;
                float px = max(length(fwidth(q)) * 0.71, 1e-4);
                // far off (or a pixel too big for the detail) the plates go calm: fine terms fade to their average
                float far = max(smoothstep(0.03, 0.12, px), smoothstep(16.0, 28.0, distance(input.positionWS, GetCameraPositionWS())));
                float near = 1.0 - far;
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float hi = max(base.r, max(base.g, base.b));
                float lo = min(base.r, min(base.g, base.b));
                float sat = (hi - lo) / max(hi, 1e-3);

                // facing the model's own up, so a tilting cell keeps its top
                float3 nOS = normalize(mul(n, (float3x3)GetObjectToWorldMatrix()));
                float up = smoothstep(0.6, 0.9, nOS.y);
                float recess = up * (1.0 - step(_RecessBelow, l.y)) * _Plates;
                float top = up * (1.0 - recess);

                // the cell by its rest place (a shake never moves it a whole pitch), the plate by its quarter
                float2 cellId = floor(input.pivotWS.xz / max(_Pitch, 0.1) + 0.5);
                float seed = MapHash21(cellId + 0.31);
                float2 quarter = step(0.0, q);
                float plateId = quarter.x + quarter.y * 2.0;
                float plateTone = MapHash21(cellId * 1.7 + plateId * 3.1);

                // brushing along the plate's grain, every other plate turned; each layer gone before it is a pixel thin
                float2 grain = fmod(quarter.x + quarter.y, 2.0) < 0.5 ? q : q.yx;
                float2 off = MapHash22(cellId + plateId * 7.3) * 50.0;
                float coarse = MapNoise(float2(grain.x * 0.25, grain.y * 7.0) + off);
                float fine = MapNoise(float2(grain.x * 0.9, grain.y * 48.0) + off.yx);
                float brush = ((coarse - 0.5) * 0.6 * saturate(1.0 - px * 20.0) + (fine - 0.5) * 0.4 * saturate(1.0 - px * 100.0)) * _Brush * near;

                // the plates' edges (slots across the middle and round the rim) and the cell's own edge
                float2 a = abs(q);
                float2 toPlate = min(a - _Half * 0.0125, _Half * 0.985 - a);
                float toEdge = max(min(toPlate.x, toPlate.y), 0.0);
                float toRim = max(_Half - max(a.x, a.y), 0.0);

                // where the tyres run it is polished, between the runs grime; rubber scuffs one way per cell
                float traffic = MapFbm(q * 0.45 + seed * 37.0);
                float polish = smoothstep(0.5, 0.78, traffic) * _Wear;
                float grime = (1.0 - smoothstep(0.22, 0.45, traffic)) * _Grime;
                float turn = seed * 6.2832;
                float2 way = float2(cos(turn), sin(turn));
                float2 along = float2(dot(q, way), dot(q, float2(-way.y, way.x)));
                float scuff = smoothstep(0.64, 0.84, MapNoise(float2(along.x * 0.3, along.y * 2.6) + seed * 91.0))
                    * smoothstep(0.35, 0.6, traffic) * _Scuff * near;
                float edgeWear = (1.0 - smoothstep(0.0, 0.12, toEdge)) * smoothstep(0.35, 0.65, MapNoise(q * 6.0 + seed * 13.0)) * _EdgeWear * _Plates * near;

                half3 albedo = base;
                float tone = 1.0 + (seed - 0.5) * 2.0 * _Tone + (plateTone - 0.5) * 0.05;
                half3 plate = albedo * tone * (1.0 + brush * 0.25);
                plate *= lerp(1.0, 1.12, polish) * lerp(1.0, 0.8, grime) * (1.0 - 0.5 * scuff);
                plate = lerp(plate, plate * 1.25 + 0.02, edgeWear);
                // grip strips and bolts alias as a pattern far off: the plate's steel there instead
                float calm = far * top * _Plates;
                plate = lerp(plate, _BareColor.rgb * 0.92 * tone * lerp(1.0, 1.06, polish) * lerp(1.0, 0.85, grime), calm);
                albedo = lerp(albedo, plate, top);
                // the sides darker toward the bottom, the slots darker still
                albedo *= lerp(lerp(0.72, 1.0, saturate(l.y / max(_RecessBelow, 0.05) * 0.5 + 0.5)), 1.0, up);
                float slot = recess * near;
                albedo = lerp(albedo, _BareColor.rgb * 0.92 * tone, recess * far);
                albedo *= 1.0 - 0.35 * slot;

                // paint (the yellow, or all of a painted bit) chips down to the steel; the deck lamp's lens is not paint
                float lens = step(0.6, base.g) * step(0.6, base.b) * step(base.r, 0.2);
                float paint = max(_Paint, smoothstep(0.55, 0.75, sat) * step(0.2, hi)) * (1.0 - lens);
                float chipAt = MapFbm(q * 2.2 + seed * 19.0 + 4.7) + polish * 0.08 + (1.0 - smoothstep(0.0, 0.1, toEdge)) * 0.15 * _Plates * near;
                float chipSoft = 0.03 + px * 4.0;
                float chip = smoothstep(0.76 - 0.12 * _Chips, 0.76 - 0.12 * _Chips + chipSoft, chipAt) * paint * lerp(1.0, 0.3, far) * step(0.001, _Chips);
                float faded = MapNoise(q * 0.8 + seed * 5.0);
                albedo = lerp(albedo, albedo * (0.95 + 0.08 * faded), paint);
                albedo = lerp(albedo, _BareColor.rgb * tone * (1.0 + brush * 0.25), chip);

                float metalShare = 1.0 - paint * (1.0 - chip);
                half metallic = _Metallic * metalShare * (1.0 - 0.7 * slot);
                half smoothness = saturate(_Smoothness + brush * 0.25 + polish * 0.18 - grime * 0.15 - scuff * 0.25 + edgeWear * 0.1);
                smoothness = lerp(smoothness, 0.3 + 0.1 * faded, paint * (1.0 - chip));
                smoothness *= 1.0 - 0.5 * slot;

                // light under the floor, through the slots and a little onto the plates; dies as the cell sinks
                float alive = saturate(1.0 - (_RestY - input.pivotWS.y) / 0.6);
                float flow = 0.7 + 0.3 * sin(_Time.y * _Flow * 6.2832 - (q.x + q.y) * 0.5 - dot(input.pivotWS.xz, float2(0.11, 0.07)));
                float rim = 1.0 - smoothstep(0.12, 0.3, toRim);
                float spill = exp(-toEdge * 16.0) * _Spill * saturate(1.0 - px * 4.0) * top * _Plates;
                float rimLine = saturate((0.14 - toRim) / (2.0 * px) + 0.5) * saturate(0.14 / px);
                float glow = ((slot * _LineGlow + spill) * lerp(_CrossGlow, 1.0, rim) + rimLine * up * far * _LineGlow * 0.6) * flow * alive;
                half3 emission = _LineColor.rgb * glow + base * (lens * _LensGlow * alive * flow);

                half3 colour = SpleefLit(input, n, v, albedo, metallic, smoothness, 1.0, emission);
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
