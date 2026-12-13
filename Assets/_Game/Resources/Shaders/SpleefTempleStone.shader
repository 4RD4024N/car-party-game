// the floor slabs of the Spleef arena Ancient Temple (TempleMap): the palette's flagstones as weathered stone. Slow tone drift, tooled
// grain and chisel strokes, a few hairline cracks with moss creeping out of them (more on the mossy slabs, whose rims grow over too),
// a worn pale rim round each cell so the tiles read, gaps and flanks darker the deeper they go, gilded bosses that tarnish, and jade
// glyphs cut into the relief slabs' pits, which wake with _Flare (the map sets it while a trap grinds). All of it is in the cell's own
// frame, so it shakes and falls with the cell; _GridOrigin and _CellSize (set by the map) give every cell its own cracks.
Shader "CarParty/Spleef Temple Stone"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Stone smoothness", Range(0, 1)) = 0.16
        _Grain ("Grain and chisel strokes", Range(0, 2)) = 1
        _Relief ("Relief strength", Range(0, 3)) = 1
        _Cracks ("Cracks", Range(0, 1)) = 0.55
        _MossColor ("Moss", Color) = (0.306, 0.451, 0.263, 1)
        _Moss ("Moss out of the cracks", Range(0, 1)) = 0.3
        _MossRim ("Moss over the rim", Range(0, 1)) = 0
        _Wear ("Worn rim", Range(0, 1)) = 0.6
        _DeckTop ("Slab top in the model (m)", Float) = 1
        _CellHalf ("Half a cell (m)", Float) = 3.96
        _CellSize ("Cell pitch (m)", Float) = 8
        _GridOrigin ("Floor corner (world)", Vector) = (0, 0, 0, 0)
        _GlyphColor ("Glyph glow", Color) = (0.29, 0.647, 0.557, 1)
        _GlyphSize ("Glyph pitch (m)", Float) = 0.36
        _Glow ("Glyph and jade glow", Range(0, 2)) = 0.35
        _Flare ("Trap flare (set by the map)", Range(0, 1)) = 0
        _FlareGlow ("Glow added at full flare", Range(0, 4)) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _MossColor, _GlyphColor;
            float4 _GridOrigin;
            float _Smoothness, _Grain, _Relief, _Cracks, _Moss, _MossRim, _Wear, _DeckTop, _CellHalf, _CellSize;
            float _GlyphSize, _Glow, _Flare, _FlareGlow;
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

            // a normal bent by a height (metres) known only at the pixel: its screen-space slopes (fine detail, no extra samples)
            float3 TempleBump(float3 n, float3 positionWS, float h, float strength)
            {
                float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
                float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = (det >= 0.0 ? 1.0 : -1.0) * (ddx(h) * r1 + ddy(h) * r2);
                float3 bent = abs(det) * n - grad * strength;
                return dot(bent, bent) > 1e-20 ? normalize(bent) : n;
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                // the cell's frame: which of its axes stands up (Z-up or Y-up import alike), the face's own plane, height in the slab
                float3 local = SpleefLocal(input);
                float3 ups = GetObjectToWorldMatrix()._m10_m11_m12;
                float3 rise = abs(ups);
                float3 upAxis = rise.x >= max(rise.y, rise.z) ? float3(1, 0, 0) : (rise.y >= rise.z ? float3(0, 1, 0) : float3(0, 0, 1));
                upAxis *= dot(ups, upAxis) >= 0.0 ? 1.0 : -1.0;
                float height = dot(local, upAxis);
                float3 nOS = TransformWorldToObjectDir(n);
                float3 an = abs(nOS);
                float2 plane = an.x >= max(an.y, an.z) ? local.yz : (an.y >= an.z ? local.xz : local.xy);
                float facing = dot(nOS, upAxis);
                half top = smoothstep(0.6, 0.9, facing);
                half flank = 1.0 - smoothstep(0.3, 0.6, abs(facing));

                // each cell its own stone: an offset from its place in the grid (steady while it shakes and sinks)
                float2 cellId = floor((input.pivotWS.xz - _GridOrigin.xz) / max(_CellSize, 0.1));
                float2 q = plane + MapHash22(cellId + 0.37) * 23.0;

                // what the palette cell is: moss, jade, gilding, the dark of a seam or pit, else stone
                half r = max(albedo.r, 1e-3), b = max(albedo.b, 1e-3);
                half moss = saturate((albedo.g / r - 1.05) * 6.0) * saturate((albedo.r / b - 1.0) * 6.0);
                half jade = saturate((albedo.b / r - 1.6) * 4.0) * saturate((albedo.g / b - 1.1) * 5.0) * saturate((2.2 - albedo.g / b) * 5.0);
                half gild = (1.0 - smoothstep(0.3, 0.4, albedo.b / r)) * step(0.08, albedo.r) * (1.0 - moss);
                half lum = dot(albedo, half3(0.2126, 0.7152, 0.0722));
                half dark = 1.0 - smoothstep(0.035, 0.06, lum);
                half stone = (1.0 - moss) * (1.0 - jade) * (1.0 - gild) * (1.0 - dark);

                // fine detail fades out with distance (no shimmer far off)
                half near = 1.0 - smoothstep(30.0, 90.0, distance(p, GetCameraPositionWS()));
                half tone = MapFbm(q * 0.45);
                half grain = MapNoise(q * 7.0);
                half clump = MapNoise(q * 2.3);
                // chisel strokes: fine parallel grooves, one run per cell, only where the mason's tool still shows
                float turn = MapHash21(cellId + 5.1) * 3.1416;
                float run = dot(plane, float2(cos(turn), sin(turn)));
                half strokes = (0.5 + 0.5 * sin(run * 40.0 + grain * 2.5)) * smoothstep(0.4, 0.7, MapNoise(q * 0.7 + 8.3)) * near * _Grain;

                // hairline cracks here and there on the tops, moss grown out along them
                float crackWall = MapCrack(q * 0.42);
                half crackOn = smoothstep(0.5, 0.68, MapNoise(q * 0.22 + 13.7)) * _Cracks;
                half crack = (1.0 - smoothstep(0.006, 0.025, crackWall)) * crackOn * top * stone * lerp(0.5, 1.0, near);
                half creep = (1.0 - smoothstep(0.02, 0.09 + 0.12 * _Moss, crackWall + (clump - 0.5) * 0.05)) * crackOn * _Moss;

                // the cell's outer rim: worn pale on plain slabs, grown over on the mossy ones
                float edge = _CellHalf - max(abs(plane.x), abs(plane.y));
                half worn = (1.0 - smoothstep(0.02, 0.16, edge + (grain - 0.5) * 0.08)) * _Wear * top * stone;
                half rimMoss = (1.0 - smoothstep(0.0, 0.7, edge - clump * 0.5)) * _MossRim;

                // glyphs cut in the relief slabs' pits (the dark floor a few cm under the top), lit jade from inside
                half pit = top * dark * (1.0 - smoothstep(0.006, 0.014, abs(height - (_DeckTop - 0.06))));
                float2 g = plane / max(_GlyphSize, 0.05);
                float2 gid = floor(g), f = frac(g) - 0.5;
                float hx = MapHash21(gid + 7.3), hy = MapHash21(gid + 19.1);
                float3 rowOn = step(0.5, frac(hx * float3(2.0, 4.0, 8.0)));
                float3 colOn = step(0.5, frac(hy * float3(2.0, 4.0, 8.0)));
                float3 rowInk = (1.0 - smoothstep(0.06, 0.1, abs(f.y - float3(-0.27, 0.0, 0.27)))) * rowOn;
                float3 colInk = (1.0 - smoothstep(0.06, 0.1, abs(f.x - float3(-0.27, 0.0, 0.27)))) * colOn;
                half glyph = max(max(rowInk.x, max(rowInk.y, rowInk.z)), max(colInk.x, max(colInk.y, colInk.z)));
                glyph *= step(max(abs(f.x), abs(f.y)), 0.34) * pit;

                half3 colour = albedo;
                half shade = lerp(0.82, 1.14, tone) * lerp(1.0, 0.93 + 0.14 * grain, near * saturate(_Grain));
                colour *= lerp(1.0, shade, saturate(stone + gild * 0.5));
                colour *= 1.0 - 0.07 * strokes * stone;
                colour = lerp(colour, colour * 0.3, crack);
                colour *= 1.0 + 0.16 * worn;
                colour *= lerp(1.0, 0.72 + 0.5 * clump, moss);
                half grown = saturate(max(creep, rimMoss) * top) * (1.0 - jade) * (1.0 - gild) * (1.0 - pit);
                colour = lerp(colour, _MossColor.rgb * (0.7 + 0.6 * clump), grown);
                // bronze gone green where the gilding has worn
                half tarnish = smoothstep(0.35, 0.7, MapFbm(q * 1.6 + 2.0));
                colour = lerp(colour, colour * 0.6 + _GlyphColor.rgb * 0.12, gild * tarnish * 0.5);

                // deeper is darker: into the gaps between flagstones and down the cell's flanks over the hole
                half gap = saturate((_DeckTop - height) / 0.1) * saturate(flank + dark);
                half foot = flank * (1.0 - saturate(height / max(_DeckTop - 0.1, 0.1)));
                half occlusion = (1.0 - 0.4 * gap) * (1.0 - 0.45 * foot);
                colour *= lerp(1.0, occlusion, 0.7);

                half smoothness = _Smoothness * (0.8 + 0.4 * tone) + 0.12 * worn;
                smoothness = lerp(smoothness, 0.04, max(moss, grown));
                smoothness = lerp(smoothness, 0.05, crack);
                smoothness = lerp(smoothness, lerp(0.62, 0.3, tarnish), gild);
                smoothness = lerp(smoothness, 0.7, jade);
                half metallic = gild * lerp(0.85, 0.3, tarnish);

                // relief: grain, strokes and cracks cut in, moss standing a little proud
                float h = (grain - 0.5) * 0.004 * near * _Grain - strokes * 0.0025 - crack * 0.01
                    + (clump - 0.5) * 0.01 * max(moss, grown) + (tone - 0.5) * 0.02;
                n = TempleBump(n, p, h, _Relief);

                half pulse = 0.75 + 0.25 * sin(_Time.y * 1.3 + dot(gid, float2(0.7, 1.3)));
                half glow = _Glow + _Flare * _FlareGlow;
                half3 emission = _GlyphColor.rgb * glow * (glyph * pulse + jade * 0.8);

                half3 lit = SpleefLit(input, n, v, colour, metallic, smoothness, occlusion, emission);
                return half4(lit, 1);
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
