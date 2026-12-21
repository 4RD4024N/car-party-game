// underglow pool on the ground (Cars.NeonUnderglow). The light comes from the tube rectangle: brightest in a band right under the
// tubes, still lit under the car, falling off like a lamp's (inverse square, soft) outside it. One pass lights the ground (multiplies
// what is there, so asphalt takes the colour like a lamp would, instead of a flat sticker), a weaker additive pass keeps it visible on
// dark ground. On a wet road (_MapWet) the glow runs out towards the camera as a reflection does.
Shader "Hidden/CarParty/Neon Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.2, 0.6, 1)
        _Fade ("Fade", Float) = 1
        _Size ("Quad size (m)", Vector) = (4, 6.5, 0, 0)
        _Rect ("Tube rectangle half size (m)", Vector) = (0.8, 1.9, 0, 0)
        _Reach ("Falloff outside (m)", Float) = 0.45
        _Light ("Lighting strength", Float) = 2.2
        _Glow ("Additive strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Fade;
            float4 _Size;
            float4 _Rect;
            float _Reach;
            float _Light;
            float _Glow;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; float2 toCamera : TEXCOORD2; };

        // 0 dry .. 1 wet road (HarbourNight)
        float _MapWet;

        Varyings Vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.uv = input.uv;
            o.fog = ComputeFogFactor(o.positionCS.z);
            // the camera's side of the quad, in its own plane (quad space, scaled to metres by _Size in the fragment)
            float3 eye = mul(GetWorldToObjectMatrix(), float4(_WorldSpaceCameraPos, 1.0)).xyz;
            o.toCamera = eye.xz - input.positionOS.xz;
            return o;
        }

        // how much light reaches this point of the ground, 0..~1.5
        float Intensity(float2 uv, float2 toCamera)
        {
            float2 p = (uv - 0.5) * _Size.xy;
            float2 edge = _Size.xy * 0.5 - abs(p);
            // wet: what lies towards the camera is drawn nearer the tubes, so the light runs out to the viewer as a streak
            float2 view = toCamera * _Size.xy;
            view *= rsqrt(max(dot(view, view), 1e-4));
            float towards = max(dot(p, view), 0.0);
            p -= view * towards * (0.65 * saturate(_MapWet));
            float2 q = abs(p) - _Rect.xy;
            // signed distance to the tube rectangle, negative under the car
            float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            float reach = max(_Reach, 0.05);
            // a lamp's falloff, softened at the tube: bright close by, a long faint tail
            float r = max(d, 0.0) / reach;
            float outside = 1.0 / (1.0 + 0.6 * r * r) * exp(-r * 0.35);
            float inside = lerp(0.6, 1.0, exp(min(d, 0.0) / 0.35));
            float i = d > 0.0 ? outside : inside;
            // hot band right under the tubes
            i += 0.6 * exp(-abs(d) / 0.1);
            // reaches nothing at the quad's border
            i *= smoothstep(0.0, reach, min(edge.x, edge.y));
            return i * saturate(_Fade);
        }
        ENDHLSL

        Pass
        {
            Name "NeonLight"
            Tags { "LightMode" = "UniversalForward" }
            // dst * (1 + src): lights the ground with its own albedo
            Blend DstColor One
            ZWrite Off
            // lies on the ground: pulled forward so it wins over it
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv, input.toCamera) * _Light);
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "NeonGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Varyings input) : SV_Target
            {
                half3 colour = _Color.rgb * (Intensity(input.uv, input.toCamera) * _Glow * (1.0 + 1.2 * saturate(_MapWet)));
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
