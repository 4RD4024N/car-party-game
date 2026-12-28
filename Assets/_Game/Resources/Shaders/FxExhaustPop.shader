// a bang in the exhaust (CarFx draws it at each tail pipe). Adds light
// T_ExhaustPop: a burst of gas, 16 frames from the side (rows 0-3) and from behind (rows 4-7); R light, G heat, B a second burst from behind
// mesh: two cards, TEXCOORD0 xy 0..1, z 0 the side one, 1 the one from behind; each turns to the eye, and the way it is looked at picks between them
Shader "CarParty/Fx Exhaust Pop"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Flipbook (data)", 2D) = "black" {}
        [HDR] _HotColor ("Heart", Color) = (2.7, 2.05, 1.25, 1)
        [HDR] _Color ("Flame", Color) = (2.4, 0.62, 0.06, 1)
        [HDR] _TailColor ("Dying", Color) = (0.95, 0.11, 0.015, 1)
        _Age ("Age", Range(0, 1)) = 0
        _Length ("Length (m)", Float) = 1
        _Width ("Width (m)", Float) = 0.5
        _Brightness ("Brightness", Range(0, 3)) = 1
        _Bend ("Sideways whip (xy)", Vector) = (0, 0, 0, 0)
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor, _Color, _TailColor;
                float4 _Bend;
                float _Age, _Length, _Width, _Brightness, _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 uvCard : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;      // this frame's and the next one's
                float4 cardFog : TEXCOORD1; // x: card, y: its share, z: fog, w: eye depth
                float blend : TEXCOORD2;
            };

            static const float SoftDepth = 0.1; // m: thins out over this much before it meets a surface

            // a frame's corner in the sheet, half a texel in from its neighbours
            float2 InFrame(float2 uv, float frame, float card)
            {
                float2 cell = float2(fmod(frame, 4.0), floor(frame / 4.0) + card * 4.0);
                uv = clamp(uv, float2(0.006, 0.012), float2(0.994, 0.988));
                return float2((cell.x + uv.x) / 4.0, 1.0 - (cell.y + 1.0 - uv.y) / 8.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float card = input.uvCard.z;
                float2 uv = input.uvCard.xy;
                float3 mouth = TransformObjectToWorld(float3(0, 0, 0));
                float3 way = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                float size = length(TransformObjectToWorldDir(float3(0, 0, 1), false));
                float3 whip = TransformObjectToWorldDir(float3(_Bend.xy, 0), false);
                float3 middle = mouth + way * (_Length * size * 0.4);
                float3 eye = normalize(GetCameraPositionWS() - middle);
                float along = abs(dot(eye, way));
                float behind = smoothstep(0.58, 0.84, along);

                float3 across = cross(way, eye);
                across = dot(across, across) > 1e-5 ? normalize(across) : float3(1, 0, 0);
                float3 position;
                if (card < 0.5)
                {
                    // from the side: along the pipe, turned about it to the eye; every other one upside down
                    float v = (uv.y - 0.5) * (frac(_Seed) < 0.5 ? 1.0 : -1.0);
                    position = mouth + way * (uv.x * _Length * size) + across * (v * _Width * size) + whip * (uv.x * uv.x * _Length);
                }
                else
                {
                    // from behind: flat to the eye, at any angle, further out as it burns
                    float3 up = normalize(cross(eye, across));
                    float turn = _Seed * 6.2832, s = sin(turn), c = cos(turn);
                    float2 q = uv - 0.5;
                    q = float2(q.x * c - q.y * s, q.x * s + q.y * c) * _Width * size;
                    float reach = 0.12 + 0.4 * _Age;
                    position = mouth + way * (_Length * size * reach) + whip * (reach * reach * _Length) + across * q.x + up * q.y;
                }
                o.positionCS = TransformWorldToHClip(position);
                float frame = saturate(_Age) * 15.0, first = floor(frame);
                o.uv = float4(InFrame(uv, first, card), InFrame(uv, min(first + 1.0, 15.0), card));
                o.blend = frame - first;
                o.cardFog = float4(card, card < 0.5 ? 1.0 - behind : behind, ComputeFogFactor(o.positionCS.z), -TransformWorldToView(position).z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 now = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).rgb;
                half3 next = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.zw).rgb;
                half3 s = lerp(now, next, i.blend);
                // two bursts were seen from behind
                half light = i.cardFog.x > 0.5 && frac(_Seed * 7.0) > 0.5 ? s.b : s.r;
                half heat = s.g;
                half3 rgb = lerp(_TailColor.rgb, _Color.rgb, smoothstep(0.12, 0.42, heat));
                rgb = lerp(rgb, _HotColor.rgb, smoothstep(0.58, 1.0, heat) * light);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                half soft = saturate((scene - i.cardFog.w) / SoftDepth);
                rgb *= light * light * (3.0 - 2.0 * light) * _Brightness * i.cardFog.y * soft;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                rgb *= saturate(ComputeFogIntensity(i.cardFog.z));
            #endif
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
