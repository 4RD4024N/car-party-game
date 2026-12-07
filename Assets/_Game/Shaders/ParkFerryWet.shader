// the ferry terminal's wet ground and painted steel (Map_Park_Ferry): the palette's colour under URP's own lighting (the harbour's lamps too), built on Map Wet Paint's passes.
// Level faces: worn blotches, hairline cracks, damp patches and standing puddles that lie mirror flat and darken the surface, so the lamps and the dusk sky show in them.
// Steep faces: rain streaks running down. Everything from the world's position, so the lines painted over the quay are wet where the quay is.
Shader "CarParty/ParkFerry Wet"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness, dry", Range(0, 1)) = 0.3
        _WetSmoothness ("Smoothness, puddle", Range(0, 1)) = 0.94
        _Puddles ("Puddles", Range(0, 1)) = 0.5
        _PuddleScale ("Puddle size (1/m)", Float) = 0.16
        _Darken ("Wet darkening", Range(0, 0.8)) = 0.4
        _Wear ("Worn blotches", Range(0, 0.6)) = 0.18
        _WearScale ("Blotch size (1/m)", Float) = 0.07
        _Cracks ("Cracks", Range(0, 1)) = 0.3
        _CrackScale ("Crack cells (1/m)", Float) = 0.22
        _Streaks ("Rain streaks on steep faces", Range(0, 1)) = 0.3
        _Bump ("Grain", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Smoothness, _WetSmoothness, _Puddles, _PuddleScale, _Darken, _Wear, _WearScale, _Cracks, _CrackScale, _Streaks, _Bump;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CARPARTY_MAP_DEPTH_PASSES
        #include "MapShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uvFog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 facet = normalize(input.normalWS);
                float level = smoothstep(0.8, 0.97, facet.y);
                float steep = 1 - smoothstep(0.35, 0.8, abs(facet.y));

                // level faces: blotches, cracks, damp and puddles over the world's plan
                float blotch = MapFbm(p.xz * _WearScale + 5.3);
                float damp = smoothstep(0.32, 0.7, MapFbm(p.xz * _PuddleScale * 0.45 + 9.1)) * level;
                float pool = MapFbm(p.xz * _PuddleScale + 3.7);
                float edge = lerp(0.86, 0.36, _Puddles);
                float puddle = smoothstep(edge, edge + 0.06, pool) * level * step(0.001, _Puddles);
                float crack = (1 - smoothstep(0.0, 0.035, MapCrack(p.xz * _CrackScale))) * level * (1 - puddle);

                // steep faces: streaks along the wall and down it, long in the fall
                float3 side = cross(float3(0, 1, 0), facet);
                side = dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0);
                float streak = smoothstep(0.45, 0.8, MapFbm(float2(dot(p, side) * 1.9, p.y * 0.23))) * steep;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                albedo *= 1 + (blotch - 0.5) * 2 * _Wear;
                albedo *= 1 - _Cracks * 0.6 * crack;
                albedo *= 1 - _Darken * saturate(puddle + damp * 0.5) - _Streaks * 0.55 * streak;

                // grain pushes the facet's normal about where it is dry; a puddle lies flat
                const float e = 0.05;
                float2 g = p.xz * 5.5;
                float h = MapNoise(g), hx = MapNoise(g + float2(e, 0)), hy = MapNoise(g + float2(0, e));
                float3 push = float3(h - hx, 0, h - hy) / e;
                float3 n = normalize(facet + push * (_Bump * 0.2 * level * (1 - puddle)));
                n = normalize(lerp(n, float3(0, 1, 0), puddle));

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = saturate(lerp(_Smoothness + 0.22 * damp + 0.2 * streak, _WetSmoothness, puddle));
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = 0;

                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.uvFog.z);
                return half4(colour.rgb, 1);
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
