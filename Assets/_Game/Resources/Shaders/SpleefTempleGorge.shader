// land, jungle and stake pit of the Spleef Ancient Temple and the ferns on its floor (SpleefTempleModels.py). Second UV x: 0 rock, 0.25 ground, 0.5 leaves, 0.75 wood, 1 water
// y: light reaching it; ground in deep shade is mud, wood in full light is freshly cut (a stake's point)
Shader "CarParty/Spleef Temple Gorge"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Abyss ("Court level over the pit, world y; 0: no pit", Float) = 0
        _RockA ("Rock", Color) = (0.4, 0.43, 0.44, 1)
        _RockB ("Rock, dark", Color) = (0.27, 0.3, 0.33, 1)
        _RockWarm ("Rock, sunny seam", Color) = (0.52, 0.49, 0.43, 1)
        _Grass ("Ledges", Color) = (0.3, 0.45, 0.17, 1)
        _LeafA ("Leaves", Color) = (0.2, 0.44, 0.15, 1)
        _LeafB ("Leaves in the sun", Color) = (0.42, 0.62, 0.2, 1)
        _LeafC ("Leaves, blue-green kind", Color) = (0.09, 0.32, 0.2, 1)
        _LeafD ("Leaves, yellow kind in the sun", Color) = (0.58, 0.64, 0.17, 1)
        _Trunk ("Trunks", Color) = (0.42, 0.34, 0.26, 1)
        _WaterA ("Water", Color) = (0.45, 0.72, 0.8, 1)
        _Foam ("Foam", Color) = (0.95, 0.98, 1, 1)
        _Mud ("Mud", Color) = (0.3, 0.23, 0.15, 1)
        _Cut ("Freshly cut wood", Color) = (0.86, 0.72, 0.48, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Abyss;
            half4 _BaseColor, _RockA, _RockB, _RockWarm, _Grass, _LeafA, _LeafB, _LeafC, _LeafD, _Trunk, _WaterA, _Foam, _Mud, _Cut;
        CBUFFER_END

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
                float kind = input.uv2.x * 4.0;
                half rock = saturate(1.0 - kind), earth = saturate(1.0 - abs(kind - 1.0)), leaf = saturate(1.0 - abs(kind - 2.0));
                half trunk = saturate(1.0 - abs(kind - 3.0)), water = saturate(kind - 3.0);
                float3 at = p - input.pivotWS;
                // round the gorge, up its wall
                float around = atan2(at.x, at.z) * max(length(at.xz), 1.0);
                float2 wall = float2(around, at.y);
                half flatness = smoothstep(0.45, 0.75, n.y);

                // tall broken blocks, wider than the noise in them, each with its own tone; a few level beds across them all
                float2 bent = wall + (float2(MapNoise(wall * 0.05), MapNoise(wall * 0.05 + 9.0)) - 0.5) * 13.0;
                float2 block = MapVoronoi(bent * float2(0.05, 0.016));
                half split = 1.0 - smoothstep(0.0, 0.16, block.y);
                float bed = at.y * 0.055 + MapNoise(wall * 0.018) * 1.3;
                half level = smoothstep(0.46, 0.5, abs(frac(bed) - 0.5));
                half tone = MapFbm(wall * 0.09);
                half3 stone = lerp(_RockB.rgb, _RockA.rgb, saturate(0.25 + 0.9 * block.x * 0.8 + (tone - 0.5) * 0.5));
                stone = lerp(stone, _RockWarm.rgb, smoothstep(0.55, 0.85, MapNoise(float2(floor(bed) * 7.3, around * 0.012))) * 0.55);
                stone *= (1.0 - 0.2 * split) * (1.0 - 0.1 * level) * (0.88 + 0.24 * tone);

                half patchy = MapNoise(wall * 0.16 + 4.0);
                half3 ground = _Grass.rgb * (0.75 + 0.5 * MapFbm(at.xz * 0.12));
                // a steep ledge shows its rock, a flat bit of rock its moss
                half green = max(earth * smoothstep(0.35, 0.6, n.y * 0.5 + MapNoise(wall * float2(0.045, 0.1) + 2.0) * 0.55 + (patchy - 0.5) * 0.4), rock * flatness);
                half3 colour = lerp(stone, ground, green * saturate(rock + earth));
                // what lies in the shade is trodden mud and dead leaves, not grass
                half shade = earth * (1.0 - smoothstep(0.28, 0.62, input.uv2.y + (patchy - 0.5) * 0.35));
                colour = lerp(colour, _Mud.rgb * (0.7 + 0.6 * MapFbm(at.xz * 0.35)), shade);

                // leaves in tufts, each tuft lit on its upper side; every few metres of the jungle its own green
                // laid on along the axis the leaf looks down most, so nothing is drawn out
                float3 facing = abs(input.normalWS);
                float2 spot = facing.y > max(facing.x, facing.z) ? at.xz : facing.x > facing.z ? at.zy : at.xy;
                float2 dapple = MapVoronoi(spot * float2(1.1, 1.5));
                float2 tuft = MapVoronoi(spot * 0.42 + 3.7);
                half sunny = saturate(n.y * 0.65 + 0.3 + (dapple.x - 0.5) * 0.45 + (tuft.x - 0.5) * 0.45);
                half kindOf = MapNoise(at.xz * 0.11 + 20.0);
                half3 dark = lerp(_LeafA.rgb, _LeafC.rgb, smoothstep(0.52, 0.7, kindOf)), bright = lerp(_LeafB.rgb, _LeafC.rgb * 1.75, smoothstep(0.52, 0.7, kindOf));
                bright = lerp(bright, _LeafD.rgb, smoothstep(0.36, 0.24, kindOf));
                half3 leaves = lerp(dark, bright, sunny) * lerp(0.4, 1.0, input.uv2.y) * (0.72 + 0.28 * smoothstep(0.0, 0.3, dapple.y)) * (0.8 + 0.2 * smoothstep(0.0, 0.25, tuft.y));
                colour = lerp(colour, leaves, leaf);
                colour = lerp(colour, _Trunk.rgb * (0.85 + 0.3 * MapNoise(wall * float2(1.6, 0.2))), trunk);
                colour = lerp(colour, _Cut.rgb, trunk * smoothstep(0.86, 0.9, input.uv2.y));

                // the sheet runs down in long strands, whiter the further it has fallen
                float run = p.y + _Time.y * 13.0;
                half strand = MapNoise(float2(around * 0.75, run * 0.05)) * 0.55 + MapNoise(float2(around * 2.1, run * 0.13 + 7.0)) * 0.45;
                half white = smoothstep(0.62, 0.3, strand + saturate((at.y + 40.0) / 120.0) * 0.28);
                half3 fall = lerp(_WaterA.rgb * (0.75 + 0.5 * strand), _Foam.rgb, white);
                colour = lerp(colour, fall, water);

                half light = lerp(lerp(0.45, 1.0, input.uv2.y), 1.0, water);
                colour *= lerp(0.65, 1.0, light);
                half smoothness = lerp(0.1, 0.6, water * (1.0 - white));
                float height = ((tone - 0.5) * 1.6 - split * 0.7 - level * 0.3) * rock + (dapple.y * 0.35 + tuft.y * 0.5) * leaf + strand * 0.5 * water;
                float far = distance(p, GetCameraPositionWS());
                n = TempleBump(n, p, height, 1.0 - 0.6 * smoothstep(120.0, 400.0, far));

                // the pit loses its light on the way down
                half abyss = _Abyss > 0.0 ? smoothstep(-42.0, -4.0, p.y - _Abyss) : 1.0;
                return half4(SpleefLit(input, n, v, colour, 0, smoothness, light, _Foam.rgb * water * 0.12) * abyss * abyss, 1);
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
