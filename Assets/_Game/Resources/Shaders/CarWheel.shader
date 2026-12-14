// a wheel's metal (CarVisuals.DressTrim puts it on rim, steel and brake disc materials, one copy per wheel). drawn in the wheel's own space
// rim (_Disc 0): the model's metal, with brake dust baked on from the hub outwards (_BrakeDust) and road dirt at the lip (_Dirt)
// brake disc (_Disc 1): turned steel with a polished band where the pads run, tempered blue when warm, glowing orange when hot (_Heat)
// _BrakeDust and _Heat come from CarDirt; _Axle and _Hub from the part's bounds: thin axis, middle, radius
// highlights are held down like the glass: a mirror rim flares white under the party sun
Shader "CarParty/Car Wheel"
{
    Properties
    {
        _BaseColor("Color", Color) = (0.7,0.7,0.72,1)
        _BaseMap("Albedo", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1)) = 0.2
        _Smoothness("Smoothness", Range(0,1)) = 0.4
        _Disc("Brake disc", Range(0,1)) = 0
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        _BrakeDust("Brake dust", Range(0,1)) = 0
        _Heat("Brake heat", Range(0,1)) = 0
        _Axle("Axle (object space)", Vector) = (1,0,0,0)
        _Hub("Hub (object space; w: radius, 0 unknown)", Vector) = (0,0,0,0)
        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _DirtColor, _Axle, _Hub;
            float _Metallic, _Smoothness, _Cutoff, _Cull, _Disc, _Dirt, _BrakeDust, _Heat;
        CBUFFER_END
        #include "CarSurface.hlsl"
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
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
                half metallic = _Metallic;
                half smoothness = _Smoothness;
                half3 emission = 0;

                // r: 0 at the hub, 1 at the part's edge; unit: metres per object unit
                float r = 0.6, unit = 1.0, radius = 0.2;
                if (_Hub.w > 1e-5)
                {
                    float3 axle = normalize(_Axle.xyz);
                    float3 from = v.positionOS - _Hub.xyz;
                    r = saturate(length(from - axle * dot(from, axle)) / _Hub.w);
                    unit = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                    radius = _Hub.w * unit;
                }
                float3 p = v.positionOS * unit;
                float mid = Noise3(p * 22.0 + 5.3);
                float fine = Noise3(p * 90.0 + 1.7);
                float px = length(fwidth(v.positionWS));
                float height = 0.0;

                if (_Disc > 0.5)
                {
                    // where the pads run: polished bright, scored in fine rings; the hat inside it stays dull and a little rusty
                    float band = smoothstep(0.42, 0.5, r) * (1.0 - smoothstep(0.96, 1.0, r));
                    float score = sin(r * radius * 2600.0 + mid * 2.0);
                    albedo = lerp(half3(0.30, 0.22, 0.17) * (0.8 + 0.4 * fine), half3(0.60, 0.61, 0.63) * (0.92 + 0.08 * score), band);
                    metallic = lerp(0.35, 0.95, band);
                    smoothness = lerp(0.2, 0.62, band);
                    height = band * score * 0.00006;

                    float heat = saturate(_Heat);
                    // warm steel tempers straw then blue, and keeps the colour as long as it is warm
                    float temper = smoothstep(0.12, 0.4, heat) * band * (0.6 + 0.4 * mid);
                    albedo = lerp(albedo, albedo * half3(0.62, 0.6, 1.0), temper * 0.55);
                    // hot: dull red at the edge of the band first, orange to yellow as it climbs
                    float hot = saturate((heat - 0.42) / 0.58);
                    hot = hot * hot * band * (0.75 + 0.25 * mid) * (0.6 + 0.4 * smoothstep(0.5, 0.85, r));
                    emission = hot * half3(3.2, 0.55, 0.06) + hot * hot * half3(2.4, 1.5, 0.3);
                }
                else
                {
                    // brake dust: dark, matt, thickest on the faces round the hub and thinning to the lip
                    float dust = saturate(_BrakeDust) * (0.4 + 0.6 * mid) * (1.0 - 0.5 * smoothstep(0.55, 1.0, r));
                    albedo = lerp(albedo, half3(0.085, 0.072, 0.06) * (0.8 + 0.4 * fine), dust * 0.85);
                    metallic = lerp(metallic, 0.0, dust);
                    smoothness = lerp(smoothness, 0.16, dust);
                    if (_Dirt > 0.001)
                    {
                        // road dirt is thrown outwards: it sits at the lip
                        float dirt = sqrt(_Dirt) * 0.7 * smoothstep(0.45, 1.0, r) * (0.35 + 0.65 * mid);
                        albedo = lerp(albedo, DryDirt(_DirtColor.rgb) * (0.85 + 0.3 * fine), dirt);
                        metallic = lerp(metallic, 0.0, dirt);
                        smoothness = lerp(smoothness, 0.08, dirt);
                    }
                }
                n = Bump(n, v.positionWS, height * saturate(1.3 - px * 300.0));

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
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = UniversalFragmentPBR(inputData, surface);
                // nothing brighter than a bright wall: no white flare. the glow is added after, it is meant to bloom
                float peak = max(color.r, max(color.g, color.b));
                color.rgb *= 1.0 / (1.0 + max(peak - 1.0, 0.0) * 0.6);
                color.rgb += emission;
                color.rgb = MixFog(color.rgb, v.fog);
                return half4(color.rgb, 1);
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
            struct DA { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct DV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            DV DNVert(DA v) { DV o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 DNFrag(DV v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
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
    }
    FallBack "Universal Render Pipeline/Lit"
}
