// power-up box shell (combat race pickups): model's palette colours, lit, power showing inside
// edges glow in _BaseColor (per box), slow breathing bands of light climb it
// fake box (_Fake 1): bands run down, glow stutters every couple of seconds
// mine (_Mine 1): unpainted colours, _GlowColor warning light beating (_Beat 0..1, set per frame, faster nearer a car)
Shader "CarParty/Fx Pickup"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Range(0, 6)) = 1.8
        _Bands ("Bands per metre", Float) = 1.6
        _Speed ("Band speed (m/s)", Float) = 0.55
        _Fake ("Fake box", Range(0, 1)) = 0
        _Mine ("Mine", Range(0, 1)) = 0
        [HDR] _GlowColor ("Mine light", Color) = (1, 0.12, 0.08, 1)
        _Beat ("Mine light beat", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GlowColor;
                float _Glow, _Bands, _Speed, _Fake, _Mine, _Beat;
            CBUFFER_END

            // 1 on a night map, 0.5 at dusk (MapLook)
            float _MapNight;
            // share of the box's glow kept at night: the night's exposure is opened up and its bloom starts lower
            static const half NightGlow = 0.2;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;  // w: fog
                float3 normalWS : TEXCOORD1;
                float3 uvHeight : TEXCOORD2;    // xy: uv, z: metres above the box's middle
                half3 sh : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uvHeight = float3(TRANSFORM_TEX(input.uv, _BaseMap), p.positionWS.y - UNITY_MATRIX_M._m13);
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 positionWS = i.positionWS.xyz;
                float3 n = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvHeight.xy).rgb * _BaseColor.rgb;

                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
                half3 rgb = albedo * (SampleSHPixel(i.sh, n) + sun.color * sun.shadowAttenuation * saturate(dot(n, sun.direction)));

                half rim = pow(1.0 - saturate(dot(n, view)), 2.5);
                float way = _Fake > 0.5 ? -1.0 : 1.0;
                half band = pow(0.5 + 0.5 * sin((i.uvHeight.z * _Bands - _Time.y * _Speed * _Bands * way) * 6.2832), 10.0);
                half breath = 0.78 + 0.22 * sin(_Time.y * 2.4);
                // fake's stutter: a blink every 2.3 s
                float beat = frac(_Time.y / 2.3);
                half stutter = _Fake * smoothstep(0.0, 0.02, beat) * (1.0 - smoothstep(0.05, 0.09, beat));

                if (_Mine > 0.5)
                    rgb += _GlowColor.rgb * _Glow * (0.04 + _Beat * (0.3 + rim * 0.9 + saturate(n.y) * 0.5));
                else
                    rgb += _BaseColor.rgb * _Glow * (rim * 1.1 + band * 0.8) * breath * (1.0 - 0.85 * stutter)
                         * lerp(1.0, NightGlow, smoothstep(0.0, 0.8, _MapNight));
                rgb = MixFog(rgb, i.positionWS.w);
                return half4(rgb, 1);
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
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GlowColor;
                float _Glow, _Bands, _Speed, _Fake, _Mine, _Beat;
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
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GlowColor;
                float _Glow, _Bands, _Speed, _Fake, _Mine, _Beat;
            CBUFFER_END
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex MapDepthVert
            #pragma fragment MapNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // same material buffer as the forward pass (SRP Batcher)
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GlowColor;
                float _Glow, _Bands, _Speed, _Fake, _Mine, _Beat;
            CBUFFER_END
            #define CARPARTY_MAP_DEPTH_PASSES
            #include "Assets/_Game/Shaders/MapShared.hlsl"
            ENDHLSL
        }

        UsePass "Hidden/Universal Render Pipeline/ObjectMotionVectorFallback/MOTIONVECTORS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
