// builders' netting on the burning city's unfinished towers (Lava_Net): hung in folds from tubes that show through it, holes burnt in it, their edges
// charred and still glowing
Shader "CarParty/Lava Net"
{
    Properties
    {
        [MainColor] _BaseColor ("Netting", Color) = (0.2, 0.66, 0.36, 1)
        _Tube ("Tubes behind it", Color) = (0.1, 0.1, 0.11, 1)
        _Burnt ("How much is burnt away", Range(0, 1)) = 0.7
        [HDR] _Ember ("Embers", Color) = (1.5, 0.3, 0.02, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Tube, _Ember;
            float _Burnt;
        CBUFFER_END

        #include "TronCalderaShared.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float4 normalFog : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalFog = float4(TransformObjectToWorldNormal(input.normalOS), ComputeFogFactor(o.positionCS.z));
            return o;
        }

        // metres along the wall and up
        float2 Place(Varyings input)
        {
            float3 n = normalize(input.normalFog.xyz), along = normalize(cross(n, float3(0, 1, 0)) + float3(1e-4, 0, 0));
            return float2(dot(input.positionWS - _WorldSpaceCameraPos, along) + dot(fmod(_WorldSpaceCameraPos, 1024.0), along), input.positionWS.y);
        }

        // how much is left here; below 0 it is burnt away
        float Left(float2 at)
        {
            float hole = CalderaNoise(at * 0.28 + 9.0) * 0.72 + CalderaNoise(at * 1.4 + 3.0) * 0.2 + CalderaNoise(at * 5.0) * 0.08;
            return lerp(0.95, 0.5, _Burnt) - hole;
        }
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

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 p = input.positionWS, n = normalize(input.normalFog.xyz), view = GetWorldSpaceNormalizeViewDir(p);
                float2 at = Place(input);
                float left = Left(at);
                clip(left);
                float3 along = normalize(cross(n, float3(0, 1, 0)) + float3(1e-4, 0, 0));
                if (!front) n = -n;
                float pixel = max(fwidth(at.x), fwidth(at.y));
                half close = saturate(1.4 - pixel * 3.0);
                // folds, deeper towards the foot of each storey's cloth, stirred a little by the fires' draught
                float sway = sin(_Time.y * 1.3 + at.x * 0.7) * 0.12;
                float fold = at.x * 4.2 + CalderaNoise(at * float2(0.7, 0.25)) * 5.0 + sway;
                n = normalize(n + along * cos(fold) * 0.5 * close);
                half3 albedo = _BaseColor.rgb * (0.78 + 0.3 * sin(fold) * close + 0.25 * CalderaNoise(at * 0.5 + 40.0));
                // the weave
                float2 mesh = abs(frac(at * 7.0) - 0.5);
                albedo *= 1.0 - 0.35 * smoothstep(0.32, 0.45, max(mesh.x, mesh.y)) * saturate(1.3 - pixel * 14.0);
                // tubes it hangs on
                float2 tube = float2(abs(frac(at.x / 2.6) - 0.5) * 2.6, abs(frac(at.y / 2.1) - 0.5) * 2.1);
                half behind = 1.0 - smoothstep(0.05, 0.09 + pixel, min(tube.x, tube.y));
                albedo = lerp(albedo, _Tube.rgb, behind * 0.6);
                // charred round the holes
                half char_ = 1.0 - smoothstep(0.03, 0.13, left);
                albedo = lerp(albedo, half3(0.02, 0.016, 0.015), char_ * 0.92);
                half beat = 0.55 + 0.45 * CalderaNoise(at * 2.0 + float2(0.0, CalderaLoop(_Time.y * 0.75)));
                half3 glow = _Ember.rgb * (1.0 - smoothstep(0.0, 0.022 + pixel * 0.1, left)) * beat;
                half occlusion = 1;
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.bakedGI = SampleSH(n);
                inputData.vertexLighting = VertexLighting(p, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = 0.08;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = occlusion;
                surface.alpha = 1;
                surface.emission = glow;
                half4 colour = UniversalFragmentPBR(inputData, surface);
                colour.rgb = MixFog(colour.rgb, input.normalFog.w);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target
            {
                clip(Left(Place(input)));
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Normals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Normals(Varyings input) : SV_Target
            {
                clip(Left(Place(input)));
                float3 n = normalize(input.normalFog.xyz);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
