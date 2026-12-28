Shader "CarParty/Workshop Lit"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _UseTexture("Metre projection", Float) = 0
        _TileSize("Texture size in metres", Float) = 1
        _TextureOrigin("Workshop origin", Vector) = (0,0,0,0)
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = .4
        _RoughMin("Texture roughness minimum", Float) = .5
        _RoughMax("Texture roughness maximum", Float) = .9
        _BumpDistance("Surface relief in metres", Float) = 0
        [NoScaleOffset] _DetailMap("Detail (R tone, G cavity, B smoothness)", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _DetailNormal("Detail's normal map", 2D) = "bump" {}
        _DetailTile("Detail tile (m)", Float) = 2
        _DetailStrength("Detail strength", Range(0,1)) = 0
        _FloorStrength("Detail strength on upward faces", Range(0,1)) = 1
        _DetailFar("Detail gone by (m)", Float) = 40
        _DetailBump("Joint depth (m)", Float) = .012
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _VertexAlpha("Use wear opacity", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 0
        [Toggle] _ZWrite("Depth write", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Shaders/SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        TEXTURE2D(_DetailNormal);
        #include "Assets/_Game/Shaders/MapDetail.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _EmissionColor, _TextureOrigin;
            float _UseTexture, _TileSize, _Metallic, _Smoothness, _VertexAlpha;
            float _RoughMin, _RoughMax, _BumpDistance;
            float _DetailTile, _DetailStrength, _FloorStrength, _DetailFar, _DetailBump;
        CBUFFER_END
        float _MapPaintDetailOff;
        float2 WorkshopPlane(float3 positionWS, float3 normalWS)
        {
            float3 p = positionWS - _TextureOrigin.xyz;
            float3 an = abs(normalWS);
            return an.y >= max(an.x,an.z) ? p.xz : an.z >= an.x ? p.xy : p.zy;
        }
        float2 WorkshopUV(float3 positionWS, float3 normalWS)
        {
            return WorkshopPlane(positionWS,normalWS) / max(_TileSize,.001);
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; float2 lightmapUV:TEXCOORD1; };
            struct V {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float4 color:COLOR; float2 uv:TEXCOORD2; float fog:TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.color = v.color; o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            #include "Assets/_Game/Shaders/MapSets.hlsl"
            half4 Frag(V v):SV_Target
            {
                float3 n = normalize(v.normalWS);
                // blender MaterialUV: XY for floors, XZ for rear walls
                float2 uv = WorkshopUV(v.positionWS,n);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
                half3 albedo = lerp(_BaseColor.rgb,tex.rgb,_UseTexture);
                float luminance = dot(tex.rgb,float3(.2126,.7152,.0722));
                // the flat colours get the maps' stylized detail (Art/MapPaint), as Map Painted draws it: tone, cavity, sheen
                float strength = _DetailStrength*(1-_MapPaintDetailOff)*saturate(1.6-distance(_WorldSpaceCameraPos,v.positionWS)/max(_DetailFar,1));
                strength *= lerp(1,_FloorStrength,smoothstep(.6,.85,n.y));
                float2 duv = WorkshopPlane(v.positionWS,n)/max(_DetailTile,.001);
                float2 duvx = ddx(duv), duvy = ddy(duv);
                half3 d = half3(.5,1,.5);
                float2 lean = 0;
                [branch] if (strength > .01)
                {
                    d = SAMPLE_TEXTURE2D_GRAD(_DetailMap,sampler_DetailMap,duv,duvx,duvy).rgb;
                    lean = MapDetailLean(SAMPLE_TEXTURE2D_GRAD(_DetailNormal,sampler_DetailMap,duv,duvx,duvy),MapDetailRelief(_DetailBump,_DetailTile)*strength);
                }
                half cavity = saturate(d.g*1.5);
                albedo *= (1+(d.r-.5)*1.6*strength)*lerp(1,cavity,strength*.6);
                // albedo-derived relief, as in the source material
                float3 dpdx = ddx(v.positionWS), dpdy = ddy(v.positionWS);
                float height = _BumpDistance*.24*_UseTexture*luminance;
                float3 r1 = cross(dpdy,n), r2 = cross(n,dpdx);
                float det = dot(dpdx,r1);
                float3 grad = sign(det)*(ddx(height)*r1+ddy(height)*r2);
                // and the detail's own normal map, in the plane WorkshopPlane took
                float3 an = abs(n);
                float3 turned = an.y >= max(an.x,an.z) ? float3(lean.x,0,lean.y) : an.z >= an.x ? float3(lean.x,lean.y,0) : float3(0,lean.y,lean.x);
                float3 joints = turned - n*dot(turned,n);
                n = normalize(normalize(abs(det)*n - grad + 1e-10*n) + joints);
                // what the map up says is asphalt or concrete (GroundTones)
                float gloss = 1;
                half3 tint;
                float named = MapGroundOf(_BaseColor.rgb, step(.75,n.y), tint);
                if (_UseTexture < .5) albedo *= tint;
                MapSetOver(_UseTexture > .5 ? MAPSET_NONE : named, .9, v.positionWS, albedo, gloss, n);
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = SAMPLE_GI(v.lightmapUV,v.vertexSH,n);
                inputData.vertexLighting = VertexLighting(v.positionWS,n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(v.lightmapUV);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = saturate(lerp(_Smoothness,1-lerp(_RoughMin,_RoughMax,luminance),_UseTexture)+(d.b-.5)*.6*strength);
                surface.normalTS = half3(0,0,1);
                surface.occlusion = lerp(1,cavity,strength);
                surface.emission = _EmissionColor.rgb;
                surface.alpha = _BaseColor.a * lerp(1,v.color.a,_VertexAlpha);
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(v.positionCS, surface, inputData);
                #endif
                half4 color = UniversalFragmentPBR(inputData,surface);
                color.rgb = MixFog(color.rgb,v.fog);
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
            #pragma vertex WorkshopMetaVertex
            #pragma fragment WorkshopMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MA { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; };
            struct MV { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; };
            MV WorkshopMetaVertex(MA v)
            {
                MV o;
                o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz,v.uv1,v.uv2);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 WorkshopMetaFragment(MV v):SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,WorkshopUV(v.positionWS,normalize(v.normalWS))).rgb;
                half3 color = lerp(_BaseColor.rgb,tex,_UseTexture);
                MetaInput meta = (MetaInput)0;
                meta.Albedo = color*(1-_Metallic)+color*_Metallic*.15;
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
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            struct DA {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
            struct DV {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;};
            DV DNVert(DA v) {DV o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;}
            #if defined(_WRITE_SMOOTHNESS)
                #define NORMALS_SMOOTHNESS (lerp(_Smoothness, 1 - _RoughMin, _UseTexture))
            #else
                #define NORMALS_SMOOTHNESS 0
            #endif
            half4 DNFrag(DV v):SV_Target
            {
                float3 n=normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(n)*.5+.5;
                    return half4(PackFloat2To888(saturate(oct)), NORMALS_SMOOTHNESS);
                #else
                    return half4(n, NORMALS_SMOOTHNESS);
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
}
