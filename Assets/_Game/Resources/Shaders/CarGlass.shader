// car window glass (CarVisuals.DressTrim): dark tinted pane that mirrors the sky at a slant
// _Dirt, _DirtColor, _DirtFrame from CarDirt, _Crack from CarDamage
// highlights held down: a mirror-bright pane flares white under the party sun
Shader "CarParty/Car Glass"
{
    Properties
    {
        _BaseColor("Tint", Color) = (0.05,0.06,0.07,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.82
        _Sky("Sky mirrored at a slant", Range(0,1)) = 0.7
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        _Crack("Cracked", Range(0,1)) = 0
        _CrackScale("Crack cells (per metre, object space)", Float) = 3.5
        _CrackCenter("Where the cracks start (object space; w: radius)", Vector) = (0,0,0,0.9)
        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Shaders/SafeReflection.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _CrackCenter, _DirtColor;
            float4x4 _DirtFrame;
            float _Smoothness, _Sky, _Cutoff, _Cull, _Crack, _CrackScale, _Dirt;
        CBUFFER_END
        #include "CarSurface.hlsl"
        #include "CarMirror.hlsl"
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3; float3 positionOS : TEXCOORD4; half3 sh : TEXCOORD5;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb * _BaseColor.rgb;
                half smoothness = _Smoothness;
                float3 carP, carN;
                CarSpace(_DirtFrame, v.positionWS, v.positionOS, n, carP, carN);
                float px = length(fwidth(carP));
                float height = 0.0;
                float clear = 1.0;

                if (_Dirt > 0.001)
                {
                    GrimeLayers g = Grimed(carP, carN, _Dirt, px);
                    albedo = lerp(albedo, GrimeColour(g, _DirtColor.rgb), g.cover * 0.9);
                    smoothness = lerp(smoothness, lerp(0.1, 0.4, g.wet), g.cover);
                    clear *= 1.0 - g.cover;
                    height += g.height;
                }
                if (_Crack > 0.001)
                {
                    float crack = Cracks(v.positionOS, _CrackScale, _CrackCenter) * _Crack;
                    albedo = lerp(albedo, half3(0.74, 0.78, 0.80), crack * 0.7);
                    smoothness = lerp(smoothness, 0.3, crack * 0.8);
                    clear *= 1.0 - crack * 0.8;
                    height -= crack * 0.0008;
                }
                n = Bump(n, v.positionWS, height * saturate(1.3 - px * 40.0));

                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
                inputData.fogCoord = v.fog;
                inputData.bakedGI = SampleSHPixel(v.sh, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = Finite(color.rgb);

                // sky by Schlick fresnel with a floor so the pane reads as glass head on, not only at a slant
                float facing = 1.0 - saturate(dot(n, view));
                float f2 = facing * facing;
                float slant = max(f2 * f2, 0.1 + 0.9 * f2 * f2 * facing);
                half3 sky = GlossyEnvironmentReflection(reflect(-view, n), v.positionWS, 1.0 - smoothness, 1.0h, inputData.normalizedScreenSpaceUV);
                half3 skyLit = min(lerp(sky, Surroundings(reflect(-view, n), carP), 0.7h), 1.2h);
                color.rgb += skyLit * (slant * _Sky * clear);

                // a tight sun glint on top of the PBR lobe
                Light sun = GetMainLight(inputData.shadowCoord);
                float3 halfDir = normalize(sun.direction + view);
                float glint = pow(saturate(dot(n, halfDir)), 900.0) * sun.shadowAttenuation;
                color.rgb += sun.color * (glint * 1.2 * clear);

                // one soft diagonal sheen across each pane, fixed to the car
                float diag = frac((carP.y + (carP.x + carP.z) * 0.7) * 0.8) - 0.5;
                float band = diag / 0.09;
                float sheen = exp(-band * band);
                color.rgb += (skyLit + 0.15) * (sheen * 0.08 * clear);
                float peak = max(color.r, max(color.g, color.b));
                color.rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);

                color.rgb = MixFog(color.rgb, v.fog);
                return half4(Finite(color.rgb), 1);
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
            struct DA { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            #if defined(_WRITE_SMOOTHNESS)
                #define NORMALS_SMOOTHNESS (_Smoothness)
            #else
                #define NORMALS_SMOOTHNESS 0
            #endif
            half4 DNFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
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
    FallBack "Universal Render Pipeline/Lit"
}
