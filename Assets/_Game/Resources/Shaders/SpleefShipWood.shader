// the Korsan Gemisi's ship round the floor (hull, castles, masts, stays, cargo, the enemy, the deck hatches): palette colour under
// URP lighting, each palette cell made into its material: wood with grain and planked walls, weathered paint chipped to the wood
// and streaked with grime, gilt and iron, glossy tar, laid rope, sails sewn from cloths with the low sun shining through them,
// and lit windows and lanterns that flicker. Patterns are in the model's own metres, so the swaying enemy keeps them.
// _Chip and _Grime stay at 0 and nothing is metallic (ART_DIRECTION: clean paint).
Shader "CarParty/Spleef Ship Wood"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Wood smoothness", Range(0, 1)) = 0.2
        _Grain ("Grain", Range(0, 1)) = 0.55
        _Strake ("Strake height (m)", Float) = 0.9
        _Seams ("Strake seams", Range(0, 1)) = 0.5
        _Chip ("Paint chipped off", Range(0, 1)) = 0
        _Grime ("Grime streaks", Range(0, 1)) = 0
        _Glow ("Lit windows and lanterns", Float) = 2.2
        _Flicker ("Lantern flicker", Range(0, 1)) = 0.25
        _SailGlow ("Sun through the sails", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Smoothness, _Grain, _Strake, _Seams, _Chip, _Grime, _Glow, _Flicker, _SailGlow;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"

        // the palette comes back exact (point filtered, no mips): its cells tell the materials apart
        float3 ShipSrgb(float3 c)
        {
            return max(1.055 * pow(max(c, 1e-5), 0.4166667) - 0.055, 0.0);
        }

        float ShipIs(float3 srgb, float3 rgb255)
        {
            float3 d = srgb - rgb255 / 255.0;
            return step(dot(d, d), 4e-4);
        }

        // a line `width` m wide every `spacing` m along x, faded out where a pixel is too big to show it
        float ShipLines(float x, float spacing, float width)
        {
            float fw = max(fwidth(x), 1e-4);
            float d = (0.5 - abs(frac(x / spacing) - 0.5)) * spacing;
            return (1.0 - smoothstep(width, width + fw * 1.5, d)) * saturate(1.0 - fw * 15.0);
        }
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
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float3 raw = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb;
                float3 albedo = raw * _BaseColor.rgb;
                float3 s = ShipSrgb(raw);

                // what each palette cell is on this ship (SpleefPirateShip.py's colours)
                float paint = ShipIs(s, float3(217, 164, 65)) + ShipIs(s, float3(168, 42, 34)) + ShipIs(s, float3(122, 32, 36))
                    + ShipIs(s, float3(90, 22, 24)) + ShipIs(s, float3(216, 209, 190)) + ShipIs(s, float3(181, 173, 152));
                float gilt = ShipIs(s, float3(232, 197, 71)) + ShipIs(s, float3(201, 154, 18));
                float iron = ShipIs(s, float3(41, 41, 46)) + ShipIs(s, float3(58, 60, 65)) + ShipIs(s, float3(24, 24, 26));
                float glow = ShipIs(s, float3(255, 226, 122)) + ShipIs(s, float3(255, 233, 168));
                float sail = ShipIs(s, float3(235, 221, 190)) + ShipIs(s, float3(226, 207, 163)) + ShipIs(s, float3(244, 236, 216))
                    + ShipIs(s, float3(217, 199, 158));
                float rope = ShipIs(s, float3(181, 167, 132)) + ShipIs(s, float3(107, 95, 72)) + ShipIs(s, float3(59, 50, 44));
                float tar = ShipIs(s, float3(43, 38, 32)) + ShipIs(s, float3(42, 35, 31));
                float plain = ShipIs(s, float3(31, 31, 36)) + ShipIs(s, float3(31, 29, 28)) + ShipIs(s, float3(242, 242, 237))
                    + ShipIs(s, float3(36, 96, 143));
                float mast = ShipIs(s, float3(138, 106, 46)) + ShipIs(s, float3(110, 74, 16));
                float wood = saturate(1.0 - paint - gilt - iron - glow - sail - rope - tar - plain);

                // the model's own frame in metres: walls run level, decks are planked along z, masts grow up y
                float3 q = SpleefLocal(input);
                float3 on = normalize(mul((float3x3)GetWorldToObjectMatrix(), n));
                float wall = step(abs(on.y), 0.6);
                float along = abs(on.x) > abs(on.z) ? q.z : q.x;
                float2 gp = wall > 0.5 ? float2(along, q.y) : float2(q.z, q.x);
                gp = mast * wall > 0.5 ? float2(q.y, q.x + q.z) : gp;

                // grain, a little of it still showing through the paint
                float fine = saturate(1.0 - max(fwidth(gp.y), 1e-4) * 30.0);
                float warp = MapNoise(float2(gp.x * 0.08, gp.y * 0.6)) * 2.0;
                float ring = frac(gp.y * 2.2 + warp);
                float late = smoothstep(0.5, 0.8, ring) * (1.0 - smoothstep(0.86, 1.0, ring));
                float fibre = lerp(0.5, MapNoise(float2(gp.x * 0.5, gp.y * 14.0)), fine);
                float grain = _Grain * (wood + 0.3 * paint) * fine;
                albedo *= (1.0 - 0.18 * late * grain) * (1.0 + (fibre - 0.5) * 0.2 * grain);

                // walls planked in strakes, butts staggered from one strake to the next, each board its own shade
                float planked = wall * (1.0 - mast) * saturate(paint + wood + tar);
                float row = floor(q.y / max(_Strake, 0.1));
                float butt = along + MapHash21(float2(row, 5.3)) * 7.0;
                float seams = max(ShipLines(q.y, max(_Strake, 0.1), 0.02), ShipLines(butt, 7.0, 0.02)) * planked * _Seams;
                albedo *= (1.0 - 0.55 * seams) * (1.0 + (MapHash21(float2(row, floor(butt / 7.0))) - 0.5) * 0.08 * planked);

                // paint worn back to the wood in places, grime run down the walls
                float chipNoise = MapFbm(float2(along, q.y) * 0.9 + 7.0) + (fibre - 0.5) * 0.15;
                float chip = smoothstep(0.66, 0.7, chipNoise) * paint * _Chip * saturate(1.0 - max(fwidth(q.y), 1e-4) * 6.0);
                float3 bare = pow(float3(75.0, 53.0, 36.0) / 255.0, 2.2);
                albedo = lerp(albedo, bare, chip);
                float grime = smoothstep(0.55, 0.9, MapNoise(float2(along * 1.1, q.y * 0.07))) * wall * (1.0 - glow) * _Grime;
                albedo *= 1.0 - 0.25 * grime;

                // laid rope: three strands twisting round it
                float twistAt = dot(q, float3(0.577, 0.577, 0.577)) * 9.0;
                float strand = sin(3.14159265 * frac(twistAt));
                albedo *= lerp(1.0, 0.75 + 0.3 * strand, rope * saturate(1.0 - max(fwidth(twistAt), 1e-4) * 2.0));

                // sails sewn from vertical cloths; the sun behind a sail shows through it
                float sewn = ShipLines(q.x, 2.6, 0.03);
                albedo *= 1.0 - 0.18 * sewn * sail;
                Light sun = GetMainLight();
                float through = saturate(dot(-n, sun.direction));
                float3 emission = albedo * sun.color * (through * _SailGlow * sail * (1.0 - 0.5 * sewn));

                // lit windows and lanterns, each flickering in its own time
                float3 lamp = floor(q / 9.0);
                float flick = 1.0 - _Flicker * MapNoise(float2(_Time.y * 2.3, MapHash21(lamp.xz + lamp.y * 7.1) * 50.0));
                emission += albedo * (glow * _Glow * flick);

                float smoothness = _Smoothness * wood + lerp(0.3, _Smoothness, chip) * paint + 0.4 * gilt * (0.8 + 0.2 * fibre)
                    + 0.35 * iron + 0.3 * glow + 0.1 * sail + 0.12 * rope + 0.3 * tar + 0.2 * plain;
                smoothness *= 1.0 - 0.3 * grime;
                float metallic = 0.0;      // gilt and iron are flat paint

                half3 colour = SpleefLit(input, n, v, (half3)albedo, (half)metallic, (half)saturate(smoothness), (half)(1.0 - 0.3 * seams), (half3)emission);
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
