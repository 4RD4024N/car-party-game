// a lit lamp's glow seen from in front: a soft camera-facing bloom with a faint level streak, added on top;
// the quad's object origin is the lamp, its corners (+-0.5) are spread over the view plane, so the renderer's own rotation and scale do not matter
Shader "Hidden/CarParty/Lamp Flare"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.95, 0.86, 1)
        _Strength ("Strength", Float) = 0
        _Size ("Size (m)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Flare"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
                float _Size;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            static const float Wide = 2.2; // the streak's reach, in glow sizes

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                // pulled toward the camera so the lamp's own glass does not cut into it
                float3 toCamera = normalize(_WorldSpaceCameraPos - centre);
                float3 p = centre + toCamera * 0.25 + (right * input.positionOS.x * Wide + up * input.positionOS.y) * _Size;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = input.positionOS.xy * 2;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float r = length(float2(p.x * Wide, p.y));
                float core = exp(-r * r * 18);
                float bloom = exp(-r * r * 4) * 0.35;
                float streak = exp(-p.y * p.y * 260) * saturate(1 - abs(p.x)) * 0.25;
                half3 c = _Color.rgb * ((core + bloom + streak) * _Strength);
                // soft cap on the brightest channel, the hue kept: piled-up flares stay their colour instead of a white wall
                c /= 1.0 + max(c.r, max(c.g, c.b)) * 0.5;
                // fog swallows it as it does the lamp
                c = MixFogColor(c, half3(0, 0, 0), input.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
