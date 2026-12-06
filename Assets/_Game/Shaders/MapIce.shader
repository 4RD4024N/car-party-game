// ice of the frozen lake map: the lake's floor, the frozen falls, icicles. The palette's colour under URP's own lighting, smooth enough to mirror the sky and
// carry the sun's streak, never chalk: under the surface the deep colour shows (more looking down, more where the ice is clear than where it is milky),
// white cracks on top with their darker walls going down under them (the same cracks seen deeper, shifted by the view), patches of frost that take the shine off;
// steep faces get frozen runs, a pale rim, and the sun coming through from behind.
Shader "CarParty/Map Ice"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (0.83, 0.9, 0.98, 1)
        _DeepColor ("Deep ice", Color) = (0.2, 0.47, 0.72, 1)
        _Look ("Deep colour showing", Range(0, 1)) = 0.6
        _Smoothness ("Smoothness", Range(0, 1)) = 0.82
        _CrackSize ("Crack cells (m)", Float) = 6
        _Cracks ("Cracks", Range(0, 1)) = 0.7
        _CrackDepth ("Crack depth (m)", Float) = 0.45
        _Frost ("Frost patches", Range(0, 1)) = 0.5
        _FrostSize ("Frost patch size (m)", Float) = 16
        _Runs ("Frozen runs (steep faces)", Range(0, 1)) = 0.5
        _Rim ("Pale rim (steep faces)", Range(0, 2)) = 0.4
        _Backlight ("Sun through the ice", Range(0, 2)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _DeepColor;
            float _Look, _Smoothness, _CrackSize, _Cracks, _CrackDepth, _Frost, _FrostSize, _Runs, _Rim, _Backlight;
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
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float nv = saturate(dot(n, v));
                float steep = 1 - smoothstep(0.5, 0.85, abs(n.y));
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                const half3 white = half3(0.95, 0.975, 1);

                // level ice
                // the cracks' grid is bent by a slow noise so its cells are no honeycomb, and a crack fades out here and there along its run
                float2 plan = p.xz;
                float size = max(_CrackSize, 0.1);
                float2 bend = (float2(MapFbm(plan / (size * 1.7) + 2.9), MapFbm(plan / (size * 1.7) + 37.1)) - 0.5) * (size * 0.9);
                float2 deeper = plan - v.xz / max(v.y, 0.3) * _CrackDepth;
                float kept = smoothstep(0.34, 0.5, MapFbm(plan / (size * 1.3) + 61.3));
                float crack = (1 - smoothstep(0.003, 0.012, MapCrack((plan + bend) / size))) * kept;
                float hair = 1 - smoothstep(0.003, 0.016, MapCrack((plan + bend * 0.6) / size * 2.9 + 4.1));
                hair *= smoothstep(0.45, 0.62, MapFbm(plan / (size * 0.9) + 13.7));
                float under = (1 - smoothstep(0.0, 0.045, MapCrack((deeper + bend) / size))) * kept;
                float milky = smoothstep(0.38, 0.7, MapFbm(plan / 21 + 9.3));
                float frost = smoothstep(0.5, 0.72, MapFbm(plan / max(_FrostSize, 0.1))) * _Frost;
                float look = 0.5 + 0.5 * nv;
                half3 level = lerp(base, _DeepColor.rgb, _Look * lerp(0.8, 0.3, milky) * look);
                level = lerp(level, _DeepColor.rgb * 0.5, under * 0.55 * (1 - 0.7 * milky));
                level = lerp(level, white, saturate(crack + hair * 0.4) * _Cracks);
                level = lerp(level, white, frost);
                float levelSmooth = lerp(_Smoothness * lerp(1, 0.8, milky), 0.3, saturate(frost + crack * 0.6));

                // steep ice: frozen runs down it
                float3 side = cross(float3(0, 1, 0), n);
                side = dot(side, side) > 1e-4 ? normalize(side) : float3(1, 0, 0);
                float along = dot(p, side);
                float run = MapNoise(float2(along * 1.9, p.y * 0.22));
                float fine = MapNoise(float2(along * 6.1, p.y * 0.55 + 3.7));
                half3 wall = lerp(base, _DeepColor.rgb, _Look * (0.3 + 0.5 * smoothstep(0.35, 0.7, run)));
                wall = lerp(wall, white, smoothstep(0.6, 0.8, fine * 0.6 + run * 0.4) * _Runs);

                Light sun = GetMainLight();
                float through = pow(saturate(dot(v, -sun.direction)), 3);
                half3 albedo = lerp(level, wall, steep);

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = lerp(levelSmooth, _Smoothness, steep);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = steep * (white * (pow(1 - nv, 3) * _Rim * 0.5) + albedo * min(sun.color, half3(1.2, 1.2, 1.2)) * (through * _Backlight));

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
