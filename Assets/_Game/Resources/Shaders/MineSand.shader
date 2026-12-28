Shader "CarParty/Mine Sand"
{
    Properties
    {
        _SandColor("Sand tint", Color) = (1,1,1,1)
        _DeepColor("Exposed sand tint", Color) = (0.66,0.56,0.44,1)
        _Smoothness("Smoothness", Range(0,1)) = 0.08
        _SurfaceIndex("Sand texture index", Float) = 0
        _HasSand("Has sand textures", Float) = 0
        _NormalStrength("Grain relief", Range(0,2)) = 0.8
        [NoScaleOffset] _SurfaceAlbedo("Sand albedo", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceNormal("Sand normal", 2DArray) = "" {}
        [NoScaleOffset] _SurfaceDetail("Sand detail", 2DArray) = "" {}
        [HideInInspector] _SurfaceMask("Surface mask", 2DArray) = "" {}
        [HideInInspector] _SurfaceIds("Surface ids", 2D) = "white" {}
        [HideInInspector] _SurfaceParams("Surface parameters", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma require 2darray
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D_ARRAY(_SurfaceAlbedo); SAMPLER(sampler_SurfaceAlbedo);
            TEXTURE2D_ARRAY(_SurfaceNormal);
            TEXTURE2D_ARRAY(_SurfaceDetail);
            CBUFFER_START(UnityPerMaterial)
                float4 _SandColor, _DeepColor;
                float _Smoothness, _SurfaceIndex, _HasSand, _NormalStrength;
            CBUFFER_END
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            #include "Assets/_Game/Shaders/MapSets.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float crater : TEXCOORD2; float fog : TEXCOORD3; half3 vertexSH : TEXCOORD4; };
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f*f*(3.0-2.0*f);
                return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x), lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
            }
            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.crater = v.color.r;
                o.fog = ComputeFogFactor(p.positionCS.z);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                // world-space projection keeps chunk seams continuous
                float2 p = v.positionWS.xz;
                float broad = Noise(p * 0.055);
                float mid = Noise(p * 0.31);
                float crater = saturate(v.crater * (0.85 + mid * 0.25));
                half3 sand = half3(0.66, 0.54, 0.38);
                float3 n = normalize(v.normalWS);
                [branch] if (_HasSand > 0.5 && _MapSetsOn > 0.5)
                {
                    half3 mean = SAMPLE_TEXTURE2D_ARRAY_LOD(_SurfaceAlbedo, sampler_SurfaceAlbedo, p, _SurfaceIndex, 10).rgb;
                    MapSet set = MapSetAt(MAPSET_SAND, v.positionWS, ddx(v.positionWS), ddy(v.positionWS), n, distance(_WorldSpaceCameraPos, v.positionWS));
                    sand = MapSetDrift(MAPSET_SAND, p, mean * _SandColor.rgb) * set.ratio;
                    n = MapSetNormal(n, set.lean);
                }
                else if (_HasSand > 0.5)
                {
                    float2 uv = p / 3.0;
                    float2 dx = ddx(uv), dy = ddy(uv);
                    // hides tiling
                    float blend = smoothstep(0.25, 0.75, Noise(p * 0.075 + 7.3));
                    float2 uvB = uv + float2(0.37, 0.61);
                    half3 albedoA = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uv, _SurfaceIndex, dx, dy).rgb;
                    half3 albedoB = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceAlbedo, sampler_SurfaceAlbedo, uvB, _SurfaceIndex, dx, dy).rgb;
                    half2 normalA = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceNormal, sampler_SurfaceAlbedo, uv, _SurfaceIndex, dx, dy).rg * 2 - 1;
                    half2 normalB = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceNormal, sampler_SurfaceAlbedo, uvB, _SurfaceIndex, dx, dy).rg * 2 - 1;
                    half detail = SAMPLE_TEXTURE2D_ARRAY_GRAD(_SurfaceDetail, sampler_SurfaceAlbedo, uv * 1.7, _SurfaceIndex, dx * 1.7, dy * 1.7).r;
                    sand = lerp(albedoA, albedoB, blend) * _SandColor.rgb;
                    sand *= 1.0 + (detail - 0.5) * 0.38;
                    half2 relief = lerp(normalA, normalB, blend) * _NormalStrength;
                    float3 tangent = normalize(float3(n.y, -n.x, 0.0) + float3(0.0001, 0, 0));
                    float3 bitangent = normalize(cross(tangent, n));
                    n = normalize(n + tangent * relief.x + bitangent * relief.y);
                }
                sand *= 0.94 + broad * 0.1 + (mid - 0.5) * 0.07;
                sand = lerp(sand, sand * _DeepColor.rgb, crater);
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(v.positionWS, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1,1,1,1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = sand;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, v.fog);
                return color;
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // same material buffer as the forward pass (SRP Batcher)
            CBUFFER_START(UnityPerMaterial)
                float4 _SandColor, _DeepColor;
                float _Smoothness, _SurfaceIndex, _HasSand, _NormalStrength;
            CBUFFER_END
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // same material buffer as the forward pass (SRP Batcher)
            CBUFFER_START(UnityPerMaterial)
                float4 _SandColor, _DeepColor;
                float _Smoothness, _SurfaceIndex, _HasSand, _NormalStrength;
            CBUFFER_END
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
