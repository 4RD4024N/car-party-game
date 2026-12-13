// the wood of the Spleef map Giant Kitchen (the butcher block under the tray, the rolling pin), read from the palette colour: warm
// browns get oiled grain running along _GrainDir (world, set by the map) and, on the tops, pale knife cuts (_Cuts); grey is the pin's
// steel, any other colour (the pin's red handles) glossy paint. Static scenery: patterns in the world.
Shader "CarParty/Spleef Kitchen Wood"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _GrainDir ("Grain direction (world)", Vector) = (0, 0, 1, 0)
        _Grain ("Grain", Range(0, 1)) = 0.6
        _GrainScale ("Ring spacing (1/m)", Float) = 0.45
        _Oil ("Wood smoothness", Range(0, 1)) = 0.38
        _Cuts ("Knife cuts", Range(0, 1)) = 0.5
        _Steel ("Steel smoothness", Range(0, 1)) = 0.65
        _Paint ("Paint smoothness", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _GrainDir;
            float _Grain, _GrainScale, _Oil, _Cuts, _Steel, _Paint;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        #include "SpleefShared.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SpleefVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            // thin cuts one way across the top: lines a metre or so apart, each only in some stretches
            float Cuts(float2 xz, float2 way, float salt)
            {
                float across = dot(xz, way) * 0.9;
                float run = dot(xz, float2(-way.y, way.x)) * 0.06;
                float keep = step(0.78, MapHash21(float2(floor(across), floor(run + MapHash21(float2(floor(across), salt)))) + salt));
                return keep * (1.0 - smoothstep(0.02, 0.06, abs(frac(across) - 0.5)));
            }

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;

                float hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                float sat = (hi - lo) / max(hi, 1e-3);
                float neutral = 1.0 - smoothstep(0.1, 0.18, sat);
                float wood = (1.0 - neutral) * smoothstep(0.17, 0.27, albedo.g / max(albedo.r, 1e-3));
                float paint = saturate(1.0 - neutral - wood);

                float3 along = normalize(float3(_GrainDir.x, 0.0, _GrainDir.z) + float3(0.0, 0.0, 1e-4));
                float3 side = float3(along.z, 0.0, -along.x);
                float a = dot(p, along), b = dot(p, side);
                float detail = saturate(1.5 - length(fwidth(float2(a * 0.05, (b + p.y) * _GrainScale))) * 3.0);

                // growth rings cut lengthwise: wavering stripes along the grain, with fine fibres
                float warp = MapFbm(float2(a * 0.015, b * 0.08)) * 3.0;
                float rings = pow(abs(sin(((b + p.y) * _GrainScale + warp) * 3.14159)), 8.0);
                float fibre = MapNoise(float2(a * 0.06, (b + p.y) * 3.0));
                float grain = _Grain * detail * (rings * 0.28 + (fibre - 0.5) * 0.14);
                albedo *= lerp(1.0, 1.0 - grain, wood);

                // knife cuts on the tops: fresh pale wood, dull
                float top = smoothstep(0.8, 0.95, n.y);
                float cut = max(Cuts(p.xz, float2(0.94, 0.34), 1.7), Cuts(p.xz, float2(-0.42, 0.91), 5.3)) * _Cuts * top * wood * detail;
                albedo *= 1.0 + cut * 0.3;

                float smoothness = wood * (_Oil - rings * 0.1 * _Grain - cut * 0.25) + neutral * _Steel + paint * _Paint;
                float metallic = neutral * 0.6;
                half3 colour = SpleefLit(input, n, v, (half3)albedo, (half)metallic, (half)saturate(smoothness), 1, 0);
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
