// obsidian floor of the Volcano Caldera tron map (the TronCalderaFloor model): black volcanic glass under URP lighting and
// shadows. Each plate lies a hair off level and the glass has slow ripples, so the sun's glint and what the glass mirrors
// break from plate to plate. The lava ring at the edge (a circle round _Center, _EdgeRadius now, lit _EdgeColor: all three
// set by the map) is mirrored in it as a warm streak towards the ring, and warms the last metres before it.
// Kept very dark: the lit glass is capped at _Cap so the cars' trails stay the brightest thing on it.
// UV0: palette cell. UV1 from the model (TronCaldera.py): two random numbers per plate, 0 where there is no plate.
Shader "CarParty/Tron Caldera Obsidian"
{
    Properties
    {
        [NoScaleOffset] [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.88
        _Sky ("Sky mirrored", Range(0, 1)) = 0.45
        _Cap ("Brightest the lit glass gets", Float) = 0.9
        _Tilt ("Plates off level (slope)", Range(0, 0.1)) = 0.03
        _Ripple ("Ripples in the glass (slope)", Range(0, 0.1)) = 0.012
        _RippleSize ("Ripple size (m)", Float) = 1.6
        _Center ("Middle of the floor (world)", Vector) = (0, 0, 0, 0)
        _EdgeRadius ("Edge radius now (m)", Float) = 1000
        [HDR] _EdgeColor ("Edge light now", Color) = (1.5, 0.75, 0.15, 1)
        _Mirror ("Edge mirrored in the glass", Range(0, 2)) = 0.5
        _MirrorHeight ("Mirrored light's height (m)", Float) = 5
        _Warm ("Warmth at the edge", Range(0, 1)) = 0.12
        _WarmReach ("Warmth reaches in (m)", Float) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EdgeColor;
            float4 _Center;
            float _Smoothness, _Sky, _Cap, _Tilt, _Ripple, _RippleSize, _EdgeRadius, _Mirror, _MirrorHeight, _Warm, _WarmReach;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #define CALDERA_DEPTH_PASSES
        #include "TronCalderaShared.hlsl"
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
                float2 plate : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uvPlate : TEXCOORD2;     // xy: palette, zw: the plate's two numbers
                float3 planFog : TEXCOORD3;     // xy: metres from the middle on the floor, z: fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uvPlate = float4(input.uv, input.plate);
                o.planFog = float3(o.positionWS.xz - _Center.xz, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 flatN = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float2 plan = input.planFog.xy;
                float r = length(plan);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvPlate.xy).rgb * _BaseColor.rgb;

                // the top only: a plate's own slope, and ripples that differ from plate to plate
                float2 plate = input.uvPlate.zw;
                float top = step(0.9, flatN.y);
                float2 slope = (plate - 0.55) * (2.2 * _Tilt) * step(0.05, plate.x + plate.y);
                float2 q = plan / max(_RippleSize, 0.05);
                float w = CalderaNoise(q * 0.5 + plate * 37.0);
                slope += float2(cos(q.x * 1.9 + w * 9.0 + plate.x * 40.0), cos(q.y * 2.3 - w * 7.0 + plate.y * 40.0)) * _Ripple;
                float3 n = normalize(float3(flatN.x - slope.x * top, flatN.y, flatN.z - slope.y * top));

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
                surface.albedo = base;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = _Sky;
                surface.alpha = 1;
                surface.emission = 0;

                half4 shaded = UniversalFragmentPBR(inputData, surface);
                half3 colour = min(shaded.rgb, _Cap);

                // the ring mirrored: follow the mirrored sight line out to the ring; the lower it meets the wall the brighter
                float3 sight = reflect(-v, n);
                float2 go = sight.xz;
                float a = max(dot(go, go), 1e-4);
                float b = dot(plan, go);
                float c = dot(plan, plan) - _EdgeRadius * _EdgeRadius;
                float run = max((-b + sqrt(max(b * b - a * c, 0.0))) / a, 0.0);
                float meets = run * abs(sight.y);
                half fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, v)), 5.0);
                half mirror = _Mirror * fresnel * exp(-meets / max(_MirrorHeight, 0.1));
                half warm = _Warm * exp(-max(_EdgeRadius - r, 0.0) / max(_WarmReach, 0.1));
                colour += _EdgeColor.rgb * ((mirror + warm) * top);

                colour = MixFog(colour, input.planFog.z);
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
            #pragma vertex CalderaShadowVert
            #pragma fragment CalderaShadowFrag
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
            #pragma vertex CalderaDepthVert
            #pragma fragment CalderaDepthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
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
