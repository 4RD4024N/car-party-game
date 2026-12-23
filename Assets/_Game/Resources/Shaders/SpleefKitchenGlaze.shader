// the Giant Kitchen's rounded things (ArtSource/Maps/_build/SpleefKitchenModels.py): colour from the palette, second UV x says what it is made of
// 0 enamel, 0.2 steel and copper, 0.4 matt (dough, paper, wood), 0.6 the oven's inside, 0.8 heating coil, 1 chocolate; y: light reaching it
// steel is drawn, not mirrored (metallic 0): a bright sky, a dark horizon line, the counter's warmth from below
Shader "CarParty/Spleef Kitchen Glaze"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Enamel ("Enamel smoothness", Range(0, 1)) = 0.6
        _Steel ("Steel smoothness", Range(0, 1)) = 0.55
        _Matt ("Matt smoothness", Range(0, 1)) = 0.22
        _Choc ("Chocolate smoothness", Range(0, 1)) = 0.7
        _Dark ("Dark chocolate", Color) = (0.36, 0.19, 0.11, 1)
        _Milk ("Milk chocolate", Color) = (0.56, 0.34, 0.2, 1)
        _Plain ("Plain matt wall (no model)", Range(0, 1)) = 0
        [HDR] _Ember ("Oven light", Color) = (1, 0.3, 0.06, 1)
        _Idle ("Oven glow at rest", Range(0, 1)) = 0.45
        _Heat ("Oven heat", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _Ember, _Dark, _Milk;
            float _Enamel, _Steel, _Matt, _Choc, _Idle, _Heat, _Plain;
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
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(SpleefVaryings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFog.xy).rgb * _BaseColor.rgb;
                float made = floor(input.uv2.x * 5.0 + 0.5), open = saturate(input.uv2.y);
                if (_Plain > 0.5)
                {
                    made = 2.0;
                    open = 1.0;
                    albedo = _BaseColor.rgb;
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 emission = 0.0;
                float smoothness = _Enamel, occlusion = lerp(0.35, 1.0, open);
                float glint = smoothstep(0.96, 0.985, saturate(dot(n, normalize(sun.direction + v)))) * sun.shadowAttenuation;
                if (made < 0.5) emission = glint * 0.45;
                else if (made < 1.5)
                {
                    float up = reflect(-v, n).y;
                    float mirror = lerp(0.62, 0.42, smoothstep(-0.7, -0.06, up));
                    mirror = lerp(mirror, 1.0, smoothstep(-0.03, 0.1, up)) + 0.25 * smoothstep(0.55, 0.9, up);
                    albedo *= mirror * 1.12 * lerp(half3(1.0, 0.93, 0.86), half3(0.95, 1.0, 1.06), smoothstep(-0.2, 0.1, up));
                    smoothness = _Steel;
                    emission = glint * 0.5;
                }
                else if (made < 2.5) smoothness = _Matt;
                else if (made < 3.5)
                {
                    smoothness = 0.2;
                    float flicker = 1.0 + 0.05 * sin(_Time.y * 7.0) * _Heat;
                    emission = albedo * _Ember.rgb * (open * open * lerp(_Idle, 2.4, _Heat) * 4.0 * flicker);
                    albedo *= 0.4;
                }
                else if (made < 4.5) emission = _Ember.rgb * lerp(0.8, 4.0, _Heat);
                else
                {
                    smoothness = _Choc;
                    albedo = lerp(_Dark.rgb, _Milk.rgb, smoothstep(0.1, 0.14, albedo.r));
                    occlusion *= 0.5;
                    emission = albedo * SampleSH(n) * 0.5 + half3(1.0, 0.86, 0.72) * glint * 0.4;
                }
                albedo *= lerp(0.45, 1.0, open);
                half3 colour = SpleefLit(input, n, v, albedo, 0.0, smoothness, occlusion, emission);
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

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack Off
}
