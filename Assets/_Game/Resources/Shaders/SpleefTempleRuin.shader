// standing stonework round Spleef arena Ancient Temple (TempleMap: pyramid, gate, piers, columns, guardians) and the gorge cliffs: clean palette colours
// slow tone drift and grit, flat gold gilding, faintly glowing jade that flares with _Flare (set by the map while a trap grinds)
// waterfalls (palette water blues) get foam streaks running down at _Flow
// patterns measured from each model's own origin, which never moves (scenery only: cells wear Spleef Temple Stone)
// streak, crack and moss knobs stay 0 (ART_DIRECTION: no cracks, streaks or dirt)
Shader "CarParty/Spleef Temple Ruin"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Stone smoothness", Range(0, 1)) = 0.14
        _Scale ("Pattern size", Float) = 1
        _Relief ("Relief strength", Range(0, 3)) = 1
        _Streaks ("Rain streaks", Range(0, 1)) = 0
        _Cracks ("Cracks", Range(0, 1)) = 0
        _MossColor ("Moss", Color) = (0.306, 0.451, 0.263, 1)
        _MossUp ("Moss on what faces up", Range(0, 1)) = 0
        _GlyphColor ("Jade glow", Color) = (0.29, 0.647, 0.557, 1)
        _Glow ("Jade glow", Range(0, 2)) = 0.4
        _Flare ("Trap flare (set by the map)", Range(0, 1)) = 0
        _FlareGlow ("Glow added at full flare", Range(0, 4)) = 1.6
        _FoamColor ("Foam", Color) = (0.95, 0.95, 0.93, 1)
        _Foam ("Foam on falling water", Range(0, 1)) = 0.7
        _Flow ("Water falls (m/s)", Float) = 7
        _Beds ("Cliff: rock beds across the face", Range(0, 1)) = 0
        _BedsTop ("Cliff: beds end here (world y)", Float) = 0
        _BedA ("Bed, light", Color) = (0.6, 0.53, 0.42, 1)
        _BedB ("Bed", Color) = (0.5, 0.43, 0.34, 1)
        _BedC ("Bed, dark", Color) = (0.41, 0.36, 0.3, 1)
        _BedMoss ("Moss on the ledges", Color) = (0.33, 0.48, 0.24, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _MossColor, _GlyphColor, _FoamColor, _BedA, _BedB, _BedC, _BedMoss;
            float _Smoothness, _Scale, _Relief, _Streaks, _Cracks, _MossUp, _Glow, _Flare, _FlareGlow, _Foam, _Flow, _Beds, _BedsTop;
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
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // normal bent by a height (m) known only at the pixel: screen-space slopes, no extra samples
            float3 RuinBump(float3 n, float3 positionWS, float h, float strength)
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

                // face's plane in metres from the model's origin (small numbers for the noise), each model its own offset
                float3 at = p - input.pivotWS;
                float3 an = abs(n);
                float2 plane = an.y >= max(an.x, an.z) ? at.xz : (an.x >= an.z ? at.zy : at.xy);
                float2 q = plane / max(_Scale, 0.01) + MapHash22(floor(input.pivotWS.xz * 0.37)) * 19.0;
                half upright = 1.0 - abs(n.y);
                half sky = smoothstep(0.55, 0.9, n.y);

                half r = max(albedo.r, 1e-3), g = max(albedo.g, 1e-3), b = max(albedo.b, 1e-3);
                half jade = saturate((albedo.b / r - 1.6) * 4.0) * saturate((albedo.g / b - 1.1) * 5.0) * saturate((2.2 - albedo.g / b) * 5.0);
                half green = saturate((albedo.g / max(r, b) - 1.3) * 4.0) * (1.0 - jade);
                half gild = (1.0 - smoothstep(0.3, 0.4, albedo.b / r)) * step(0.08, albedo.r) * (1.0 - green);
                half water = saturate((albedo.b / r - 1.5) * 3.0) * saturate((albedo.b / g - 1.02) * 12.0);
                half stone = (1.0 - green) * (1.0 - jade) * (1.0 - gild) * (1.0 - water);

                if (_Beds > 0.5)
                {
                    float rock = saturate(stone + green) * step(p.y, _BedsTop);
                    float2 wall = float2(plane.x, p.y);
                    float bed = p.y * 0.085 + MapNoise(wall * 0.022) * 2.6 + MapNoise(wall * 0.09 + 5.0) * 0.5;
                    float layer = floor(bed), into = frac(bed);
                    float pick = MapHash21(float2(layer, 3.7));
                    half3 now = pick < 0.34 ? _BedA.rgb : pick < 0.7 ? _BedB.rgb : _BedC.rgb;
                    float soft = max(fwidth(bed), 1e-4);
                    // moss hangs from the top of some beds, ragged below
                    float hang = 1.0 - 0.75 * MapNoise(float2(wall.x * 0.16 + layer * 7.0, 1.3)) * step(0.45, MapHash21(float2(layer, 9.1)));
                    now *= 1.0 - 0.25 * smoothstep(0.1 + soft, 0.0, into);
                    now = lerp(now, _BedMoss.rgb * (0.9 + 0.2 * MapNoise(wall * 0.5)), smoothstep(hang - soft, hang + soft, into));
                    albedo = lerp(albedo, now, rock);
                    stone = max(stone, rock);
                    green *= 1.0 - rock;
                    gild *= 1.0 - rock;
                }

                half near = 1.0 - smoothstep(60.0, 220.0, distance(p, GetCameraPositionWS()));
                half tone = MapFbm(q * 0.18);
                half grit = MapNoise(q * 1.6);
                half clump = MapNoise(q * 0.9 + 3.3);

                half streak = smoothstep(0.55, 0.85, MapNoise(float2(plane.x * 1.3 / max(_Scale, 0.01), at.y * 0.06))) * upright * _Streaks;
                float crackWall = MapCrack(q * 0.3);
                half crackOn = smoothstep(0.5, 0.7, MapNoise(q * 0.12 + 7.9)) * _Cracks;
                half crack = (1.0 - smoothstep(0.008, 0.03, crackWall)) * crackOn * stone * lerp(0.4, 1.0, near);
                half creep = (1.0 - smoothstep(0.02, 0.1, crackWall + (clump - 0.5) * 0.06)) * crackOn * stone;
                half mossy = max(sky * smoothstep(0.42, 0.62, MapFbm(q * 0.35 + 3.0)) * _MossUp, creep * 0.8) * stone;

                half3 colour = albedo;
                colour *= lerp(1.0, lerp(0.8, 1.15, tone) * (0.92 + 0.16 * grit * near), saturate(stone + gild * 0.5 + green * 0.6));
                colour *= 1.0 - 0.3 * streak * stone;
                colour = lerp(colour, colour * 0.3, crack);
                colour = lerp(colour, _MossColor.rgb * (0.7 + 0.6 * clump), mossy);

                // foam runs down on the cliff's own X across and the world's height
                float3 side = GetObjectToWorldMatrix()._m00_m10_m20;
                float across = dot(at, side / max(length(side), 1e-5));
                float fall = p.y + _Time.y * _Flow;
                half sheet = MapNoise(float2(across * 1.1, fall * 0.07)) * 0.6 + MapNoise(float2(across * 3.2, fall * 0.21 + 5.0)) * 0.4;
                half foam = smoothstep(0.5, 0.8, sheet) * _Foam * water * upright;
                colour = lerp(colour * lerp(1.0, 0.8 + 0.3 * sheet, water * upright), _FoamColor.rgb, foam);

                half smoothness = _Smoothness * (0.8 + 0.4 * tone);
                smoothness = lerp(smoothness, 0.04, max(green, mossy));
                smoothness = lerp(smoothness, 0.4, gild);
                smoothness = lerp(smoothness, 0.7, jade);
                smoothness = lerp(smoothness, lerp(0.85, 0.5, foam), water);
                half metallic = 0;      // clean gold paint (ART_DIRECTION: no metal, no tarnish)

                float h = ((grit - 0.5) * 0.03 * near + (tone - 0.5) * 0.12) * _Scale * stone - crack * 0.03 * _Scale
                    + (clump - 0.5) * 0.03 * _Scale * max(green, mossy) + foam * 0.02;
                n = RuinBump(n, p, h, _Relief);

                half glow = _Glow + _Flare * _FlareGlow;
                half3 emission = _GlyphColor.rgb * glow * jade + _FoamColor.rgb * foam * 0.12;

                half3 lit = SpleefLit(input, n, v, colour, metallic, smoothness, 1, emission);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
