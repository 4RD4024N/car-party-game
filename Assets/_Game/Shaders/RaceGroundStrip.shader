// the strips beside the race tracks' road: grass verge from the same grass and snow as the land (RaceGround.hlsl),
// so verge and terrain meet without a seam, worn to earth near the road; with Gravel on, the gravel trap:
// pebbles near, loose and darker in ruts cars left
Shader "CarParty/Race Ground Strip"
{
    Properties
    {
        _GrassLush ("Grass lush", Color) = (0.25, 0.46, 0.12, 1)
        _GrassDry ("Grass dry", Color) = (0.55, 0.55, 0.26, 1)
        _GrassDark ("Grass dark patches", Color) = (0.13, 0.3, 0.08, 1)
        _DryAmount ("Dry drifts", Range(0, 1)) = 0.5
        _FlowerColor ("Flowers", Color) = (0.95, 0.82, 0.25, 1)
        _Flowers ("Flower fields", Range(0, 1)) = 0
        _DirtColor ("Earth", Color) = (0.33, 0.25, 0.17, 1)
        _RockColor ("Stones", Color) = (0.52, 0.5, 0.47, 1)
        _RockDark ("Stones dark", Color) = (0.22, 0.21, 0.2, 1)
        _Snow ("Snow", Range(0, 1)) = 0
        _SnowLine ("Snow line (world y)", Float) = 40
        _Worn ("Worn to earth by the road", Range(0, 1)) = 0.4
        [ToggleUI] _Gravel ("Gravel trap", Float) = 0
        _GravelColor ("Gravel", Color) = (0.6, 0.56, 0.5, 1)
        _GravelDark ("Gravel dark", Color) = (0.36, 0.34, 0.31, 1)
        _DetailFar ("Fine detail gone by (m)", Float) = 26
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassLush, _GrassDry, _GrassDark, _FlowerColor, _DirtColor, _RockColor, _RockDark, _GravelColor, _GravelDark;
            float _DryAmount, _Flowers, _Snow, _SnowLine, _Worn, _Gravel, _DetailFar;
        CBUFFER_END

        // rock beds and lichen are the terrain's; the strip shows none
        #define _Strata 0.0
        #define _Lichen 0.0
        #define CARPARTY_RACE_DEPTH_PASSES
        #include "RaceShared.hlsl"
        #include "RaceGround.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RaceVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(RaceVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float2 w = p.xz;
                float across = input.uv.x;
                float along = input.uv.y;

                float fp = RaceFootprint(p);
                float near = RaceNear(p, _DetailFar);
                float fine = RaceKeep(fp, 0.12) * near;
                float mid = RaceKeep(fp, 1.0);
                float width = RaceRoadWidth(input.uv, 12.0);
                float beyond = RaceBeyondEdge(input.uv, width);

                float3 albedo;
                float smoothness, occlusion = 1.0;
                if (_Gravel > 0.5)
                {
                    float big = MapFbm(w * 0.25 + 1.0);
                    float pebbleA = lerp(0.5, MapNoise(w * 17.0), fine);
                    float pebbleB = lerp(0.5, MapNoise(float2(w.x * 0.8 - w.y * 0.6, w.x * 0.6 + w.y * 0.8) * 29.0 + 3.0), fine);
                    float3 c = lerp(_GravelDark.rgb, _GravelColor.rgb, saturate(0.35 + big * 0.5 + (pebbleA - 0.5) * 0.9));
                    c *= 0.9 + 0.2 * pebbleB;
                    // ruts where cars ploughed through, the gravel pushed up and darker
                    float rut = smoothstep(0.62, 0.8, MapNoise(float2(across * 1.8, along * 0.035)) * (0.6 + 0.6 * MapNoise(float2(along * 0.02, 5.0))));
                    c *= 1.0 - 0.3 * rut;
                    albedo = c;
                    smoothness = 0.12 + 0.05 * rut;
                    occlusion = 1.0 - 0.3 * (1.0 - pebbleA) * fine;
                }
                else
                {
                    float hg, hd;
                    float3 grass = RaceGrassColour(w, fine, mid, hg);
                    float3 dirt = RaceDirtColour(w, fine, mid, hd);
                    // bald and rutted where wheels drop off the road, fewer further out
                    // in clods (voronoi), so the bare patches end in broken edges, not blobs
                    float clods = MapVoronoiStep(w * 1.4 + 8.1);
                    float worn = smoothstep(0.55, 0.75, MapFbm(float2(along * 0.06, across * 0.3 + 2.0)) + hg * 0.15 + clods * 0.1);
                    worn *= (1.0 - smoothstep(1.0, 3.5, beyond + clods * 0.7)) * _Worn;
                    albedo = lerp(grass, dirt, worn);
                    smoothness = lerp(0.1, 0.12, worn);
                    occlusion = 1.0 - 0.15 * (1.0 - hg) * mid;
                    float snow = RaceSnow(p, n, hg);
                    albedo = lerp(albedo, float3(0.86, 0.89, 0.93) * (0.94 + 0.06 * hg), snow);
                    smoothness = lerp(smoothness, 0.38, snow);
                }

                half3 colour = RaceLit(p, input.positionCS, input.pivotFog.w, n, (half3)albedo, 0, (half)smoothness, (half)occlusion);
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
            #pragma vertex RaceShadowVert
            #pragma fragment RaceShadowFrag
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
            #pragma vertex RaceDepthVert
            #pragma fragment RaceDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex RaceDepthVert
            #pragma fragment RaceNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
