// triplanar surface textures (arrays built by SurfaceSetup) over flat palette colours, in metres since model UVs only hit a palette cell
// surface from _SurfaceIds or _SurfaceIndex; finish (_SurfaceIds blue or _Finish) and weathering (_Weathering 0 = off) per colour
Shader "CarParty/Surface Triplanar"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Palette", 2D) = "white" {}
        _Metallic("Metallic (no surface)", Range(0,1)) = 0
        _Smoothness("Smoothness (no surface)", Range(0,1)) = .15
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _SurfaceIndex("Surface (-1: the palette cell's)", Float) = -1
        _SurfaceUse("Surface use (0 its colour, 1 detail)", Float) = 1
        _SurfaceStrength("Surface strength", Range(0,1)) = 1
        _NormalStrength("Relief strength", Range(0,3)) = 1.5
        _DetailContrast("Detail contrast (over the flat colour)", Range(0,6)) = 3
        _BaseContrast("Own colour contrast", Range(0,3)) = 1.6
        _TileBreak("Break up the tiling (0 off)", Range(0,1)) = 1
        _MacroShade("Slow shade over many tiles", Range(0,0.5)) = 0.16
        _SurfaceObjectSpace("Follow the object (moving objects)", Float) = 0
        _Finish("Finish (-1: the palette cell's; 0 matte 1 gloss 2 metal 3 chrome 4 glass 5 rubber 6 satin)", Float) = -1
        _Weathering("Weathering (tone drift, dust, streaks)", Range(0,2)) = 1
        [NoScaleOffset] _SurfaceIds("Palette cell surfaces", 2D) = "black" {}
        [NoScaleOffset] _SurfaceParams("Surface scales", 2D) = "black" {}
        [NoScaleOffset] _SurfaceAlbedo("Surface colour", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceDetail("Surface detail", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceNormal("Surface relief", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceMask("Surface metallic / smoothness", 2DArray) = "" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _EmissionColor;
            float _Metallic, _Smoothness, _SurfaceIndex, _SurfaceUse, _SurfaceStrength, _NormalStrength, _SurfaceObjectSpace;
            float _DetailContrast, _BaseContrast, _TileBreak, _MacroShade;
            float _Finish, _Weathering;
        CBUFFER_END
        #include "SurfaceTriplanar.hlsl"
        #include "Assets/_Game/Shaders/GroundPress.hlsl"
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 lightmapUV:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2; float fog:TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            V Vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            half4 Frag(V v):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SurfaceResult s = SampleSurface(v.uv, v.positionWS, normalize(v.normalWS));
                float3 n = s.normalWS;
                half3 ground = s.albedo;
                half gloss = s.smoothness, shade = 1;
                GroundPress(v.positionWS, n, ground, gloss, shade);
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = SAMPLE_GI(v.lightmapUV, v.vertexSH, n);
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(v.lightmapUV);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = ground;
                surface.metallic = s.metallic;
                surface.smoothness = gloss;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = shade;
                surface.emission = _EmissionColor.rgb;
                surface.alpha = 1;
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(v.positionCS, surface, inputData);
                #endif
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceMetaVertex
            #pragma fragment SurfaceMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv0:TEXCOORD0; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; };
            struct MV { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; };
            MV SurfaceMetaVertex(MA v)
            {
                MV o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv0;
                return o;
            }
            half4 SurfaceMetaFragment(MV v):SV_Target
            {
                SurfaceResult s = SampleSurface(v.uv, v.positionWS, normalize(v.normalWS));
                MetaInput meta = (MetaInput)0;
                meta.Albedo = s.albedo * (1 - s.metallic) + s.albedo * s.metallic * .15;
                meta.Emission = _EmissionColor.rgb;
                return MetaFragment(meta);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            struct DA { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct DV { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            DV DNVert(DA v)
            {
                DV o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 DNFrag(DV v):SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * .5 + .5;
                    return half4(PackFloat2To888(saturate(oct)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapShadowVert
            #pragma fragment MapShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapDepthFrag
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    // no Fallback: with UsePass above, Unity 6 would drop the whole subshader
}
