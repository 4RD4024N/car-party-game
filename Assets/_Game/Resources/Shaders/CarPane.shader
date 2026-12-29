// see-through car glass (CarVisuals.DressTrim): windows, and the clear covers over the lamps
// _BaseColor: tint, alpha how much of what is behind it is hidden; _Mirror: how much of the surroundings it shows head on
// the mirrored light lies over the pane at full strength however clear the pane is (premultiplied)
Shader "CarParty/Car Pane"
{
    Properties
    {
        _BaseColor("Tint", Color) = (0.13,0.18,0.21,0.62)
        _BaseMap("Unused (the model's slot)", 2D) = "white" {}
        _Mirror("Mirrored head on", Range(0,1)) = 0.1
        _Dirt("Dirt", Range(0,1)) = 0
        _DirtColor("Dirt colour", Color) = (0.34,0.28,0.21,1)
        _Crack("Cracked", Range(0,1)) = 0
        _CrackScale("Crack cells (per metre, object space)", Float) = 3.5
        _CrackCenter("Where the cracks start (object space; w: radius)", Vector) = (0,0,0,0.9)
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _CrackCenter, _DirtColor;
            float4x4 _DirtFrame;
            float _Mirror, _Cull, _Crack, _CrackScale, _Dirt;
        CBUFFER_END
        #include "CarSurface.hlsl"
        #include "CarMirror.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2; float fog : TEXCOORD3;
            };
            V Vert(A v)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 Frag(V v) : SV_Target
            {
                float3 n = normalize(v.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                float3 carP, carN;
                CarSpace(_DirtFrame, v.positionWS, v.positionOS, n, carP, carN);
                half away = 1.0h - (half)saturate(dot(n, view));
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.positionWS));
                half3 lit = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);

                // looked through at a slant the pane is thicker
                half hides = lerp(_BaseColor.a, 1.0h, 0.35h * away * away * away);
                half3 tint = _BaseColor.rgb;
                half clean = 1.0h - 0.6h * (half)_Dirt;
                if (_Crack > 0.001)
                {
                    half crack = (half)(Cracks(v.positionOS, _CrackScale, _CrackCenter) * _Crack);
                    tint = lerp(tint, half3(0.74, 0.78, 0.80), crack);
                    hides = lerp(hides, 0.9h, crack);
                    clean *= 1.0h - 0.8h * crack;
                }
                half mirror = lerp((half)_Mirror, 0.8h, away * away * away * away) * clean;
                half3 color = tint * lit * hides * (1.0h - mirror);
                color += min(Surroundings(reflect(-view, n), carP), 1.2h) * mirror;
                float glint = pow(saturate(dot(n, normalize(sun.direction + view))), 700.0) * sun.shadowAttenuation;
                color += sun.color * (half)(glint * 1.5) * clean;

                half alpha = saturate(hides + mirror * (1.0h - hides));
                color = MixFogColor(color, unity_FogColor.rgb * alpha, v.fog);
                return half4(clamp(color, 0.0h, 8.0h), alpha);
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
    }
}
