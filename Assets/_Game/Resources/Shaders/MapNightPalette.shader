// the night hunt maps' palette models: _Kind 0 the ground (earth, grass and trodden ways drawn in world metres round the model's own colour),
// 1 mushroom flesh (fibres, spots, light coming through the caps). Lit a little by the night sky from above, so the ground under a car
// seen from high up is no darker than the fog round it
Shader "CarParty/Map Night Palette"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Kind ("0 ground, 1 mushroom", Float) = 0
        _Grass ("Grass", Color) = (0.38, 0.47, 0.27, 1)
        _GrassDry ("Grass, dry", Color) = (0.47, 0.48, 0.29, 1)
        _Earth ("Earth", Color) = (0.46, 0.38, 0.29, 1)
        _Way ("Trodden way", Color) = (0.62, 0.54, 0.43, 1)
        _Own ("Share of the model's own colour", Range(0, 1)) = 0
        _Green ("Grass over earth", Range(0, 1)) = 0.5
        _Ways ("Ways: along x at z, along z at x, a second at x, half width (m)", Vector) = (0, 0, -95, 0)
        _Middle ("Map's middle", Vector) = (0, 0, 0, 0)
        _Sky ("Night sky on what looks up", Color) = (0.22, 0.25, 0.32, 1)
        _Through ("Light through the caps", Color) = (0.2, 0.12, 0.35, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Grass, _GrassDry, _Earth, _Way, _Sky, _Through;
            float4 _Ways, _Middle;
            float _Kind, _Own, _Green;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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

            // fog is worked out at the pixel: the ground's corners are far apart, and behind the camera theirs is cut off at none
            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                input.uvFog.z = ComputeFogFactor(TransformWorldToHClip(p).z);
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                half3 own = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uvFog.xy, 0).rgb * _BaseColor.rgb;
                float px = max(length(ddx(p)), length(ddy(p)));
                half near = 1.0 - smoothstep(0.02, 0.09, px), mid = 1.0 - smoothstep(0.15, 0.7, px);
                half3 colour, glow = 0.0;
                half smoothness = 0.12;
                float height = 0.0;
                if (_Kind < 0.5)
                {
                    float2 w = p.xz, m = w - _Middle.xz;
                    float slow = MapFbm(w * 0.035 + 3.1), broad = MapFbm(w * 0.11 + 11.0), fine = MapNoise(w * 2.3), grain = MapNoise(w * 9.0);
                    // the ways: their edges wander, two ruts run along them
                    float way = 0.0, rut = 0.0;
                    if (_Ways.w > 0.0)
                    {
                        float wander = (MapNoise(w * 0.13) - 0.5) * 2.6 + (fine - 0.5) * 0.7;
                        float3 off = abs(float3(m.y - _Ways.x, m.x - _Ways.y, m.x - _Ways.z) + (MapNoise(w * 0.045 + 5.0) - 0.5) * 2.0);
                        float d = min(off.x, min(off.y, off.z));
                        way = 1.0 - smoothstep(_Ways.w - 0.7, _Ways.w + 0.9, d + wander);
                        rut = way * (1.0 - smoothstep(0.2, 0.55, abs(d - 1.35)));
                    }
                    // the model's own colour says grass, earth or paving where it knows better
                    half green = saturate((own.g / max(max(own.r, own.b), 1e-3) - 1.04) * 9.0);
                    half pale = smoothstep(0.1, 0.24, dot(own, half3(0.3, 0.59, 0.11)));
                    float cover = lerp(_Green, lerp(0.12, 0.92, green), _Own);
                    float grassy = smoothstep(0.42, 0.58, cover + (broad - 0.5) * 0.9 + (slow - 0.5) * 0.7 + (fine - 0.5) * 0.18) * (1.0 - way);
                    // tufts: rounded clumps, no direction of their own
                    float2 bent = w + (float2(MapNoise(w * 1.3 + 17.0), MapNoise(w * 1.3 + 43.0)) - 0.5) * 0.4;
                    float blades = MapNoise(bent * 3.1) * 0.45 + MapNoise(bent * 7.7 + 5.0) * 0.35 + grain * 0.2;
                    half3 grass = lerp(_Grass.rgb, _GrassDry.rgb, smoothstep(0.5, 0.75, MapNoise(w * 0.07 + 31.0) * 0.6 + slow * 0.4)) * lerp(1.0, 0.62 + 0.76 * blades, mid);
                    half3 earth = _Earth.rgb * (0.78 + 0.44 * broad) * lerp(1.0, 0.84 + 0.32 * grain, near);
                    // stones pressed into it, a leaf here and there
                    float2 pebble = MapVoronoi(w * 1.35);
                    half stone = (1.0 - smoothstep(0.1, 0.16, length(frac(w * 1.35 + MapHash21(floor(w * 1.35))) - 0.5) * 0.55)) * step(0.84, MapHash21(floor(w * 1.35 + 7.0))) * mid * (1.0 - grassy);
                    earth = lerp(earth, half3(0.15, 0.145, 0.135) * (0.8 + 0.4 * pebble.x), stone * 0.8);
                    half3 trod = _Way.rgb * (0.82 + 0.36 * broad) * (1.0 - 0.24 * rut) * lerp(1.0, 0.88 + 0.24 * grain, near);
                    colour = lerp(earth, trod, way);
                    colour = lerp(colour, grass, grassy);
                    // paths the model has: paving stones
                    float2 slab = w * 0.7;
                    slab.x += 0.5 * frac(floor(slab.y) * 0.5) * 2.0;
                    float2 e = abs(frac(slab) - 0.5);
                    half joint = smoothstep(0.455, 0.485, max(e.x, e.y)) * mid;
                    half paved = pale * (1.0 - green) * _Own;
                    half3 paving = own * (0.8 + 0.3 * MapHash21(floor(slab))) * (1.0 - 0.45 * joint) * lerp(1.0, 0.9 + 0.2 * grain, near);
                    colour = lerp(colour, paving, paved);
                    height = ((fine - 0.5) * 0.05 + (grain - 0.5) * 0.012 * near + blades * 0.05 * grassy - rut * 0.05 + stone * 0.03) * (1.0 - paved) - joint * 0.02 * paved;
                    smoothness = lerp(0.1, 0.32, rut * 0.7 + paved * 0.5);
                    float gloss = 1.0;
                    MapSetOver(paved > 0.5 ? MAPSET_CONCRETE : grassy > 0.5 ? MAPSET_TURF : MAPSET_EARTH, 0.9, p, colour, gloss, n);
                }
                else
                {
                    float3 at = p - input.pivotWS;
                    float round_ = atan2(at.x, at.z);
                    half lum = dot(own, half3(0.3, 0.59, 0.11));
                    half cap = smoothstep(0.1, 0.6, n.y), under = smoothstep(0.1, 0.7, -n.y), stem = 1.0 - saturate(abs(n.y) * 1.8);
                    // fibres up the stem, folds under the cap, pale freckles over it
                    float fibre = MapNoise(float2(round_ * 14.0, at.y * 0.35)) * 0.6 + MapNoise(float2(round_ * 37.0, at.y * 0.8 + 4.0)) * 0.4;
                    float gill = 0.5 + 0.5 * sin(round_ * 90.0);
                    float2 cell = MapVoronoi(at.xz * 0.9);
                    half freckle = smoothstep(0.3, 0.42, cell.y) * step(0.45, cell.x) * cap * mid;
                    colour = own * 1.5 * (0.85 + 0.35 * MapFbm(at.xz * 0.4 + at.y * 0.3));
                    colour *= lerp(1.0, 0.62 + 0.76 * fibre, stem * mid);
                    colour *= lerp(1.0, 0.7 + 0.45 * gill, under * near);
                    colour = lerp(colour, colour * 0.6 + half3(0.42, 0.38, 0.4), freckle * 0.55);
                    // moss creeping up from the ground
                    half moss = smoothstep(2.4, 0.2, at.y + (MapNoise(float2(round_ * 5.0, at.y)) - 0.5) * 2.2) * stem;
                    colour = lerp(colour, _Grass.rgb * (0.7 + 0.6 * fibre), moss * 0.75);
                    half rim = pow(1.0 - saturate(dot(n, v)), 3.0);
                    glow = _Through.rgb * (0.32 * rim + 0.22 * under + 0.05 * cap) * (0.5 + lum * 2.0);
                    height = (fibre - 0.5) * 0.06 * stem + freckle * 0.05 + (gill - 0.5) * 0.02 * under * near;
                    smoothness = lerp(0.18, 0.5, cap);
                }
                n = RuinBump(n, p, height, 1.0);
                glow += colour * _Sky.rgb * (0.5 + 0.5 * n.y) * 4.0;
                return half4(SpleefLit(input, n, v, colour, 0.0, smoothness, 1, glow), 1);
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
