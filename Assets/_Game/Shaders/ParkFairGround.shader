// the fairground's field (Map_Park_Fair) after rain: grass and gravel drawn over the palette's flat colours under URP's own lighting, so the lanterns and the
// booths' coloured light lie on it. A cell greener than it is red or blue is grass: clumps, blades' grain, worn to earth in patches; the rest is gravel: stones'
// specks, finer grit, dark puddles that stand level and mirror the lamps. Damp: grass has a sheen, gravel less, the puddles nearly a mirror's.
// The fine grain fades with distance before a pixel outgrows it.
Shader "CarParty/ParkFair Ground"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _GrassSmooth ("Grass smoothness", Range(0, 1)) = 0.42
        _GravelSmooth ("Gravel smoothness", Range(0, 1)) = 0.3
        _PuddleSmooth ("Puddle smoothness", Range(0, 1)) = 0.88
        _Puddles ("Puddles on the gravel", Range(0, 1)) = 0.35
        _Wear ("Worn grass", Range(0, 1)) = 0.5
        _WearColor ("Worn grass's earth", Color) = (0.3, 0.24, 0.16, 1)
        _Grain ("Grain", Range(0, 1)) = 0.6
        _Relief ("Relief", Range(0, 1)) = 0.3
        _GrainReach ("Grain seen to (m)", Float) = 60
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _WearColor;
            float _GrassSmooth, _GravelSmooth, _PuddleSmooth, _Puddles, _Wear, _Grain, _Relief, _GrainReach;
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
                float2 q = p.xz;
                half3 cell = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float grass = step(max(cell.r, cell.b) * 1.1, cell.g);
                float near = saturate(1 - distance(p, _WorldSpaceCameraPos) / max(_GrainReach, 1)) * _Grain;
                // metres of ground under a pixel: a grain fades out before a pixel outgrows it (at a low angle that is close by)
                float2 spread = fwidth(q);
                float foot = max(spread.x, spread.y);
                float fine = near * saturate(1 - foot * 14.0), mid = near * saturate(1 - foot * 9.0), coarse = near * saturate(1 - foot * 4.0);

                // grass: clumps of another tone, the blades' grain, earth where feet and tyres wore it through
                float clump = MapFbm(q * 0.35);
                float blades = MapNoise(q * 9.0);
                float worn = smoothstep(0.66 - 0.2 * _Wear, 0.82 - 0.2 * _Wear, MapFbm(q * 0.11 + 31.7)) * step(0.001, _Wear);
                half3 turf = cell * (0.78 + 0.42 * clump) * (1 + (blades - 0.5) * 0.6 * mid + (MapNoise(q * 3.1 + 7.7) - 0.5) * 0.3 * coarse);
                turf = lerp(turf, _WearColor.rgb * (0.8 + 0.4 * blades), worn * 0.75);

                // gravel: stones as specks, drifts of finer grit, water standing in the low places
                float stones = MapNoise(q * 14.0), pebbles = MapNoise(q * 4.0 + 3.9);
                float grit = MapFbm(q * 0.6 + 5.3);
                float puddle = smoothstep(0.7 - 0.25 * _Puddles, 0.76 - 0.25 * _Puddles, MapFbm(q * 0.16 + 11.9)) * step(0.001, _Puddles);
                half3 stone = cell * (0.8 + 0.32 * grit) * (1 + (stones - 0.5) * 0.8 * fine + (pebbles - 0.5) * 0.45 * coarse);
                stone = lerp(stone, stone * 0.42, puddle);

                half3 albedo = lerp(stone, turf, grass);
                float smoothness = lerp(lerp(_GravelSmooth, _PuddleSmooth, puddle), _GrassSmooth * (1 - 0.6 * worn), grass);
                // the ground's small relief breaks the lamps' highlights up; a puddle lies flat
                float level = lerp(1 - puddle, 1, grass);
                float3 push = float3(MapNoise(q * 5.0) - 0.5, 0, MapNoise(q * 5.0 + 17.3) - 0.5) * (_Relief * near * saturate(1 - foot * 5.0) * level);
                float3 n = normalize(facet + push);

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
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;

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
