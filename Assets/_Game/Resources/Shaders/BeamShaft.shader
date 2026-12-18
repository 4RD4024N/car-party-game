// a headlight's beam in the night air (CarBeams' flat cone; uv.x: round it, uv.y: share of the way out). Barely there: as thick
// as the air it is seen through, drifting wisps with gaps between them instead of an even body, and lit the way mist is, mostly
// towards whoever looks into the lamp: from behind the car next to nothing of it shows. Added over the scene
Shader "Hidden/CarParty/Beam Shaft"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.92, 0.8, 1)
        _Strength ("Strength", Float) = 0
        _Air ("Lit air", Range(0, 1)) = 0.34
        _Behind ("Share of it seen from behind", Range(0, 1)) = 0.14
        _Wisps ("Wisps", Range(0, 1)) = 0.8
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
                float _Strength, _Air, _Behind, _Wisps, _Soft;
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
                // cubed: the outline melts away long before the cone ends
                float depthOfAir = min(chord * chord * chord * 2.0 / run, 2.0);

                // out of the lens, not stuck on it; then thinning fast, a faint rest of it far out
                float out1 = 1.0 - along;
                float fall = smoothstep(0.0, 0.07, along) * out1 * out1 * (0.12 + 0.88 * exp(-along * 5.0));

                // mist throws light on ahead: full into the lamp, a breath of it from the side and behind
                float ahead = dot(TransformObjectToWorldDir(float3(0, 0, 1)), view);
                const float g = 0.62;
                float phase = pow(abs((1.0 - g) * (1.0 - g) / (1.0 + g * g - 2.0 * g * ahead)), 1.5);
                phase = lerp(_Behind, 1.0, saturate(phase));
                float sceneZ = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                float soft = saturate((sceneZ - i.positionCS.w) / max(_Soft, 0.01));
                float close = saturate((i.positionCS.w - 0.6) / 1.5); // a camera inside it
                // the mask: slow banks of mist with finer wisps in them, standing in the world as the car drives through
                float3 at = i.positionWS + float3(_Time.y * 0.22, -_Time.y * 0.06, _Time.y * 0.14);
                float banks = MapFbm(at.xz * 0.45 + at.y * 0.8);
                float fine = MapNoise(at.xz * 2.3 + at.y * 3.1 + 5.0);
                float dust = lerp(1.0, smoothstep(0.3, 0.75, banks) * (0.55 + 0.9 * fine), _Wisps);
                return half4(_Color.rgb * (_Strength * _Air * fall * depthOfAir * phase * soft * close * dust), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
