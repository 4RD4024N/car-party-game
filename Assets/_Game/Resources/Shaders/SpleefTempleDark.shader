// the dark in the Ancient Temple's pit: black layers, each hiding part of what is under it (SpleefTempleModels.py, dark). No fog: the bottom stays black
// a breath of dark smoke drifts in each, fainter the lower: seen past the brim they slide over one another, which is what tells the eye how deep it goes
Shader "CarParty/Spleef Temple Dark"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Palette (unused)", 2D) = "white" {}
        _Strength ("What one layer hides", Range(0, 1)) = 0.26
        _Smoke ("Smoke", Color) = (0.27, 0.32, 0.35, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" }
        Pass
        {
            Name "Dark"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                half4 _Smoke;
            CBUFFER_END

            #include "Assets/_Game/Shaders/MapShared.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float deep : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                // metres under the court (the model's origin)
                o.deep = TransformObjectToWorld(float3(0, 0, 0)).y - o.positionWS.y;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float layer = input.deep * 1.7;
                float2 q = input.positionWS.xz * 0.075 + float2(layer * 3.1, layer * 1.3) + _Time.y * float2(0.035, 0.02) * (frac(layer * 0.37) - 0.3);
                half drift = MapNoise(q) * 0.65 + MapNoise(q * 2.7 + 5.0) * 0.35;
                half smoke = smoothstep(0.42, 0.85, drift) * saturate((47.0 - input.deep) / 32.0);
                return half4(_Smoke.rgb * smoke, _Strength);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
