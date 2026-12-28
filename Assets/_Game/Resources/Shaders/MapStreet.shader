// flat grounds of the traffic maps, drawn in world metres round one colour: _Kind 0 asphalt, 1 paving stones in running bond, 2 lawn, 3 poured concrete in bays,
// 4 large flagstones. Detail stays within the colour's own tone and fades where it would flicker; the material keeps the plain one's name and colour (surface sounds)
Shader "CarParty/Map Street"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.2, 0.2, 0.22, 1)
        _Kind ("0 asphalt, 1 paving, 2 lawn, 3 concrete, 4 flagstones", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Kind;
        CBUFFER_END

        #include "SpleefShared.hlsl"
        #include "Assets/_Game/Shaders/MapSets.hlsl"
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

            // blocks in running bond: x how far into the joint, y the block's own number
            float2 Bond(float2 w, float2 size, float joint, float aa)
            {
                float2 q = w / size;
                q.x += 0.5 * fmod(abs(floor(q.y)), 2.0);
                float2 edge = (0.5 - abs(frac(q) - 0.5)) * size;
                return float2(1.0 - smoothstep(joint, joint + max(aa, 0.012), min(edge.x, edge.y)), MapHash21(floor(q) + 3.7));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS), v = GetWorldSpaceNormalizeViewDir(p);
                float2 w = p.xz;
                float px = max(length(ddx(w)), length(ddy(w)));
                float close_ = 1.0 - smoothstep(0.015, 0.06, px), mid = 1.0 - smoothstep(0.08, 0.4, px);
                float broad = MapFbm(w * 0.09 + 3.0);
                half3 colour = _BaseColor.rgb;
                float height = 0.0, smoothness = 0.12;
                if (_Kind < 0.5)
                {
                    // stones in the binder, lighter chips among them; laid in strips, so the tone changes slowly
                    float2 stone = MapVoronoi(w * 13.0);
                    float chip = smoothstep(0.08, 0.3, stone.y);
                    colour *= lerp(0.93, 1.08, broad);
                    colour *= 1.0 + close_ * (chip * (0.1 + 0.42 * stone.x * stone.x) - 0.14);
                    colour *= 1.0 + mid * 0.1 * (MapNoise(w * 3.7) - 0.5);
                    height = chip * 0.006 * close_;
                    smoothness = 0.18;
                }
                else if (_Kind < 1.5)
                {
                    float2 b = Bond(w, float2(0.62, 0.31), 0.012, px);
                    colour *= lerp(1.0, lerp(0.86, 1.13, b.y), mid) * lerp(0.93, 1.07, broad);
                    colour *= lerp(1.0, 0.55, b.x * mid);
                    colour *= 1.0 + close_ * 0.12 * (MapNoise(w * 19.0) - 0.5);
                    height = -b.x * 0.012 * mid;
                }
                else if (_Kind < 2.5)
                {
                    // tufts, the mower's lanes, drier places
                    float2 bent = w + (float2(MapNoise(w * 1.3 + 17.0), MapNoise(w * 1.3 + 43.0)) - 0.5) * 0.4;
                    float blade = MapNoise(bent * 3.3) * 0.45 + MapNoise(bent * 8.1 + 5.0) * 0.35 + MapNoise(w * 21.0) * 0.2;
                    float lane = smoothstep(-0.25, 0.25, sin(dot(w, float2(0.94, 0.34)) * 1.7));
                    colour *= lerp(1.0, 0.6 + 0.8 * blade, mid) * lerp(0.95, 1.05, lane);
                    colour = lerp(colour, colour * half3(1.28, 1.08, 0.8), smoothstep(0.5, 0.8, broad) * 0.5);
                    height = blade * 0.05 * mid;
                    smoothness = 0.05;
                }
                else if (_Kind < 3.5)
                {
                    float2 b = Bond(w, float2(3.0, 3.0), 0.02, px);
                    colour *= lerp(0.96, 1.03, b.y) * lerp(0.95, 1.05, broad) * lerp(1.0, 0.7, b.x * (1.0 - smoothstep(0.15, 0.9, px)));
                    colour *= 1.0 + close_ * 0.1 * (MapNoise(w * float2(26.0, 7.0)) - 0.5);
                    height = -b.x * 0.01 * mid;
                }
                else
                {
                    float2 b = Bond(w, float2(1.5, 1.0), 0.016, px);
                    colour *= lerp(1.0, lerp(0.9, 1.09, b.y), 1.0 - smoothstep(0.2, 1.0, px)) * lerp(0.94, 1.06, broad);
                    colour *= lerp(1.0, 0.62, b.x * mid) * (1.0 + close_ * 0.08 * (MapNoise(w * 15.0) - 0.5));
                    height = -b.x * 0.012 * mid;
                    smoothness = 0.2;
                }
                n = SpleefBump(n, p, height, 1.0);
                // the stones, blades and pores themselves; the joints and the mower's lanes stay as drawn
                [branch] if (_MapSetsOn > 0.5)
                {
                    float kind = _Kind < 0.5 ? MAPSET_ASPHALT : _Kind > 1.5 && _Kind < 2.5 ? MAPSET_TURF : MAPSET_CONCRETE;
                    MapSet set = MapSetFade(MapSetAt(kind, p, ddx(p), ddy(p), float3(0, 1, 0), distance(_WorldSpaceCameraPos, p)), 0.85);
                    colour *= set.ratio;
                    smoothness *= set.gloss;
                    n = MapSetNormal(n, set.lean);
                }
                return half4(SpleefLit(input, n, v, colour, 0.0, smoothness, 1.0, 0.0), 1);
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
