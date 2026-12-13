// rock of the Volcano Caldera tron map (the crater, its spires and pillars): "CarParty/Surface Triplanar" as it is (same
// properties, so a copy of the palette material carries over; its functions come from SurfaceTriplanar.hlsl, whose contract is
// the UnityPerMaterial block below), plus the heat that soaks into the rock's foot from the lava it stands by.
// A rock inside the edge glows low and faint from its hot ring; once the lava has flooded past it (further out than
// _EdgeRadius from _Center, both set by the map), and on the crater that always stands in lava, the glow climbs higher.
Shader "CarParty/Tron Caldera Rock"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Palette", 2D) = "white" {}
        _Metallic ("Metallic (no surface)", Range(0, 1)) = 0
        _Smoothness ("Smoothness (no surface)", Range(0, 1)) = 0.15
        _SurfaceIndex ("Surface (-1: the palette cell's)", Float) = -1
        _SurfaceUse ("Surface use (0 its colour, 1 detail)", Float) = 1
        _SurfaceStrength ("Surface strength", Range(0, 1)) = 1
        _NormalStrength ("Relief strength", Range(0, 3)) = 1.5
        _DetailContrast ("Detail contrast (over the flat colour)", Range(0, 6)) = 3
        _BaseContrast ("Own colour contrast", Range(0, 3)) = 1.6
        _TileBreak ("Break up the tiling (0 off)", Range(0, 1)) = 1
        _MacroShade ("Slow shade over many tiles", Range(0, 0.5)) = 0.16
        _SurfaceObjectSpace ("Follow the object (moving objects)", Float) = 0
        _Finish ("Finish (-1: the palette cell's)", Float) = -1
        _Weathering ("Weathering (tone drift, dust, streaks)", Range(0, 2)) = 1
        [NoScaleOffset] _SurfaceIds ("Palette cell surfaces", 2D) = "black" {}
        [NoScaleOffset] _SurfaceParams ("Surface scales", 2D) = "black" {}
        [NoScaleOffset] _SurfaceAlbedo ("Surface colour", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceDetail ("Surface detail", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceNormal ("Surface relief", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceMask ("Surface metallic / smoothness", 2DArray) = "" {}
        [HDR] _HeatColor ("Heat", Color) = (1, 0.42, 0.1, 1)
        _Heat ("Heat at the foot, inside the edge", Range(0, 2)) = 0.45
        _HeatHeight ("Heat climbs, inside the edge (m)", Float) = 1.6
        _FloodHeat ("Heat at the foot, in the lava", Range(0, 2)) = 0.9
        _FloodHeight ("Heat climbs, in the lava (m)", Float) = 5
        _Center ("Middle of the floor (world)", Vector) = (0, 0, 0, 0)
        _EdgeRadius ("Edge radius now (m)", Float) = 1000
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _HeatColor, _Center;
            float _Metallic, _Smoothness, _SurfaceIndex, _SurfaceUse, _SurfaceStrength, _NormalStrength, _SurfaceObjectSpace;
            float _DetailContrast, _BaseContrast, _TileBreak, _MacroShade;
            float _Finish, _Weathering;
            float _Heat, _HeatHeight, _FloodHeat, _FloodHeight, _EdgeRadius;
        CBUFFER_END

        #include "Assets/_Game/Shaders/SurfaceTriplanar.hlsl"
        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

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
                float3 place : TEXCOORD3;       // metres from the middle of the floor: x, up, z
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvFog = float3(input.uv, ComputeFogFactor(o.positionCS.z));
                o.place = o.positionWS - _Center.xyz;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 faceN = normalize(input.normalWS);
                SurfaceResult s = SampleSurface(input.uvFog.xy, input.positionWS, faceN);
                float3 n = s.normalWS;

                // heat from the lava at its foot: fades with height, soaks unevenly into the rock, shows most on faces that look down at it
                float3 place = input.place;
                half flooded = smoothstep(-1.5, 1.5, length(place.xz) - _EdgeRadius);
                float climbs = max(lerp(_HeatHeight, _FloodHeight, flooded), 0.05);
                half soak = CalderaNoise(float2(place.x + place.y * 0.5, place.z - place.y * 0.5) * 0.75);
                half heat = lerp(_Heat, _FloodHeat, flooded) * exp(-max(place.y, 0.0) / climbs);
                heat *= (0.55 + 0.45 * soak) * saturate(0.8 - 0.5 * faceN.y) * (0.88 + 0.12 * sin(_Time.y * 1.7 + soak * 9.0));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(input.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = s.albedo;
                surface.metallic = s.metallic;
                surface.specular = 0;
                surface.smoothness = s.smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = _HeatColor.rgb * heat;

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
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
    FallBack Off
}
