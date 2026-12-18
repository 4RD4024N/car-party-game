// a headlight's beam in the night air (CarBeams' flat cone, uv.y: share of the way out): brightest at the lamp, as thick as the air
// it is seen through, soft where it meets a wall or the road, faint drifting dust. Added over the scene
Shader "Hidden/CarParty/Beam Shaft"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.92, 0.8, 1)
        _Strength ("Strength", Float) = 0
        _Air ("Lit air", Range(0, 1)) = 0.2
        _Soft ("Soft meeting (m)", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Shaders/MapShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength, _Air, _Soft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float along = i.uv.y;
                // metres of lit air the eye looks through here: the chord of the flat cone's cross-section (CarBeams.ShaftMesh),
                // nothing at its outline from wherever it is seen
                float2 size = lerp(float2(0.1, 0.07), float2(2.1, 0.42), along);
                float2 rim;
                sincos(i.uv.x * 6.2831853, rim.y, rim.x);
                float2 through = TransformWorldToObjectDir(view).xy / size;
                float run = max(length(through), 0.15);
                float chord = abs(dot(rim, through)) / run;
                float depthOfAir = min(chord * chord * 2.0 / run, 3.0);
                float out1 = 1.0 - along;
                float fall = out1 * out1 * out1 / (1.0 + along * along * 6.0);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((sceneZ - i.positionCS.w) / max(_Soft, 0.01));
                float close = saturate((i.positionCS.w - 0.6) / 1.5); // a camera inside it
                float3 drift = i.positionWS * 0.9 + float3(_Time.y * 0.25, -_Time.y * 0.05, _Time.y * 0.15);
                float dust = 0.72 + 0.56 * MapNoise(drift.xz + drift.y * 1.7);
                return half4(_Color.rgb * (_Strength * _Air * fall * depthOfAir * soft * close * dust), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
